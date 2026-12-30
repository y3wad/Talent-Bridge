using System.ComponentModel.DataAnnotations;
using backend.Models;
using backend.Pictures;

namespace backend.Support;

/// <summary>
/// Open a thread with its first message (flow 11). A representative opens it for themself; an Admin names the
/// representative, and the thread follows the same rules as if that representative opened it.
/// A university's thread belongs to a college or is university-wide (D55):
/// - With <see cref="ReportedStudentEmail"/>, it belongs to the student's college (university-wide when the student
///   has none). A college representative can only report their own college's students (UC44).
/// - Otherwise a college representative's thread belongs to their college unless <see cref="UniversityWide"/> is
///   set; the lead's is university-wide unless <see cref="CollegeId"/> names one of the university's colleges.
/// Company threads use neither field.
/// </summary>
public record OpenThreadRequest(
    [Required, MaxLength(SupportThread.MaxSubjectLength)] string Subject,
    [Required, MaxLength(SupportMessage.MaxBodyLength)] string Body,
    [Range(1, int.MaxValue)] int? RepresentativeId,
    [EmailAddress, MaxLength(256)] string? ReportedStudentEmail,
    [Range(1, int.MaxValue)] int? CollegeId = null,
    bool UniversityWide = false);

public record SendMessageRequest([Required, MaxLength(SupportMessage.MaxBodyLength)] string Body);

/// <summary>Admin: take the thread (no id) or give it to another Admin.</summary>
public record AssignThreadRequest([Range(1, int.MaxValue)] int? AdminId);

/// <summary>
/// Moves a university thread (D55): no <see cref="CollegeId"/> makes it university-wide (the college's
/// representatives, the lead or an Admin); a college id moves it to that college (the lead or an Admin).
/// </summary>
public record MoveThreadRequest([Range(1, int.MaxValue)] int? CollegeId);

public record OrganizationRef(int Id, string Name, OrganizationType Type);
public record RepresentativeRef(int Id, string Name, string Email);
public record StaffRef(int Id, string Name);
public record ReportedStudentRef(string Email, string FullName);
public record CollegeRef(int Id, string Name);

/// <summary>
/// <see cref="College"/> is the college the thread belongs to; <see cref="UniversityWide"/> is true for a university
/// thread with no college, which only the lead and Admins see (D55).
/// </summary>
public record ThreadSummaryResponse(
    int Id,
    string Subject,
    SupportThreadStatus Status,
    OrganizationRef Organization,
    RepresentativeRef Representative,
    CollegeRef? College,
    bool UniversityWide,
    StaffRef? AssignedAdmin,
    string OpenedByEmail,
    ReportedStudentRef? ReportedStudent,
    DateTime CreatedAt,
    DateTime? ClosedAt,
    DateTime LastMessageAt,
    int MessageCount);

/// <summary><see cref="SenderRole"/> is "Representative" or "Admin".</summary>
public record MessageResponse(int Id, int ThreadId, string SenderEmail, string SenderName, AccountRole SenderRole, string Body, DateTime SentAt) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null. Always null in a live message: one message goes to several people,
    /// and the address would work for only one of them.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(SenderEmail);
}

public record ThreadDetailResponse(ThreadSummaryResponse Thread, IReadOnlyList<MessageResponse> Messages) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => ShownPhotos.Set(Messages, photoOf);
}
