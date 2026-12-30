using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>
/// The sign-in state of one browser tab's connection (D90). The access token lives only in this server's memory; the
/// refresh token is also kept in the browser's protected storage so a page reload can sign back in. Without "Remember
/// me" the tokens are shared with the tabs duplicated from this one (<see cref="TabSessions"/>, D97); with it, tabs
/// share them through the browser's storage. The API client reads and renews the tokens; pages read
/// <see cref="Account"/>.
/// <para>
/// A connection belongs to one account. When another account signs in with "Remember me" in another tab, this one is
/// replaced (<see cref="IsReplaced"/>) and the page is loaded again as the new account.
/// </para>
/// </summary>
public sealed class AuthSession(ISessionStore store, TimeProvider time, TabSessions tabSessions, BrowserKey browser, ILogger<AuthSession> logger)
    : IOpenTab, IDisposable
{
    /// <summary>The access token is renewed when it has less than this left.</summary>
    public static readonly TimeSpan RenewBefore = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim rememberedLock = new(1, 1);
    private TokenPair? remembered;  // with "Remember me": this connection's own copy
    private TabSession? shared;     // without it: the session of this tab and its duplicates

    /// <summary>The page in the browser gets it (SessionGate.razor) and gives it back when it closes (D109). Never logged.</summary>
    public string PageKey { get; } = BrowserKey.NewKey();

    public AccountInfo? Account { get; private set; }
    public bool IsSignedIn => Account is not null && Tokens is not null;

    /// <summary>True once the stored session was read back (or found missing) after the page loaded.</summary>
    public bool Restored { get; private set; }

    /// <summary>
    /// True once the browser remembers another account than this connection's. From then on the connection has no tokens
    /// and takes no others, so nothing that was started as the old account can be sent as the new one. SessionGate.razor
    /// then loads the page again.
    /// </summary>
    public bool IsReplaced { get; private set; }

    /// <summary>The account that this tab showed before, until the user closes the notice about it (AccountNotice.razor).</summary>
    public TabAccount? Before { get; private set; }

    /// <summary>Raised when the account or the sign-in state changes.</summary>
    public event Action? Changed;

    /// <summary>
    /// Raised when the session ended without the user signing out in this tab: the refresh token was refused, or the
    /// user signed out in a duplicate of the tab.
    /// </summary>
    public event Action? Expired;

    /// <summary>
    /// Runs work that another tab caused on this tab's own connection. Set by SessionGate.razor to the component's
    /// InvokeAsync.
    /// </summary>
    internal Func<Func<Task>, Task> RunOnTab { get; set; } = work => work();

    internal TokenPair? Tokens => shared is { } session ? session.Tokens : remembered;

    internal bool IsFresh(TokenPair? tokens) =>
        tokens?.AccessToken is not null && tokens.AccessTokenExpiresAt - time.GetUtcNow().UtcDateTime > RenewBefore;

    /// <summary>Keeps the tokens of a new sign-in. An older session of this tab stays with its duplicates.</summary>
    internal async Task SignInAsync(TokenResponse tokens, bool remember)
    {
        using var held = await LockTokensAsync(default); // a renewal of the older session is finished first
        if (IsReplaced)
            return;
        LeaveShared();
        Before = null;
        var pair = TokenPair.From(tokens);
        remembered = remember ? pair : null;
        shared = remember ? null : tabSessions.Start(this, browser.Value, pair);
        await store.SaveAsync(ToStore()!, signIn: true);
    }

    /// <summary>
    /// Keeps a renewed pair, or the one that a password change returned. Without "Remember me" every open tab of the
    /// session keeps it, without waiting for the browser: a tab that cannot be reached takes it from this server when
    /// it reloads. The session is the one that was held, so its other tabs get the pair even when this one was closed.
    /// </summary>
    internal async Task RenewAsync(HeldTokens held, TokenResponse tokens)
    {
        var pair = TokenPair.From(tokens);
        if (held.Session is not null)
        {
            tabSessions.Publish(held.Session, pair);
            return;
        }
        await LoadRememberedAsync(); // another account may have signed in during the call, and its session must stay
        if (IsReplaced)
            return;
        if (IsOther(pair.Email)) // the browser's copy had no email (an older version), and was another account's
        {
            await store.SaveAsync(ToStore(pair));
            Replace();
            return;
        }
        remembered = pair;
        await store.SaveAsync(ToStore(pair));
    }

    /// <summary>After a page load: takes up the stored session. False: there is none, or it ended in another tab.</summary>
    internal async Task<bool> ResumeAsync()
    {
        if (await store.LoadAsync() is not { } stored)
            return false;
        if (stored.Remember)
        {
            remembered = new TokenPair(null, default, stored.RefreshToken, default, stored.Email);
            return true;
        }
        shared = tabSessions.Open(this, browser.Value, stored);
        if (shared.Tokens is not { } newest)
        {
            await ForgetAsync(expired: false, alsoRemembered: false);
            return false;
        }
        if (newest.RefreshToken != stored.RefreshToken)
            await store.SaveAsync(ToStore()!);
        return true;
    }

    /// <summary>
    /// Waits until no other call renews or ends this session: a call of this connection or, without "Remember me", of
    /// any tab that shares the session.
    /// </summary>
    internal async Task<HeldTokens> LockTokensAsync(CancellationToken ct)
    {
        while (shared is { } session)
        {
            await session.RenewalLock.WaitAsync(ct);
            if (shared == session)
            {
                shared = tabSessions.Current(this, session);
                if (shared == session)
                    return new HeldTokens(session, session.RenewalLock);
            }
            session.RenewalLock.Release(); // it changed while this call waited
        }
        await rememberedLock.WaitAsync(ct);
        return new HeldTokens(null, rememberedLock);
    }

    /// <summary>
    /// The refresh token to use now. With "Remember me" the browser's copy wins when it differs: another tab of the
    /// same browser has already swapped the token, and using the old one would count as reuse and end every session of
    /// the account (backend reuse protection). Null: no session, or the browser's copy is another account's.
    /// </summary>
    internal async Task<string?> CurrentRefreshTokenAsync()
    {
        if (await LoadRememberedAsync() is { } stored)
            remembered = remembered! with { RefreshToken = stored.RefreshToken };
        return Tokens?.RefreshToken;
    }

    /// <summary>Another tab changed the session that the browser remembers: is it still this account's?</summary>
    internal async Task CheckRememberedAsync()
    {
        using var held = await LockTokensAsync(default); // after a renewal in progress
        await LoadRememberedAsync();
    }

    /// <summary>
    /// After a page load, once the account is known. True: this tab showed another account before, so it has to open
    /// the home page of this one.
    /// </summary>
    internal async Task<bool> SwitchedAsync()
    {
        if (remembered is null || Account is not { } account)
            return false;
        var tab = await store.LoadTabAccountAsync();
        var switched = tab is not null && !IsSame(tab.Email, account.Email);
        if (tab is null || switched)
            await store.SaveTabAccountAsync(tab = new TabAccount(account.Email, Before: tab is null ? null : tab with { Before = null }));
        Before = tab.Before;
        return switched;
    }

    /// <summary>An action of the replaced account was not sent. The page that opens next tells the user.</summary>
    internal async Task NoteCancelledAsync()
    {
        if (Account is { } account)
            await store.SaveTabAccountAsync(new TabAccount(account.Email, Cancelled: true));
    }

    /// <summary>The user has read which account the tab showed before.</summary>
    public async Task CloseNoticeAsync()
    {
        Before = null;
        Changed?.Invoke();
        if (Account is { } account)
            await store.SaveTabAccountAsync(new TabAccount(account.Email));
    }

    internal void SetAccount(AccountInfo account)
    {
        Account = account;
        Changed?.Invoke();
    }

    internal void MarkRestored()
    {
        Restored = true;
        Changed?.Invoke();
    }

    /// <summary>
    /// Forgets the session here, in the browser and in the tabs that share it. <paramref name="expired"/>: not the
    /// user's choice.
    /// </summary>
    internal async Task EndAsync(HeldTokens held, bool expired)
    {
        if (held.Session is not null)
            tabSessions.End(held.Session, by: this);
        else
            await LoadRememberedAsync();
        if (IsReplaced)
            return; // what the browser remembers is another account's
        // Without "Remember me", a refused token says nothing about a session that another tab remembers.
        await ForgetAsync(expired, alsoRemembered: held.Session is null || !expired);
    }

    void IOpenTab.TokensChanged() => _ = OnTabAsync(async () =>
    {
        if (shared is not null && ToStore() is { } stored)
            await store.SaveAsync(stored);
    });

    void IOpenTab.Ended(TabSession session) => _ = OnTabAsync(async () =>
    {
        if (shared == session) // not when this tab has signed in again since
            await ForgetAsync(expired: true, alsoRemembered: false);
    });

    /// <summary>The connection ended: the tab was closed or reloaded, or it slept too long.</summary>
    public void Dispose()
    {
        if (shared is not null)
            tabSessions.Disconnect(this, shared);
        shared = null;
    }

    private async Task OnTabAsync(Func<Task> work)
    {
        try
        {
            await RunOnTab(work);
        }
        catch (Exception ex)
        {
            // Usually a tab that is asleep or just closed. It gets the news from TabSessions when it reloads.
            logger.LogInformation("A tab could not be told about its session ({Error}).", ex.GetType().Name);
        }
    }

    private async Task ForgetAsync(bool expired, bool alsoRemembered)
    {
        var wasSignedIn = Account is not null;
        LeaveShared();
        remembered = null;
        Account = null;
        Before = null;
        try
        {
            await store.ClearAsync(alsoRemembered);
        }
        finally
        {
            Changed?.Invoke();
            if (expired && wasSignedIn)
                Expired?.Invoke();
        }
    }

    /// <summary>
    /// With "Remember me": this account's session as the browser keeps it now. When the browser keeps another account's,
    /// this connection is replaced.
    /// </summary>
    private async Task<StoredSession?> LoadRememberedAsync()
    {
        if (remembered is null || await store.LoadAsync() is not { Remember: true } stored)
            return null;
        if (!IsOther(stored.Email))
            return stored;
        Replace();
        return null;
    }

    private void Replace()
    {
        logger.LogInformation("Another account signed in in this browser. The tab goes over to it.");
        remembered = null;
        IsReplaced = true;
        Changed?.Invoke();
    }

    /// <summary>False also while one of the two is not known (an entry of an older version).</summary>
    private bool IsOther(string? email) => remembered?.Email is { } own && email is not null && !IsSame(own, email);

    private static bool IsSame(string one, string other) => one.Equals(other, StringComparison.OrdinalIgnoreCase);

    private void LeaveShared()
    {
        if (shared is not null)
            tabSessions.Leave(this, shared);
        shared = null;
    }

    /// <summary>Null: the session has ended.</summary>
    private StoredSession? ToStore() => Tokens is { } tokens ? ToStore(tokens) : null;

    private StoredSession ToStore(TokenPair tokens) => shared is null
        ? new StoredSession(tokens.RefreshToken, Remember: true, Email: tokens.Email)
        : new StoredSession(tokens.RefreshToken, Remember: false, shared.Id, tokens.RefreshTokenExpiresAt, SavedAt: time.GetUtcNow().UtcDateTime);
}

/// <summary>
/// The right to renew or end a session, until disposed. <see cref="Session"/> is null with "Remember me" and when
/// signed out.
/// </summary>
internal sealed class HeldTokens(TabSession? session, SemaphoreSlim renewalLock) : IDisposable
{
    public TabSession? Session { get; } = session;
    public void Dispose() => renewalLock.Release();
}
