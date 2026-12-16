namespace backend.Models;

/// <summary>
/// A verified university student. <see cref="Email"/> is the primary key and also the
/// foreign key to <see cref="Account"/> (shared key), always stored normalized.
/// Only verified students have a row.
/// </summary>
public class Student
{
    private string _email = string.Empty;

    public string Email
    {
        get => _email;
        set => _email = EmailNormalizer.Normalize(value);
    }

    /// <summary>The student's university.</summary>
    public int OrganizationId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    /// <summary>The student's major, from their university's list (D55). Its college is the student's college.</summary>
    public int? MajorId { get; set; }

    /// <summary>True once the student finishes the setup walkthrough.</summary>
    public bool ProfileSetupCompleted { get; set; }

    public Account Account { get; set; } = null!;
    public Organization University { get; set; } = null!;
    public Major? Major { get; set; }
    public ICollection<StudentSkill> Skills { get; set; } = new List<StudentSkill>();
    public ICollection<Team> CreatedTeams { get; set; } = new List<Team>();
    public ICollection<TeamMember> TeamMemberships { get; set; } = new List<TeamMember>();
    public ICollection<JobOfferRecipient> JobOffers { get; set; } = new List<JobOfferRecipient>();
}
