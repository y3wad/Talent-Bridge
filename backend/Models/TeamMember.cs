namespace backend.Models;

/// <summary>
/// Child of the <see cref="Team"/> aggregate. Created only by <see cref="Team"/>.
/// Composite key: (TeamId, StudentEmail).
/// </summary>
public class TeamMember
{
    // Used by EF Core when loading from the database.
    private TeamMember() { }

    internal TeamMember(Guid teamId, string studentEmail, MemberRole memberRole)
    {
        TeamId = teamId;
        StudentEmail = EmailNormalizer.Normalize(studentEmail);
        MemberRole = memberRole;
        JoinedAt = DateTime.UtcNow;
    }

    public Guid TeamId { get; private set; }
    public string StudentEmail { get; private set; } = string.Empty;
    public MemberRole MemberRole { get; private set; }
    public DateTime JoinedAt { get; private set; }

    public Team Team { get; private set; } = null!;
    public Student Student { get; private set; } = null!;
}
