namespace backend.Models;

/// <summary>
/// The team leader's invitation to a student (D42). The student becomes a member only by accepting it,
/// through <see cref="Team.AcceptInvitation"/>. At most one Pending invitation per team and student.
/// </summary>
public class TeamInvitation
{
    // Used by EF Core when loading from the database.
    private TeamInvitation() { }

    internal TeamInvitation(Guid teamId, string studentEmail)
    {
        TeamId = teamId;
        StudentEmail = EmailNormalizer.Normalize(studentEmail);
        Status = TeamInvitationStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public Guid TeamId { get; private set; }

    /// <summary>The invited student.</summary>
    public string StudentEmail { get; private set; } = string.Empty;

    public TeamInvitationStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }

    /// <summary>When it was accepted, declined or cancelled (UTC).</summary>
    public DateTime? RespondedAt { get; private set; }

    public Team Team { get; private set; } = null!;
    public Student Student { get; private set; } = null!;

    internal void Accept() => Close(TeamInvitationStatus.Accepted);

    /// <summary>The invited student says no.</summary>
    public void Decline() => Close(TeamInvitationStatus.Declined);

    /// <summary>The leader withdraws the invitation.</summary>
    public void Cancel() => Close(TeamInvitationStatus.Cancelled);

    private void Close(TeamInvitationStatus status)
    {
        if (Status != TeamInvitationStatus.Pending)
            throw new InvalidOperationException("Only a pending invitation can be answered or cancelled.");

        Status = status;
        RespondedAt = DateTime.UtcNow;
    }
}
