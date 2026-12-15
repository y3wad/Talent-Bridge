namespace backend.Models;

/// <summary>
/// Maintains an organization's presence and relations, manages its evaluators,
/// posts challenges, and sends job offers for companies.
/// </summary>
public class Representative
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
    public ICollection<SupportThread> SupportThreads { get; set; } = new List<SupportThread>();
}
