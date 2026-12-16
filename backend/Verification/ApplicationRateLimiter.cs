using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace backend.Verification;

/// <summary>
/// Limits ID proof applications per applicant email (D53): <see cref="VerificationOptions.ApplyPerEmailLimit"/>
/// attempts per <see cref="VerificationOptions.ApplyWindowMinutes"/>, counting refused attempts too. The per-IP limit
/// in Program.cs is a wider guard against floods; this one is the narrow, per-applicant limit. Kept in memory, so it
/// is per server instance.
/// </summary>
public sealed class ApplicationRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;

    public ApplicationRateLimiter(IOptions<VerificationOptions> options)
    {
        var permits = Math.Max(1, options.Value.ApplyPerEmailLimit);
        var window = TimeSpan.FromMinutes(Math.Max(1, options.Value.ApplyWindowMinutes));
        _limiter = PartitionedRateLimiter.Create<string, string>(email =>
            RateLimitPartition.GetFixedWindowLimiter(email, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = window,
                QueueLimit = 0
            }));
    }

    /// <summary>Takes one attempt for the (normalized) email; false when its limit for the window is used up.</summary>
    public bool TryAcquire(string email)
    {
        using var lease = _limiter.AttemptAcquire(email);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
