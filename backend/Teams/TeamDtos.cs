using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using backend.Challenges;
using backend.Models;
using backend.Pictures;

namespace backend.Teams;

/// <summary>Create a team for a challenge (UC12, D46). Representing a university is asked for separately (D47).</summary>
public record CreateTeamRequest([Required, MaxLength(TeamLimits.MaxNameLength)] string Name);

public record RenameTeamRequest([Required, MaxLength(TeamLimits.MaxNameLength)] string Name);

public record InviteRequest([Required, EmailAddress, MaxLength(320)] string Email);

/// <summary>The challenge a team was formed for.</summary>
public record TeamChallengeRef(Guid Id, string Title, DateTime Deadline);

public record TeamMemberResponse(string Email, string FullName, OrganizationRef University, MemberRole Role, DateTime JoinedAt) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(Email);
}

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
    DateTime? RespondedAt) : IShowsPhotos
{
    /// <summary>The photos of the leader and of the invited student (D124), as in <see cref="TeamMemberResponse.Photo"/>.</summary>
    public string? LeaderPhoto { get; set; }
    public string? StudentPhoto { get; set; }

    /// <summary>Only for the photo: the answer names the leader without the address.</summary>
    [JsonIgnore] public string LeaderEmail { get; init; } = string.Empty;

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => (LeaderPhoto, StudentPhoto) = (photoOf(LeaderEmail), photoOf(StudentEmail));
}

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
    IReadOnlyList<InvitationResponse> PendingInvitations) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf)
    {
        ShownPhotos.Set(Members, photoOf);
        ShownPhotos.Set(PendingInvitations, photoOf);
    }
}

/// <summary>A representation request as the university's representatives see it (D47).</summary>
public record RepresentationRequestResponse(
    Guid TeamId,
    string TeamName,
    TeamChallengeRef Challenge,
    TeamStage Stage,
    RepresentationResponse Representation,
    IReadOnlyList<TeamMemberResponse> Members) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => ShownPhotos.Set(Members, photoOf);
}

public static class TeamLimits
{
    public const int MaxNameLength = 100;
}
