using System.ComponentModel.DataAnnotations;
using backend.Challenges;
using backend.Common;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Notifications;

/// <summary>Settings of the notifications (D104), from the <c>Notifications</c> section.</summary>
public class NotificationOptions
{
    public const string SectionName = "Notifications";

    public int KeepDays { get; set; } = 90;

    /// <summary>How often the server looks for challenges whose deadline has passed, and deletes old notifications.</summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(5);
}

/// <summary>
/// The website writes the text from the kind. <see cref="Title"/> is the challenge, the position or the major;
/// <see cref="Name"/> the person, team, university, college or company; <see cref="TargetId"/> the challenge or team it leads to.
/// </summary>
public record NotificationResponse(long Id, NotificationKind Kind, string Title, string? Name, string? TargetId, DateTime CreatedAt, bool Read);

public record UnreadNotificationsResponse(int Unread);

/// <summary>Marks everything up to this notification as read, so that one which came in the meantime stays unread.</summary>
public record ReadNotificationsRequest([Range(1, long.MaxValue)] long UpToId);

/// <summary>An account's own notifications (D104).</summary>
public class NotificationService(AppDbContext db)
{
    public const int MaxPageSize = 50;

    public async Task<PagedResponse<NotificationResponse>> ListAsync(Viewer viewer, bool unread, int page, int pageSize, CancellationToken ct)
    {
        (page, pageSize) = (Math.Clamp(page, 1, 100_000), Math.Clamp(pageSize, 1, MaxPageSize));
        var own = Of(viewer).Where(n => !unread || n.ReadAt == null);
        var items = await own.OrderByDescending(n => n.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(n => new NotificationResponse(n.Id, n.Kind, n.Title, n.Name, n.TargetId, n.CreatedAt, n.ReadAt != null)).ToListAsync(ct);
        return new PagedResponse<NotificationResponse>(items, await own.CountAsync(ct), page, pageSize);
    }

    public async Task<UnreadNotificationsResponse> UnreadAsync(Viewer viewer, CancellationToken ct) =>
        new(await Of(viewer).CountAsync(n => n.ReadAt == null, ct));

    public async Task<ServiceResult<UnreadNotificationsResponse>> MarkReadAsync(Viewer viewer, long id, CancellationToken ct)
    {
        if (!await Of(viewer).AnyAsync(n => n.Id == id, ct))
            return ServiceResult<UnreadNotificationsResponse>.Fail(ServiceError.NotFound, "Notification not found.");
        await MarkAsync(Of(viewer).Where(n => n.Id == id), ct);
        return await UnreadAsync(viewer, ct);
    }

    public async Task<UnreadNotificationsResponse> MarkReadUpToAsync(Viewer viewer, long id, CancellationToken ct)
    {
        await MarkAsync(Of(viewer).Where(n => n.Id <= id), ct);
        return await UnreadAsync(viewer, ct);
    }

    private IQueryable<Notification> Of(Viewer viewer)
    {
        var email = viewer.Email;
        return db.Notifications.Where(n => n.AccountEmail == email);
    }

    private static Task MarkAsync(IQueryable<Notification> notifications, CancellationToken ct) =>
        notifications.Where(n => n.ReadAt == null).ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, DateTime.UtcNow), ct);
}

/// <summary>What no request does: tells evaluators that a deadline has passed, and deletes old notifications.</summary>
public class NotificationUpkeep(AppDbContext db, IOptions<NotificationOptions> options)
{
    // A server that was off for longer than this has other news.
    private static readonly TimeSpan LooksBack = TimeSpan.FromDays(7);

    /// <summary>
    /// Once per deadline: a challenge whose deadline is moved and passes again is told again. Closing a challenge early
    /// tells the evaluators at once (<see cref="Notifier.NotifySolutionsToScoreAsync"/>). Returns how many challenges.
    /// </summary>
    public async Task<int> TellAboutDeadlinesAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var since = now - LooksBack;
        var ended = await db.Challenges.Where(c => c.Status == ChallengeStatus.Open && c.Deadline <= now && c.Deadline > since
                && c.Submissions.Any(s => s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.UnderReview))
            .ToListAsync(ct);
        var told = 0;
        foreach (var challenge in ended)
        {
            var target = challenge.Id.ToString();
            if (await db.Notifications.AnyAsync(n => n.Kind == NotificationKind.SolutionsToScore && n.TargetId == target && n.CreatedAt >= challenge.Deadline, ct))
                continue;
            await db.NotifySolutionsToScoreAsync(challenge, ct);
            told++;
        }
        await db.SaveChangesAsync(ct);
        return told;
    }

    public Task<int> DeleteOldAsync(CancellationToken ct)
    {
        var before = DateTime.UtcNow.AddDays(-Math.Max(1, options.Value.KeepDays));
        return db.Notifications.Where(n => n.CreatedAt < before).ExecuteDeleteAsync(ct);
    }
}

/// <summary>Runs <see cref="NotificationUpkeep"/> every few minutes.</summary>
public sealed class NotificationUpkeepWorker(IServiceScopeFactory scopes, IOptions<NotificationOptions> options, ILogger<NotificationUpkeepWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.CheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var upkeep = scope.ServiceProvider.GetRequiredService<NotificationUpkeep>();
                await upkeep.TellAboutDeadlinesAsync(stoppingToken);
                await upkeep.DeleteOldAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "The notifications' upkeep failed; it is tried again in a few minutes.");
            }
    }
}
