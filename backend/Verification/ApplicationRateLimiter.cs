using backend.Auth;
using backend.Common;
using Microsoft.Extensions.Options;

namespace backend.Verification;

/// <summary>
/// Limits ID proof applications per applicant email (D53): <see cref="VerificationOptions.ApplyPerEmailLimit"/>
/// attempts per <see cref="VerificationOptions.ApplyWindowMinutes"/>, counting refused attempts too. The per-IP limit
/// in Program.cs is a wider guard against floods; this one is the narrow, per-applicant limit. Kept in a bounded
/// in-memory store (D82), so it is per server instance and starts empty after a restart.
/// </summary>
public sealed class ApplicationRateLimiter(IOptions<VerificationOptions> options, IOptions<AuthRateLimitOptions> limits)
{
    private readonly int _permits = Math.Max(1, options.Value.ApplyPerEmailLimit);
    private readonly RateLimitCounterStore _attempts = new(
        TimeSpan.FromMinutes(Math.Max(1, options.Value.ApplyWindowMinutes)), limits.Value.MaxTrackedKeys);

    /// <summary>Takes one attempt for the (normalized) email; false when its limit for the window is used up.</summary>
    public bool TryAcquire(string email)
    {
        if (_attempts.Peek(email).Count >= _permits)
            return false;
        _attempts.Increment(email);
        return true;
    }
}
