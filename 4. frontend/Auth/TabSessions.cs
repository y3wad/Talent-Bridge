using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>Section "Sessions". See README, "Settings".</summary>
public sealed class TabSessionOptions
{
    public const string SectionName = "Sessions";

    /// <summary>How many sign-ins without "Remember me" this server keeps in memory at most.</summary>
    public int MaxTabSessions { get; set; } = 10_000;

    /// <summary>How long after its last tab was closed such a sign-in ends (D109). A page that is loaded again is back long before.</summary>
    public TimeSpan EndAfterClosing { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long it lasts without a connected tab when nothing said that the tab was closed (D109): a sleeping computer, a
    /// lost connection, or a browser that crashed.
    /// </summary>
    public TimeSpan EndWhenUnused { get; set; } = TimeSpan.FromHours(8);
}

/// <summary>
/// The tokens of a session and the account they belong to. Right after a page load only the refresh token is known and,
/// with "Remember me", the email.
/// </summary>
internal sealed record TokenPair(
    string? AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt, string? Email)
{
    public static TokenPair From(TokenResponse tokens) => new(
        tokens.AccessToken, tokens.AccessTokenExpiresAt.ToUniversalTime(),
        tokens.RefreshToken, tokens.RefreshTokenExpiresAt.ToUniversalTime(), tokens.Email);
}

/// <summary>An open tab, as <see cref="TabSessions"/> tells it about its session. Called from other tabs' connections.</summary>
internal interface IOpenTab
{
    /// <summary>The key by which the page in the browser says that it closes (D109). Another one after each page load.</summary>
    string PageKey { get; }

    /// <summary>The session has a new token pair: keep it in this tab's storage.</summary>
    void TokensChanged();

    /// <summary>The session ended in another tab, by signing out or because its token was refused.</summary>
    void Ended(TabSession session);
}

/// <summary>One sign-in without "Remember me", shared by the tab it was made in and the tabs duplicated from it.</summary>
internal sealed class TabSession(string id, string? browser, TokenPair tokens)
{
    private volatile TokenPair? tokens = tokens;

    public string Id { get; set; } = id;
    public string? Browser { get; } = browser;

    /// <summary>The newest pair. Null: the session ended.</summary>
    public TokenPair? Tokens { get => tokens; set => tokens = value; }

    /// <summary>One renewal at a time for all the tabs.</summary>
    public SemaphoreSlim RenewalLock { get; } = new(1, 1);

    /// <summary>The connected tabs.</summary>
    public List<IOpenTab> Tabs { get; } = [];

    /// <summary>
    /// The keys of the pages that did not say that they closed, also without a connection: that page may be asleep.
    /// </summary>
    public HashSet<string> Pages { get; } = new(StringComparer.Ordinal);

    /// <summary>When the last page said that it closed. Null: a page is still there.</summary>
    public DateTime? ClosedAt { get; set; }

    /// <summary>Since when no tab is connected.</summary>
    public DateTime? UnusedSince { get; set; }

    public DateTime ExpiresAt { get; set; } = tokens.RefreshTokenExpiresAt;
    public long LastUsed { get; set; }

    /// <summary>
    /// False for a copy opened in another browser until the API has accepted its token: until then it takes no place
    /// in the list, so opening copies again and again cannot push out other sessions.
    /// </summary>
    public bool Listed { get; set; } = true;

    public bool BelongsTo(string? otherBrowser) => Browser is not null && otherBrowser is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Browser), Encoding.ASCII.GetBytes(otherBrowser));
}

/// <summary>
/// The sign-ins without "Remember me" on this server (D97). Duplicating a tab copies its stored session, so the copies
/// share one refresh token, and the backend takes the second use of a swapped token for theft (D29, D94). Here the
/// copies find each other by the session ID stored with the token: they renew once, one at a time, and every open tab
/// gets the new pair. A tab that slept or reloaded takes the newest pair from here before it calls the API.
/// <para>
/// A copy in a browser with another <see cref="BrowserKey"/> is never given the newer pair. It goes on alone with the
/// token it has, so the backend's protection against a stolen token still works.
/// </para>
/// <para>
/// A browser restores the storage of a closed tab when it is opened again. So a page tells this server when it closes
/// (D109), and the sign-in ends when none is back within a minute (<see cref="ClosedTabs"/>). A page that is only loaded
/// again says the same and is back at once.
/// </para>
/// </summary>
public sealed class TabSessions(IOptions<TabSessionOptions> options, TimeProvider time)
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, TabSession> sessions = new(StringComparer.Ordinal);
    private readonly List<string> unused = []; // refresh tokens of stored sessions that were too old to go on
    private long uses;

    /// <summary>How many are kept, ended ones included.</summary>
    internal int Count { get { lock (gate) return sessions.Count; } }

    /// <summary>A new sign-in in this tab.</summary>
    internal TabSession Start(IOpenTab tab, string? browser, TokenPair tokens)
    {
        lock (gate)
            return Join(tab, new TabSession(BrowserKey.NewKey(), browser, tokens));
    }

    /// <summary>
    /// The page loaded with a stored session: a reload, a duplicated tab, or one that slept. Its tokens are null when
    /// the session already ended: in another tab, because its tabs were closed, or unused for too long.
    /// </summary>
    internal TabSession Open(IOpenTab tab, string? browser, StoredSession stored)
    {
        var own = new TokenPair(null, default, stored.RefreshToken, stored.ExpiresAt ?? Now.AddDays(1), Email: null);
        lock (gate)
        {
            RemoveExpired();
            if (stored.SessionId is not { } id || !sessions.TryGetValue(id, out var found))
            {
                if (stored.SavedAt + options.Value.EndWhenUnused > Now || stored.SavedAt is null)
                    return Join(tab, new TabSession(stored.SessionId ?? BrowserKey.NewKey(), browser, own));
                // This server was started again since, so only the browser knows when it was used. Not listed under its ID: a
                // copy of the tab may have been used until now.
                unused.Add(stored.RefreshToken);
                return new TabSession(BrowserKey.NewKey(), browser, own) { Listed = false, Tokens = null };
            }
            if (!found.BelongsTo(browser))
                return Join(tab, new TabSession(BrowserKey.NewKey(), browser, own) { Listed = false });
            KeepNewest(found, own);
            return Join(tab, found);
        }
    }

    /// <summary>
    /// The session to renew, asked again each time: it may have been pushed out of the list, and a tab that reloaded
    /// after that has started it again.
    /// </summary>
    internal TabSession Current(IOpenTab tab, TabSession session)
    {
        lock (gate)
        {
            if (session.Tokens is not { } tokens)
                return session;
            if (sessions.TryGetValue(session.Id, out var found) && found != session)
            {
                if (found.BelongsTo(session.Browser))
                {
                    session.Tabs.Remove(tab);
                    session.Pages.Remove(tab.PageKey);
                    KeepNewest(found, tokens);
                    return Join(tab, found);
                }
                session.Id = BrowserKey.NewKey(); // another browser has the ID now
            }
            List(session);
            return session;
        }
    }

    /// <summary>A renewal or a password change: every open tab of the session gets the new pair.</summary>
    internal void Publish(TabSession session, TokenPair tokens)
    {
        IOpenTab[] tabs;
        lock (gate)
        {
            session.Tokens = tokens;
            session.ExpiresAt = tokens.RefreshTokenExpiresAt;
            session.Listed = true;
            List(session);
            tabs = [.. session.Tabs];
        }
        foreach (var tab in tabs)
            tab.TokensChanged();
    }

    /// <summary>
    /// Ends the session in every tab. The tokens are forgotten, but the ID stays until the last refresh token would
    /// have expired: a tab that slept is then told that the session ended, instead of sending the API an old token,
    /// which would end the account's sessions on other devices too.
    /// </summary>
    internal void End(TabSession session, IOpenTab by)
    {
        IOpenTab[] others;
        lock (gate)
        {
            session.Tokens = null;
            others = [.. session.Tabs.Where(t => t != by)];
            session.Tabs.Clear();
            session.Pages.Clear();
        }
        foreach (var tab in others)
            tab.Ended(session);
    }

    /// <summary>The tab signed in again, or signed out. The session stays for the tabs that share it.</summary>
    internal void Leave(IOpenTab tab, TabSession session)
    {
        lock (gate)
        {
            Remove(tab, session);
            if (session.Pages.Remove(tab.PageKey) && session.Pages.Count == 0)
                session.ClosedAt = Now;
        }
    }

    /// <summary>The tab's connection ended. Unless its page says that it closed, it may be asleep and come back.</summary>
    internal void Disconnect(IOpenTab tab, TabSession session)
    {
        lock (gate)
            Remove(tab, session);
    }

    /// <summary>A page said that it closes, or is loaded again (D109). It can come before or after the end of its connection.</summary>
    internal void Close(string pageKey, string? browser)
    {
        lock (gate)
        {
            if (sessions.Values.FirstOrDefault(s => s.Pages.Contains(pageKey)) is not { } session || !session.BelongsTo(browser))
                return;
            session.Pages.Remove(pageKey);
            if (session.Tabs.Find(t => t.PageKey == pageKey) is { } tab)
                Remove(tab, session);
            if (session.Pages.Count == 0)
                session.ClosedAt = Now;
        }
    }

    /// <summary>
    /// Ends the sessions whose tabs were all closed a minute ago, or that no tab used for 8 hours (D109). Returns their
    /// refresh tokens, for the API to revoke. A tab that is opened again is told that the session ended.
    /// </summary>
    internal IReadOnlyList<string> EndUnused()
    {
        lock (gate)
        {
            var tokens = new List<string>(unused);
            unused.Clear();
            foreach (var session in sessions.Values.Where(s => s.Tabs.Count == 0
                && (s.ClosedAt + options.Value.EndAfterClosing <= Now || s.UnusedSince + options.Value.EndWhenUnused <= Now)))
            {
                if (session.Tokens is not { } newest || !session.RenewalLock.Wait(0)) // a renewal is on its way: next time
                    continue;
                tokens.Add(newest.RefreshToken);
                session.Tokens = null;
                session.Pages.Clear();
                session.RenewalLock.Release();
            }
            return tokens;
        }
    }

    private TabSession Join(IOpenTab tab, TabSession session)
    {
        List(session);
        if (session.Tokens is not null && !session.Tabs.Contains(tab))
        {
            session.Tabs.Add(tab);
            session.Pages.Add(tab.PageKey);
            session.ClosedAt = session.UnusedSince = null;
        }
        return session;
    }

    private void Remove(IOpenTab tab, TabSession session)
    {
        if (session.Tabs.Remove(tab) && session.Tabs.Count == 0)
            session.UnusedSince = Now;
    }

    private void List(TabSession session)
    {
        session.LastUsed = ++uses;
        if (!session.Listed || sessions.ContainsKey(session.Id))
            return;
        RemoveExpired();
        while (sessions.Count >= Math.Max(1, options.Value.MaxTabSessions))
            sessions.Remove(sessions.Values.MinBy(s => (s.Tabs.Count > 0, s.LastUsed))!.Id);
        sessions.Add(session.Id, session);
    }

    /// <summary>After a restart of this server a tab with an older token may have come first.</summary>
    private static void KeepNewest(TabSession session, TokenPair other)
    {
        if (session.Tokens is { } held && held.RefreshToken != other.RefreshToken && other.RefreshTokenExpiresAt > held.RefreshTokenExpiresAt)
        {
            session.Tokens = other;
            session.ExpiresAt = other.RefreshTokenExpiresAt;
        }
    }

    private void RemoveExpired()
    {
        foreach (var expired in sessions.Values.Where(s => s.ExpiresAt <= Now).ToList())
            sessions.Remove(expired.Id);
    }

    private DateTime Now => time.GetUtcNow().UtcDateTime;
}
