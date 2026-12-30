using backend.Common;
using backend.Data;
using backend.Models;
using backend.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Organizations;

/// <summary>
/// A university's colleges and majors, students' majors, and the representatives' read-only student list (D22, D55).
/// - Anyone can read a university's colleges and majors (the registration form uses them).
/// - Admins and the university's lead add and rename colleges.
/// - Admins, the lead and the college's representatives manage the college's majors.
/// - A student picks a major from their university's list, which places them in its college.
/// - The lead sees all of the university's students; a college representative sees their college's.
/// </summary>
public class CollegeService(AppDbContext db)
{
    public const int MaxStudents = 500;

    public async Task<ServiceResult<IReadOnlyList<CollegeResponse>>> ListAsync(int universityId, CancellationToken ct)
    {
        if (!await IsUniversityAsync(universityId, ct))
            return Fail<IReadOnlyList<CollegeResponse>>(ServiceError.NotFound, "University not found.");
        var colleges = await db.Colleges.AsNoTracking()
            .Where(c => c.UniversityId == universityId)
            .OrderBy(c => c.Name)
            .Select(c => new CollegeResponse(c.Id, c.Name, c.Majors
                .OrderBy(m => m.Name)
                .Select(m => new MajorResponse(m.Id, m.Name, m.Category == null ? null : new CategoryRef(m.Category.Id, m.Category.Name)))
                .ToList()))
            .ToListAsync(ct);
        return colleges;
    }

    public async Task<ServiceResult<CollegeResponse>> CreateCollegeAsync(Viewer viewer, int universityId, string? rawName, CancellationToken ct)
    {
        var check = await CheckUniversityManagerAsync(viewer, universityId, ct);
        if (check is not null)
            return Fail<CollegeResponse>(check.Value.Error, check.Value.Message);
        var name = NameText.Clean(rawName);
        if (name.Length is 0 or > College.MaxNameLength)
            return Fail<CollegeResponse>(ServiceError.Validation, $"A college name is 1 to {College.MaxNameLength} characters.");
        if (await CollegeNameTakenAsync(universityId, name, null, ct))
            return Fail<CollegeResponse>(ServiceError.Conflict, "This university already has a college with this name.");

        var college = new College { UniversityId = universityId, Name = name };
        db.Colleges.Add(college);
        if (!await DbErrors.TrySaveAsync(db, ct))
            return Fail<CollegeResponse>(ServiceError.Conflict, "This university already has a college with this name.");
        return new CollegeResponse(college.Id, college.Name, []);
    }

    public async Task<ServiceResult<CollegeResponse>> RenameCollegeAsync(
        Viewer viewer, int universityId, int collegeId, string? rawName, CancellationToken ct)
    {
        var check = await CheckUniversityManagerAsync(viewer, universityId, ct);
        if (check is not null)
            return Fail<CollegeResponse>(check.Value.Error, check.Value.Message);
        var college = await db.Colleges.FirstOrDefaultAsync(c => c.Id == collegeId && c.UniversityId == universityId, ct);
        if (college is null)
            return Fail<CollegeResponse>(ServiceError.NotFound, "College not found at this university.");
        var name = NameText.Clean(rawName);
        if (name.Length is 0 or > College.MaxNameLength)
            return Fail<CollegeResponse>(ServiceError.Validation, $"A college name is 1 to {College.MaxNameLength} characters.");
        if (await CollegeNameTakenAsync(universityId, name, collegeId, ct))
            return Fail<CollegeResponse>(ServiceError.Conflict, "This university already has a college with this name.");

        college.Name = name;
        if (!await DbErrors.TrySaveAsync(db, ct))
            return Fail<CollegeResponse>(ServiceError.Conflict, "This university already has a college with this name.");
        return (await ListAsync(universityId, ct)).Value!.Single(c => c.Id == collegeId);
    }

    public async Task<ServiceResult<MajorResponse>> CreateMajorAsync(Viewer viewer, int collegeId, MajorRequest request, CancellationToken ct)
    {
        var college = await ManagedCollegeAsync(viewer, collegeId, ct);
        if (!college.Succeeded)
            return Fail<MajorResponse>(college.Error, college.Message!);
        var fields = await ValidateMajorAsync(college.Value!, request, null, ct);
        if (!fields.Succeeded)
            return Fail<MajorResponse>(fields.Error, fields.Message!);

        var major = new Major { CollegeId = collegeId, Name = fields.Value!.Name, CategoryId = request.CategoryId };
        db.Majors.Add(major);
        if (!await DbErrors.TrySaveAsync(db, ct))
            return Fail<MajorResponse>(ServiceError.Conflict, "This university already has a major with this name.");
        return (await MajorAsync(major.Id, ct))!;
    }

    /// <summary>Renames a major or changes its category link (no category removes the link).</summary>
    public async Task<ServiceResult<MajorResponse>> UpdateMajorAsync(
        Viewer viewer, int collegeId, int majorId, MajorRequest request, CancellationToken ct)
    {
        var college = await ManagedCollegeAsync(viewer, collegeId, ct);
        if (!college.Succeeded)
            return Fail<MajorResponse>(college.Error, college.Message!);
        var major = await db.Majors.FirstOrDefaultAsync(m => m.Id == majorId && m.CollegeId == collegeId, ct);
        if (major is null)
            return Fail<MajorResponse>(ServiceError.NotFound, "Major not found in this college.");
        var fields = await ValidateMajorAsync(college.Value!, request, majorId, ct);
        if (!fields.Succeeded)
            return Fail<MajorResponse>(fields.Error, fields.Message!);

        major.Name = fields.Value!.Name;
        major.CategoryId = request.CategoryId;
        if (!await DbErrors.TrySaveAsync(db, ct))
            return Fail<MajorResponse>(ServiceError.Conflict, "This university already has a major with this name.");
        return (await MajorAsync(majorId, ct))!;
    }

    /// <summary>Removes a major no student has.</summary>
    public async Task<ServiceResult<bool>> DeleteMajorAsync(Viewer viewer, int collegeId, int majorId, CancellationToken ct)
    {
        var college = await ManagedCollegeAsync(viewer, collegeId, ct);
        if (!college.Succeeded)
            return Fail<bool>(college.Error, college.Message!);
        var major = await db.Majors.FirstOrDefaultAsync(m => m.Id == majorId && m.CollegeId == collegeId, ct);
        if (major is null)
            return Fail<bool>(ServiceError.NotFound, "Major not found in this college.");
        if (await db.Students.AnyAsync(s => s.MajorId == majorId, ct)
            || await db.MajorTransfers.AnyAsync(t => t.FromMajorId == majorId || t.ToMajorId == majorId, ct)
            || await db.StudentVerifications.AnyAsync(v => v.MajorId == majorId, ct))
            return Fail<bool>(ServiceError.Conflict, "Students, transfers or applications use this major. Rename it instead.");

        db.Majors.Remove(major);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// Student: picks their first major from their university's list (D55, D56). Later changes go through their
    /// college's representatives. Students verified with an ID card get their major checked by an Admin at review, so
    /// they cannot pick it themselves; the lead or an Admin sets a missing one.
    /// </summary>
    public async Task<ServiceResult<StudentMajorResponse>> SetStudentMajorAsync(Viewer student, int majorId, CancellationToken ct)
    {
        var current = await db.Students.AsNoTracking().Where(s => s.Email == student.Email).Select(s => s.MajorId).FirstAsync(ct);
        if (current is not null)
            return Fail<StudentMajorResponse>(ServiceError.Conflict,
                "Your major is already set. Your college's representatives can change it.");
        if (await db.HasCheckedMajorAsync(student.Email, ct))
            return Fail<StudentMajorResponse>(ServiceError.Forbidden,
                "Your major is checked against your student ID. Ask your university's lead representative or TalentBridge staff to set it.");

        var major = await db.Majors.AsNoTracking()
            .Where(m => m.Id == majorId && m.College.UniversityId == student.OrganizationId)
            .Select(m => new StudentMajorResponse(new MajorRef(m.Id, m.Name), new CollegeRef(m.College.Id, m.College.Name)))
            .FirstOrDefaultAsync(ct);
        if (major is null)
            return Fail<StudentMajorResponse>(ServiceError.NotFound, "Major not found at your university.");

        var profile = await db.Students.FirstAsync(s => s.Email == student.Email, ct);
        profile.MajorId = majorId;
        await db.SaveChangesAsync(ct);
        return major;
    }

    /// <summary>
    /// The read-only student list (D22, D55): Admins and the university's lead see all of its students (optionally one
    /// college's); a college representative sees their own college's. At most <see cref="MaxStudents"/>, by name.
    /// </summary>
    public async Task<ServiceResult<IReadOnlyList<UniversityStudentResponse>>> ListStudentsAsync(
        Viewer viewer, int universityId, int? collegeId, string? search, CancellationToken ct)
    {
        var isRepresentative = viewer.Role == AccountRole.Representative && viewer.OrganizationId == universityId;
        if (!viewer.IsAdmin && !isRepresentative)
            return Fail<IReadOnlyList<UniversityStudentResponse>>(ServiceError.NotFound, "University not found.");
        if (!await IsUniversityAsync(universityId, ct))
            return Fail<IReadOnlyList<UniversityStudentResponse>>(ServiceError.NotFound, "University not found.");

        if (isRepresentative && !viewer.IsLead)
        {
            if (viewer.CollegeId is not int own)
                return Fail<IReadOnlyList<UniversityStudentResponse>>(ServiceError.Forbidden,
                    "This representative has no college yet. The university's lead representative places them in one.");
            if (collegeId is not null && collegeId != own)
                return Fail<IReadOnlyList<UniversityStudentResponse>>(ServiceError.Forbidden, "You see your own college's students only.");
            collegeId = own;
        }

        var query = db.Students.AsNoTracking().Where(s => s.OrganizationId == universityId && s.Account.ArchivedAt == null); // D130
        if (collegeId is not null)
            query = query.Where(s => s.Major != null && s.Major.CollegeId == collegeId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(s => EF.Functions.ILike(s.FullName, pattern, "\\") || EF.Functions.ILike(s.Email, pattern, "\\"));
        }

        var students = await query
            .OrderBy(s => s.FullName).ThenBy(s => s.Email)
            .Take(MaxStudents)
            .Select(s => new UniversityStudentResponse(
                s.Email,
                s.FullName,
                s.Major == null ? null : new MajorRef(s.Major.Id, s.Major.Name),
                s.Major == null ? null : new CollegeRef(s.Major.College.Id, s.Major.College.Name),
                s.Account.IsActive,
                s.TeamMemberships.Count,
                db.SubmissionMembers.Count(m => m.StudentEmail == s.Email),
                db.Rewards.Count(r => r.Submission.Members.Any(m => m.StudentEmail == s.Email)),
                s.JobOffers.Count))
            .ToListAsync(ct);
        return students;
    }

    private Task<bool> IsUniversityAsync(int id, CancellationToken ct) =>
        db.Organizations.AnyAsync(o => o.Id == id && o.Type == OrganizationType.University, ct);

    /// <summary>Null when the viewer may manage the university's colleges (an Admin or its lead).</summary>
    private async Task<(ServiceError Error, string Message)?> CheckUniversityManagerAsync(Viewer viewer, int universityId, CancellationToken ct)
    {
        if (!await IsUniversityAsync(universityId, ct))
            return (ServiceError.NotFound, "University not found.");
        if (viewer.IsAdmin || (viewer.Role == AccountRole.Representative && viewer.IsLead && viewer.OrganizationId == universityId))
            return null;
        return (ServiceError.Forbidden, "Only Admins and the university's lead representative manage colleges.");
    }

    /// <summary>The college, when the viewer may manage its majors: an Admin, the university's lead, or its representatives.</summary>
    private async Task<ServiceResult<College>> ManagedCollegeAsync(Viewer viewer, int collegeId, CancellationToken ct)
    {
        var college = await db.Colleges.AsNoTracking().FirstOrDefaultAsync(c => c.Id == collegeId, ct);
        if (college is null)
            return Fail<College>(ServiceError.NotFound, "College not found.");
        var allowed = viewer.IsAdmin
            || (viewer.Role == AccountRole.Representative && viewer.OrganizationId == college.UniversityId
                && (viewer.IsLead || viewer.CollegeId == collegeId));
        return allowed
            ? college
            : Fail<College>(ServiceError.Forbidden, "Only the college's representatives, the university's lead and Admins manage its majors.");
    }

    private record MajorFields(string Name);

    private async Task<ServiceResult<MajorFields>> ValidateMajorAsync(College college, MajorRequest request, int? majorId, CancellationToken ct)
    {
        var name = NameText.Clean(request.Name);
        if (name.Length is 0 or > Major.MaxNameLength)
            return Fail<MajorFields>(ServiceError.Validation, $"A major name is 1 to {Major.MaxNameLength} characters.");
        if (request.CategoryId is int categoryId && !await db.Categories.AnyAsync(c => c.Id == categoryId, ct))
            return Fail<MajorFields>(ServiceError.NotFound, "Category not found.");
        var lower = name.ToLower();
        if (await db.Majors.AnyAsync(m => m.Id != majorId && m.College.UniversityId == college.UniversityId && m.Name.ToLower() == lower, ct))
            return Fail<MajorFields>(ServiceError.Conflict, "This university already has a major with this name.");
        return new MajorFields(name);
    }

    private Task<bool> CollegeNameTakenAsync(int universityId, string name, int? exceptId, CancellationToken ct)
    {
        var lower = name.ToLower();
        return db.Colleges.AnyAsync(c => c.UniversityId == universityId && c.Id != exceptId && c.Name.ToLower() == lower, ct);
    }

    private Task<MajorResponse?> MajorAsync(int id, CancellationToken ct) =>
        db.Majors.AsNoTracking().Where(m => m.Id == id)
            .Select(m => new MajorResponse(m.Id, m.Name, m.Category == null ? null : new CategoryRef(m.Category.Id, m.Category.Name)))
            .FirstOrDefaultAsync(ct);

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}

public static class StudentMajorRules
{
    /// <summary>
    /// True for a student whose ID an Admin checked: the major is checked against the ID too, so the student does not
    /// choose it. The university's lead or an Admin sets a missing one (D56).
    /// </summary>
    public static Task<bool> HasCheckedMajorAsync(this AppDbContext db, string email, CancellationToken ct) =>
        db.StudentVerifications.AnyAsync(v => v.Email == email
            && v.Status == VerificationStatus.Verified && v.Method == VerificationMethod.StudentIdProof, ct);
}
