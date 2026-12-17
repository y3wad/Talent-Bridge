using System.Linq.Expressions;
using backend.Challenges;
using backend.Common;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Submissions;

/// <summary>
/// Team submissions (flow 5, UC15–UC16). A team submits once, for the challenge it was formed for, and can change the
/// link until the deadline (D43, D46). Submitting records the team's members, which stay fixed until the result;
/// student profiles are built from that record (D46).
/// </summary>
public class SubmissionService(AppDbContext db)
{
    public async Task<ServiceResult<SubmissionResponse>> SubmitAsync(Viewer student, Guid challengeId, SubmitRequest request, CancellationToken ct)
    {
        var team = await db.Teams.Include(t => t.Members)
            .Include(t => t.Invitations.Where(i => i.Status == TeamInvitationStatus.Pending))
            .FirstOrDefaultAsync(t => t.Id == request.TeamId, ct);
        if (team is null || !team.HasMember(student.Email))
            return Fail(ServiceError.NotFound, "Team not found.");
        if (team.ChallengeId != challengeId)
            return Fail(ServiceError.Validation, "This team was formed for another challenge. Form a team for this one.");

        var challenge = await db.Challenges.AsNoTracking().FirstAsync(c => c.Id == challengeId, ct);
        if (challenge.Status != ChallengeStatus.Open || challenge.Deadline <= DateTime.UtcNow)
            return Fail(ServiceError.Validation, "This challenge is closed to new submissions.");

        if (!TryNormalizeUrl(request.SolutionUrl, out var url))
            return Fail(ServiceError.Validation, "The solution link must be a full http or https address.");
        if (await db.Submissions.AnyAsync(s => s.TeamId == team.Id, ct))
            return Fail(ServiceError.Conflict, "This team has already submitted. Edit that submission instead.");

        var eligibility = await CheckTeamAsync(team, challenge, ct);
        if (eligibility is not null)
            return eligibility;

        var submission = Submission.For(team, url);
        team.CancelPendingInvitations();
        db.Submissions.Add(submission);
        if (!await DbErrors.TrySaveAsync(db, ct))
            return Fail(ServiceError.Conflict, "This team has already submitted.");
        return (await LoadAsync(submission.Id, ct))!;
    }

    /// <summary>A team member replaces the link, before the deadline and before the review starts (D43).</summary>
    public async Task<ServiceResult<SubmissionResponse>> UpdateAsync(Viewer student, int id, UpdateSubmissionRequest request, CancellationToken ct)
    {
        var submission = await db.Submissions.Include(s => s.Challenge).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (submission is null || !await IsRecordedMemberAsync(student, id, ct))
            return Fail(ServiceError.NotFound, "Submission not found.");
        if (submission.Status != SubmissionStatus.Submitted)
            return Fail(ServiceError.Conflict, "A submission can be changed only before its review starts.");
        if (submission.Challenge.Status != ChallengeStatus.Open || submission.Challenge.Deadline <= DateTime.UtcNow)
            return Fail(ServiceError.Validation, "The challenge is closed; the submission can no longer be changed.");
        if (!TryNormalizeUrl(request.SolutionUrl, out var url))
            return Fail(ServiceError.Validation, "The solution link must be a full http or https address.");

        submission.UpdateSolution(url);
        await db.SaveChangesAsync(ct);
        return (await LoadAsync(id, ct))!;
    }

    /// <summary>Team members, the posting organization and Admins can see a submission. Others get 404.</summary>
    public async Task<ServiceResult<SubmissionResponse>> GetAsync(Viewer viewer, int id, CancellationToken ct)
    {
        var access = await db.Submissions.AsNoTracking().Where(s => s.Id == id)
            .Select(s => new { s.Challenge.PostedByOrganizationId, s.Challenge.CollegeId }).FirstOrDefaultAsync(ct);
        if (access is null)
            return Fail(ServiceError.NotFound, "Submission not found.");
        if (SeesScores(viewer, access.PostedByOrganizationId, access.CollegeId))
            return (await LoadForOrganizationAsync(id, ct))!;
        return await IsRecordedMemberAsync(viewer, id, ct)
            ? (await LoadAsync(id, ct))!
            : Fail(ServiceError.NotFound, "Submission not found.");
    }

    /// <summary>The posting organization's representatives and evaluators, and Admins, list a challenge's submissions.</summary>
    public async Task<ServiceResult<IReadOnlyList<SubmissionResponse>>> ListForChallengeAsync(
        Viewer viewer, Guid challengeId, SubmissionStatus? status, CancellationToken ct)
    {
        var postedBy = await db.Challenges.Where(c => c.Id == challengeId)
            .Select(c => new { c.PostedByOrganizationId, c.CollegeId }).FirstOrDefaultAsync(ct);
        if (postedBy is null)
            return ServiceResult<IReadOnlyList<SubmissionResponse>>.Fail(ServiceError.NotFound, "Challenge not found.");
        if (!SeesScores(viewer, postedBy.PostedByOrganizationId, postedBy.CollegeId))
            return ServiceResult<IReadOnlyList<SubmissionResponse>>.Fail(ServiceError.Forbidden, postedBy.CollegeId is null
                ? "Only the posting organization can see its submissions."
                : "Only the challenge's college and the university's lead can see its submissions.");

        var query = db.Submissions.AsNoTracking().Where(s => s.ChallengeId == challengeId);
        if (status is { } wanted)
            query = query.Where(s => s.Status == wanted);
        var list = await query.OrderBy(s => s.SubmittedAt).Select(Projection).ToListAsync(ct);
        return ServiceResult<IReadOnlyList<SubmissionResponse>>.Ok(await WithReviewAsync(list, ct));
    }

    /// <summary>
    /// The student's profile list: every submission the student was recorded in, won or not, including those of ended
    /// challenges (D40, D46).
    /// </summary>
    public async Task<IReadOnlyList<SubmissionResponse>> ListMineAsync(Viewer student, CancellationToken ct) =>
        await db.Submissions.AsNoTracking()
            .Where(s => s.Members.Any(m => m.StudentEmail == student.Email))
            .OrderByDescending(s => s.SubmittedAt)
            .Select(Projection)
            .ToListAsync(ct);

    // ---------- Eligibility (D41, D44) ----------

    /// <summary>
    /// Team size and the challenge's university rule. Members already pass the university rule when they join;
    /// it is checked again here in case a member's university changed since.
    /// </summary>
    private async Task<ServiceResult<SubmissionResponse>?> CheckTeamAsync(Team team, Challenge challenge, CancellationToken ct)
    {
        var count = team.Members.Count;
        if (challenge.MinTeamSize is { } min && count < min)
            return Fail(ServiceError.Validation, $"This challenge needs a team of at least {min} members.");
        if (challenge.MaxTeamSize is { } max && count > max)
            return Fail(ServiceError.Validation, $"This challenge allows at most {max} team members.");

        if (challenge.Visibility != ChallengeVisibility.University)
            return null;
        var emails = team.Members.Select(m => m.StudentEmail).ToList();
        var outside = await db.Students
            .Where(s => emails.Contains(s.Email) && s.OrganizationId != challenge.TargetUniversityId)
            .Select(s => s.Email).OrderBy(e => e).ToListAsync(ct);
        return outside.Count > 0
            ? Fail(ServiceError.Validation,
                $"This challenge is only for students of its university. Not eligible: {string.Join(", ", outside)}.")
            : null;
    }

    // ---------- Helpers ----------

    /// <summary>Recorded in the submission (D46). Members are fixed from submission to result, so this is the team.</summary>
    private Task<bool> IsRecordedMemberAsync(Viewer viewer, int submissionId, CancellationToken ct) =>
        db.SubmissionMembers.AnyAsync(m => m.SubmissionId == submissionId && m.StudentEmail == viewer.Email, ct);

    private static bool TryNormalizeUrl(string raw, out string url)
    {
        url = raw.Trim();
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && !string.IsNullOrEmpty(uri.Host);
    }

    private static ServiceResult<SubmissionResponse> Fail(ServiceError error, string message) =>
        ServiceResult<SubmissionResponse>.Fail(error, message);

    private Task<SubmissionResponse?> LoadAsync(int id, CancellationToken ct) =>
        db.Submissions.AsNoTracking().Where(s => s.Id == id).Select(Projection).FirstOrDefaultAsync(ct);

    /// <summary>
    /// The submission as the posting organization or an Admin sees it: with its score summary (D48). Used after
    /// evaluation steps. Null if it does not exist.
    /// </summary>
    public async Task<SubmissionResponse?> LoadForOrganizationAsync(int id, CancellationToken ct)
    {
        var response = await LoadAsync(id, ct);
        return response is null ? null : (await WithReviewAsync([response], ct))[0];
    }

    /// <summary>Admins and those who manage the challenge: for a university's challenge, its college and the lead (D64).</summary>
    private static bool SeesScores(Viewer viewer, int postedByOrganizationId, int? collegeId) =>
        viewer.IsAdmin || viewer.ManagesChallenge(postedByOrganizationId, collegeId);

    /// <summary>Adds the score summary (count and average) to each submission (D48).</summary>
    private async Task<IReadOnlyList<SubmissionResponse>> WithReviewAsync(IReadOnlyList<SubmissionResponse> responses, CancellationToken ct)
    {
        var ids = responses.Select(r => r.Id).ToList();
        var stats = await db.Evaluations.AsNoTracking().Where(e => ids.Contains(e.SubmissionId))
            .GroupBy(e => e.SubmissionId)
            .Select(g => new { SubmissionId = g.Key, Count = g.Count(), Average = g.Average(e => (double)e.Score) })
            .ToDictionaryAsync(x => x.SubmissionId, ct);
        return responses.Select(r => r with
        {
            Review = stats.TryGetValue(r.Id, out var s)
                ? new ReviewSummary(s.Count, Math.Round(s.Average, 1))
                : new ReviewSummary(0, null)
        }).ToList();
    }

    private static readonly Expression<Func<Submission, SubmissionResponse>> Projection = s => new SubmissionResponse(
        s.Id,
        new ChallengeSummary(s.Challenge.Id, s.Challenge.Title,
            new OrganizationRef(s.Challenge.PostedByOrganization.Id, s.Challenge.PostedByOrganization.Name),
            s.Challenge.Status, s.Challenge.Deadline),
        new TeamSummary(s.Team.Id, s.Team.Name, s.Members.OrderBy(m => m.MemberRole).ThenBy(m => m.StudentEmail)
            .Select(m => new SubmissionMemberResponse(m.StudentEmail, m.Student.FullName, m.MemberRole)).ToList()),
        s.SolutionUrl,
        s.Status,
        s.Status == SubmissionStatus.Winner || s.Status == SubmissionStatus.NotSelected,
        s.RejectionFeedback,
        s.SubmittedAt,
        s.Rewards.OrderBy(r => r.Id).Select(r => new RewardResponse(r.Id, r.RewardType, r.Description, r.Amount, r.GrantedAt, r.UpdatedAt)).ToList(),
        null);
}
