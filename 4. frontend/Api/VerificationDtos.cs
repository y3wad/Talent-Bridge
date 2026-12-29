namespace TalentBridge.Api;

// The backend's answers for the Admin's review of ID applications (backend/Verification, flow 9).

public enum VerificationMethod { EmailDomain, StudentIdProof }

public enum VerificationStatus { Pending, Verified, Rejected }

public sealed record UniversityRef(int Id, string Name, bool IsPartner);

public sealed record AdminRef(int Id, string Name);

/// <summary>What the ID check noticed. The reasons are in English; <c>IdCheckReasons</c> has them in Arabic.</summary>
public sealed record AiCheckResponse(bool Suspicious, double? Score, IReadOnlyList<string> Reasons);

/// <summary>An application as Admins see it. The university is one of the list or a typed name, and <see cref="AiCheck"/> is null when the check did not run.</summary>
public sealed record VerificationResponse(int Id, string Email, string FullName, VerificationMethod Method, VerificationStatus Status,
    UniversityRef? University, string? NewUniversityName, MajorChoice? Major, AiCheckResponse? AiCheck, bool ProofAvailable,
    DateTime? ProofDeletedAt, DateTime SubmittedAt, DateTime? ReviewedAt, AdminRef? ReviewedBy, string? ReviewNote)
{
    /// <summary>The longest note to the applicant (StudentVerification.MaxReviewNoteLength in the backend).</summary>
    public const int MaxNoteLength = 1000;

    /// <summary>The applications of one status, or all of them, without the rows of those who registered with a university email.</summary>
    public static string ListOf(VerificationStatus? status) =>
        Query.Of("api/verifications", new() { ["status"] = status?.ToString(), ["method"] = nameof(VerificationMethod.StudentIdProof) });

    public string? UniversityName => University?.Name ?? NewUniversityName;
}

public sealed record AttemptSummary(int Id, VerificationMethod Method, VerificationStatus Status, DateTime SubmittedAt, DateTime? ReviewedAt, string? ReviewNote);

public sealed record VerificationDetailResponse(VerificationResponse Application, IReadOnlyList<AttemptSummary> OtherAttempts);
