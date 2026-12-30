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

    /// <summary>An Admin opened or blocked the challenge: tells whoever posted it, or, when that account is disabled, the representatives who manage it.</summary>
    public static async Task NotifyPosterAsync(this AppDbContext db, Challenge challenge, NotificationKind kind, CancellationToken ct)
    {
        List<string> accounts = await db.Accounts.AnyAsync(a => a.Email == challenge.PostedByEmail && a.IsActive, ct)
            ? [challenge.PostedByEmail]
            : await db.RepresentativesFor(challenge.PostedByOrganizationId, challenge.CollegeId).ToListAsync(ct);
        db.Notify(accounts, kind, challenge.Title, target: challenge.Id);
    }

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
