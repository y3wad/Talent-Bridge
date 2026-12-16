using System.ComponentModel.DataAnnotations;
using backend.Challenges;
using backend.Models;

namespace backend.Teams;

/// <summary>Create a team for a challenge (UC12, D46). Representing a university is asked for separately (D47).</summary>
public record CreateTeamRequest([Required, MaxLength(TeamLimits.MaxNameLength)] string Name);

public record RenameTeamRequest([Required, MaxLength(TeamLimits.MaxNameLength)] string Name);

public record InviteRequest([Required, EmailAddress, MaxLength(320)] string Email);

/// <summary>The challenge a team was formed for.</summary>
public record TeamChallengeRef(Guid Id, string Title, DateTime Deadline);

public record TeamMemberResponse(string Email, string FullName, OrganizationRef University, MemberRole Role, DateTime JoinedAt);

public record InvitationResponse(
    int Id,
    Guid TeamId,
    string TeamName,
    TeamChallengeRef Challenge,
    string LeaderName,
    string StudentEmail,
    string StudentName,
    TeamInvitationStatus Status,
    DateTime CreatedAt,
    DateTime? RespondedAt);

/// <summary>The team's request to represent a university and its outcome (D47).</summary>
public record RepresentationResponse(
    OrganizationRef University,
    RepresentationStatus Status,
    DateTime RequestedAt,
    string? DecidedByEmail,
    DateTime? DecidedAt);

/// <summary>
/// <see cref="Stage"/>: members change only while <see cref="TeamStage.Forming"/>; they are fixed from submission to
/// result, and the team is closed afterwards (D46). <see cref="SubmissionId"/> is set once the team has submitted.
/// </summary>
public record TeamResponse(
    Guid Id,
    string Name,
    TeamChallengeRef Challenge,
    string LeaderEmail,
    TeamStage Stage,
    int? SubmissionId,
    RepresentationResponse? Representation,
    IReadOnlyList<TeamMemberResponse> Members,
    IReadOnlyList<InvitationResponse> PendingInvitations);

/// <summary>A representation request as the university's representatives see it (D47).</summary>
public record RepresentationRequestResponse(
    Guid TeamId,
    string TeamName,
    TeamChallengeRef Challenge,
    TeamStage Stage,
    RepresentationResponse Representation,
    IReadOnlyList<TeamMemberResponse> Members);

public static class TeamLimits
{
    public const int MaxNameLength = 100;
}
