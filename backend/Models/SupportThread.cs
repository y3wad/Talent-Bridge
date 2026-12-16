namespace backend.Models;

/// <summary>
/// A real-time direct conversation between a representative's organization and TalentBridge staff (D23, D54, D55).
/// Messages are stored in <see cref="Messages"/> and pushed through the SignalR hub. Every Admin can read and reply.
/// For a company, every representative of the company can too. For a university, the thread belongs to one
/// <see cref="College"/> (that college's representatives and the university's lead see it) or, with no college, is
/// university-wide (only the lead sees it). Admins take, close and reopen threads; threads can move between scopes.
/// </summary>
public class SupportThread
{
    private string _openedByEmail = string.Empty;
    private string? _reportedStudentEmail;

    /// <summary>Longest subject, in characters.</summary>
    public const int MaxSubjectLength = 200;

    public int Id { get; set; }

    /// <summary>The representative the thread is with. Who else sees it depends on the scope (D55).</summary>
    public int RepresentativeId { get; set; }

    /// <summary>Staff member who owns the thread. Null until an Admin takes it. Every Admin can still reply (D54).</summary>
    public int? AssignedAdminId { get; set; }

    /// <summary>Who opened the thread (the representative or an Admin).</summary>
    public string OpenedByEmail
    {
        get => _openedByEmail;
        set => _openedByEmail = EmailNormalizer.Normalize(value);
    }

    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// A student this thread reports (UC44, D54). Must be a student of the thread representative's university.
    /// </summary>
    public string? ReportedStudentEmail
    {
        get => _reportedStudentEmail;
        set => _reportedStudentEmail = value is null ? null : EmailNormalizer.Normalize(value);
    }

    /// <summary>
    /// The university college the thread belongs to (D55). Null on a university thread means university-wide (only the
    /// lead and Admins see it); always null for a company. Must be a college of the representative's university.
    /// </summary>
    public int? CollegeId { get; set; }

    public SupportThreadStatus Status { get; private set; } = SupportThreadStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; private set; }

    public Representative Representative { get; set; } = null!;
    public Admin? AssignedAdmin { get; set; }
    public Account OpenedBy { get; set; } = null!;
    public Student? ReportedStudent { get; set; }
    public College? College { get; set; }
    public ICollection<SupportMessage> Messages { get; set; } = new List<SupportMessage>();

    /// <summary>Closes the thread: it becomes read-only until an Admin reopens it.</summary>
    public void Close()
    {
        if (Status == SupportThreadStatus.Closed)
            throw new InvalidOperationException("This thread is already closed.");

        Status = SupportThreadStatus.Closed;
        ClosedAt = DateTime.UtcNow;
    }

    /// <summary>Reopens a closed thread, keeping its history (D54). Only Admins do this (checked in the service).</summary>
    public void Reopen()
    {
        if (Status != SupportThreadStatus.Closed)
            throw new InvalidOperationException("This thread is not closed.");

        Status = SupportThreadStatus.Open;
        ClosedAt = null;
    }
}
