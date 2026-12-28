using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace TalentBridge.Auth;

/// <summary>
/// What is kept in the browser between page loads (D90): the refresh token and, without "Remember me", the ID by which
/// duplicated tabs find each other on this server, and when the token expires (D97).
/// </summary>
public sealed record StoredSession(string RefreshToken, bool Remember, string? SessionId = null, DateTime? ExpiresAt = null);

/// <summary>Where the refresh token is kept between page loads.</summary>
public interface ISessionStore
{
    /// <summary>This tab's own session first, then the remembered one.</summary>
    Task<StoredSession?> LoadAsync();

    /// <summary><paramref name="signIn"/>: a new sign-in, which replaces what the browser kept before it.</summary>
    Task SaveAsync(StoredSession session, bool signIn = false);

    /// <summary><paramref name="remembered"/>: also the session kept with "Remember me", which other tabs may use.</summary>
    Task ClearAsync(bool remembered = true);
}

/// <summary>
/// The browser's storage, encrypted with this server's Data Protection keys (D90): local storage with "Remember me"
/// (kept after the browser closes, until the token expires), otherwise session storage (ends with the tab; duplicating
/// the tab copies it, D97). The browser cannot read or change the token. Works only after the first interactive render
/// (it uses JS interop).
/// </summary>
public sealed class BrowserSessionStore(ProtectedLocalStorage local, ProtectedSessionStorage session, ILogger<BrowserSessionStore> logger)
    : ISessionStore
{
    private const string Key = "tb-session";

    public async Task<StoredSession?> LoadAsync() =>
        await TryGetAsync(session) ?? await TryGetAsync(local);

    public async Task SaveAsync(StoredSession stored, bool signIn = false)
    {
        if (stored.Remember)
        {
            await local.SetAsync(Key, stored);
            await session.DeleteAsync(Key);
        }
        else
        {
            await session.SetAsync(Key, stored);
            if (signIn)
                await local.DeleteAsync(Key);
        }
    }

    public async Task ClearAsync(bool remembered = true)
    {
        if (remembered)
            await local.DeleteAsync(Key);
        await session.DeleteAsync(Key);
    }

    private async Task<StoredSession?> TryGetAsync(ProtectedBrowserStorage storage)
    {
        try
        {
            var result = await storage.GetAsync<StoredSession>(Key);
            return result.Success ? result.Value : null;
        }
        catch (CryptographicException)
        {
            // Saved under other Data Protection keys (lost or replaced): unreadable, so start signed out.
            logger.LogInformation("A stored session could not be read with the current Data Protection keys; it was removed.");
            await storage.DeleteAsync(Key);
            return null;
        }
    }
}
