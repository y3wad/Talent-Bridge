using System.ComponentModel.DataAnnotations;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Pictures;
using backend.Notifications;
using backend.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Organizations;

/// <summary>Staff: set a student's major directly (see <see cref="MajorTransferService.ChangeMajorAsync"/>).</summary>
public record ChangeStudentMajorRequest([Range(1, int.MaxValue)] int MajorId);

/// <summary>A college representative asks to move one of their students to another college's major (D56).</summary>
public record RequestMajorTransferRequest(
    [Required, EmailAddress, MaxLength(256)] string StudentEmail,
    [Range(1, int.MaxValue)] int ToMajorId,
    [MaxLength(MajorTransfer.MaxNoteLength)] string? Note);

public record TransferNoteRequest([MaxLength(MajorTransfer.MaxNoteLength)] string? Note);

public record MajorInCollege(MajorRef Major, CollegeRef College);
public record StudentRef(string Email, string FullName) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(Email);
}

public record MajorTransferResponse(
    int Id,
    StudentRef Student,
    MajorInCollege From,
    MajorInCollege To,
    MajorTransferStatus Status,
    string? Note,
    string RequestedByEmail,
    string? DecidedByEmail,
    string? DecisionNote,
    DateTime CreatedAt,
    DateTime? DecidedAt) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => ShownPhotos.Set([Student], photoOf);
}

/// <summary>
/// Changing a student's major after their first pick (D56).
/// - The university's lead and Admins change any student's major directly.
/// - A college representative changes the major of their college's students directly to another major of the same
///   college. For a major in another college they request a transfer, and a representative of the receiving college
///   (or the lead, or an Admin) accepts or declines it. The requesting college, the lead or an Admin can cancel it.
/// - A direct change cancels the student's pending transfer.
/// </summary>
public class MajorTransferService(AppDbContext db)
{
    public async Task<ServiceResult<StudentMajorResponse>> ChangeMajorAsync(
        Viewer viewer, int universityId, string studentEmail, int majorId, CancellationToken ct)
    {
        if (!InUniversity(viewer, universityId))
            return Fail<StudentMajorResponse>(ServiceError.NotFound, "University not found.");
        var email = NormalizeOrNull(studentEmail);
        var student = email is null ? null
            : await db.Students.Include(s => s.Major).FirstOrDefaultAsync(s => s.Email == email && s.OrganizationId == universityId && s.Account.ArchivedAt == null, ct);
        var collegeRep = !viewer.IsAdmin && !viewer.IsLead;
        if (student is null || (collegeRep && (viewer.CollegeId is null || student.Major?.CollegeId != viewer.CollegeId)))
            return Fail<StudentMajorResponse>(ServiceError.NotFound,
                collegeRep ? "No student of this college has that email." : "Student not found at this university.");

        var target = await db.Majors.AsNoTracking().Include(m => m.College)
            .FirstOrDefaultAsync(m => m.Id == majorId && m.College.UniversityId == universityId, ct);
        if (target is null)
            return Fail<StudentMajorResponse>(ServiceError.NotFound, "Major not found at this university.");
        if (student.MajorId == majorId)
            return Fail<StudentMajorResponse>(ServiceError.Conflict, "The student already has this major.");
        if (collegeRep && target.CollegeId != viewer.CollegeId)
            return Fail<StudentMajorResponse>(ServiceError.Conflict,
                "This major is in another college. Request a transfer; that college's representatives accept it.");

        student.MajorId = majorId;
        var pending = await db.MajorTransfers.FirstOrDefaultAsync(t => t.StudentEmail == email && t.Status == MajorTransferStatus.Pending, ct);
        pending?.Cancel(viewer.Email, "The major was changed directly.");
        db.Notify(student.Email, NotificationKind.MajorChanged, target.Name, target.College.Name);
        await db.SaveChangesAsync(ct);
        return new StudentMajorResponse(new MajorRef(target.Id, target.Name), new CollegeRef(target.College.Id, target.College.Name));
    }

    public async Task<ServiceResult<MajorTransferResponse>> RequestAsync(
        Viewer viewer, int universityId, RequestMajorTransferRequest request, CancellationToken ct)
    {
        if (!InUniversity(viewer, universityId))
            return Fail<MajorTransferResponse>(ServiceError.NotFound, "University not found.");
        if (viewer.IsAdmin || viewer.IsLead)
            return Fail<MajorTransferResponse>(ServiceError.Validation,
                "The lead and Admins change a student's major directly.");
        if (viewer.CollegeId is not int ownCollege)
            return Fail<MajorTransferResponse>(ServiceError.Forbidden,
                "This representative has no college yet. The university's lead representative places them in one.");

        var email = NormalizeOrNull(request.StudentEmail);
        var student = email is null ? null : await db.Students.AsNoTracking().Include(s => s.Major)
            .FirstOrDefaultAsync(s => s.Email == email && s.OrganizationId == universityId && s.Account.ArchivedAt == null, ct);
        if (student?.Major is null || student.Major.CollegeId != ownCollege)
            return Fail<MajorTransferResponse>(ServiceError.NotFound, "No student of this college has that email.");

        var target = await db.Majors.AsNoTracking().Include(m => m.College)
            .FirstOrDefaultAsync(m => m.Id == request.ToMajorId && m.College.UniversityId == universityId, ct);
        if (target is null)
            return Fail<MajorTransferResponse>(ServiceError.NotFound, "Major not found at this university.");
        if (target.CollegeId == ownCollege)
            return Fail<MajorTransferResponse>(ServiceError.Validation,
                "This major is in your college. Change it directly instead.");
        if (await db.MajorTransfers.AnyAsync(t => t.StudentEmail == email && t.Status == MajorTransferStatus.Pending, ct))
            return Fail<MajorTransferResponse>(ServiceError.Conflict, "This student already has a pending transfer.");

        var transfer = MajorTransfer.Request(email!, student.MajorId!.Value, target.Id, viewer.Email, request.Note);
        db.MajorTransfers.Add(transfer);
        db.Notify(await db.RepresentativesFor(universityId, target.CollegeId).ToListAsync(ct), NotificationKind.MajorChangeRequested, target.Name, student.FullName);
        if (!await DbErrors.TrySaveAsync(db, ct))
            return Fail<MajorTransferResponse>(ServiceError.Conflict, "This student already has a pending transfer.");
        return (await ResponseAsync(transfer.Id, ct))!;
    }

    /// <summary>
    /// Admins and the lead: every transfer of the university. A college representative: those leaving or reaching their
    /// college. Pending ones first, then newest first.
    /// </summary>
    public async Task<ServiceResult<IReadOnlyList<MajorTransferResponse>>> ListAsync(
        Viewer viewer, int universityId, MajorTransferStatus? status, CancellationToken ct)
    {
        if (!InUniversity(viewer, universityId))
            return Fail<IReadOnlyList<MajorTransferResponse>>(ServiceError.NotFound, "University not found.");
        var query = db.MajorTransfers.AsNoTracking().Where(t => t.ToMajor.College.UniversityId == universityId && t.Student.Account.ArchivedAt == null); // D130
        if (!viewer.IsAdmin && !viewer.IsLead)
        {
            var own = viewer.CollegeId ?? -1;
            query = query.Where(t => t.FromMajor.CollegeId == own || t.ToMajor.CollegeId == own);
        }
        if (status is not null)
            query = query.Where(t => t.Status == status);
        var list = await Project(query
                .OrderBy(t => t.Status == MajorTransferStatus.Pending ? 0 : 1)
                .ThenByDescending(t => t.CreatedAt))
            .ToListAsync(ct);
        return list;
    }

    /// <summary>
    /// The receiving college's representatives, the lead or an Admin: accept; the student's major changes. If the major
    /// changed since the request, nothing is accepted: the transfer is closed as Cancelled and returned with 200.
    /// </summary>
    public async Task<ServiceResult<MajorTransferResponse>> AcceptAsync(Viewer viewer, int universityId, int id, CancellationToken ct)
    {
        var loaded = await LoadForDecisionAsync(viewer, universityId, id, receiving: true, ct);
        if (!loaded.Succeeded)
            return Fail<MajorTransferResponse>(loaded.Error, loaded.Message!);
        var transfer = loaded.Value!;

        var student = await db.Students.FirstAsync(s => s.Email == transfer.StudentEmail, ct);
        if (student.MajorId != transfer.FromMajorId)
        {
            // The major changed since the request, so the transfer is no longer needed: close it quietly and leave
            // the student's major as it is (D56).
            transfer.Cancel(viewer.Email, "No longer needed: the student's major changed since the request.");
        }
        else
        {
            transfer.Accept(viewer.Email);
            student.MajorId = transfer.ToMajorId;
            db.Notify(student.Email, NotificationKind.MajorChanged, transfer.ToMajor.Name, transfer.ToMajor.College.Name);
        }
        await db.SaveChangesAsync(ct);
        return (await ResponseAsync(id, ct))!;
    }

    /// <summary>The receiving college's representatives, the lead or an Admin: decline, with an optional note.</summary>
    public async Task<ServiceResult<MajorTransferResponse>> DeclineAsync(Viewer viewer, int universityId, int id, string? note, CancellationToken ct)
    {
        var loaded = await LoadForDecisionAsync(viewer, universityId, id, receiving: true, ct);
        if (!loaded.Succeeded)
            return Fail<MajorTransferResponse>(loaded.Error, loaded.Message!);
        loaded.Value!.Decline(viewer.Email, note);
        db.Notify(loaded.Value.StudentEmail, NotificationKind.MajorChangeDeclined, loaded.Value.ToMajor.Name, loaded.Value.ToMajor.College.Name);
        await db.SaveChangesAsync(ct);
        return (await ResponseAsync(id, ct))!;
    }

    /// <summary>The requesting college's representatives, the lead or an Admin: withdraw a pending request.</summary>
    public async Task<ServiceResult<MajorTransferResponse>> CancelAsync(Viewer viewer, int universityId, int id, string? note, CancellationToken ct)
    {
        var loaded = await LoadForDecisionAsync(viewer, universityId, id, receiving: false, ct);
        if (!loaded.Succeeded)
            return Fail<MajorTransferResponse>(loaded.Error, loaded.Message!);
        loaded.Value!.Cancel(viewer.Email, note);
        await db.SaveChangesAsync(ct);
        return (await ResponseAsync(id, ct))!;
    }

    private async Task<ServiceResult<MajorTransfer>> LoadForDecisionAsync(
        Viewer viewer, int universityId, int id, bool receiving, CancellationToken ct)
    {
        if (!InUniversity(viewer, universityId))
            return Fail<MajorTransfer>(ServiceError.NotFound, "University not found.");
        var transfer = await db.MajorTransfers.Include(t => t.FromMajor).Include(t => t.ToMajor).ThenInclude(m => m.College)
            .FirstOrDefaultAsync(t => t.Id == id && t.ToMajor.College.UniversityId == universityId && t.Student.Account.ArchivedAt == null, ct);
        var collegeRep = !viewer.IsAdmin && !viewer.IsLead;
        if (transfer is null
            || (collegeRep && viewer.CollegeId != transfer.FromMajor.CollegeId && viewer.CollegeId != transfer.ToMajor.CollegeId))
            return Fail<MajorTransfer>(ServiceError.NotFound, "Transfer not found.");
        if (collegeRep && viewer.CollegeId != (receiving ? transfer.ToMajor.CollegeId : transfer.FromMajor.CollegeId))
            return Fail<MajorTransfer>(ServiceError.Forbidden, receiving
                ? "The receiving college's representatives decide on a transfer."
                : "Only the requesting college's representatives cancel a transfer.");
        if (transfer.Status != MajorTransferStatus.Pending)
            return Fail<MajorTransfer>(ServiceError.Conflict, "This transfer has already been decided.");
        return transfer;
    }

    private static bool InUniversity(Viewer viewer, int universityId) =>
        viewer.IsAdmin || (viewer.Role == AccountRole.Representative && viewer.OrganizationId == universityId
            && viewer.OrganizationType == OrganizationType.University);

    private static string? NormalizeOrNull(string? email)
    {
        try { return EmailNormalizer.Normalize(email ?? string.Empty); }
        catch (ArgumentException) { return null; }
    }

    private Task<MajorTransferResponse?> ResponseAsync(int id, CancellationToken ct) =>
        Project(db.MajorTransfers.AsNoTracking().Where(t => t.Id == id)).FirstOrDefaultAsync(ct);

    private static IQueryable<MajorTransferResponse> Project(IQueryable<MajorTransfer> transfers) =>
        transfers.Select(t => new MajorTransferResponse(
            t.Id,
            new StudentRef(t.Student.Email, t.Student.FullName),
            new MajorInCollege(new MajorRef(t.FromMajor.Id, t.FromMajor.Name), new CollegeRef(t.FromMajor.College.Id, t.FromMajor.College.Name)),
            new MajorInCollege(new MajorRef(t.ToMajor.Id, t.ToMajor.Name), new CollegeRef(t.ToMajor.College.Id, t.ToMajor.College.Name)),
            t.Status,
            t.Note,
            t.RequestedByEmail,
            t.DecidedByEmail,
            t.DecisionNote,
            t.CreatedAt,
            t.DecidedAt));

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
