namespace backend.Models;

/// <summary>
/// Maintains an organization's presence and relations, manages its evaluators,
/// posts challenges, and sends job offers for companies.
/// A university has one lead representative (<see cref="IsLead"/>) for the whole university; its other
/// representatives each belong to one <see cref="College"/> (D55). Company representatives use neither.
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

    /// <summary>The university's lead representative (at most one per university, never with a college; D55).</summary>
    public bool IsLead { get; set; }

    /// <summary>The college a university's non-lead representative belongs to (D55). Null for leads and companies.</summary>
    public int? CollegeId { get; set; }

    public Organization Organization { get; set; } = null!;
    public College? College { get; set; }
    public Account Account { get; set; } = null!;
    public ICollection<SupportThread> SupportThreads { get; set; } = new List<SupportThread>();
}
