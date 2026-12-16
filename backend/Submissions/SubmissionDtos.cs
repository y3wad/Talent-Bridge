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
public record SubmissionMemberResponse(string Email, string FullName, MemberRole Role);

/// <summary>The team and the members it had when it submitted (D46).</summary>
public record TeamSummary(Guid Id, string Name, IReadOnlyList<SubmissionMemberResponse> Members);

public record SubmissionResponse(
    int Id,
    ChallengeSummary Challenge,
    TeamSummary Team,
    string SolutionUrl,
    SubmissionStatus Status,
    string? RejectionFeedback,
    DateTime SubmittedAt);

public static class SubmissionLimits
{
    public const int MaxUrlLength = 2000;
}
