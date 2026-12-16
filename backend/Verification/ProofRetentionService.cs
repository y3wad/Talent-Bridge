using backend.Data;
using backend.Models;
using backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Verification;

/// <summary>
/// Retention job (D11, D53): a set number of days after the Admin's decision, deletes the ID image, clears a rejected
/// application's password hash and sets <see cref="StudentVerification.ProofDeletedAt"/>. Runs at startup, then on an interval.
/// </summary>
public class ProofRetentionService(
    IServiceScopeFactory scopes, IOptions<VerificationOptions> options, ILogger<ProofRetentionService> logger) : BackgroundService
{
    private const int BatchSize = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.RetentionCheckInterval;
        if (interval <= TimeSpan.Zero)
            interval = TimeSpan.FromHours(24);

        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var files = scope.ServiceProvider.GetRequiredService<IFileStorage>();
                var cleared = await RunOnceAsync(db, files, options.Value.RetentionDays, stoppingToken);
                if (cleared > 0)
                    logger.LogInformation("Retention: deleted {Count} ID image(s) past the retention period.", cleared);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Retention job failed; it runs again at the next interval.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Clears every decided ID proof application past the retention period. Returns how many were cleared.</summary>
    public static async Task<int> RunOnceAsync(AppDbContext db, IFileStorage files, int retentionDays, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(-Math.Max(0, retentionDays));
        var total = 0;
        while (true)
        {
            var due = await db.StudentVerifications
                .Where(v => v.Method == VerificationMethod.StudentIdProof
                            && v.Status != VerificationStatus.Pending
                            && v.ReviewedAt <= cutoff
                            && v.ProofDeletedAt == null)
                .OrderBy(v => v.Id)
                .Take(BatchSize)
                .ToListAsync(ct);
            if (due.Count == 0)
                return total;

            foreach (var application in due)
            {
                if (application.ProofReference is not null)
                    await files.DeleteAsync(application.ProofReference, ct);
                application.MarkProofDeleted();
            }
            await db.SaveChangesAsync(ct);
            total += due.Count;
        }
    }
}
