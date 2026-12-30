using backend.Data;
using Microsoft.EntityFrameworkCore;

namespace backend.Auth;

/// <summary>
/// Deletes refresh tokens that expired more than 30 days ago, at startup and then every day (D106). They have had no
/// use since they expired, and every refresh adds a new one.
/// </summary>
public sealed class RefreshTokenCleanup(IServiceScopeFactory scopes, TimeProvider time, ILogger<RefreshTokenCleanup> logger) : BackgroundService
{
    public static readonly TimeSpan KeptAfterExpiry = TimeSpan.FromDays(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var deleted = await DeleteOldAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), time.GetUtcNow().UtcDateTime, stoppingToken);
                if (deleted > 0)
                    logger.LogInformation("Deleted {Count} refresh token(s) that expired more than {Days} days ago.", deleted, KeptAfterExpiry.Days);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Expired refresh tokens could not be deleted; it is tried again in a day.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public static Task<int> DeleteOldAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var limit = now - KeptAfterExpiry;
        return db.RefreshTokens.Where(t => t.ExpiresAt < limit).ExecuteDeleteAsync(ct);
    }
}
