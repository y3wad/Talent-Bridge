namespace TalentBridge.Api;

// The backend's answers for solutions, their results and rewards (backend/Submissions and Evaluations).

public enum SubmissionStatus { Submitted, UnderReview, Evaluated, Winner, Rejected, NotSelected }
public enum RewardType { Cash, Internship, Certificate, Prize }

public sealed record ChallengeSummary(Guid Id, string Title, OrganizationRef PostedByOrganization, ChallengeStatus Status, DateTime Deadline)
{
    /// <summary>Its solutions can be reviewed: the deadline has passed, or the challenge was closed (D48).</summary>
    public bool IsOver(DateTime utcNow) => Status == ChallengeStatus.Closed || (Status == ChallengeStatus.Open && Deadline <= utcNow);
}

/// <summary>A member as recorded when the team sent its solution.</summary>
public sealed record SubmissionMemberResponse(string Email, string FullName, MemberRole Role);
public sealed record TeamSummary(Guid Id, string Name, IReadOnlyList<SubmissionMemberResponse> Members);
public sealed record RewardResponse(int Id, RewardType Type, string Description, decimal? Amount);

/// <summary>The scores of a solution: only for the organization that posted the challenge and for Admins (D48).</summary>
public sealed record ReviewSummary(int EvaluationCount, double? AverageScore);

public sealed record SubmissionResponse(
    int Id,
    ChallengeSummary Challenge,
    TeamSummary Team,
    string SolutionUrl,
    SubmissionStatus Status,
    string? RejectionFeedback,
    DateTime SubmittedAt,
    IReadOnlyList<RewardResponse> Rewards,
    ReviewSummary? Review = null)
{
    public bool HasResult => Status is SubmissionStatus.Winner or SubmissionStatus.Rejected or SubmissionStatus.NotSelected;

    /// <summary>It has neither a score nor a result yet.</summary>
    public bool IsWaiting => Status is SubmissionStatus.Submitted or SubmissionStatus.UnderReview;

    /// <summary>The link can be replaced until the deadline, or until the review starts.</summary>
    public bool CanChange(DateTime utcNow) =>
        Status == SubmissionStatus.Submitted && Challenge.Status == ChallengeStatus.Open && Challenge.Deadline > utcNow;
}

public sealed record EvaluatorRef(int Id, string Name);

/// <summary>One evaluator's score with its two texts, as the organization sees it. The team gets the texts only.</summary>
public sealed record EvaluationResponse(int Id, int SubmissionId, EvaluatorRef Evaluator, int Score, string WhatWorkedWell, string WhatToImprove,
    DateTime CreatedAt, DateTime? UpdatedAt);

/// <summary>The answer when an evaluator has chosen the winner.</summary>
public sealed record WinnerResponse(SubmissionResponse Winner, int NotSelectedCount, ChallengeStatus ChallengeStatus);

/// <summary>What the evaluators wrote for the team. It comes with the result, without scores and names.</summary>
public sealed record FeedbackItem(string WhatWorkedWell, string WhatToImprove);
public sealed record TeamFeedbackResponse(int SubmissionId, SubmissionStatus Status, bool Available, string? RejectionFeedback, IReadOnlyList<FeedbackItem> Feedback);
