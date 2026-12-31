using TalentBridge.Auth;

namespace TalentBridge.Api;

// A company's request to a university to run a challenge together (backend/Challenges/CollaborationDtos.cs, D135).

/// <summary>Cancelled: the company took the request back before an answer. Ended: it left a collaboration that was accepted.</summary>
public enum CollaborationStatus { Pending, Accepted, Declined, Cancelled, Ended }

/// <summary>
/// The request as it is part of a challenge. An accepted one is there for everybody who sees the challenge, the rest only for
/// the company, the university's representatives and Admins.
/// </summary>
public sealed record CollaborationInfo(CollaborationStatus Status, DateTime RequestedAt, DateTime? DecidedAt, string? DeclineReason);

/// <summary>
/// The request as the university sees it. <see cref="ChallengeStatus"/> and <see cref="Deadline"/> are null once it is declined,
/// cancelled or ended. A pending one whose challenge is not PendingUniversity waits for the check of a change by the company.
/// </summary>
public sealed record CollaborationResponse(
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
    bool CanAnswer)
{
    /// <summary>The requests to the representative's university, or for an Admin to all of them.</summary>
    public const string List = "api/collaborations";
    /// <summary>Longest reason for declining, in characters.</summary>
    public const int MaxReasonLength = 1000;

    /// <summary>The requests without an answer. Some can only be read for now: <see cref="CanAnswer"/>.</summary>
    public static string Waiting(int most) => $"{List}?status={nameof(CollaborationStatus.Pending)}&pageSize={most}";
}

public sealed record CollaborationDetailResponse(CollaborationResponse Request, CollaborationProgress? Progress);

/// <summary>What has come of an accepted challenge. The teams are those that this representative may see; the numbers and the winner are of all teams.</summary>
public sealed record CollaborationProgress(int TeamCount, int SubmittedCount, string? WinnerTeam, IReadOnlyList<CollaborationTeam> Teams);

public sealed record CollaborationTeam(Guid Id, string Name, CollegeRef? College, bool HasSubmitted, bool IsWinner, IReadOnlyList<TeamMemberResponse> Members);
