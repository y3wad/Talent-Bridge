using TalentBridge.Auth;

namespace TalentBridge.Api;

// The backend's answers for support threads (backend/Support/SupportDtos.cs). A thread is a conversation between a company or
// a university and TalentBridge; the pages call it a conversation.

public enum SupportThreadStatus { Open, Closed }

public sealed record RepresentativeRef(int Id, string Name, string Email);
public sealed record StaffRef(int Id, string Name);
public sealed record ReportedStudentRef(string Email, string FullName);

/// <summary>
/// A company's thread is seen by all its representatives. A university's belongs to a college (its representatives and the lead
/// see it) or to the whole university (<see cref="UniversityWide"/>: only the lead does). The Admins see every thread (D55).
/// </summary>
public sealed record ThreadSummaryResponse(
    int Id, string Subject, SupportThreadStatus Status, OrganizationRef Organization, RepresentativeRef Representative, CollegeRef? College, bool UniversityWide,
    StaffRef? AssignedAdmin, string OpenedByEmail, ReportedStudentRef? ReportedStudent, DateTime CreatedAt, DateTime? ClosedAt, DateTime LastMessageAt, int MessageCount)
{
    public const string List = "api/support/threads";
    public const int MaxSubjectLength = 200; // SupportThread in the backend

    public bool IsOpen => Status == SupportThreadStatus.Open;

    /// <summary>No Admin has taken it yet.</summary>
    public bool WaitsForAdmin => IsOpen && AssignedAdmin is null;
    public bool AtUniversity => UniversityWide || College is not null;
}

public sealed record MessageResponse(int Id, int ThreadId, string SenderEmail, string SenderName, string SenderRole, string Body, DateTime SentAt, string? Photo = null)
{
    public const int MaxBodyLength = 4000; // SupportMessage in the backend

    public bool FromAdmin => SenderRole == Roles.Admin;
}

public sealed record ThreadDetailResponse(ThreadSummaryResponse Thread, IReadOnlyList<MessageResponse> Messages);
