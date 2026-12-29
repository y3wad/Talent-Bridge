using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>
/// How far a student's registration is (D100): the address a code was sent to, and once the code was right, the proof
/// that registration asks for. <paramref name="Listed"/> is null for a university that is not in the list.
/// </summary>
public sealed record StartedRegistration(
    string Email,
    string UniversityName,
    UniversityOption? Listed,
    Guid AttemptId,
    DateTime CodeExpiresAt,
    DateTime ResendAt,
    string? Proof = null,
    DateTime? ProofExpiresAt = null)
{
    public bool IsConfirmed(DateTime now) => Proof is not null && ProofExpiresAt > now;
    public bool AwaitsCode(DateTime now) => Proof is null && CodeExpiresAt > now;
}

/// <summary>Keeps a started registration in the browser, so it goes on after a reload or a lost connection.</summary>
public interface IRegistrationStore
{
    Task<StartedRegistration?> LoadAsync();
    Task SaveAsync(StartedRegistration started);
    Task ClearAsync();
}

/// <summary>This tab's session storage, encrypted with this server's Data Protection keys like the session (D90). It ends with the tab.</summary>
public sealed class BrowserRegistrationStore(ProtectedSessionStorage storage) : IRegistrationStore
{
    private const string Key = "tb-registration";

    public async Task<StartedRegistration?> LoadAsync()
    {
        try
        {
            var kept = await storage.GetAsync<StartedRegistration>(Key);
            return kept.Success ? kept.Value : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            await storage.DeleteAsync(Key); // kept under other keys, or by an older version: start again
            return null;
        }
    }

    public async Task SaveAsync(StartedRegistration started) => await storage.SetAsync(Key, started);
    public async Task ClearAsync() => await storage.DeleteAsync(Key);
}
