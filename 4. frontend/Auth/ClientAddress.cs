using System.Net;

namespace TalentBridge.Auth;

/// <summary>
/// The user's IP address for this browser tab's connection (D88). Read from the page request by App.razor and set
/// once when the interactive part starts; the API client sends it in X-Forwarded-For on every call, so the backend
/// counts its per-IP limits per user and not for the whole frontend server.
/// </summary>
public sealed class ClientAddress
{
    public string? Value { get; private set; }

    /// <summary>Takes the first valid address and ignores later calls, so it cannot change during the session.</summary>
    public void Set(string? address)
    {
        if (Value is null && IPAddress.TryParse(address, out var parsed))
            Value = (parsed.IsIPv4MappedToIPv6 ? parsed.MapToIPv4() : parsed).ToString();
    }
}
