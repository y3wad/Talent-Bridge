namespace TalentBridge.Api;

// The backend's answers for solutions, their results and rewards (backend/Submissions and Evaluations).

public enum SubmissionStatus { Submitted, UnderReview, Evaluated, Winner, Rejected, NotSelected }
public enum RewardType { Cash, Internship, Certificate, Prize }

public sealed record ChallengeSummary(Guid Id, string Title, OrganizationRef PostedByOrganization, ChallengeStatus Status, DateTime Deadline);

/// <summary>A member as recorded when the team sent its solution.</summary>
public sealed record SubmissionMemberResponse(string Email, string FullName, MemberRole Role);
public sealed record TeamSummary(Guid Id, string Name, IReadOnlyList<SubmissionMemberResponse> Members);
public sealed record RewardResponse(int Id, RewardType Type, string Description, decimal? Amount);

public sealed record SubmissionResponse(
    int Id,
    ChallengeSummary Challenge,
    TeamSummary Team,
    string SolutionUrl,
    SubmissionStatus Status,
    string? RejectionFeedback,
    DateTime SubmittedAt,
    IReadOnlyList<RewardResponse> Rewards)
{
    public bool HasResult => Status is SubmissionStatus.Winner or SubmissionStatus.Rejected or SubmissionStatus.NotSelected;

    /// <summary>The link can be replaced until the deadline, or until the review starts.</summary>
    public bool CanChange(DateTime utcNow) =>
        Status == SubmissionStatus.Submitted && Challenge.Status == ChallengeStatus.Open && Challenge.Deadline > utcNow;
}

/// <summary>What the evaluators wrote for the team. It comes with the result, without scores and names.</summary>
public sealed record FeedbackItem(string WhatWorkedWell, string WhatToImprove);
public sealed record TeamFeedbackResponse(int SubmissionId, SubmissionStatus Status, bool Available, string? RejectionFeedback, IReadOnlyList<FeedbackItem> Feedback);
