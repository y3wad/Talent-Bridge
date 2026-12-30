namespace backend.Models;

/// <summary>
/// Child of the <see cref="Team"/> aggregate. Created only by <see cref="Team"/>.
/// Composite key: (TeamId, StudentEmail). <see cref="ChallengeId"/> copies the team's challenge so the database
/// can keep a student in one team per challenge (D46); the (TeamId, ChallengeId) foreign key keeps the copy right.
/// </summary>
public class TeamMember
{
    // Used by EF Core when loading from the database.
    private TeamMember() { }

    internal TeamMember(Guid teamId, Guid challengeId, string studentEmail, MemberRole memberRole)
    {
        TeamId = teamId;
        ChallengeId = challengeId;
        StudentEmail = EmailNormalizer.Normalize(studentEmail);
        MemberRole = memberRole;
        JoinedAt = DateTime.UtcNow;
    }

    public Guid TeamId { get; private set; }
    public Guid ChallengeId { get; private set; }
    public string StudentEmail { get; private set; } = string.Empty;
    public MemberRole MemberRole { get; internal set; }
    public DateTime JoinedAt { get; private set; }

    public Team Team { get; private set; } = null!;
    public Student Student { get; private set; } = null!;
}
