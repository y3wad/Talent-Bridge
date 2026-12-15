namespace backend.Models;

/// <summary>
/// One category of a challenge. A challenge can have several, because one project can need
/// several majors. Composite key: (ChallengeId, CategoryId).
/// </summary>
public class ChallengeCategory
{
    public Guid ChallengeId { get; set; }
    public int CategoryId { get; set; }

    /// <summary>Classifier confidence. Null when the poster chose the category.</summary>
    public double? Score { get; set; }

    public Challenge Challenge { get; set; } = null!;
    public Category Category { get; set; } = null!;
}
