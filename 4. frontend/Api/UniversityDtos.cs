using TalentBridge.Auth;

namespace TalentBridge.Api;

// The backend's answers about a university's students and the changes of their majors (backend/Organizations). Its colleges
// and majors are in RegistrationDtos.cs, because the registration forms read them too.

/// <summary>A student as the university's representatives and the Admins see them: the major, and what they have done so far.</summary>
public sealed record UniversityStudentResponse(
    string Email, string FullName, MajorRef? Major, CollegeRef? College, bool IsActive,
    int TeamCount, int SubmissionCount, int RewardCount, int JobOfferCount, string? Photo = null)
{
    /// <summary>The API gives at most so many students at once, by name.</summary>
    public const int MostAtOnce = 500;
}

/// <summary>Cancelled: by the college that asked, or because the major was changed in the meantime.</summary>
public enum MajorTransferStatus { Pending, Accepted, Declined, Cancelled }

public sealed record StudentRef(string Email, string FullName, string? Photo = null);

public sealed record MajorInCollege(MajorRef Major, CollegeRef College);

/// <summary>A college representative's request to move a student to a major of another college (D56).</summary>
public sealed record MajorTransferResponse(
    int Id, StudentRef Student, MajorInCollege From, MajorInCollege To, MajorTransferStatus Status, string? Note,
    string RequestedByEmail, string? DecidedByEmail, string? DecisionNote, DateTime CreatedAt, DateTime? DecidedAt)
{
    public const int MaxNoteLength = 500;

    /// <summary>The university's lead and the representatives of the college that would receive the student.</summary>
    public bool MayBeDecidedBy(AccountInfo? account) => Status == MajorTransferStatus.Pending && MayAct(account, To.College);

    /// <summary>The university's lead and the representatives of the college that asked.</summary>
    public bool MayBeCancelledBy(AccountInfo? account) => Status == MajorTransferStatus.Pending && MayAct(account, From.College);

    private static bool MayAct(AccountInfo? account, CollegeRef college) =>
        account is { IsRepresentative: true } && (account.IsLead || account.CollegeId == college.Id);
}
