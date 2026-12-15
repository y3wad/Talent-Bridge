namespace backend.Models;

/// <summary>
/// A real-time direct conversation between a representative and TalentBridge staff.
/// Messages are stored in <see cref="Messages"/> and pushed to both sides through the SignalR hub.
/// </summary>
public class SupportThread
{
    private string _openedByEmail = string.Empty;

    public int Id { get; set; }
    public int RepresentativeId { get; set; }

    /// <summary>Staff member handling the thread. Null until an Admin takes it.</summary>
    public int? AssignedAdminId { get; set; }

    /// <summary>Who opened the thread (the representative or an Admin).</summary>
    public string OpenedByEmail
    {
        get => _openedByEmail;
        set => _openedByEmail = EmailNormalizer.Normalize(value);
    }

    public string Subject { get; set; } = string.Empty;
    public SupportThreadStatus Status { get; private set; } = SupportThreadStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; private set; }

    public Representative Representative { get; set; } = null!;
    public Admin? AssignedAdmin { get; set; }
    public Account OpenedBy { get; set; } = null!;
    public ICollection<SupportMessage> Messages { get; set; } = new List<SupportMessage>();

    public void Close()
    {
        if (Status == SupportThreadStatus.Closed)
            throw new InvalidOperationException("This thread is already closed.");

        Status = SupportThreadStatus.Closed;
        ClosedAt = DateTime.UtcNow;
    }
}
