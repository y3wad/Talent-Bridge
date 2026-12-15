namespace backend.Models;

/// <summary>
/// A prize for the whole team of a winning submission, recording the evaluator who granted it.
/// A winning submission has at least one. Never deleted by cascade; only an Admin can delete one,
/// through an explicit override.
/// </summary>
public class Reward
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public int GrantedByEvaluatorId { get; set; }

    /// <summary>Internship is a reward, separate from job offers.</summary>
    public RewardType RewardType { get; set; }

    /// <summary>Monetary value, if any. numeric(10,2).</summary>
    public decimal? Amount { get; set; }
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;

    public Submission Submission { get; set; } = null!;
    public Evaluator GrantedBy { get; set; } = null!;
    public ICollection<JobOffer> JobOffers { get; set; } = new List<JobOffer>();
}
