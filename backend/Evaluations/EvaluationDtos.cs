using System.ComponentModel.DataAnnotations;
using backend.Models;
using backend.Submissions;

namespace backend.Evaluations;

/// <summary>Score (0 to 100) and the two required feedback texts (D48).</summary>
public record EvaluateRequest(
    [Required, Range(Evaluation.MinScore, Evaluation.MaxScore)] int? Score,
    [Required, MaxLength(EvaluationLimits.MaxFeedbackLength)] string WhatWorkedWell,
    [Required, MaxLength(EvaluationLimits.MaxFeedbackLength)] string WhatToImprove);

/// <summary>Reject an invalid submission, optionally saying why (D19, D49).</summary>
public record RejectRequest([MaxLength(EvaluationLimits.MaxFeedbackLength)] string? Feedback);

/// <summary>Add or change the feedback of a rejected submission.</summary>
public record RejectionFeedbackRequest([MaxLength(EvaluationLimits.MaxFeedbackLength)] string? Feedback);

/// <summary>One reward for the winning team (D50).</summary>
public record RewardRequest(
    [Required] RewardType? Type,
    [Required, MaxLength(EvaluationLimits.MaxRewardDescriptionLength)] string Description,
    [Range(typeof(decimal), "0.01", "99999999.99")] decimal? Amount);

/// <summary>Select the winner with at least one reward (D20).</summary>
public record SelectWinnerRequest([Required, MinLength(1), MaxLength(EvaluationLimits.MaxRewards)] List<RewardRequest> Rewards);

public record EvaluatorRef(int Id, string Name);

/// <summary>An evaluation as the posting organization and Admins see it, with its score.</summary>
public record EvaluationResponse(
    int Id,
    int SubmissionId,
    EvaluatorRef Evaluator,
    int Score,
    string WhatWorkedWell,
    string WhatToImprove,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>One evaluation's feedback as the team sees it: no score, no evaluator (D48).</summary>
public record FeedbackItem(string WhatWorkedWell, string WhatToImprove);

/// <summary>
/// The team's view of its own result (D48). <see cref="Available"/> is false until the result; then
/// <see cref="Feedback"/> holds every evaluation's two texts. Never scores, rankings or other teams' evaluations.
/// </summary>
public record TeamFeedbackResponse(
    int SubmissionId,
    SubmissionStatus Status,
    bool Available,
    string? RejectionFeedback,
    IReadOnlyList<FeedbackItem> Feedback);

/// <summary>The winning submission (with its rewards) and how many others were marked NotSelected.</summary>
public record WinnerResponse(SubmissionResponse Winner, int NotSelectedCount, ChallengeStatus ChallengeStatus);

public static class EvaluationLimits
{
    public const int MaxFeedbackLength = 4000;
    public const int MaxRewardDescriptionLength = 500;
    public const int MaxRewards = 10;
}
