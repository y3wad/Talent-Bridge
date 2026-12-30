using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using backend.Common;
using backend.Models;
using Microsoft.Extensions.Options;

namespace backend.Auth;

/// <summary>
/// Rate limits on the anonymous account endpoints (D70, D82) and on GET /health (D77), from the <c>RateLimits</c>
/// section. Every number is configuration; the defaults are below.
/// </summary>
public class AuthRateLimitOptions
{
    public const string SectionName = "RateLimits";

    /// <summary>Login attempts per IP address (any outcome).</summary>
    public int LoginPerIp { get; set; } = 60;
    public int LoginPerIpWindowMinutes { get; set; } = 1;

    /// <summary>Failed logins per email and IP address; a success resets the pair.</summary>
    public int LoginFailuresPerEmailAndIp { get; set; } = 10;
    public int LoginFailureWindowMinutes { get; set; } = 15;

    /// <summary>Failed logins per email across all addresses; past it, attempts are slowed down, never blocked.</summary>
    public int LoginFailuresPerEmail { get; set; } = 50;
    public int LoginFailuresPerEmailWindowMinutes { get; set; } = 60;
    public int LoginSlowdownMinMilliseconds { get; set; } = 2000;
    public int LoginSlowdownStepMilliseconds { get; set; } = 250;
    public int LoginSlowdownMaxMilliseconds { get; set; } = 5000;

    public int RegisterPerIp { get; set; } = 100;
    public int RegisterPerEmail { get; set; } = 5;
    public int RegisterWindowMinutes { get; set; } = 15;

    /// <summary>IP ranges in CIDR notation (for example partner campuses) whose addresses register with a higher limit.</summary>
    public string[] TrustedNetworks { get; set; } = [];
    public int RegisterPerTrustedIp { get; set; } = 1000;

    /// <summary>Refresh requests carry no email, so only the address is limited; token reuse is caught by D29.</summary>
    public int RefreshPerIp { get; set; } = 120;
    public int RefreshWindowMinutes { get; set; } = 1;

    /// <summary>Wrong two-factor codes per account (D86); a success resets them.</summary>
    public int TwoFactorFailuresPerAccount { get; set; } = 5;
    public int TwoFactorFailureWindowMinutes { get; set; } = 15;

    /// <summary>Two-factor code attempts per IP address (any outcome, D86).</summary>
    public int TwoFactorAttemptsPerIp { get; set; } = 30;
    public int TwoFactorAddressWindowMinutes { get; set; } = 15;

    /// <summary>Password changes per IP address (any outcome, D92). Failures per account share TwoFactorFailuresPerAccount.</summary>
    public int PasswordPerIp { get; set; } = 10;
    public int PasswordWindowMinutes { get; set; } = 15;

    /// <summary>GET /health calls per IP address (D77). The Docker probe calls from 127.0.0.1 inside the container,
    /// a counter of its own, about twice a minute.</summary>
    public int HealthPerIp { get; set; } = 60;
    public int HealthWindowMinutes { get; set; } = 1;

    /// <summary>The most keys each in-memory counter store holds; when full, the oldest go first.</summary>
    public int MaxTrackedKeys { get; set; } = 100_000;

    /// <summary>The trusted ranges, parsed; a wrong entry stops the startup.</summary>
    public IReadOnlyList<IPNetwork> ParseTrustedNetworks() =>
        TrustedNetworks.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n =>
            IPNetwork.TryParse(n.Trim(), out var network)
                ? network
                : throw new InvalidOperationException(
                    $"{SectionName}:TrustedNetworks entry \"{n}\" is not an IP range. Use CIDR notation, for example 10.20.0.0/16.")).ToList();
}

/// <summary>Names of the per-IP policies in Program.cs, used with [EnableRateLimiting] on the auth endpoints.</summary>
public static class AuthRateLimitPolicies
{
    public const string Login = "auth-login";
    public const string Register = "auth-register";
    /// <summary>Asking for an email code and sending one in (D100): the numbers of registration, counted on their own.</summary>
    public const string EmailCode = "auth-email-code";
    public const string EmailCodeConfirm = "auth-email-code-confirm";
    /// <summary>The same two steps for a forgotten password (D103), again with the numbers of registration.</summary>
    public const string PasswordReset = "auth-password-reset";
    public const string PasswordResetConfirm = "auth-password-reset-confirm";
    /// <summary>And for two-factor authentication reset by email: asking for the code, and confirming or cancelling (D108).</summary>
    public const string TwoFactorReset = "auth-two-factor-reset";
    public const string TwoFactorResetConfirm = "auth-two-factor-reset-confirm";
    public const string Refresh = "auth-refresh";
    public const string Password = "auth-password";

    /// <summary>
    /// The address a client is counted under. For IPv6 it is the network of 64 bits: a home or a phone gets at least that
    /// much, so whoever was counted by single addresses could take a new one for every try (D125).
    /// </summary>
    public static IPAddress? ClientAddress(HttpContext context)
    {
        var address = ExactAddress(context);
        if (address is not { AddressFamily: AddressFamily.InterNetworkV6 })
            return address;
        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();
        return new IPAddress(bytes);
    }

    /// <summary>The address as it is, for comparing it with configured networks; IPv4 written as IPv6 is read as IPv4.</summary>
    public static IPAddress? ExactAddress(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        return address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address;
    }
}

/// <summary>
/// The per-email limits for login and registration (D82), in bounded in-memory stores, per server instance.
/// </summary>
public sealed class AuthAttemptLimiter(IOptions<AuthRateLimitOptions> options, ILogger<AuthAttemptLimiter> logger, TimeProvider? time = null)
{
    private readonly AuthRateLimitOptions _o = options.Value;
    private readonly RateLimitCounterStore _pairFailures = new(
        TimeSpan.FromMinutes(Math.Max(1, options.Value.LoginFailureWindowMinutes)), options.Value.MaxTrackedKeys, time);
    private readonly RateLimitCounterStore _emailFailures = new(
        TimeSpan.FromMinutes(Math.Max(1, options.Value.LoginFailuresPerEmailWindowMinutes)), options.Value.MaxTrackedKeys, time);
    private readonly RateLimitCounterStore _registrations = new(
        TimeSpan.FromMinutes(Math.Max(1, options.Value.RegisterWindowMinutes)), options.Value.MaxTrackedKeys, time);

    /// <summary>Keys held by the three stores (for tests and diagnostics).</summary>
    public int TrackedKeys => _pairFailures.Count + _emailFailures.Count + _registrations.Count;

    /// <summary>How long this email and address must wait, when their failures reached the limit; otherwise null.</summary>
    public TimeSpan? LoginBlocked(string email, string address)
    {
        var (count, retryAfter) = _pairFailures.Peek(PairKey(email, address));
        return count >= Math.Max(1, _o.LoginFailuresPerEmailAndIp) ? retryAfter : null;
    }

    /// <summary>The wait before this login attempt: zero until the email's failures across addresses reach the cap.</summary>
    public TimeSpan LoginDelay(string email)
    {
        var cap = Math.Max(1, _o.LoginFailuresPerEmail);
        var (count, _) = _emailFailures.Peek(Key(email));
        if (count < cap)
            return TimeSpan.Zero;
        var ms = Math.Min(Math.Max(0, _o.LoginSlowdownMaxMilliseconds),
            Math.Max(0, _o.LoginSlowdownMinMilliseconds) + (long)Math.Max(0, _o.LoginSlowdownStepMilliseconds) * (count - cap));
        return TimeSpan.FromMilliseconds(ms);
    }

    /// <summary>Counts a wrong email or password for the pair and for the email.</summary>
    public void LoginFailed(string email, string address)
    {
        _pairFailures.Increment(PairKey(email, address));
        if (_emailFailures.Increment(Key(email)) == Math.Max(1, _o.LoginFailuresPerEmail))
            logger.LogWarning(
                "Failed logins for account {AccountRef} reached {Cap} in {Minutes} minutes from several addresses; further attempts are slowed down.",
                AccountRef(email), _o.LoginFailuresPerEmail, _o.LoginFailuresPerEmailWindowMinutes);
    }

    /// <summary>A successful login clears its pair's failures; the email's cross-address count stays.</summary>
    public void LoginSucceeded(string email, string address) => _pairFailures.Reset(PairKey(email, address));

    /// <summary>Takes one registration attempt for the email; when its limit is used up, returns how long to wait.</summary>
    public TimeSpan? TryRegister(string email)
    {
        var key = Key(email);
        var (count, retryAfter) = _registrations.Peek(key);
        if (count >= Math.Max(1, _o.RegisterPerEmail))
            return retryAfter;
        _registrations.Increment(key);
        return null;
    }

    private static string Key(string email) => string.IsNullOrWhiteSpace(email) ? string.Empty : EmailNormalizer.Normalize(email);

    private static string PairKey(string email, string address) => Key(email) + "|" + address;

    /// <summary>A short, stable reference to an account for logs, without the email itself (D73).</summary>
    public static string AccountRef(string email) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Key(email))))[..12];
}

/// <summary>Plain-language 429 answers with a Retry-After header (D53, D70).</summary>
public static class RateLimitAnswers
{
    /// <summary>"Try again in a minute.", "Try again in 12 minutes." or, from an hour and a half on, "Try again in 5 hours."</summary>
    public static string TryAgainIn(TimeSpan? retryAfter)
    {
        if (retryAfter is not { } wait)
            return "Try again later.";
        var minutes = (int)Math.Ceiling(Math.Max(1, wait.TotalSeconds) / 60);
        return minutes switch
        {
            <= 1 => "Try again in a minute.",
            < 90 => $"Try again in {minutes} minutes.",
            _ => $"Try again in {(int)Math.Ceiling(wait.TotalHours)} hours."
        };
    }

    public static void SetRetryAfter(HttpResponse response, TimeSpan? retryAfter)
    {
        if (retryAfter is { } wait)
            response.Headers.RetryAfter = ((int)Math.Ceiling(Math.Max(1, wait.TotalSeconds))).ToString();
    }

    /// <summary>The message for a per-IP limit, by policy.</summary>
    public static string ForAddress(string? policy, TimeSpan? retryAfter) => policy switch
    {
        AuthRateLimitPolicies.Login => "Too many sign-in attempts from this network. " + TryAgainIn(retryAfter),
        AuthRateLimitPolicies.Register or AuthRateLimitPolicies.EmailCode or AuthRateLimitPolicies.EmailCodeConfirm => "Too many registrations from this network. " + TryAgainIn(retryAfter),
        AuthRateLimitPolicies.PasswordReset or AuthRateLimitPolicies.PasswordResetConfirm => "Too many password resets from this network. " + TryAgainIn(retryAfter),
        AuthRateLimitPolicies.TwoFactorReset or AuthRateLimitPolicies.TwoFactorResetConfirm => "Too many two-factor attempts from this network. " + TryAgainIn(retryAfter),
        AuthRateLimitPolicies.Refresh => "Too many session refreshes from this network. " + TryAgainIn(retryAfter),
        AuthRateLimitPolicies.Password => "Too many password changes from this network. " + TryAgainIn(retryAfter),
        HealthEndpoint.RateLimitPolicy => "Too many health checks from this address. " + TryAgainIn(retryAfter),
        _ => "Too many applications from this address. Try again later."
    };
}
