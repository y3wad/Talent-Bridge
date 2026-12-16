namespace backend.Models;

/// <summary>
/// A request to move a student to a major in another college of the same university (D56). A representative of the
/// student's current college asks; a representative of the receiving college (or the university's lead, or an Admin)
/// accepts or declines. Accepting changes the student's major, which moves them to the new college. At most one
/// pending request per student.
/// </summary>
public class MajorTransfer
{
    private string _studentEmail = string.Empty;
    private string _requestedByEmail = string.Empty;
    private string? _decidedByEmail;

    /// <summary>Longest note, in characters.</summary>
    public const int MaxNoteLength = 500;

    public int Id { get; private set; }

    public string StudentEmail
    {
        get => _studentEmail;
        private set => _studentEmail = EmailNormalizer.Normalize(value);
    }

    /// <summary>The student's major when the request was made.</summary>
    public int FromMajorId { get; private set; }
    public int ToMajorId { get; private set; }

    public string RequestedByEmail
    {
        get => _requestedByEmail;
        private set => _requestedByEmail = EmailNormalizer.Normalize(value);
    }

    /// <summary>Why the student is moving, from the requester.</summary>
    public string? Note { get; private set; }

    public MajorTransferStatus Status { get; private set; } = MajorTransferStatus.Pending;

    public string? DecidedByEmail
    {
        get => _decidedByEmail;
        private set => _decidedByEmail = value is null ? null : EmailNormalizer.Normalize(value);
    }

    /// <summary>The receiving college's answer when declining, or why it was cancelled.</summary>
    public string? DecisionNote { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? DecidedAt { get; private set; }

    public Student Student { get; private set; } = null!;
    public Major FromMajor { get; private set; } = null!;
    public Major ToMajor { get; private set; } = null!;
    public Account RequestedBy { get; private set; } = null!;
    public Account? DecidedBy { get; private set; }

    private MajorTransfer() { }

    public static MajorTransfer Request(string studentEmail, int fromMajorId, int toMajorId, string requestedByEmail, string? note)
    {
        if (fromMajorId == toMajorId)
            throw new ArgumentException("The student already has this major.");
        return new MajorTransfer
        {
            StudentEmail = studentEmail,
            FromMajorId = fromMajorId,
            ToMajorId = toMajorId,
            RequestedByEmail = requestedByEmail,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        };
    }

    public void Accept(string byEmail) => Decide(MajorTransferStatus.Accepted, byEmail, null);
    public void Decline(string byEmail, string? note) => Decide(MajorTransferStatus.Declined, byEmail, note);
    public void Cancel(string byEmail, string? note) => Decide(MajorTransferStatus.Cancelled, byEmail, note);

    private void Decide(MajorTransferStatus status, string byEmail, string? note)
    {
        if (Status != MajorTransferStatus.Pending)
            throw new InvalidOperationException("This transfer has already been decided.");
        Status = status;
        DecidedByEmail = byEmail;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        DecidedAt = DateTime.UtcNow;
    }
}
