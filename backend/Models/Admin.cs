namespace backend.Models;

/// <summary>Profile of a TalentBridge staff member (site moderator or manager).</summary>
public class Admin
{
    private string _email = string.Empty;

    public int Id { get; set; }

    /// <summary>Login account. Unique.</summary>
    public string Email
    {
        get => _email;
        set => _email = EmailNormalizer.Normalize(value);
    }

    public string Name { get; set; } = string.Empty;

    /// <summary>Staff role, for example "Moderator" or "Partner manager".</summary>
    public string JobTitle { get; set; } = string.Empty;

    public Account Account { get; set; } = null!;
    public ICollection<StudentVerification> ReviewedVerifications { get; set; } = new List<StudentVerification>();
    public ICollection<SupportThread> AssignedThreads { get; set; } = new List<SupportThread>();
}
