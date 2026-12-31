using System.ComponentModel.DataAnnotations;
using backend.Models;
using backend.Pictures;
using backend.Support;
using backend.Teams;

namespace backend.Challenges;

/// <summary>Accept a company's request (D135). <see cref="Revision"/> is the challenge's one that was read: after a change the answer is refused.</summary>
public record AcceptCollaborationRequest([Required, Range(1, int.MaxValue)] int? Revision);

/// <summary>Decline a company's request, with a reason that the company reads (D135). <see cref="Revision"/> as in <see cref="AcceptCollaborationRequest"/>.</summary>
public record DeclineCollaborationRequest(
    [Required, Range(1, int.MaxValue)] int? Revision,
    [Required, MaxLength(Collaboration.MaxReasonLength)] string Reason);

/// <summary><see cref="WithoutLead"/>, for Admins: only the requests that wait for an Admin, because the university has no active lead.</summary>
public record CollaborationQuery(CollaborationStatus? Status, bool WithoutLead = false, int Page = 1, int PageSize = 20);

/// <summary>
/// A company's request to a university (D135). <see cref="Title"/> is the one the university last got.
/// <see cref="ChallengeStatus"/> and <see cref="Deadline"/> are null once the request is declined, cancelled or ended: the
/// university then keeps only the title and its answer. A pending request can be answered while the challenge is
/// <c>PendingUniversity</c>; otherwise a change of the company is being checked. <see cref="CanAnswer"/> says whether the one
/// who asks is the one to answer: the lead representative, or an Admin while the university has no active one.
/// </summary>
public record CollaborationResponse(
    Guid ChallengeId,
    string Title,
    OrganizationRef Company,
    OrganizationRef University,
    CollaborationStatus Status,
    DateTime RequestedAt,
    DateTime? DecidedAt,
    string? DecidedByEmail,
    string? DeclineReason,
    DateTime? EndedAt,
    ChallengeStatus? ChallengeStatus,
    DateTime? Deadline,
    bool CanAnswer);

/// <summary>One request, and what has come of it since the university accepted.</summary>
public record CollaborationDetailResponse(CollaborationResponse Request, CollaborationProgress? Progress) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => (Progress as IShowsPhotos)?.SetPhotos(photoOf);
}

/// <summary>
/// The accepted challenge as the university follows it: how many teams there are and how many have submitted, the winning team's
/// name once it is chosen, and the teams themselves. The lead gets all of them, a college's representative those whose leader
/// studies there, as with team requests (D66). No solutions, scores or feedback.
/// </summary>
public record CollaborationProgress(int TeamCount, int SubmittedCount, string? WinnerTeam, IReadOnlyList<CollaborationTeam> Teams) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => ShownPhotos.Set(Teams, photoOf);
}

/// <summary><see cref="College"/> is the one that the team's leader studies in; null while the leader has no major.</summary>
public record CollaborationTeam(Guid Id, string Name, CollegeRef? College, bool HasSubmitted, bool IsWinner, IReadOnlyList<TeamMemberResponse> Members) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => ShownPhotos.Set(Members, photoOf);
}
