using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Notifications;

/// <summary>
/// Adds notifications to the current changes (D104): they are saved together with the action they are about, or not at all.
/// </summary>
public static class Notifier
{
    public static void Notify(this AppDbContext db, IEnumerable<string> accounts, NotificationKind kind, string title, string? name = null, Guid? target = null)
    {
        var now = DateTime.UtcNow;
        // Nobody reads those of a deleted account, whose row stays for its name (D130).
        db.Notifications.AddRange(accounts.Distinct().Where(email => !email.EndsWith(Account.DeletedDomain, StringComparison.Ordinal)).Select(email => new Notification
        {
            AccountEmail = email, Kind = kind, Title = title, Name = name, TargetId = target?.ToString(), CreatedAt = now
        }));
    }

    public static void Notify(this AppDbContext db, string account, NotificationKind kind, string title, string? name = null, Guid? target = null) =>
        db.Notify([account], kind, title, name, target);

    /// <summary>An Admin or a university decided about the challenge: tells whoever posted it, or, when that account is disabled, the representatives who manage it.</summary>
    public static async Task NotifyPosterAsync(this AppDbContext db, Challenge challenge, NotificationKind kind, CancellationToken ct, string? name = null)
    {
        List<string> accounts = await db.Accounts.AnyAsync(a => a.Email == challenge.PostedByEmail && a.IsActive, ct)
            ? [challenge.PostedByEmail]
            : await db.RepresentativesFor(challenge.PostedByOrganizationId, challenge.CollegeId).ToListAsync(ct);
        db.Notify(accounts, kind, challenge.Title, name, challenge.Id);
    }

    /// <summary>An Admin ended the challenge: tells the representatives who manage it and whoever posted it, each of them once (D136).</summary>
    public static async Task NotifyManagersAsync(this AppDbContext db, Challenge challenge, NotificationKind kind, CancellationToken ct)
    {
        var managers = await db.RepresentativesFor(challenge.PostedByOrganizationId, challenge.CollegeId).ToListAsync(ct);
        var poster = await db.Accounts.Where(a => a.Email == challenge.PostedByEmail && a.IsActive).Select(a => a.Email).ToListAsync(ct);
        db.Notify(managers.Concat(poster), kind, challenge.Title, target: challenge.Id);
    }

    /// <summary>
    /// Tells the university's lead about a request, or about a new text of a challenge it was asked about (D135). True when it
    /// is a new request. Without an active lead nobody is told: the request is one of the numbers on the Admins' home page.
    /// </summary>
    public static async Task<bool> NotifyUniversityAsync(this AppDbContext db, Challenge challenge, CancellationToken ct)
    {
        var news = challenge.TakeNews();
        if (news != CollaborationNews.None)
            db.Notify(await db.RepresentativesFor(challenge.TargetUniversityId!.Value, null).ToListAsync(ct),
                news == CollaborationNews.Requested ? NotificationKind.CollaborationRequested : NotificationKind.CollaborationChanged,
                challenge.Title, await db.NameOfAsync(challenge.PostedByOrganizationId, ct), challenge.Id);
        return news == CollaborationNews.Requested;
    }

    /// <summary>The company went elsewhere or gave the challenge up: tells the lead of the university that had the request (D135).</summary>
    public static async Task NotifyUniversityLeftAsync(this AppDbContext db, Challenge challenge, Collaboration left, CancellationToken ct) =>
        db.Notify(await db.RepresentativesFor(left.UniversityId, null).ToListAsync(ct),
            left.Status == CollaborationStatus.Ended ? NotificationKind.CollaborationEnded : NotificationKind.CollaborationCancelled,
            left.Title, await db.NameOfAsync(challenge.PostedByOrganizationId, ct), challenge.Id);

    /// <summary>A challenge was closed before its deadline: tells the lead of the university that had accepted it, whoever closed it (D136).</summary>
    public static async Task NotifyUniversityClosedAsync(this AppDbContext db, Challenge challenge, CancellationToken ct)
    {
        if (challenge.CurrentCollaboration is { Status: CollaborationStatus.Accepted } accepted)
            db.Notify(await db.RepresentativesFor(accepted.UniversityId, null).ToListAsync(ct), NotificationKind.CollaborationClosed,
                challenge.Title, await db.NameOfAsync(challenge.PostedByOrganizationId, ct), challenge.Id);
    }

    public static Task<string> NameOfAsync(this AppDbContext db, int organizationId, CancellationToken ct) =>
        db.Organizations.Where(o => o.Id == organizationId).Select(o => o.Name).FirstAsync(ct);

    /// <summary>The active representatives of an organization who handle something of this college (D55, D64, D66): its own, and the lead. Without a college at a company: all of them; at a university: the lead.</summary>
    public static IQueryable<string> RepresentativesFor(this AppDbContext db, int organizationId, int? collegeId) => db.Representatives
        .Where(r => r.OrganizationId == organizationId && r.Account.IsActive
            && (r.IsLead || r.Organization.Type == OrganizationType.Company || (collegeId != null && r.CollegeId == collegeId)))
        .Select(r => r.Email);

    /// <summary>The active evaluators who score the challenge (D14, D64).</summary>
    public static IQueryable<string> EvaluatorsOf(this AppDbContext db, Challenge challenge)
    {
        var (organization, college) = (challenge.PostedByOrganizationId, challenge.CollegeId);
        return db.Evaluators.Where(e => e.OrganizationId == organization && e.Account.IsActive && (college == null || e.CollegeId == college)).Select(e => e.Email);
    }

    /// <summary>The challenge takes no more solutions: tells its evaluators when some wait for a score, except the one who closed it.</summary>
    public static async Task NotifySolutionsToScoreAsync(this AppDbContext db, Challenge challenge, CancellationToken ct, string? closedBy = null)
    {
        if (await db.Submissions.AnyAsync(s => s.ChallengeId == challenge.Id
                && (s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.UnderReview), ct))
            db.Notify(await db.EvaluatorsOf(challenge).Where(e => e != closedBy).ToListAsync(ct), NotificationKind.SolutionsToScore, challenge.Title, target: challenge.Id);
    }
}
