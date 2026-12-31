using TalentBridge.Auth;

namespace TalentBridge.Api;

// The backend's answers for challenges (backend/Challenges/ChallengeDtos.cs). A test compares the values of the enums
// here and in TeamDtos.cs and SubmissionDtos.cs with the backend's.

public enum ChallengeStatus { Draft, PendingReview, Open, Blocked, Closed, Archived, PendingUniversity, DeclinedByUniversity, Withdrawn }
public enum ChallengeVisibility { Public, University }
public enum ChallengeDifficulty { Beginner, Intermediate, Advanced }

public sealed record OrganizationRef(int Id, string Name);

/// <summary>A category of a challenge, the most fitting one first.</summary>
public sealed record CategoryRef(int Id, string Name, double? Score);

/// <summary>A category or a skill to choose from.</summary>
public sealed record NamedOption(int Id, string Name);

/// <summary>
/// What the last check found: only for the organization that posted the challenge and for Admins. The notes are for Admins (D60).
/// </summary>
public sealed record ModerationInfo(double? QualityScore, string? QualityReasons, DateTime? QualityCheckedAt, int? ModeratedByAdminId,
    DateTime? ModeratedAt, string? AdminNotes);

/// <summary>
/// <see cref="Collaboration"/>: a company's request to the university (D135). A company's challenge for one university without it
/// was open before universities were asked, or nobody has been asked yet. <see cref="HasTeams"/> is there for those who manage it.
/// </summary>
public sealed record ChallengeResponse(
    Guid Id,
    string Title,
    string Description,
    string Goals,
    IReadOnlyList<string> Objectives,
    IReadOnlyList<string> Deliverables,
    IReadOnlyList<string> EvaluationCriteria,
    ChallengeDifficulty? Difficulty,
    int? EstimatedHours,
    int? MinTeamSize,
    int? MaxTeamSize,
    ChallengeVisibility Visibility,
    ChallengeStatus Status,
    DateTime Deadline,
    DateTime CreatedAt,
    OrganizationRef PostedByOrganization,
    string PostedByEmail,
    OrganizationRef? TargetUniversity,
    CollegeRef? College,
    Guid? CompletedByTeamId,
    IReadOnlyList<CategoryRef> Categories,
    IReadOnlyList<string> Skills,
    ModerationInfo? Moderation = null,
    CollaborationInfo? Collaboration = null,
    int Revision = 1,
    bool? HasTeams = null)
{
    /// <summary>Teams can still be formed and solutions sent.</summary>
    public bool IsRunning(DateTime utcNow) => Status == ChallengeStatus.Open && Deadline > utcNow;

    /// <summary>It never opens again.</summary>
    public bool IsOver => Status is ChallengeStatus.Closed or ChallengeStatus.Archived or ChallengeStatus.Withdrawn;

    /// <summary>A company's challenge for the students of this university; null for all others, also for a university's own (D135).</summary>
    public OrganizationRef? OtherUniversity => TargetUniversity is { } target && target.Id != PostedByOrganization.Id ? target : null;

    /// <summary>The university that accepted to run the challenge together with the company (D135).</summary>
    public OrganizationRef? Partner => Collaboration is { Status: CollaborationStatus.Accepted } ? TargetUniversity : null;
}

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>Challenges for the signed-in student. <see cref="Source"/> is "ai", or "fallback" for the newest ones.</summary>
public sealed record RecommendationsResponse(string Source, IReadOnlyList<ChallengeResponse> Items);
