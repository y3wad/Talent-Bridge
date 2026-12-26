using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>
/// The sign-in state of one browser tab's connection (D90). The access token lives only here, in this server's
/// memory; the refresh token is also kept in the browser's protected storage so a page reload can sign back in.
/// The API client reads and renews the tokens; pages read <see cref="Account"/>.
/// </summary>
public sealed class AuthSession(ISessionStore store, TimeProvider time)
{
    /// <summary>The access token is renewed when it has less than this left.</summary>
    public static readonly TimeSpan RenewBefore = TimeSpan.FromSeconds(30);

    private string? accessToken;
    private DateTime accessTokenExpiresAt;
    private string? refreshToken;
    private bool remember;

    /// <summary>One refresh at a time for this connection.</summary>
    internal SemaphoreSlim RefreshLock { get; } = new(1, 1);

    /// <summary>Counts token changes, so a caller that waited for the lock can see that another call refreshed.</summary>
    internal int TokenVersion { get; private set; }

    public AccountInfo? Account { get; private set; }
    public bool IsSignedIn => Account is not null && refreshToken is not null;

    /// <summary>True once the stored session was read back (or found missing) after the page loaded.</summary>
    public bool Restored { get; private set; }

    /// <summary>Raised when the account or the sign-in state changes.</summary>
    public event Action? Changed;

    /// <summary>Raised when the session ended without the user signing out (the refresh token was refused).</summary>
    public event Action? Expired;

    internal string? AccessToken => accessToken;
    internal bool HasRefreshToken => refreshToken is not null;

    internal bool AccessTokenIsFresh =>
        accessToken is not null && accessTokenExpiresAt - time.GetUtcNow().UtcDateTime > RenewBefore;

    /// <summary>Keeps a new token pair: the access token in memory, the refresh token also in the browser.</summary>
    internal async Task StoreTokensAsync(TokenResponse tokens, bool? rememberChoice = null)
    {
        if (rememberChoice is { } choice)
            remember = choice;
        accessToken = tokens.AccessToken;
        accessTokenExpiresAt = tokens.AccessTokenExpiresAt.ToUniversalTime();
        refreshToken = tokens.RefreshToken;
        TokenVersion++;
        await store.SaveAsync(new StoredSession(tokens.RefreshToken, remember));
    }

    /// <summary>
    /// The refresh token to use now. The browser's copy wins when it differs: another tab of the same browser
    /// (with "Remember me") has already swapped the token, and using the old one would count as reuse and end every
    /// session of the account (backend reuse protection).
    /// </summary>
    internal async Task<string?> CurrentRefreshTokenAsync()
    {
        var stored = await store.LoadAsync();
        if (stored is not null && stored.RefreshToken != refreshToken)
        {
            refreshToken = stored.RefreshToken;
            remember = stored.Remember;
        }
        return refreshToken;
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

    /// <summary>Forgets the session here and in the browser. <paramref name="expired"/>: not the user's choice.</summary>
    internal async Task ClearAsync(bool expired)
    {
        var wasSignedIn = IsSignedIn;
        accessToken = null;
        refreshToken = null;
        Account = null;
        TokenVersion++;
        await store.ClearAsync();
        Changed?.Invoke();
        if (expired && wasSignedIn)
            Expired?.Invoke();
    }
}
