namespace backend.Models;

/// <summary>
/// One verification attempt. For the ID proof route this row is the application itself:
/// it holds the applicant's data until an Admin decides, and no account exists before then.
/// A rejected applicant applies again by adding a new row.
/// </summary>
public class StudentVerification
{
    private string _email = string.Empty;

    public int Id { get; set; }

    /// <summary>Applicant's email. A plain column, not a foreign key: no account exists until approval.</summary>
    public string Email
    {
        get => _email;
        set => _email = EmailNormalizer.Normalize(value);
    }

    public VerificationMethod Method { get; set; }
    public VerificationStatus Status { get; private set; } = VerificationStatus.Pending;
    public string FullName { get; set; } = string.Empty;

    /// <summary>University picked from the list, or the one created on approval from <see cref="NewUniversityName"/>.</summary>
    public int? OrganizationId { get; set; }

    /// <summary>University name typed in by the applicant when it is not in the list.</summary>
    public string? NewUniversityName { get; set; }

    /// <summary>
    /// ID route: the major the applicant picked from the listed university's majors. The Admin checks it against the
    /// ID image and may correct it at approval; the approved student gets it (D56). Empty for a typed new university.
    /// </summary>
    public int? MajorId { get; set; }

    /// <summary>
    /// Applicant's hashed password. Moved to the account and cleared on approval. Kept on a pending or
    /// rejected application so the applicant can log in to see the result, and cleared by the retention job.
    /// </summary>
    public string? PasswordHash { get; set; }

    /// <summary>Key of the uploaded ID image in file storage. Empty for <see cref="VerificationMethod.EmailDomain"/>.</summary>
    public string? ProofReference { get; set; }
    public DateTime? ProofDeletedAt { get; set; }

    /// <summary>AI flag: the image may be AI-generated or edited. Null if the check did not run.</summary>
    public bool? AiSuspicious { get; set; }
    public double? AiScore { get; set; }
    public string? AiReasons { get; set; }

    public int? ReviewedByAdminId { get; private set; }

    /// <summary>Admin's note, for example the reason for a rejection. Shown to the applicant.</summary>
    public string? ReviewNote { get; private set; }

    /// <summary>The website's language when the applicant applied: "ar" or "en". The email with the decision is written in it (D104).</summary>
    public string Language { get; set; } = "ar";
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; private set; }

    public Organization? University { get; set; }
    public Major? Major { get; set; }
    public Admin? ReviewedBy { get; private set; }

    /// <summary>Longest Admin note, in characters.</summary>
    public const int MaxReviewNoteLength = 1000;

    /// <summary>
    /// Creates the history row for a partner-university registration, which is verified at once.
    /// </summary>
    public static StudentVerification VerifiedByEmailDomain(string email, string fullName, int organizationId) => new()
    {
        Email = email,
        Method = VerificationMethod.EmailDomain,
        Status = VerificationStatus.Verified,
        FullName = fullName,
        OrganizationId = organizationId,
        ReviewedAt = DateTime.UtcNow
    };

    /// <summary>
    /// Creates a pending ID proof application (flow 9, D53): either a university from the list or a typed name,
    /// never both. The password is already hashed; the image is already stored under <paramref name="proofReference"/>.
    /// </summary>
    public static StudentVerification ApplyWithProof(
        string email, string fullName, int? organizationId, string? newUniversityName, string passwordHash, string proofReference,
        int? majorId = null)
    {
        if (majorId is not null && organizationId is null)
            throw new ArgumentException("A major can only be picked for a listed university.");
        if ((organizationId is null) == string.IsNullOrWhiteSpace(newUniversityName))
            throw new ArgumentException("Pick a university from the list or type its name, not both.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("A full name is required.", nameof(fullName));
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(proofReference);

        return new StudentVerification
        {
            Email = email,
            Method = VerificationMethod.StudentIdProof,
            FullName = fullName.Trim(),
            OrganizationId = organizationId,
            NewUniversityName = newUniversityName?.Trim(),
            MajorId = majorId,
            PasswordHash = passwordHash,
            ProofReference = proofReference
        };
    }

    /// <summary>Stores the AI flag on the image (D9). Reasons are kept one per line.</summary>
    public void RecordAiCheck(bool suspicious, double score, IEnumerable<string>? reasons)
    {
        AiSuspicious = suspicious;
        AiScore = Math.Clamp(score, 0, 1);
        var lines = (reasons ?? []).Select(r => r.Trim()).Where(r => r.Length > 0).ToList();
        AiReasons = lines.Count == 0 ? null : string.Join('\n', lines);
    }

    /// <summary>The AI reasons as a list (empty when there are none).</summary>
    public IReadOnlyList<string> AiReasonList() =>
        string.IsNullOrEmpty(AiReasons) ? [] : AiReasons.Split('\n');

    /// <summary>
    /// Approves a pending application. The service creates the Account, Student and (if needed)
    /// the Organization in the same transaction, moving <see cref="PasswordHash"/> to the account first.
    /// The Admin may link it to a different university than the applicant chose (D53); the note is optional.
    /// </summary>
    public void Approve(int adminId, int organizationId, string? note = null)
    {
        EnsurePending();
        Status = VerificationStatus.Verified;
        OrganizationId = organizationId;
        ReviewedByAdminId = adminId;
        ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        ReviewedAt = DateTime.UtcNow;
        PasswordHash = null;
    }

    /// <summary>
    /// Rejects a pending application with a required note, shown to the applicant at login (D53). The password hash
    /// is kept so the applicant can log in to see the result until the retention period ends.
    /// </summary>
    public void Reject(int adminId, string note)
    {
        if (string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("Rejecting an application needs a note.", nameof(note));
        EnsurePending();
        Status = VerificationStatus.Rejected;
        ReviewedByAdminId = adminId;
        ReviewNote = note.Trim();
        ReviewedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Records that the retention job deleted the ID image (D11): sets <see cref="ProofDeletedAt"/> and clears a
    /// rejected application's password hash. The key stays as a record of what was stored.
    /// </summary>
    public void MarkProofDeleted()
    {
        if (Status == VerificationStatus.Pending)
            throw new InvalidOperationException("A pending application keeps its ID image.");
        ProofDeletedAt = DateTime.UtcNow;
        PasswordHash = null;
    }

    private void EnsurePending()
    {
        if (Status != VerificationStatus.Pending)
            throw new InvalidOperationException("Only a pending application can be reviewed.");
    }
}
