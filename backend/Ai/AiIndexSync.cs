using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Ai;

/// <summary>What one re-sync did. <see cref="Available"/> is false when the text AI could not be reached.</summary>
public record AiIndexSyncReport(bool Available, int Checked, int Missing, int Indexed);

/// <summary>
/// Keeps the text AI's stored challenge vectors complete (D58). The service stores a challenge's vector when it
/// classifies it; after a fresh install or a lost vector file it would not know older challenges, and
/// recommendations would put them last. This asks the service which published challenges it is missing, and which of those
/// that wait for a university (D135), and sends their text again.
/// </summary>
public class AiIndexSync(AppDbContext db, IAiService ai, ILogger<AiIndexSync> logger)
{
    private const int BatchSize = 50;

    public async Task<AiIndexSyncReport> RunAsync(CancellationToken ct)
    {
        var ids = await db.Challenges.AsNoTracking()
            .Where(c => c.Status == ChallengeStatus.Open || c.Status == ChallengeStatus.Closed || c.Status == ChallengeStatus.PendingUniversity)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => c.Id)
            .ToListAsync(ct);
        if (ids.Count == 0)
            return new AiIndexSyncReport(true, 0, 0, 0);

        var missing = new List<Guid>();
        foreach (var chunk in ids.Chunk(1000))
        {
            var found = await ai.FindMissingAsync(chunk, ct);
            if (found is null)
                return new AiIndexSyncReport(false, ids.Count, 0, 0);
            missing.AddRange(found);
        }

        var categories = await db.Categories.AsNoTracking().OrderBy(c => c.Name).Select(c => c.Name).ToListAsync(ct);
        var indexed = 0;
        foreach (var batch in missing.Chunk(BatchSize))
        {
            var texts = await db.Challenges.AsNoTracking()
                .Where(c => batch.Contains(c.Id))
                .Select(c => new
                {
                    c.Id, c.Title, c.Description, c.Goals, c.Objectives, c.Deliverables, c.EvaluationCriteria,
                    c.Deadline, c.Difficulty, c.EstimatedHours, c.PostedByOrganizationId,
                    Skills = c.RequiredSkills.Select(s => s.Skill.Name).ToList(),
                })
                .ToListAsync(ct);
            var request = texts.Select(c => new ChallengeText(c.Id, c.Title, c.Description, c.Goals, c.Objectives,
                    c.Deliverables, c.EvaluationCriteria, c.Skills, c.Deadline, c.Difficulty?.ToString(), c.EstimatedHours,
                    categories, c.PostedByOrganizationId))
                .ToList();
            var count = await ai.IndexAsync(request, ct);
            if (count is null)
                return new AiIndexSyncReport(false, ids.Count, missing.Count, indexed);
            indexed += count.Value;
        }

        if (missing.Count > 0)
            logger.LogInformation("Re-sent {Indexed} of {Missing} challenges the text AI was missing.", indexed, missing.Count);
        return new AiIndexSyncReport(true, ids.Count, missing.Count, indexed);
    }
}

/// <summary>Runs <see cref="AiIndexSync"/> shortly after startup and then every <see cref="AiOptions.IndexSyncInterval"/>.</summary>
public class AiIndexSyncWorker(IServiceScopeFactory scopes, IOptions<AiOptions> options, ILogger<AiIndexSyncWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.BaseUrl))
            return; // no text AI configured
        try
        {
            await Task.Delay(options.Value.IndexSyncStartupDelay, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var report = await scope.ServiceProvider.GetRequiredService<AiIndexSync>().RunAsync(stoppingToken);
                    if (!report.Available)
                        logger.LogWarning("Text AI re-sync skipped: the service is unavailable.");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Text AI re-sync failed.");
                }
                await Task.Delay(options.Value.IndexSyncInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
