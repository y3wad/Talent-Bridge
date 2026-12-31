using System.ComponentModel.DataAnnotations;
using backend.Models;
using backend.Pictures;
using backend.Support;

namespace backend.Challenges;

/// <summary>
/// The challenge template, used to post (UC7) and to edit (UC8) a challenge (D41). Objectives, deliverables and
/// evaluation criteria are lists, one item each. Difficulty, estimated hours and team size are optional.
/// <see cref="CollegeId"/> is for universities only (D64): the lead chooses the college; college representatives and
/// evaluators may leave it empty, since they post for their own college.
/// </summary>
public record ChallengeRequest(
    [Required, MaxLength(200)] string Title,
    [Required, MaxLength(10000)] string Description,
    [Required, MaxLength(ChallengeLimits.MaxGoalsLength)] string Goals,
    [Required, MaxLength(ChallengeLimits.MaxListItems)] List<string> Objectives,
    [Required, MaxLength(ChallengeLimits.MaxListItems)] List<string> Deliverables,
    [Required, MaxLength(ChallengeLimits.MaxListItems)] List<string> EvaluationCriteria,
    [Required] ChallengeVisibility? Visibility,
    int? TargetUniversityId,
    [Required] DateTime? Deadline,
    [MaxLength(ChallengeLimits.MaxSkills)] List<string>? Skills,
    ChallengeDifficulty? Difficulty,
    [Range(1, ChallengeLimits.MaxEstimatedHours)] int? EstimatedHours,
    [Range(1, ChallengeLimits.MaxTeamSize)] int? MinTeamSize,
    [Range(1, ChallengeLimits.MaxTeamSize)] int? MaxTeamSize,
    [Range(1, int.MaxValue)] int? CollegeId = null);

public record SetCategoriesRequest([Required, MinLength(1), MaxLength(ChallengeLimits.MaxCategories)] List<int> CategoryIds);

public record ManualReviewRequest(bool Approve, [MaxLength(2000)] string? Reasons);

public record ChallengeQuery(
    string? Search,
    int? CategoryId,
    string? Skill,
    ChallengeStatus? Status,
    ChallengeVisibility? Visibility,
    bool Mine = false,
    int Page = 1,
    int PageSize = 20);

public record OrganizationRef(int Id, string Name);
public record CategoryRef(int Id, string Name, double? Score);

/// <summary>Result of the last checks. Shown only to the posting organization and to Admins.</summary>
/// <summary><see cref="AdminNotes"/> is shown to Admins only (D60).</summary>
public record ModerationInfo(double? QualityScore, string? QualityReasons, DateTime? QualityCheckedAt, int? ModeratedByAdminId, DateTime? ModeratedAt,
    string? AdminNotes);

/// <summary>
/// A company's request to the university the challenge is for (D135). Everybody who sees the challenge sees an accepted one;
/// the rest is shown only to the company, the university's representatives and Admins.
/// </summary>
public record CollaborationInfo(CollaborationStatus Status, DateTime RequestedAt, DateTime? DecidedAt, string? DeclineReason);

/// <summary>
/// <see cref="Collaboration"/> is null when no university was asked. A challenge that is for one university without it was
/// opened before universities were asked, or is the university's own. <see cref="Revision"/> counts the changes of the text:
/// the university sends back the one it has read. <see cref="HasTeams"/> is shown to those who manage the challenge: from the
/// first team on, a company cannot change who it is for.
/// </summary>
public record ChallengeResponse(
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
    ModerationInfo? Moderation,
    CollaborationInfo? Collaboration,
    int Revision,
    bool? HasTeams);

public record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => ShownPhotos.Set(Items, photoOf);
}

/// <summary><see cref="Source"/> is "ai" when the AI service ranked the list, or "fallback" when it was unavailable.</summary>
public record RecommendationsResponse(string Source, IReadOnlyList<ChallengeResponse> Items);

public static class ChallengeLimits
{
    public const int MaxSkills = 20;
    public const int MaxSkillLength = 100;
    public const int MaxCategories = 5;
    public const int MaxPageSize = 100;
    public const int MaxGoalsLength = 3000;
    public const int MaxListItems = 10;
    public const int MaxItemLength = 500;
    public const int MaxEstimatedHours = 1000;
    public const int MaxTeamSize = 20;
}
