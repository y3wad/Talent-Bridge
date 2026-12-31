using System.Linq.Expressions;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Notifications;
using backend.Support;
using backend.Teams;
using Microsoft.EntityFrameworkCore;

namespace backend.Challenges;

/// <summary>
/// The university's side of a company's challenge for its students (D135, flow 22): its lead accepts or declines, all its
/// representatives read the requests, and follow what comes of the accepted ones. An Admin answers for a university without an
/// active lead. What the company does stands in <see cref="ChallengeService"/>.
/// </summary>
public class CollaborationService(AppDbContext db)
{
    /// <summary>The newest first. Representatives: their university's requests (none at a company). Admins: all.</summary>
    public async Task<PagedResponse<CollaborationResponse>> ListAsync(Viewer viewer, CollaborationQuery query, CancellationToken ct)
    {
        var requests = VisibleTo(viewer);
        if (query.Status is { } status)
            requests = requests.Where(c => c.Status == status);
        if (query.WithoutLead)
            requests = requests.Where(WaitsForAdmin);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, ChallengeLimits.MaxPageSize);
        var total = await requests.CountAsync(ct);
        var items = await requests.OrderByDescending(c => c.RequestedAt).ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(ResponseFor(viewer))
            .ToListAsync(ct);
        return new PagedResponse<CollaborationResponse>(items, total, page, pageSize);
    }

    /// <summary>The last request about the challenge to the representative's university; for an Admin, the last one to any.</summary>
    public async Task<ServiceResult<CollaborationDetailResponse>> GetAsync(Viewer viewer, Guid challengeId, CancellationToken ct)
    {
        var request = await VisibleTo(viewer).Where(c => c.ChallengeId == challengeId).OrderByDescending(c => c.RequestedAt)
            .Select(ResponseFor(viewer)).FirstOrDefaultAsync(ct);
        if (request is null)
            return NotFound();
        return new CollaborationDetailResponse(request,
            request.Status == CollaborationStatus.Accepted ? await ProgressAsync(viewer, challengeId, ct) : null);
    }

    public Task<ServiceResult<CollaborationDetailResponse>> AcceptAsync(Viewer viewer, Guid challengeId, AcceptCollaborationRequest request, CancellationToken ct) =>
        AnswerAsync(viewer, challengeId, request.Revision!.Value, null, ct);

    public async Task<ServiceResult<CollaborationDetailResponse>> DeclineAsync(Viewer viewer, Guid challengeId, DeclineCollaborationRequest request, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(request.Reason)
            ? ServiceResult<CollaborationDetailResponse>.Fail(ServiceError.Validation, "A reason is required to decline.")
            : await AnswerAsync(viewer, challengeId, request.Revision!.Value, request.Reason.Trim(), ct);

    /// <summary>Accepts without a <paramref name="reason"/>, declines with one.</summary>
    private async Task<ServiceResult<CollaborationDetailResponse>> AnswerAsync(Viewer viewer, Guid challengeId, int revision, string? reason, CancellationToken ct)
    {
        // The row is held, so that the company cannot change or withdraw the challenge while the answer is saved
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Challenges" WHERE "Id" = {challengeId} FOR UPDATE""", ct);
        if (!await VisibleTo(viewer).AnyAsync(c => c.ChallengeId == challengeId, ct))
            return NotFound();
        var challenge = await db.Challenges.Include(c => c.Collaborations).Include(c => c.TargetUniversity).FirstAsync(c => c.Id == challengeId, ct);
        var request = challenge.CurrentCollaboration;

        if (request is null || request.Status != CollaborationStatus.Pending || (!viewer.IsAdmin && request.UniversityId != viewer.OrganizationId))
            return Conflict("This request has already been answered or taken back.");
        if (viewer.IsAdmin)
        {
            if (await HasActiveLeadAsync(request.UniversityId, ct))
                return Conflict("The university has an active lead representative, who answers this request.");
        }
        else if (!viewer.IsLead)
            return ServiceResult<CollaborationDetailResponse>.Fail(ServiceError.Forbidden, "Only the lead representative answers a company's request.");
        if (challenge.Status != ChallengeStatus.PendingUniversity)
            return Conflict("The company has changed this challenge, and the change is being checked. You can answer when it is approved.");
        if (challenge.Revision != revision)
            return Conflict("The company has changed this challenge. Read it again before you answer.");

        if (reason is not null)
            challenge.DeclineCollaboration(viewer.Email, reason);
        else if (challenge.Deadline <= DateTime.UtcNow)
            return Conflict("The deadline has passed. The company has to set a new one before you can accept.");
        else if (!challenge.TargetUniversity!.IsPartner)
            return Conflict("This university is no longer a partner university, so it cannot accept.");
        else
            challenge.AcceptCollaboration(viewer.Email);

        await db.NotifyPosterAsync(challenge, reason is null ? NotificationKind.CollaborationAccepted : NotificationKind.CollaborationDeclined, ct,
            challenge.TargetUniversity!.Name);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(viewer, challengeId, ct);
    }

    // ---------- Helpers ----------

    private IQueryable<Collaboration> VisibleTo(Viewer viewer)
    {
        var universityId = viewer.OrganizationId;
        return viewer.IsAdmin ? db.Collaborations.AsNoTracking() : db.Collaborations.AsNoTracking().Where(c => c.UniversityId == universityId);
    }

    /// <summary>Can be answered now, and the university has no active lead to do it.</summary>
    public static readonly Expression<Func<Collaboration, bool>> WaitsForAdmin = c =>
        c.Status == CollaborationStatus.Pending && c.Challenge.Status == ChallengeStatus.PendingUniversity
        && !c.University.Representatives.Any(r => r.IsLead && r.Account.IsActive);

    private Task<bool> HasActiveLeadAsync(int universityId, CancellationToken ct) =>
        db.Representatives.AnyAsync(r => r.OrganizationId == universityId && r.IsLead && r.Account.IsActive, ct);

    private static Expression<Func<Collaboration, CollaborationResponse>> ResponseFor(Viewer viewer)
    {
        var (admin, lead) = (viewer.IsAdmin, viewer.IsLead);
        return c => new CollaborationResponse(
            c.ChallengeId, c.Title,
            new OrganizationRef(c.Challenge.PostedByOrganization.Id, c.Challenge.PostedByOrganization.Name),
            new OrganizationRef(c.University.Id, c.University.Name),
            c.Status, c.RequestedAt, c.DecidedAt, c.DecidedByEmail, c.DeclineReason, c.EndedAt,
            c.Status == CollaborationStatus.Pending || c.Status == CollaborationStatus.Accepted ? c.Challenge.Status : null,
            c.Status == CollaborationStatus.Pending || c.Status == CollaborationStatus.Accepted ? c.Challenge.Deadline : null,
            c.Status == CollaborationStatus.Pending && c.Challenge.Status == ChallengeStatus.PendingUniversity
                && (lead || (admin && !c.University.Representatives.Any(r => r.IsLead && r.Account.IsActive))));
    }

    private async Task<CollaborationProgress> ProgressAsync(Viewer viewer, Guid challengeId, CancellationToken ct)
    {
        var all = db.Teams.AsNoTracking().Where(t => t.ChallengeId == challengeId);
        var (everyTeam, collegeId) = (viewer.IsAdmin || viewer.IsLead, viewer.CollegeId);
        var shown = await all
            .Where(t => everyTeam || (t.Creator.Major != null && t.Creator.Major.CollegeId == collegeId))
            .OrderBy(t => t.CreatedAt).ThenBy(t => t.Id)
            .Select(t => new CollaborationTeam(t.Id, t.Name,
                t.Creator.Major == null ? null : new CollegeRef(t.Creator.Major.College.Id, t.Creator.Major.College.Name),
                t.Submissions.Any(), t.Challenge.CompletedByTeamId == t.Id,
                t.Members.OrderBy(m => m.JoinedAt).Select(m => new TeamMemberResponse(m.StudentEmail, m.Student.FullName,
                    new OrganizationRef(m.Student.University.Id, m.Student.University.Name), m.MemberRole, m.JoinedAt)).ToList()))
            .ToListAsync(ct);
        return new CollaborationProgress(
            await all.CountAsync(ct),
            await all.CountAsync(t => t.Submissions.Any(), ct),
            await all.Where(t => t.Challenge.CompletedByTeamId == t.Id).Select(t => t.Name).FirstOrDefaultAsync(ct),
            shown);
    }

    private static ServiceResult<CollaborationDetailResponse> NotFound() =>
        ServiceResult<CollaborationDetailResponse>.Fail(ServiceError.NotFound, "Request not found.");

    private static ServiceResult<CollaborationDetailResponse> Conflict(string message) =>
        ServiceResult<CollaborationDetailResponse>.Fail(ServiceError.Conflict, message);
}
