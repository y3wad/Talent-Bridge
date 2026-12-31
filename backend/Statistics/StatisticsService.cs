using System.Linq.Expressions;
using backend.Challenges;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Teams;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace backend.Statistics;

/// <summary>
/// Counts for the home pages (D105, UC59), always in the database and only what the viewer may see. An answer is kept for a
/// minute in this server's memory, so opening a home page again and again costs nothing.
/// </summary>
public class StatisticsService(AppDbContext db, ChallengeService challenges, TeamService teams, IMemoryCache kept)
{
    public const int WeeksShown = 12;
    private static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(1);

    public async Task<StatisticsResponse> GetAsync(Viewer viewer, CancellationToken ct)
    {
        // Admins all see the same numbers. The role and the college are part of the key: both can change within the minute.
        var key = (nameof(StatisticsService), viewer.IsAdmin ? "" : viewer.Email, viewer.Role, viewer.OrganizationId, viewer.CollegeId, viewer.IsLead);
        if (kept.TryGetValue(key, out StatisticsResponse? known))
            return known!;

        var counted = new StatisticsResponse(DateTime.UtcNow);
        counted = viewer.Role switch
        {
            AccountRole.Student => counted with { Student = await StudentAsync(viewer, ct) },
            AccountRole.Representative => counted with { Representative = await RepresentativeAsync(viewer, ct) },
            AccountRole.Evaluator => counted with { Evaluator = await EvaluatorAsync(viewer, ct) },
            _ => counted with { Admin = await AdminAsync(counted.CountedAt, ct) }
        };
        return kept.Set(key, counted, KeptFor);
    }

    private async Task<StudentStatistics> StudentAsync(Viewer student, CancellationToken ct)
    {
        var email = student.Email;
        var submissions = db.Submissions.Where(s => s.Members.Any(m => m.StudentEmail == email));
        return new StudentStatistics(
            OpenChallenges: await challenges.BrowsableBy(student).CountAsync(ct),
            Teams: await db.TeamMembers.CountAsync(m => m.StudentEmail == email, ct),
            WaitingSubmissions: await submissions.CountAsync(s => Submission.InProgress.Contains(s.Status), ct),
            Wins: await submissions.CountAsync(s => s.Status == SubmissionStatus.Winner, ct),
            Invitations: await db.TeamInvitations.CountAsync(i => i.StudentEmail == email && i.Status == TeamInvitationStatus.Pending, ct),
            JobOffers: await db.JobOfferRecipients.CountAsync(r => r.StudentEmail == email && r.Status == JobOfferStatus.Pending, ct));
    }

    private async Task<RepresentativeStatistics> RepresentativeAsync(Viewer viewer, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var own = ManagedBy(viewer);
        var submissions = own.SelectMany(c => c.Submissions);
        var atUniversity = viewer.OrganizationType == OrganizationType.University;
        return new RepresentativeStatistics(
            OpenChallenges: await own.CountAsync(c => c.Status == ChallengeStatus.Open && c.Deadline > now, ct),
            DecidedChallenges: await own.CountAsync(c => c.CompletedByTeamId != null, ct),
            Submissions: await submissions.CountAsync(ct),
            ToEvaluate: await submissions.CountAsync(WaitsForScore(now), ct),
            JobOffers: atUniversity ? null : await JobOffersAsync(viewer.OrganizationId, ct),
            University: atUniversity ? await UniversityAsync(viewer, ct) : null);
    }

    private async Task<JobOfferStatistics> JobOffersAsync(int? companyId, CancellationToken ct)
    {
        var offered = db.JobOfferRecipients.Where(r => r.JobOffer.CompanyId == companyId && r.Status != JobOfferStatus.Withdrawn);
        return new JobOfferStatistics(await offered.CountAsync(ct), await offered.CountAsync(r => r.Status == JobOfferStatus.Accepted, ct));
    }

    private async Task<UniversityStatistics> UniversityAsync(Viewer viewer, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var (universityId, college, all) = (viewer.OrganizationId, viewer.CollegeId, viewer.IsLead);
        return new UniversityStatistics(
            Students: await db.Students.CountAsync(s => s.OrganizationId == universityId && s.Account.ArchivedAt == null
                && (all || (s.Major != null && s.Major.CollegeId == college)), ct),
            TeamRequests: await teams.RepresentationRequestsFor(viewer).CountAsync(t => t.RepresentationStatus == RepresentationStatus.Pending
                && t.Submissions.Count == 0 && t.Challenge.Status == ChallengeStatus.Open && t.Challenge.Deadline > now, ct), // still forming (D47)
            MajorTransfers: await db.MajorTransfers.CountAsync(t => t.Status == MajorTransferStatus.Pending && t.Student.Account.ArchivedAt == null
                && t.ToMajor.College.UniversityId == universityId && (all || t.ToMajor.CollegeId == college), ct),
            Collaborations: !all ? 0 : await db.Collaborations.CountAsync(c => c.UniversityId == universityId
                && c.Status == CollaborationStatus.Pending && c.Challenge.Status == ChallengeStatus.PendingUniversity, ct));
    }

    private async Task<EvaluatorStatistics> EvaluatorAsync(Viewer viewer, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var own = ManagedBy(viewer);
        return new EvaluatorStatistics(
            ToEvaluate: await own.SelectMany(c => c.Submissions).CountAsync(WaitsForScore(now), ct),
            Evaluated: await db.Evaluations.CountAsync(e => e.Evaluator.Email == viewer.Email, ct),
            WithoutResult: await own.CountAsync(c => (c.Status == ChallengeStatus.Closed || (c.Status == ChallengeStatus.Open && c.Deadline <= now))
                && c.CompletedByTeamId == null && c.Submissions.Any(s => Submission.InProgress.Contains(s.Status)), ct));
    }

    private async Task<AdminStatistics> AdminAsync(DateTime now, CancellationToken ct)
    {
        var waiting = new WaitingStatistics(
            IdApplications: await db.StudentVerifications.CountAsync(v => v.Method == VerificationMethod.StudentIdProof && v.Status == VerificationStatus.Pending, ct),
            Challenges: await db.Challenges.CountAsync(c => c.Status == ChallengeStatus.PendingReview, ct),
            SupportThreads: await db.SupportThreads.CountAsync(t => t.Status == SupportThreadStatus.Open && t.AssignedAdminId == null, ct),
            Collaborations: await db.Collaborations.CountAsync(CollaborationService.WaitsForAdmin, ct));
        var totals = new TotalStatistics(
            Students: await db.Students.CountAsync(s => s.Account.ArchivedAt == null, ct),
            Universities: await db.Organizations.CountAsync(o => o.Type == OrganizationType.University, ct),
            Companies: await db.Organizations.CountAsync(o => o.Type == OrganizationType.Company, ct),
            Challenges: await db.Challenges.CountAsync(ct),
            Submissions: await db.Submissions.CountAsync(ct));

        // One row per day from the database, added up to weeks here.
        var first = now.Date.AddDays(-(int)now.DayOfWeek - 7 * (WeeksShown - 1));
        var registered = await db.Students.Where(s => s.Account.CreatedAt >= first).GroupBy(s => s.Account.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() }).ToListAsync(ct);
        var submitted = await db.Submissions.Where(s => s.SubmittedAt >= first).GroupBy(s => s.SubmittedAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() }).ToListAsync(ct);
        var weeks = Enumerable.Range(0, WeeksShown).Select(week => new WeekStatistics(
            DateOnly.FromDateTime(first.AddDays(7 * week)),
            registered.Where(d => (d.Day - first).Days / 7 == week).Sum(d => d.Count),
            submitted.Where(d => (d.Day - first).Days / 7 == week).Sum(d => d.Count))).ToList();
        return new AdminStatistics(waiting, totals, weeks);
    }

    /// <summary>The challenges of the viewer's organization that the viewer manages; as <see cref="Viewer.ManagesChallenge"/> (D64).</summary>
    private IQueryable<Challenge> ManagedBy(Viewer viewer)
    {
        var (organization, college, all) = (viewer.OrganizationId, viewer.CollegeId, viewer.IsLead);
        return db.Challenges.Where(c => c.PostedByOrganizationId == organization && (c.CollegeId == null || all || c.CollegeId == college));
    }

    /// <summary>Not scored by anybody, and scoring has started: the deadline has passed or the challenge is closed (D48).</summary>
    private static Expression<Func<Submission, bool>> WaitsForScore(DateTime now) => s =>
        (s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.UnderReview)
        && (s.Challenge.Status == ChallengeStatus.Closed || (s.Challenge.Status == ChallengeStatus.Open && s.Challenge.Deadline <= now));
}
