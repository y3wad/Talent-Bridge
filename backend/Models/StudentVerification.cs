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
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; private set; }

    public Organization? University { get; set; }
    public Admin? ReviewedBy { get; private set; }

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
    /// Approves a pending application. The service creates the Account, Student and (if needed)
    /// the Organization in the same transaction, moving <see cref="PasswordHash"/> to the account first.
    /// </summary>
    public void Approve(int adminId, int organizationId)
    {
        EnsurePending();
        Status = VerificationStatus.Verified;
        OrganizationId = organizationId;
        ReviewedByAdminId = adminId;
        ReviewedAt = DateTime.UtcNow;
        PasswordHash = null;
    }

    /// <summary>
    /// Rejects a pending application. The password hash is kept so the applicant can log in
    /// to see the result until the retention period ends.
    /// </summary>
    public void Reject(int adminId, string? note)
    {
        EnsurePending();
        Status = VerificationStatus.Rejected;
        ReviewedByAdminId = adminId;
        ReviewNote = note;
        ReviewedAt = DateTime.UtcNow;
    }

    private void EnsurePending()
    {
        if (Status != VerificationStatus.Pending)
            throw new InvalidOperationException("Only a pending application can be reviewed.");
    }
}
