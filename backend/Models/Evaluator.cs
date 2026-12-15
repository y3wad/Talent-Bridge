namespace backend.Models;

/// <summary>
/// Posts challenges, scores submissions, selects winners, grants rewards
/// and (for companies) sends job offers.
/// </summary>
public class Evaluator
{
    private string _email = string.Empty;

    public int Id { get; set; }
    public int OrganizationId { get; set; }

    /// <summary>Login account (an organization email). Unique.</summary>
    public string Email
    {
        get => _email;
        set => _email = EmailNormalizer.Normalize(value);
    }

    public string Name { get; set; } = string.Empty;

    public Organization Organization { get; set; } = null!;
    public Account Account { get; set; } = null!;
    public ICollection<Evaluation> Evaluations { get; set; } = new List<Evaluation>();
    public ICollection<Reward> GrantedRewards { get; set; } = new List<Reward>();
}
