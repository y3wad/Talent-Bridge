using backend.Challenges;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Notifications;
using Microsoft.EntityFrameworkCore;

namespace backend.Teams;

/// <summary>
/// Teams formed for one challenge, and their invitations (flow 4, UC12–UC14).
/// Only the leader invites, cancels invitations, renames, removes members and asks to represent the university (D18);
/// a student joins only by accepting an invitation (D42) and is in at most one team per challenge. Members change only
/// while the team is forming; they are fixed from submission to result, and the team is closed afterwards (D46).
/// A university's representatives approve or decline a team's request to represent it (D47).
/// </summary>
public class TeamService(AppDbContext db, ChallengeService challenges)
{
    public async Task<ServiceResult<TeamResponse>> CreateAsync(Viewer student, Guid challengeId, CreateTeamRequest request, CancellationToken ct)
    {
        // Held until the team is saved: from the first team on, a company cannot change who the challenge is for (D135).
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Challenges" WHERE "Id" = {challengeId} FOR SHARE""", ct);

        // Students can form a team only for a challenge they can browse: running and for their audience.
        if (!await challenges.BrowsableBy(student).AnyAsync(c => c.Id == challengeId, ct))
            return ServiceResult<TeamResponse>.Fail(ServiceError.NotFound, "Challenge not found.");
        if (await InTeamForChallengeAsync(student.Email, challengeId, ct))
            return AlreadyInTeam<TeamResponse>(student.Email);

        var team = new Team(request.Name, student.Email, challengeId);
        db.Teams.Add(team);
        if (!await DbErrors.TrySaveAsync(db, ct))
            return AlreadyInTeam<TeamResponse>(student.Email);
        await transaction.CommitAsync(ct);
        return (await LoadResponseAsync(team.Id, ct))!;
    }

    /// <summary>The teams the student is a member of, newest first; optionally only the one for a challenge.</summary>
    public async Task<IReadOnlyList<TeamResponse>> ListMineAsync(Viewer student, Guid? challengeId, CancellationToken ct)
    {
        var memberships = db.TeamMembers.Where(m => m.StudentEmail == student.Email);
        if (challengeId is { } id)
            memberships = memberships.Where(m => m.ChallengeId == id);
        var ids = await memberships.OrderByDescending(m => m.JoinedAt).Select(m => m.TeamId).ToListAsync(ct);

        var result = new List<TeamResponse>();
        foreach (var teamId in ids)
            result.Add((await LoadResponseAsync(teamId, ct))!);
        return result;
    }

    /// <summary>
    /// Members see their team; Admins any team; representatives of the university a team asked to represent see that
    /// team (D47). Others get 404.
    /// </summary>
    public async Task<ServiceResult<TeamResponse>> GetAsync(Viewer viewer, Guid id, CancellationToken ct)
    {
        var allowed = viewer.IsAdmin
            || (viewer.Role == AccountRole.Representative
                && await RepresentationRequestsFor(viewer).AnyAsync(t => t.Id == id, ct))
            || await db.TeamMembers.AnyAsync(m => m.TeamId == id && m.StudentEmail == viewer.Email, ct);
        var response = allowed ? await LoadResponseAsync(id, ct) : null;
        return response ?? ServiceResult<TeamResponse>.Fail(ServiceError.NotFound, "Team not found.");
    }

    public async Task<ServiceResult<TeamResponse>> RenameAsync(Viewer student, Guid id, RenameTeamRequest request, CancellationToken ct)
    {
        var (team, error) = await LoadForLeaderChangeAsync(student, id, ct);
        if (error is not null)
            return Fail<TeamResponse>(error.Value);

        team!.Name = request.Name.Trim();
        await db.SaveChangesAsync(ct);
        return (await LoadResponseAsync(id, ct))!;
    }

    // ---------- Invitations (D42) ----------

    public async Task<ServiceResult<InvitationResponse>> InviteAsync(Viewer student, Guid teamId, InviteRequest request, CancellationToken ct)
    {
        var (team, error) = await LoadForLeaderChangeAsync(student, teamId, ct, withPendingInvitations: true);
        if (error is not null)
            return Fail<InvitationResponse>(error.Value);

        var email = EmailNormalizer.Normalize(request.Email);
        var invitee = await db.Students.AsNoTracking().Where(s => s.Email == email && s.Account.ArchivedAt == null)
            .Select(s => new { s.Email, s.OrganizationId }).FirstOrDefaultAsync(ct);
        if (invitee is null)
            return ServiceResult<InvitationResponse>.Fail(ServiceError.NotFound, "No student with that email.");
        if (team!.HasMember(email))
            return ServiceResult<InvitationResponse>.Fail(ServiceError.Conflict, $"{email} is already a member of this team.");
        if (await InTeamForChallengeAsync(email, team.ChallengeId, ct))
            return AlreadyInTeam<InvitationResponse>(email);

        var joinError = await CheckCanJoinAsync(team, invitee.Email, invitee.OrganizationId, countPendingInvitations: true, ct);
        if (joinError is not null)
            return Fail<InvitationResponse>(joinError.Value);

        TeamInvitation invitation;
        try
        {
            invitation = team.Invite(email);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<InvitationResponse>.Fail(ServiceError.Conflict, ex.Message);
        }
        db.Notify(email, NotificationKind.TeamInvitation, await TitleOfAsync(team.ChallengeId, ct), team.Name, team.ChallengeId);

        if (!await DbErrors.TrySaveAsync(db, ct))
            return ServiceResult<InvitationResponse>.Fail(ServiceError.Conflict, $"{email} already has a pending invitation to this team.");
        return (await LoadInvitationAsync(invitation.Id, ct))!;
    }

    public async Task<ServiceResult<InvitationResponse>> CancelInvitationAsync(Viewer student, Guid teamId, int invitationId, CancellationToken ct)
    {
        var (_, error) = await LoadAsLeaderAsync(student, teamId, ct);
        if (error is not null)
            return Fail<InvitationResponse>(error.Value);

        var invitation = await db.TeamInvitations.FirstOrDefaultAsync(i => i.Id == invitationId && i.TeamId == teamId, ct);
        if (invitation is null)
            return ServiceResult<InvitationResponse>.Fail(ServiceError.NotFound, "Invitation not found.");
        if (invitation.Status != TeamInvitationStatus.Pending)
            return ServiceResult<InvitationResponse>.Fail(ServiceError.Conflict, "Only a pending invitation can be cancelled.");

        invitation.Cancel();
        await db.SaveChangesAsync(ct);
        return (await LoadInvitationAsync(invitationId, ct))!;
    }

    /// <summary>Pending invitations sent to the student.</summary>
    public async Task<IReadOnlyList<InvitationResponse>> ListMyInvitationsAsync(Viewer student, CancellationToken ct) =>
        await db.TeamInvitations.AsNoTracking()
            .Where(i => i.StudentEmail == student.Email && i.Status == TeamInvitationStatus.Pending)
            .OrderByDescending(i => i.CreatedAt)
            .Select(InvitationProjection)
            .ToListAsync(ct);

    public async Task<ServiceResult<TeamResponse>> AcceptAsync(Viewer student, int invitationId, CancellationToken ct)
    {
        var invitation = await db.TeamInvitations.FirstOrDefaultAsync(i => i.Id == invitationId && i.StudentEmail == student.Email, ct);
        if (invitation is null)
            return ServiceResult<TeamResponse>.Fail(ServiceError.NotFound, "Invitation not found.");
        if (invitation.Status != TeamInvitationStatus.Pending)
            return ServiceResult<TeamResponse>.Fail(ServiceError.Conflict, "This invitation was already answered or cancelled.");

        var team = await db.Teams.Include(t => t.Members).FirstAsync(t => t.Id == invitation.TeamId, ct);
        var stageError = await CheckFormingAsync(team.Id, ct);
        if (stageError is not null)
            return Fail<TeamResponse>(stageError.Value);
        if (await InTeamForChallengeAsync(student.Email, team.ChallengeId, ct))
            return AlreadyInTeam<TeamResponse>(student.Email);

        // Checked again: the challenge's rules apply, and the team may have asked to represent its university since.
        var joinError = await CheckCanJoinAsync(team, student.Email, student.OrganizationId, countPendingInvitations: false, ct);
        if (joinError is not null)
            return Fail<TeamResponse>(joinError.Value);

        try
        {
            team.AcceptInvitation(invitation);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<TeamResponse>.Fail(ServiceError.Conflict, ex.Message);
        }
        await NotifyLeaderAsync(student, team, NotificationKind.InvitationAccepted, ct);
        if (!await DbErrors.TrySaveAsync(db, ct))
            return AlreadyInTeam<TeamResponse>(student.Email);
        return (await LoadResponseAsync(team.Id, ct))!;
    }

    public async Task<ServiceResult<InvitationResponse>> DeclineAsync(Viewer student, int invitationId, CancellationToken ct)
    {
        var invitation = await db.TeamInvitations.FirstOrDefaultAsync(i => i.Id == invitationId && i.StudentEmail == student.Email, ct);
        if (invitation is null)
            return ServiceResult<InvitationResponse>.Fail(ServiceError.NotFound, "Invitation not found.");
        if (invitation.Status != TeamInvitationStatus.Pending)
            return ServiceResult<InvitationResponse>.Fail(ServiceError.Conflict, "This invitation was already answered or cancelled.");

        invitation.Decline();
        await NotifyLeaderAsync(student, await db.Teams.FirstAsync(t => t.Id == invitation.TeamId, ct), NotificationKind.InvitationDeclined, ct);
        await db.SaveChangesAsync(ct);
        return (await LoadInvitationAsync(invitationId, ct))!;
    }

    // ---------- Members ----------

    /// <summary>The leader removes a member (flow 4) while the team is forming. The leader cannot be removed.</summary>
    public async Task<ServiceResult<TeamResponse>> RemoveMemberAsync(Viewer student, Guid teamId, string memberEmail, CancellationToken ct)
    {
        var (team, error) = await LoadForLeaderChangeAsync(student, teamId, ct);
        if (error is not null)
            return Fail<TeamResponse>(error.Value);
        return await RemoveAsync(team!, memberEmail, ct);
    }

    /// <summary>A member leaves the team while it is forming. The leader cannot leave.</summary>
    public async Task<ServiceResult<TeamResponse>> LeaveAsync(Viewer student, Guid teamId, CancellationToken ct)
    {
        var team = await db.Teams.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == teamId, ct);
        if (team is null || !team.HasMember(student.Email))
            return ServiceResult<TeamResponse>.Fail(ServiceError.NotFound, "Team not found.");
        var stageError = await CheckFormingAsync(teamId, ct);
        if (stageError is not null)
            return Fail<TeamResponse>(stageError.Value);
        return await RemoveAsync(team, student.Email, ct, leaving: true);
    }

    private async Task<ServiceResult<TeamResponse>> RemoveAsync(Team team, string memberEmail, CancellationToken ct, bool leaving = false)
    {
        try
        {
            team.RemoveMember(memberEmail);
        }
        catch (KeyNotFoundException ex)
        {
            return ServiceResult<TeamResponse>.Fail(ServiceError.NotFound, ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<TeamResponse>.Fail(ServiceError.Conflict, leaving ? "The team leader cannot leave the team." : ex.Message);
        }
        await db.SaveChangesAsync(ct);
        return (await LoadResponseAsync(team.Id, ct))!;
    }

    // ---------- Representing a university (D47) ----------

    /// <summary>
    /// The leader asks to represent the leader's university, while the team is forming. Every member must come from
    /// it, and no invitation may be pending for a student from elsewhere.
    /// </summary>
    public async Task<ServiceResult<TeamResponse>> RequestRepresentationAsync(Viewer student, Guid teamId, CancellationToken ct)
    {
        var (team, error) = await LoadForLeaderChangeAsync(student, teamId, ct);
        if (error is not null)
            return Fail<TeamResponse>(error.Value);
        if (student.OrganizationId is not { } universityId)
            return ServiceResult<TeamResponse>.Fail(ServiceError.Validation, "Your account has no university.");
        if (team!.RestrictedToUniversity)
            return ServiceResult<TeamResponse>.Fail(ServiceError.Conflict, "The team already asked to represent its university.");

        var emails = team.Members.Select(m => m.StudentEmail).ToList();
        var outsideMembers = await db.Students.Where(s => emails.Contains(s.Email) && s.OrganizationId != universityId)
            .Select(s => s.Email).OrderBy(e => e).ToListAsync(ct);
        if (outsideMembers.Count > 0)
            return ServiceResult<TeamResponse>.Fail(ServiceError.Validation,
                $"Every member must be from your university to represent it. From elsewhere: {string.Join(", ", outsideMembers)}.");

        var outsideInvited = await db.TeamInvitations
            .Where(i => i.TeamId == teamId && i.Status == TeamInvitationStatus.Pending && i.Student.OrganizationId != universityId)
            .Select(i => i.StudentEmail).OrderBy(e => e).ToListAsync(ct);
        if (outsideInvited.Count > 0)
            return ServiceResult<TeamResponse>.Fail(ServiceError.Validation,
                $"Cancel the invitations to students from other universities first: {string.Join(", ", outsideInvited)}.");

        team.RequestRepresentation(universityId);
        // Whoever decides (D66): the lead, and the representatives of the college of the leader's major.
        var collegeId = await db.Students.Where(s => s.Email == student.Email).Select(s => s.Major == null ? null : (int?)s.Major.CollegeId).FirstAsync(ct);
        db.Notify(await db.RepresentativesFor(universityId, collegeId).ToListAsync(ct), NotificationKind.RepresentationRequested,
            await TitleOfAsync(team.ChallengeId, ct), team.Name, team.Id);
        await db.SaveChangesAsync(ct);
        return (await LoadResponseAsync(teamId, ct))!;
    }

    /// <summary>The leader withdraws a pending request or gives up an approved one, while the team is forming.</summary>
    public async Task<ServiceResult<TeamResponse>> WithdrawRepresentationAsync(Viewer student, Guid teamId, CancellationToken ct)
    {
        var (team, error) = await LoadForLeaderChangeAsync(student, teamId, ct);
        if (error is not null)
            return Fail<TeamResponse>(error.Value);
        try
        {
            team!.WithdrawRepresentation();
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<TeamResponse>.Fail(ServiceError.Conflict, ex.Message);
        }
        await db.SaveChangesAsync(ct);
        return (await LoadResponseAsync(teamId, ct))!;
    }

    /// <summary>
    /// The university's lead, or a representative of the college of the team leader's major, approves or declines a
    /// pending request, before the team's result (D66). Other representatives get 404.
    /// </summary>
    public async Task<ServiceResult<RepresentationRequestResponse>> DecideRepresentationAsync(
        Viewer representative, Guid teamId, bool approve, CancellationToken ct)
    {
        var team = await RepresentationRequestsFor(representative).FirstOrDefaultAsync(t => t.Id == teamId, ct);
        if (team is null)
            return ServiceResult<RepresentationRequestResponse>.Fail(ServiceError.NotFound, "Representation request not found.");
        if (team.RepresentationStatus != RepresentationStatus.Pending)
            return ServiceResult<RepresentationRequestResponse>.Fail(ServiceError.Conflict, "This request was already decided.");

        var stage = await StageOfAsync(teamId, ct);
        if (stage is TeamStage.Finished or TeamStage.Missed)
            return ServiceResult<RepresentationRequestResponse>.Fail(ServiceError.Conflict, "The team is closed.");

        if (approve)
            team.ApproveRepresentation(representative.Email);
        else
            team.DeclineRepresentation(representative.Email);
        db.Notify(await db.TeamMembers.Where(m => m.TeamId == teamId).Select(m => m.StudentEmail).ToListAsync(ct),
            approve ? NotificationKind.RepresentationApproved : NotificationKind.RepresentationDeclined, await TitleOfAsync(team.ChallengeId, ct),
            await db.Organizations.Where(o => o.Id == team.UniversityId).Select(o => o.Name).FirstAsync(ct), team.Id);
        await db.SaveChangesAsync(ct);
        return (await LoadRequestsAsync(db.Teams.Where(t => t.Id == teamId), ct)).Single();
    }

    /// <summary>Requests the representative handles (D66): all of the university's for the lead, those of their college's students for a college representative; pending ones unless a status is given.</summary>
    public async Task<IReadOnlyList<RepresentationRequestResponse>> ListRepresentationRequestsAsync(
        Viewer representative, RepresentationStatus? status, CancellationToken ct)
    {
        var wanted = status ?? RepresentationStatus.Pending;
        var query = RepresentationRequestsFor(representative).Where(t => t.RepresentationStatus == wanted);
        return await LoadRequestsAsync(query, ct);
    }

    // ---------- Stage (D46) ----------

    /// <summary>The team's stage, from its submission and its challenge. Null if the team does not exist.</summary>
    public async Task<TeamStage?> StageOfAsync(Guid teamId, CancellationToken ct)
    {
        var facts = await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => new
        {
            Submission = t.Submissions.Select(s => (SubmissionStatus?)s.Status).FirstOrDefault(),
            t.Challenge.Status,
            t.Challenge.Deadline
        }).FirstOrDefaultAsync(ct);
        return facts is null ? null : StageOf(facts.Submission, facts.Status, facts.Deadline);
    }

    public static TeamStage StageOf(SubmissionStatus? submission, ChallengeStatus challenge, DateTime deadline) => submission switch
    {
        SubmissionStatus.Winner or SubmissionStatus.NotSelected or SubmissionStatus.Rejected => TeamStage.Finished,
        not null => TeamStage.Submitted,
        null when challenge == ChallengeStatus.Open && deadline > DateTime.UtcNow => TeamStage.Forming,
        null => TeamStage.Missed
    };

    // ---------- Helpers ----------

    /// <summary>
    /// Representation requests a representative handles (D66): every request to the university for its lead; for a
    /// college representative, those whose team leader studies a major of their college. A leader without a major
    /// goes to the lead only.
    /// </summary>
    public IQueryable<Team> RepresentationRequestsFor(Viewer representative)
    {
        var universityId = representative.OrganizationId;
        var isLead = representative.IsLead;
        var collegeId = representative.CollegeId;
        return db.Teams.Where(t => t.RepresentationStatus != null && t.UniversityId == universityId
            && (isLead || db.Students.Any(s => s.Email == t.CreatedByEmail && s.Major != null && s.Major.CollegeId == collegeId)));
    }

    private Task<string> TitleOfAsync(Guid challengeId, CancellationToken ct) =>
        db.Challenges.Where(c => c.Id == challengeId).Select(c => c.Title).FirstAsync(ct);

    /// <summary>Tells the team's leader what an invited student answered (D104).</summary>
    private async Task NotifyLeaderAsync(Viewer student, Team team, NotificationKind answer, CancellationToken ct) =>
        db.Notify(team.CreatedByEmail, answer, await TitleOfAsync(team.ChallengeId, ct),
            await db.Students.Where(s => s.Email == student.Email).Select(s => s.FullName).FirstAsync(ct), team.Id);

    private Task<bool> InTeamForChallengeAsync(string email, Guid challengeId, CancellationToken ct) =>
        db.TeamMembers.AnyAsync(m => m.ChallengeId == challengeId && m.StudentEmail == email, ct);

    /// <summary>Changes to members, invitations and the name need a forming team (D46).</summary>
    private async Task<(ServiceError, string)?> CheckFormingAsync(Guid teamId, CancellationToken ct) =>
        await StageOfAsync(teamId, ct) switch
        {
            TeamStage.Forming => null,
            TeamStage.Submitted => (ServiceError.Conflict, "The team has submitted: its members are fixed until the result."),
            _ => (ServiceError.Conflict, "The team is closed: its challenge has ended for it.")
        };

    /// <summary>
    /// The challenge's university rule, the team's representation (D47) and the maximum team size (D41).
    /// When inviting, pending invitations count towards the size, since each may be accepted.
    /// </summary>
    private async Task<(ServiceError, string)?> CheckCanJoinAsync(
        Team team, string email, int? studentUniversityId, bool countPendingInvitations, CancellationToken ct)
    {
        var challenge = await db.Challenges.AsNoTracking().Where(c => c.Id == team.ChallengeId)
            .Select(c => new { c.Visibility, c.TargetUniversityId, c.MaxTeamSize }).FirstAsync(ct);

        if (challenge.Visibility == ChallengeVisibility.University && studentUniversityId != challenge.TargetUniversityId)
            return (ServiceError.Validation, $"This challenge is only for students of its university; {email} is not eligible.");
        if (team.RestrictedToUniversity && studentUniversityId != team.UniversityId)
            return (ServiceError.Validation, $"The team represents its university, so every member must come from it; {email} does not.");

        if (challenge.MaxTeamSize is { } max)
        {
            var pending = countPendingInvitations
                ? await db.TeamInvitations.CountAsync(i => i.TeamId == team.Id && i.Status == TeamInvitationStatus.Pending, ct)
                : 0;
            if (team.Members.Count + pending >= max)
                return (ServiceError.Validation, countPendingInvitations
                    ? $"This challenge allows at most {max} team members, counting pending invitations."
                    : $"This challenge allows at most {max} team members, and the team is full.");
        }
        return null;
    }

    private async Task<(Team? Team, (ServiceError, string)? Error)> LoadAsLeaderAsync(
        Viewer student, Guid teamId, CancellationToken ct, bool withPendingInvitations = false)
    {
        var query = db.Teams.Include(t => t.Members).AsQueryable();
        if (withPendingInvitations)
            query = query.Include(t => t.Invitations.Where(i => i.Status == TeamInvitationStatus.Pending));
        var team = await query.FirstOrDefaultAsync(t => t.Id == teamId, ct);

        if (team is null || !team.HasMember(student.Email))
            return (null, (ServiceError.NotFound, "Team not found."));
        if (team.CreatedByEmail != student.Email)
            return (null, (ServiceError.Forbidden, "Only the team leader can do this."));
        return (team, null);
    }

    /// <summary>As <see cref="LoadAsLeaderAsync"/>, and the team must be forming.</summary>
    private async Task<(Team? Team, (ServiceError, string)? Error)> LoadForLeaderChangeAsync(
        Viewer student, Guid teamId, CancellationToken ct, bool withPendingInvitations = false)
    {
        var (team, error) = await LoadAsLeaderAsync(student, teamId, ct, withPendingInvitations);
        if (error is not null)
            return (null, error);
        var stageError = await CheckFormingAsync(teamId, ct);
        return stageError is null ? (team, null) : (null, stageError);
    }

    private static ServiceResult<T> Fail<T>((ServiceError Error, string Message) error) => ServiceResult<T>.Fail(error.Error, error.Message);

    private static ServiceResult<T> AlreadyInTeam<T>(string email) => ServiceResult<T>.Fail(ServiceError.Conflict,
        $"{email} is already in a team for this challenge. A student can be in one team per challenge.");

    private async Task<TeamResponse?> LoadResponseAsync(Guid id, CancellationToken ct)
    {
        var team = await db.Teams.AsNoTracking().Where(t => t.Id == id).Select(t => new
        {
            t.Id,
            t.Name,
            Challenge = new TeamChallengeRef(t.Challenge.Id, t.Challenge.Title, t.Challenge.Deadline),
            ChallengeStatus = t.Challenge.Status,
            t.CreatedByEmail,
            Submission = t.Submissions.Select(s => new { s.Id, s.Status }).FirstOrDefault(),
            Representation = t.RepresentationStatus == null ? null : new RepresentationResponse(
                new OrganizationRef(t.University!.Id, t.University.Name), t.RepresentationStatus.Value,
                t.RepresentationRequestedAt!.Value, t.RepresentationDecidedByEmail, t.RepresentationDecidedAt),
            Members = t.Members.OrderBy(m => m.JoinedAt).Select(m => new TeamMemberResponse(
                m.StudentEmail, m.Student.FullName, new OrganizationRef(m.Student.University.Id, m.Student.University.Name),
                m.MemberRole, m.JoinedAt)).ToList()
        }).FirstOrDefaultAsync(ct);
        if (team is null)
            return null;

        var pending = await db.TeamInvitations.AsNoTracking()
            .Where(i => i.TeamId == id && i.Status == TeamInvitationStatus.Pending)
            .OrderBy(i => i.CreatedAt).Select(InvitationProjection).ToListAsync(ct);
        var stage = StageOf(team.Submission?.Status, team.ChallengeStatus, team.Challenge.Deadline);
        return new TeamResponse(team.Id, team.Name, team.Challenge, team.CreatedByEmail, stage, team.Submission?.Id,
            team.Representation, team.Members, pending);
    }

    private static async Task<List<RepresentationRequestResponse>> LoadRequestsAsync(IQueryable<Team> teams, CancellationToken ct)
    {
        var rows = await teams.AsNoTracking().OrderBy(t => t.RepresentationRequestedAt).Select(t => new
        {
            t.Id,
            t.Name,
            Challenge = new TeamChallengeRef(t.Challenge.Id, t.Challenge.Title, t.Challenge.Deadline),
            ChallengeStatus = t.Challenge.Status,
            Submission = t.Submissions.Select(s => (SubmissionStatus?)s.Status).FirstOrDefault(),
            Representation = new RepresentationResponse(
                new OrganizationRef(t.University!.Id, t.University.Name), t.RepresentationStatus!.Value,
                t.RepresentationRequestedAt!.Value, t.RepresentationDecidedByEmail, t.RepresentationDecidedAt),
            Members = t.Members.OrderBy(m => m.JoinedAt).Select(m => new TeamMemberResponse(
                m.StudentEmail, m.Student.FullName, new OrganizationRef(m.Student.University.Id, m.Student.University.Name),
                m.MemberRole, m.JoinedAt)).ToList()
        }).ToListAsync(ct);

        return rows.Select(r => new RepresentationRequestResponse(r.Id, r.Name, r.Challenge,
            StageOf(r.Submission, r.ChallengeStatus, r.Challenge.Deadline), r.Representation, r.Members)).ToList();
    }

    private Task<InvitationResponse?> LoadInvitationAsync(int id, CancellationToken ct) =>
        db.TeamInvitations.AsNoTracking().Where(i => i.Id == id).Select(InvitationProjection).FirstOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<TeamInvitation, InvitationResponse>> InvitationProjection =
        i => new InvitationResponse(i.Id, i.TeamId, i.Team.Name,
            new TeamChallengeRef(i.Team.Challenge.Id, i.Team.Challenge.Title, i.Team.Challenge.Deadline),
            i.Team.Creator.FullName, i.StudentEmail, i.Student.FullName, i.Status, i.CreatedAt, i.RespondedAt) { LeaderEmail = i.Team.CreatedByEmail };
}
