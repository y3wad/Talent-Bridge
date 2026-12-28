using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>
/// The sign-in state of one browser tab's connection (D90). The access token lives only in this server's memory; the
/// refresh token is also kept in the browser's protected storage so a page reload can sign back in. Without "Remember
/// me" the tokens are shared with the tabs duplicated from this one (<see cref="TabSessions"/>, D97); with it, tabs
/// share them through the browser's storage. The API client reads and renews the tokens; pages read
/// <see cref="Account"/>.
/// </summary>
public sealed class AuthSession(ISessionStore store, TimeProvider time, TabSessions tabSessions, BrowserKey browser, ILogger<AuthSession> logger)
    : IOpenTab, IDisposable
{
    /// <summary>The access token is renewed when it has less than this left.</summary>
    public static readonly TimeSpan RenewBefore = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim rememberedLock = new(1, 1);
    private TokenPair? remembered;  // with "Remember me": this connection's own copy
    private TabSession? shared;     // without it: the session of this tab and its duplicates

    public AccountInfo? Account { get; private set; }
    public bool IsSignedIn => Account is not null && Tokens is not null;

    /// <summary>True once the stored session was read back (or found missing) after the page loaded.</summary>
    public bool Restored { get; private set; }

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
        LeaveShared();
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
        remembered = pair;
        await store.SaveAsync(ToStore()!);
    }

    /// <summary>After a page load: takes up the stored session. False: there is none, or it ended in another tab.</summary>
    internal async Task<bool> ResumeAsync()
    {
        if (await store.LoadAsync() is not { } stored)
            return false;
        if (stored.Remember)
        {
            remembered = new TokenPair(null, default, stored.RefreshToken, default);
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
    /// the account (backend reuse protection).
    /// </summary>
    internal async Task<string?> CurrentRefreshTokenAsync()
    {
        if (shared is not null || remembered is null)
            return Tokens?.RefreshToken;
        if (await store.LoadAsync() is { Remember: true } stored && stored.RefreshToken != remembered.RefreshToken)
            remembered = remembered with { RefreshToken = stored.RefreshToken };
        return remembered.RefreshToken;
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

    /// <summary>The tab was closed or reloaded.</summary>
    public void Dispose() => LeaveShared();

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

    private void LeaveShared()
    {
        if (shared is not null)
            tabSessions.Leave(this, shared);
        shared = null;
    }

    /// <summary>Null: the session has ended.</summary>
    private StoredSession? ToStore() => Tokens is not { } tokens ? null
        : shared is null ? new StoredSession(tokens.RefreshToken, Remember: true)
        : new StoredSession(tokens.RefreshToken, Remember: false, shared.Id, tokens.RefreshTokenExpiresAt);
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
