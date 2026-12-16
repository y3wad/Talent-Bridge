using System.ComponentModel.DataAnnotations;
using backend.Auth;
using backend.Models;

namespace backend.Verification;

/// <summary>
/// The ID proof application form (flow 9), sent as multipart form data. Pick a university with
/// <see cref="UniversityId"/> or type one in <see cref="NewUniversityName"/>, not both.
/// </summary>
public class ApplyRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(PasswordRules.MinLength), MaxLength(PasswordRules.MaxLength)]
    public string Password { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int? UniversityId { get; set; }

    [MaxLength(200)]
    public string? NewUniversityName { get; set; }

    /// <summary>A photo or scan of the student ID: JPEG, PNG or WebP, at most 5 MB (D53).</summary>
    [Required]
    public IFormFile? Proof { get; set; }
}

/// <summary>What the applicant gets back. The AI flag and the Admin's review stay internal until the decision.</summary>
public record ApplicationReceivedResponse(int Id, string Email, VerificationStatus Status, DateTime SubmittedAt);

/// <summary>An Admin's decision. A rejection needs a note; an approval may link a different university (D53).</summary>
public record ReviewRequest(
    [Required] bool? Approve,
    [MaxLength(StudentVerification.MaxReviewNoteLength)] string? Note,
    [Range(1, int.MaxValue)] int? UniversityId);

public record UniversityRef(int Id, string Name, bool IsPartner);

public record AdminRef(int Id, string Name);

/// <summary>The AI flag on the ID image. Null on the application when the check did not run.</summary>
public record AiCheckResponse(bool Suspicious, double? Score, IReadOnlyList<string> Reasons);

/// <summary>An application as Admins see it.</summary>
public record VerificationResponse(
    int Id,
    string Email,
    string FullName,
    VerificationMethod Method,
    VerificationStatus Status,
    UniversityRef? University,
    string? NewUniversityName,
    AiCheckResponse? AiCheck,
    bool ProofAvailable,
    DateTime? ProofDeletedAt,
    DateTime SubmittedAt,
    DateTime? ReviewedAt,
    AdminRef? ReviewedBy,
    string? ReviewNote);

/// <summary>Another attempt by the same email, for context while reviewing.</summary>
public record AttemptSummary(int Id, VerificationMethod Method, VerificationStatus Status, DateTime SubmittedAt, DateTime? ReviewedAt, string? ReviewNote);

public record VerificationDetailResponse(VerificationResponse Application, IReadOnlyList<AttemptSummary> OtherAttempts);

public static class VerificationLimits
{
    /// <summary>Largest ID image, in bytes (5 MB).</summary>
    public const long MaxProofBytes = 5 * 1024 * 1024;

    /// <summary>Largest whole request: the image plus the text fields.</summary>
    public const long MaxRequestBytes = MaxProofBytes + 64 * 1024;
}

/// <summary>Settings from the "Verification" section.</summary>
public class VerificationOptions
{
    public const string SectionName = "Verification";

    /// <summary>Days after the decision before the ID image and a rejected applicant's password hash are deleted (D11).</summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>How often the retention job runs.</summary>
    public TimeSpan RetentionCheckInterval { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Attempts allowed per applicant email per window, refused ones included (D53).</summary>
    public int ApplyPerEmailLimit { get; set; } = 5;

    /// <summary>
    /// Applications allowed from one IP address per window: a wider guard against floods. Higher than the per-email
    /// limit because students on one campus network can share an address.
    /// </summary>
    public int ApplyPerIpLimit { get; set; } = 30;

    public int ApplyWindowMinutes { get; set; } = 15;
}
