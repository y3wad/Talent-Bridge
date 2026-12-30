using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace TalentBridge.Auth;

/// <summary>
/// What is kept in the browser between page loads (D90): the refresh token. With "Remember me" also the account's email,
/// so the other tabs see when another account signs in (null in an entry of an older version). Without it, the ID by
/// which duplicated tabs find each other on this server, when the token expires (D97), and when it was saved: that is less
/// than 15 minutes before the last use (D109).
/// </summary>
public sealed record StoredSession(
    string RefreshToken, bool Remember, string? SessionId = null, DateTime? ExpiresAt = null, string? Email = null, DateTime? SavedAt = null);

/// <summary>The account that a tab with "Remember me" shows. It is kept in that tab, for its next page load (D90).</summary>
/// <param name="Cancelled">An action of this account was cancelled, because another account signed in.</param>
/// <param name="Before">The account that the tab showed before this one, until the user closes the notice about it.</param>
public sealed record TabAccount(string Email, bool Cancelled = false, TabAccount? Before = null);

/// <summary>Where the refresh token is kept between page loads.</summary>
public interface ISessionStore
{
    /// <summary>This tab's own session first, then the remembered one.</summary>
    Task<StoredSession?> LoadAsync();

    /// <summary><paramref name="signIn"/>: a new sign-in, which replaces what the browser kept before it.</summary>
    Task SaveAsync(StoredSession session, bool signIn = false);

    /// <summary><paramref name="remembered"/>: also the session kept with "Remember me", which other tabs may use.</summary>
    Task ClearAsync(bool remembered = true);

    /// <summary>The account that this tab showed last. Null: none, or one without "Remember me".</summary>
    Task<TabAccount?> LoadTabAccountAsync();

    Task SaveTabAccountAsync(TabAccount account);
}

/// <summary>
/// The browser's storage, encrypted with this server's Data Protection keys (D90): local storage with "Remember me"
/// (kept after the browser closes, until the token expires), otherwise session storage (ends with the tab; duplicating
/// the tab copies it, D97, and opening a closed tab again brings it back, D109). The browser cannot read or change the
/// token. Works only after the first interactive render (it uses JS interop).
/// </summary>
public sealed class BrowserSessionStore(ProtectedLocalStorage local, ProtectedSessionStorage session, ILogger<BrowserSessionStore> logger)
    : ISessionStore
{
    private const string Key = "tb-session"; // js/app.js listens for changes of this one
    private const string TabAccountKey = "tb-account";

    public async Task<StoredSession?> LoadAsync() =>
        await TryGetAsync<StoredSession>(session, Key) ?? await TryGetAsync<StoredSession>(local, Key);

    public async Task SaveAsync(StoredSession stored, bool signIn = false)
    {
        if (stored.Remember)
        {
            await local.SetAsync(Key, stored);
            await session.DeleteAsync(Key);
            if (signIn)
                await SaveTabAccountAsync(new TabAccount(stored.Email!));
        }
        else
        {
            await session.SetAsync(Key, stored);
            if (signIn)
            {
                await local.DeleteAsync(Key);
                await session.DeleteAsync(TabAccountKey);
            }
        }
    }

    public async Task ClearAsync(bool remembered = true)
    {
        if (remembered)
            await local.DeleteAsync(Key);
        await session.DeleteAsync(Key);
        await session.DeleteAsync(TabAccountKey);
    }

    public Task<TabAccount?> LoadTabAccountAsync() => TryGetAsync<TabAccount>(session, TabAccountKey);

    public async Task SaveTabAccountAsync(TabAccount account) => await session.SetAsync(TabAccountKey, account);

    private async Task<T?> TryGetAsync<T>(ProtectedBrowserStorage storage, string key) where T : class
    {
        try
        {
            var result = await storage.GetAsync<T>(key);
            return result.Success ? result.Value : null;
        }
        catch (CryptographicException)
        {
            // Saved under other Data Protection keys (lost or replaced): unreadable, so start signed out.
            logger.LogInformation("A stored session could not be read with the current Data Protection keys; it was removed.");
            await storage.DeleteAsync(key);
            return null;
        }
    }
}
