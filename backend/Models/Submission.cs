namespace backend.Models;

/// <summary>
/// A team's solution for a challenge. Status moves Submitted → UnderReview → Evaluated → Winner or Rejected,
/// and changes only through the methods below, which refuse transitions that are not allowed.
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

    /// <summary>Any state except Winner or Rejected → Rejected, with optional feedback.</summary>
    public void Reject(string? feedback)
    {
        if (Status is SubmissionStatus.Winner or SubmissionStatus.Rejected)
            throw new InvalidOperationException("A winning or already rejected submission cannot be rejected.");

        Status = SubmissionStatus.Rejected;
        RejectionFeedback = feedback;
    }

    /// <summary>Adds or changes the feedback of a rejected submission afterwards.</summary>
    public void UpdateRejectionFeedback(string? feedback)
    {
        if (Status != SubmissionStatus.Rejected)
            throw new InvalidOperationException("Only a rejected submission has rejection feedback.");

        RejectionFeedback = feedback;
    }
}
