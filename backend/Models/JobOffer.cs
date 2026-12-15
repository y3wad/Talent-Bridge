namespace backend.Models;

/// <summary>
/// An optional offer from a company, sent by one of its representatives or evaluators.
/// Not a reward. Either attached to a win (<see cref="RewardId"/> and <see cref="SubmissionId"/> both set)
/// or sent on its own (both null). Addressed to one or more students in <see cref="Recipients"/>.
/// </summary>
public class JobOffer
{
    private string _sentByEmail = string.Empty;

    public int Id { get; set; }
    public int CompanyId { get; set; }

    /// <summary>Company representative or evaluator who sent the offer.</summary>
    public string SentByEmail
    {
        get => _sentByEmail;
        set => _sentByEmail = EmailNormalizer.Normalize(value);
    }

    public int? RewardId { get; set; }
    public int? SubmissionId { get; set; }

    /// <summary>Position offered.</summary>
    public string Title { get; set; } = string.Empty;
    public DateTime SentAt { get; set; } = DateTime.UtcNow;

    public Organization Company { get; set; } = null!;
    public Account SentBy { get; set; } = null!;
    public Reward? Reward { get; set; }
    public Submission? Submission { get; set; }
    public ICollection<JobOfferRecipient> Recipients { get; set; } = new List<JobOfferRecipient>();

    /// <summary>
    /// Sets every recipient who has not answered yet to Withdrawn. Load <see cref="Recipients"/> first.
    /// Allowed for the company's representatives and Admins (checked in the service).
    /// </summary>
    public void Withdraw()
    {
        foreach (var recipient in Recipients.Where(r => r.Status == JobOfferStatus.Pending))
            recipient.MarkWithdrawn();
    }
}
