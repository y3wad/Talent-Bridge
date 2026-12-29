using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace TalentBridge.Auth;

/// <summary>What a visitor has started in this tab and waits for an email.</summary>
public interface IKeptInTab
{
    static abstract string StorageKey { get; }
}

/// <summary>Keeps it in the browser, so it goes on after a reload or a lost connection (D100).</summary>
public interface ITabStore<T> where T : class, IKeptInTab
{
    Task<T?> LoadAsync();
    Task SaveAsync(T started);
    Task ClearAsync();
}

/// <summary>This tab's session storage, encrypted with this server's Data Protection keys like the session (D90). It ends with the tab.</summary>
public sealed class BrowserTabStore<T>(ProtectedSessionStorage storage) : ITabStore<T> where T : class, IKeptInTab
{
    public async Task<T?> LoadAsync()
    {
        try
        {
            var kept = await storage.GetAsync<T>(T.StorageKey);
            return kept.Success ? kept.Value : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            await storage.DeleteAsync(T.StorageKey); // kept under other keys, or by an older version: start again
            return null;
        }
    }

    public async Task SaveAsync(T started) => await storage.SetAsync(T.StorageKey, started);
    public async Task ClearAsync() => await storage.DeleteAsync(T.StorageKey);
}
