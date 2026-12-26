using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace TalentBridge.Auth;

/// <summary>What is kept in the browser between page loads: the refresh token only (D90).</summary>
public sealed record StoredSession(string RefreshToken, bool Remember);

/// <summary>Where the refresh token is kept between page loads.</summary>
public interface ISessionStore
{
    Task<StoredSession?> LoadAsync();
    Task SaveAsync(StoredSession session);
    Task ClearAsync();
}

/// <summary>
/// The browser's storage, encrypted with this server's Data Protection keys (D90): local storage with "Remember me"
/// (kept after the browser closes, until the token expires), otherwise session storage (ends with the tab). The
/// browser cannot read or change the token. Works only after the first interactive render (it uses JS interop).
/// </summary>
public sealed class BrowserSessionStore(ProtectedLocalStorage local, ProtectedSessionStorage session, ILogger<BrowserSessionStore> logger)
    : ISessionStore
{
    private const string Key = "tb-session";

    public async Task<StoredSession?> LoadAsync() =>
        await TryGetAsync(local) ?? await TryGetAsync(session);

    public async Task SaveAsync(StoredSession stored)
    {
        if (stored.Remember)
        {
            await local.SetAsync(Key, stored);
            await session.DeleteAsync(Key);
        }
        else
        {
            await session.SetAsync(Key, stored);
            await local.DeleteAsync(Key);
        }
    }

    public async Task ClearAsync()
    {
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
