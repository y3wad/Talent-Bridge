namespace TalentBridge.Api;

// The backend's answers for teams and invitations (backend/Teams/TeamDtos.cs).

/// <summary>Members change only while Forming. Missed: the challenge ended before the team sent a solution.</summary>
public enum TeamStage { Forming, Submitted, Finished, Missed }
public enum MemberRole { Leader, Member }
public enum RepresentationStatus { Pending, Approved, Declined }
public enum TeamInvitationStatus { Pending, Accepted, Declined, Cancelled }

/// <summary>The challenge a team was formed for.</summary>
public sealed record TeamChallengeRef(Guid Id, string Title, DateTime Deadline);

public sealed record TeamMemberResponse(string Email, string FullName, OrganizationRef University, MemberRole Role, DateTime JoinedAt, string? Photo = null);

public sealed record InvitationResponse(
    int Id,
    Guid TeamId,
    string TeamName,
    TeamChallengeRef Challenge,
    string LeaderName,
    string StudentEmail,
    string StudentName,
    TeamInvitationStatus Status,
    DateTime CreatedAt,
    string? LeaderPhoto = null,
    string? StudentPhoto = null);

/// <summary>The team's request to represent its university, and the answer.</summary>
public sealed record RepresentationResponse(OrganizationRef University, RepresentationStatus Status, DateTime RequestedAt, DateTime? DecidedAt);

/// <summary>A team's request to represent the university, as its representatives see it.</summary>
public sealed record RepresentationRequestResponse(
    Guid TeamId, string TeamName, TeamChallengeRef Challenge, TeamStage Stage, RepresentationResponse Representation, IReadOnlyList<TeamMemberResponse> Members)
{
    public const string List = "api/representation-requests";

    /// <summary>Nobody has answered yet, and the team is not finished, so an answer is still possible (D66).</summary>
    public bool Waits => Representation.Status == RepresentationStatus.Pending && Stage is TeamStage.Forming or TeamStage.Submitted;

    public TeamMemberResponse? Leader => Members.FirstOrDefault(m => m.Role == MemberRole.Leader);
}

public sealed record TeamResponse(
    Guid Id,
    string Name,
    TeamChallengeRef Challenge,
    string LeaderEmail,
    TeamStage Stage,
    int? SubmissionId,
    RepresentationResponse? Representation,
    IReadOnlyList<TeamMemberResponse> Members,
    IReadOnlyList<InvitationResponse> PendingInvitations)
{
    public bool IsLedBy(string? email) => string.Equals(LeaderEmail, email, StringComparison.OrdinalIgnoreCase);
}
