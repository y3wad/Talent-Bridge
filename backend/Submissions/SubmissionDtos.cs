using System.ComponentModel.DataAnnotations;
using backend.Challenges;
using backend.Models;

namespace backend.Submissions;

/// <summary>Submit a solution link for a team formed for this challenge (flow 5, UC15, D46).</summary>
public record SubmitRequest([Required] Guid? TeamId, [Required, MaxLength(SubmissionLimits.MaxUrlLength)] string SolutionUrl);

/// <summary>Replace the solution link before the deadline, while the submission is still Submitted (D43).</summary>
public record UpdateSubmissionRequest([Required, MaxLength(SubmissionLimits.MaxUrlLength)] string SolutionUrl);

public record ChallengeSummary(Guid Id, string Title, OrganizationRef PostedByOrganization, ChallengeStatus Status, DateTime Deadline);

/// <summary>A member as recorded when the team submitted (D46).</summary>
/// <remarks>Without a photo, for everybody (D124): a solution is what gets judged, by evaluators and by whoever chooses the winner.</remarks>
public record SubmissionMemberResponse(string Email, string FullName, MemberRole Role);

/// <summary>The team and the members it had when it submitted (D46).</summary>
public record TeamSummary(Guid Id, string Name, IReadOnlyList<SubmissionMemberResponse> Members);

/// <summary>A reward of a winning submission. UpdatedAt is set when TalentBridge staff changed it (D52).</summary>
public record RewardResponse(int Id, RewardType Type, string Description, decimal? Amount, DateTime GrantedAt, DateTime? UpdatedAt);

/// <summary>
/// Scores of a submission, for the posting organization and Admins only (D48). Students never see scores or
/// rankings.
/// </summary>
public record ReviewSummary(int EvaluationCount, double? AverageScore);

/// <summary>
/// <see cref="CountsAsParticipation"/>: the submission is valid and has its result (Winner or NotSelected), so it
/// shows as participation on the members' profiles (D49). <see cref="Review"/> is set only for the posting
/// organization and Admins.
/// </summary>
public record SubmissionResponse(
    int Id,
    ChallengeSummary Challenge,
    TeamSummary Team,
    string SolutionUrl,
    SubmissionStatus Status,
    bool CountsAsParticipation,
    string? RejectionFeedback,
    DateTime SubmittedAt,
    IReadOnlyList<RewardResponse> Rewards,
    ReviewSummary? Review = null);

public static class SubmissionLimits
{
    public const int MaxUrlLength = 2000;
}
