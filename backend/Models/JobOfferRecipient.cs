namespace backend.Models;

/// <summary>
/// One student a job offer is addressed to, with that student's own answer.
/// Composite key: (JobOfferId, StudentEmail).
/// </summary>
public class JobOfferRecipient
{
    private string _studentEmail = string.Empty;

    public int JobOfferId { get; set; }

    public string StudentEmail
    {
        get => _studentEmail;
        set => _studentEmail = EmailNormalizer.Normalize(value);
    }

    public JobOfferStatus Status { get; private set; } = JobOfferStatus.Pending;

    /// <summary>When the student answered or the offer was withdrawn (UTC).</summary>
    public DateTime? RespondedAt { get; private set; }

    public JobOffer JobOffer { get; set; } = null!;
    public Student Student { get; set; } = null!;

    public void Accept() => Answer(JobOfferStatus.Accepted);

    public void Decline() => Answer(JobOfferStatus.Declined);

    internal void MarkWithdrawn() => Answer(JobOfferStatus.Withdrawn);

    private void Answer(JobOfferStatus status)
    {
        if (Status != JobOfferStatus.Pending)
            throw new InvalidOperationException("This offer has already been answered or withdrawn.");

        Status = status;
        RespondedAt = DateTime.UtcNow;
    }
}
