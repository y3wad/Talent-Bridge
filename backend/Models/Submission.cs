namespace backend.Models;

/// <summary>
/// A team's solution for a challenge. Status moves Submitted → UnderReview → Evaluated → Winner or NotSelected;
/// Rejected marks an invalid submission (D49). Status changes only through the methods below, which refuse
/// transitions that are not allowed.
/// </summary>
public class Submission
{
    public int Id { get; set; }
    public Guid ChallengeId { get; set; }
    public Guid TeamId { get; set; }
    public string SolutionUrl { get; set; } = string.Empty;
    public SubmissionStatus Status { get; private set; } = SubmissionStatus.Submitted;

    /// <summary>Optional feedback for the team when the submission is rejected.</summary>
    public string? RejectionFeedback { get; private set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    public Challenge Challenge { get; set; } = null!;
    public Team Team { get; set; } = null!;
    public ICollection<Evaluation> Evaluations { get; set; } = new List<Evaluation>();
    public ICollection<Reward> Rewards { get; set; } = new List<Reward>();
    public ICollection<JobOffer> JobOffers { get; set; } = new List<JobOffer>();

    /// <summary>The team's members when it submitted (D46).</summary>
    public ICollection<SubmissionMember> Members { get; private set; } = new List<SubmissionMember>();

    /// <summary>
    /// The team's submission for its challenge. Records the current members (load them first); from here on the
    /// service keeps the team's members fixed (D46).
    /// </summary>
    public static Submission For(Team team, string solutionUrl)
    {
        if (string.IsNullOrWhiteSpace(solutionUrl))
            throw new ArgumentException("A solution link is required.", nameof(solutionUrl));
        if (team.Members.Count == 0)
            throw new ArgumentException("Load the team's members before submitting.", nameof(team));

        var submission = new Submission { ChallengeId = team.ChallengeId, TeamId = team.Id, SolutionUrl = solutionUrl };
        foreach (var member in team.Members)
            submission.Members.Add(new SubmissionMember(member.StudentEmail, member.MemberRole));
        return submission;
    }

    /// <summary>Replaces the solution link. Allowed only while the submission is still Submitted (D43); the service also checks the deadline.</summary>
    public void UpdateSolution(string solutionUrl)
    {
        if (string.IsNullOrWhiteSpace(solutionUrl))
            throw new ArgumentException("A solution link is required.", nameof(solutionUrl));
        if (Status != SubmissionStatus.Submitted)
            throw new InvalidOperationException("A submission can be changed only before its review starts.");

        SolutionUrl = solutionUrl;
    }

    /// <summary>Statuses before the result: the team is <see cref="TeamStage.Submitted"/> (D46).</summary>
    public static readonly SubmissionStatus[] InProgress =
        [SubmissionStatus.Submitted, SubmissionStatus.UnderReview, SubmissionStatus.Evaluated];

    /// <summary>Submitted → UnderReview.</summary>
    public void StartReview()
    {
        if (Status != SubmissionStatus.Submitted)
            throw new InvalidOperationException("Only a submitted submission can be put under review.");

        Status = SubmissionStatus.UnderReview;
    }

    /// <summary>UnderReview or Evaluated → Evaluated (a submission can have several evaluations).</summary>
    public void MarkEvaluated()
    {
        if (Status is not (SubmissionStatus.UnderReview or SubmissionStatus.Evaluated))
            throw new InvalidOperationException("Only a submission under review can be evaluated.");

        Status = SubmissionStatus.Evaluated;
    }

    /// <summary>Evaluated → Winner.</summary>
    public void MarkWinner()
    {
        if (Status != SubmissionStatus.Evaluated)
            throw new InvalidOperationException("Only an evaluated submission can be selected as the winner.");

        Status = SubmissionStatus.Winner;
    }

    /// <summary>Evaluated → NotSelected: valid, but another submission won (D49).</summary>
    public void MarkNotSelected()
    {
        if (Status != SubmissionStatus.Evaluated)
            throw new InvalidOperationException("Only an evaluated submission can be marked as not selected.");

        Status = SubmissionStatus.NotSelected;
    }

    /// <summary>
    /// Before the result → Rejected: the submission is invalid (D49), with optional feedback.
    /// A decided submission (Winner, NotSelected or Rejected) cannot be rejected.
    /// </summary>
    public void Reject(string? feedback)
    {
        if (Decided.Contains(Status))
            throw new InvalidOperationException("A submission that already has its result cannot be rejected.");

        Status = SubmissionStatus.Rejected;
        RejectionFeedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
    }

    /// <summary>Statuses that are the result: the team is <see cref="TeamStage.Finished"/> (D46, D49).</summary>
    public static readonly SubmissionStatus[] Decided =
        [SubmissionStatus.Winner, SubmissionStatus.NotSelected, SubmissionStatus.Rejected];

    /// <summary>Valid submissions with a result: they count as participation on members' profiles (D49).</summary>
    public static readonly SubmissionStatus[] Participation = [SubmissionStatus.Winner, SubmissionStatus.NotSelected];

    /// <summary>Adds or changes the feedback of a rejected submission afterwards.</summary>
    public void UpdateRejectionFeedback(string? feedback)
    {
        if (Status != SubmissionStatus.Rejected)
            throw new InvalidOperationException("Only a rejected submission has rejection feedback.");

        RejectionFeedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
    }
}
