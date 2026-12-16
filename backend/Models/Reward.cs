namespace backend.Models;

/// <summary>
/// A prize for the whole team of a winning submission, recording the evaluator who granted it (D20).
/// An evaluator must grant at least one when selecting a winner. Never deleted by cascade. TalentBridge staff
/// (Admins) can change or delete any reward through an explicit override, which records who changed it (D52).
/// </summary>
public class Reward
{
    // Used by EF Core when loading from the database.
    private Reward() { }

    /// <summary>
    /// Creates a reward (D50). The description is required. <see cref="RewardType.Cash"/> needs a positive amount,
    /// <see cref="RewardType.Prize"/> may have one, and <see cref="RewardType.Certificate"/> and
    /// <see cref="RewardType.Internship"/> have none.
    /// </summary>
    public Reward(int submissionId, int grantedByEvaluatorId, RewardType rewardType, string description, decimal? amount)
    {
        SetDetails(rewardType, description, amount);
        SubmissionId = submissionId;
        GrantedByEvaluatorId = grantedByEvaluatorId;
        GrantedAt = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public int SubmissionId { get; private set; }
    public int GrantedByEvaluatorId { get; private set; }

    /// <summary>Internship is a reward, separate from job offers.</summary>
    public RewardType RewardType { get; private set; }

    /// <summary>What the team receives, for example "Laptop" or "3-month paid internship" (D50).</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>Monetary value, if any. numeric(10,2).</summary>
    public decimal? Amount { get; private set; }
    public DateTime GrantedAt { get; private set; }

    /// <summary>When an Admin last changed the reward; null if never changed (D52).</summary>
    public DateTime? UpdatedAt { get; private set; }

    /// <summary>The Admin who last changed the reward; null if never changed (D52).</summary>
    public int? UpdatedByAdminId { get; private set; }

    public Submission Submission { get; private set; } = null!;
    public Evaluator GrantedBy { get; private set; } = null!;
    public Admin? UpdatedBy { get; private set; }
    public ICollection<JobOffer> JobOffers { get; private set; } = new List<JobOffer>();

    /// <summary>Admin override: changes the type, description and amount, with the same rules as creating (D52).</summary>
    public void UpdateByAdmin(int adminId, RewardType rewardType, string description, decimal? amount)
    {
        SetDetails(rewardType, description, amount);
        UpdatedAt = DateTime.UtcNow;
        UpdatedByAdminId = adminId;
    }

    /// <summary>The amount rule for a reward type, or null when the amount fits it.</summary>
    public static string? AmountError(RewardType rewardType, decimal? amount) => rewardType switch
    {
        RewardType.Cash when amount is not > 0 => "A cash reward needs an amount above zero.",
        RewardType.Prize when amount is <= 0 => "A prize's amount, if given, must be above zero.",
        RewardType.Certificate or RewardType.Internship when amount is not null => $"A {rewardType} reward has no amount.",
        _ => null
    };

    private void SetDetails(RewardType rewardType, string description, decimal? amount)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("A reward needs a description.", nameof(description));
        if (AmountError(rewardType, amount) is { } error)
            throw new ArgumentException(error, nameof(amount));

        RewardType = rewardType;
        Description = description.Trim();
        Amount = amount;
    }
}
