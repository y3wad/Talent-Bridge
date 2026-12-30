using backend.Ai;
using backend.Auth;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Organizations;
using backend.Storage;
using Microsoft.EntityFrameworkCore;

namespace backend.Verification;

/// <summary>
/// Student ID proof applications for non-partner universities (flow 9; D9, D10, D11, D53). No account exists until an
/// Admin approves: the application row holds the applicant's data. The ID verification AI (a service separate from the
/// text AI) only flags the image.
/// </summary>
public class VerificationService(
    AppDbContext db, PasswordService passwords, IFileStorage files, IIdVerificationAi idAi,
    ApplicationRateLimiter limiter, EmailProofs emailProofs, TimeProvider time, ILogger<VerificationService> logger)
{
    private const string UsePartnerRegistration =
        "This university is a TalentBridge partner. Register with your university email address instead.";

    /// <summary>Flow 9: an applicant sends their details and a student ID image.</summary>
    public async Task<ServiceResult<ApplicationReceivedResponse>> ApplyAsync(ApplyRequest request, CancellationToken ct)
    {
        string email;
        try { email = EmailNormalizer.Normalize(request.Email); }
        catch (ArgumentException) { return Fail<ApplicationReceivedResponse>(ServiceError.Validation, "Enter a valid email address."); }

        // Narrow limit per applicant email, refused attempts included (D53); the per-IP limit is a wider guard.
        if (!limiter.TryAcquire(email))
            return Fail<ApplicationReceivedResponse>(ServiceError.TooManyRequests,
                "Too many attempts for this email address. Try again later.");

        if (RegistrationProblems.Of(await emailProofs.CheckAsync(request.EmailProof, email)) is { } notConfirmed)
            return Fail<ApplicationReceivedResponse>(ServiceError.Forbidden, notConfirmed);

        if (string.IsNullOrWhiteSpace(request.FullName))
            return Fail<ApplicationReceivedResponse>(ServiceError.Validation, "A full name is required.");

        // The ID route is only for non-partner universities (D9).
        var domain = email[(email.LastIndexOf('@') + 1)..];
        if (await db.Organizations.AnyAsync(o => o.IsPartner && o.EmailDomain != null && o.EmailDomain.ToLower() == domain, ct))
            return Fail<ApplicationReceivedResponse>(ServiceError.Validation, RegistrationProblems.PartnerEmail);

        var typedName = NormalizeName(request.NewUniversityName);
        if ((request.UniversityId is null) == (typedName is null))
            return Fail<ApplicationReceivedResponse>(ServiceError.Validation,
                "Pick your university from the list, or type its name if it is not there (not both).");

        int? universityId = request.UniversityId;
        if (universityId is not null)
        {
            var picked = await db.Organizations.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == universityId && o.Type == OrganizationType.University, ct);
            if (picked is null)
                return Fail<ApplicationReceivedResponse>(ServiceError.NotFound, RegistrationProblems.UniversityNotFound);
            if (picked.IsPartner)
                return Fail<ApplicationReceivedResponse>(ServiceError.Validation, UsePartnerRegistration);
        }
        else
        {
            // A typed name that matches a listed university counts as picking it.
            var existing = await FindUniversityByNameAsync(typedName!, ct);
            if (existing is { IsPartner: true })
                return Fail<ApplicationReceivedResponse>(ServiceError.Validation, UsePartnerRegistration);
            if (existing is not null)
            {
                universityId = existing.Id;
                typedName = null;
            }
        }

        // The major comes from the listed university's majors; a new typed university has none yet (D56).
        if (request.MajorId is int majorId)
        {
            if (universityId is null)
                return Fail<ApplicationReceivedResponse>(ServiceError.Validation,
                    "A university that is not listed has no majors yet. Leave the major empty.");
            if (!await db.Majors.AnyAsync(m => m.Id == majorId && m.College.UniversityId == universityId, ct))
                return Fail<ApplicationReceivedResponse>(ServiceError.NotFound, "Major not found at this university.");
        }

        if (await db.Accounts.AnyAsync(a => a.Email == email, ct))
            return Fail<ApplicationReceivedResponse>(ServiceError.Conflict, RegistrationProblems.EmailTaken);
        if (await db.StudentVerifications.AnyAsync(v => v.Email == email && v.Status == VerificationStatus.Pending, ct))
            return Fail<ApplicationReceivedResponse>(ServiceError.Conflict, RegistrationProblems.ApplicationPending);

        var proof = request.Proof;
        if (proof is null || proof.Length == 0)
            return Fail<ApplicationReceivedResponse>(ServiceError.Validation, "Attach a photo or scan of your student ID.");
        if (proof.Length > VerificationLimits.MaxProofBytes)
            return Fail<ApplicationReceivedResponse>(ServiceError.Validation, "The ID image must be at most 5 MB. Make it smaller (crop it or lower the photo quality) and upload it again.");

        byte[] bytes;
        await using (var input = proof.OpenReadStream())
        using (var buffer = new MemoryStream((int)proof.Length))
        {
            await input.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }
        // Checked by content, not by the file name or the declared type.
        if (ProofImage.Detect(bytes) is not { } format)
            return Fail<ApplicationReceivedResponse>(ServiceError.Validation, "The ID image must be a JPEG, PNG or WebP image.");
        if (ProofImage.HasTooManyPixels(bytes))
            return Fail<ApplicationReceivedResponse>(ServiceError.Validation, "The ID image has too many pixels, at most 70 million in all. Take the photo in the phone's normal size and upload it again.");

        string key;
        using (var content = new MemoryStream(bytes, writable: false))
            key = await files.SaveAsync(content, format.Extension, ct);

        try
        {
            var application = StudentVerification.ApplyWithProof(
                email, NameText.Clean(request.FullName), universityId, typedName, passwords.Hash(request.Password), key, request.MajorId);
            application.Language = request.Language;

            // The AI only adds a flag; when it is unavailable the fields stay empty and an Admin still reviews (D9).
            // The applicant's name and university go with the image, so the card can be compared with them (D59).
            var universityName = universityId is int listedId
                ? await db.Organizations.Where(o => o.Id == listedId).Select(o => o.Name).FirstOrDefaultAsync(ct)
                : typedName;
            var check = await idAi.CheckIdImageAsync(bytes, format.ContentType, "id" + format.Extension,
                new IdApplicant(application.FullName, universityName), ct);
            if (check is not null)
                application.RecordAiCheck(check.Suspicious, check.Score, check.Reasons);

            db.StudentVerifications.Add(application);
            if (!await DbErrors.TrySaveAsync(db, ct))
            {
                // A parallel request created a pending application for this email (unique index).
                await files.DeleteAsync(key, CancellationToken.None);
                return Fail<ApplicationReceivedResponse>(ServiceError.Conflict, RegistrationProblems.ApplicationPending);
            }
            return new ApplicationReceivedResponse(application.Id, application.Email, application.Status, application.SubmittedAt);
        }
        catch
        {
            await files.DeleteAsync(key, CancellationToken.None);
            throw;
        }
    }

    /// <summary>Admin: applications, optionally by status and method. Pending ones come oldest first, others newest first.</summary>
    public async Task<IReadOnlyList<VerificationResponse>> ListAsync(
        VerificationStatus? status, VerificationMethod? method, CancellationToken ct)
    {
        // The application of somebody whose account is archived is not in the list either (D130).
        var query = WithDetails().Where(v => !db.Accounts.Any(a => a.Email == v.Email && a.ArchivedAt != null));
        if (status is not null)
            query = query.Where(v => v.Status == status);
        if (method is not null)
            query = query.Where(v => v.Method == method);
        query = status == VerificationStatus.Pending
            ? query.OrderBy(v => v.SubmittedAt).ThenBy(v => v.Id)
            : query.OrderByDescending(v => v.SubmittedAt).ThenByDescending(v => v.Id);

        return (await query.ToListAsync(ct)).Select(ToResponse).ToList();
    }

    /// <summary>Admin: one application with the same email's other attempts.</summary>
    public async Task<ServiceResult<VerificationDetailResponse>> GetAsync(int id, CancellationToken ct)
    {
        var application = await WithDetails().FirstOrDefaultAsync(v => v.Id == id, ct);
        if (application is null)
            return Fail<VerificationDetailResponse>(ServiceError.NotFound, "Application not found.");
        return await DetailAsync(application, ct);
    }

    /// <summary>Admin: the stored ID image, while it is kept.</summary>
    public async Task<ServiceResult<(Stream Content, string ContentType)>> OpenProofAsync(int id, CancellationToken ct)
    {
        var application = await db.StudentVerifications.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id, ct);
        if (application is null)
            return Fail<(Stream, string)>(ServiceError.NotFound, "Application not found.");
        if (application.ProofReference is null)
            return Fail<(Stream, string)>(ServiceError.NotFound, "This application has no ID image.");
        if (application.ProofDeletedAt is not null)
            return Fail<(Stream, string)>(ServiceError.NotFound, "The ID image was deleted after the retention period.");

        var stream = await files.OpenReadAsync(application.ProofReference, ct);
        if (stream is null)
        {
            logger.LogWarning("ID image for application {Id} is missing from file storage.", id);
            return Fail<(Stream, string)>(ServiceError.NotFound, "The ID image is missing from file storage.");
        }
        return (stream, ProofImage.ContentTypeOf(application.ProofReference));
    }

    /// <summary>
    /// Admin: approve or reject a pending application, in one transaction with the application row locked (flow 9).
    /// Approval creates the account and student, and the university only if no listed one is used.
    /// </summary>
    public async Task<ServiceResult<VerificationDetailResponse>> ReviewAsync(Viewer admin, int id, ReviewRequest request, CancellationToken ct)
    {
        if (admin.AdminId is not int adminId)
            return Fail<VerificationDetailResponse>(ServiceError.Forbidden, "Only TalentBridge staff review applications.");

        var approve = request.Approve!.Value;
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (!approve && note is null)
            return Fail<VerificationDetailResponse>(ServiceError.Validation, "Rejecting an application needs a note for the applicant.");
        if (!approve && (request.UniversityId is not null || request.MajorId is not null))
            return Fail<VerificationDetailResponse>(ServiceError.Validation, "Only an approval links a university or sets a major.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var application = (await db.StudentVerifications
            .FromSqlInterpolated($"SELECT * FROM \"StudentVerifications\" WHERE \"Id\" = {id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();
        if (application is null)
            return Fail<VerificationDetailResponse>(ServiceError.NotFound, "Application not found.");
        if (application.Status != VerificationStatus.Pending)
            return Fail<VerificationDetailResponse>(ServiceError.Conflict, "This application has already been reviewed.");

        if (!approve)
        {
            application.Reject(adminId, note!);
            await QueueDecisionEmailAsync(application, ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return await GetAsync(id, ct);
        }

        if (await db.Accounts.AnyAsync(a => a.Email == application.Email, ct))
            return Fail<VerificationDetailResponse>(ServiceError.Conflict, "An account with this email already exists.");

        // The Admin can link a listed university instead of the one chosen or typed, which avoids duplicates (D53).
        int universityId;
        var chosenId = request.UniversityId ?? application.OrganizationId;
        if (chosenId is not null)
        {
            var university = await db.Organizations.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == chosenId && o.Type == OrganizationType.University, ct);
            if (university is null)
                return Fail<VerificationDetailResponse>(ServiceError.NotFound, "University not found.");
            if (university.IsPartner)
                return Fail<VerificationDetailResponse>(ServiceError.Validation,
                    "A partner university's students register with their university email; link a non-partner university or reject.");
            universityId = university.Id;
        }
        else
        {
            var name = NormalizeName(application.NewUniversityName)!;
            var existing = await FindUniversityByNameAsync(name, ct);
            if (existing is { IsPartner: true })
                return Fail<VerificationDetailResponse>(ServiceError.Validation,
                    "The typed name matches a partner university; link a non-partner university or reject.");
            if (existing is not null)
                universityId = existing.Id;
            else
            {
                var created = new Organization { Name = name, Type = OrganizationType.University, IsPartner = false };
                db.Organizations.Add(created);
                await db.SaveChangesAsync(ct);
                universityId = created.Id;
            }
        }

        // The Admin has checked the major against the ID image and may correct it (D56). Each university has its own
        // majors, so a major of another university is matched by name at the linked one (D67). The applicant's pick
        // is dropped when it has no single match there; the student then picks a major later.
        int? majorId = null;
        if ((request.MajorId ?? application.MajorId) is int wantedMajorId)
        {
            var match = await MatchMajorAsync(wantedMajorId, universityId, ct);
            if (match.Succeeded)
                majorId = match.Value;
            else if (request.MajorId is not null)
                return Fail<VerificationDetailResponse>(match.Error, match.Message!);
        }
        application.MajorId = majorId;

        db.Accounts.Add(new Account
        {
            Email = application.Email,
            PasswordHash = application.PasswordHash!,
            Role = AccountRole.Student,
            IsActive = true
        });
        db.Students.Add(new Student
        {
            Email = application.Email,
            OrganizationId = universityId,
            FullName = application.FullName,
            MajorId = majorId,
            ProfileSetupCompleted = false
        });
        application.Approve(adminId, universityId, note);
        await QueueDecisionEmailAsync(application, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Admin: delete a rejected application for good, with its ID image and the emails that belong to it (D132). There is no
    /// account behind it, and the person may apply again. Other applications of the same address stay.
    /// </summary>
    public async Task<ServiceResult<bool>> DeleteRejectedAsync(Viewer admin, int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var application = (await db.StudentVerifications
            .FromSqlInterpolated($"SELECT * FROM \"StudentVerifications\" WHERE \"Id\" = {id} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (application is null)
            return Fail<bool>(ServiceError.NotFound, "Application not found.");
        if (application.Status != VerificationStatus.Rejected)
            return Fail<bool>(ServiceError.Conflict, "Only a rejected application can be deleted.");

        // The image goes first: when it cannot be deleted, nothing is, and the Admin sees that it failed.
        if (application.ProofReference is not null)
            await files.DeleteAsync(application.ProofReference, ct);

        var email = application.Email;
        // The code that confirmed the address for this application; a newer one belongs to the next.
        await db.EmailConfirmations
            .Where(c => c.Email == email && c.Purpose == EmailCodePurpose.Registration && c.CreatedAt <= application.SubmittedAt)
            .ExecuteDeleteAsync(ct);
        // The email with the decision, unless a later decision has its own.
        if (!await db.StudentVerifications.AnyAsync(v => v.Email == email && v.ReviewedAt > application.ReviewedAt, ct))
            await db.OutgoingEmails.Where(e => e.Email == email && e.Kind == OutgoingEmailKind.ApplicationDecided).ExecuteDeleteAsync(ct);
        await db.StudentVerifications.Where(v => v.Id == id).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        logger.LogWarning("A rejected ID application was deleted by Admin {AdminRef}.", AuthAttemptLimiter.AccountRef(admin.Email));
        return true;
    }

    /// <summary>The email that there is a decision (D104) goes out within a minute, or later when the day's emails are used up. An older one that still waits says the same, so it is dropped.</summary>
    private async Task QueueDecisionEmailAsync(StudentVerification application, CancellationToken ct)
    {
        var email = application.Email;
        await db.OutgoingEmails.Where(e => e.Email == email && e.Kind == OutgoingEmailKind.ApplicationDecided && e.SentAt == null).ExecuteDeleteAsync(ct);
        var now = time.GetUtcNow().UtcDateTime;
        db.OutgoingEmails.Add(new OutgoingEmail
        {
            Kind = OutgoingEmailKind.ApplicationDecided, Email = email, Language = application.Language, CreatedAt = now, NextTryAt = now
        });
    }

    private IQueryable<StudentVerification> WithDetails() =>
        db.StudentVerifications.AsNoTracking().Include(v => v.University).Include(v => v.ReviewedBy)
            .Include(v => v.Major).ThenInclude(m => m!.College);

    private async Task<VerificationDetailResponse> DetailAsync(StudentVerification application, CancellationToken ct)
    {
        var others = await db.StudentVerifications.AsNoTracking()
            .Where(v => v.Email == application.Email && v.Id != application.Id)
            .OrderByDescending(v => v.SubmittedAt)
            .Select(v => new AttemptSummary(v.Id, v.Method, v.Status, v.SubmittedAt, v.ReviewedAt, v.ReviewNote))
            .ToListAsync(ct);
        return new VerificationDetailResponse(ToResponse(application), others);
    }

    private static VerificationResponse ToResponse(StudentVerification v) => new(
        v.Id, v.Email, v.FullName, v.Method, v.Status,
        v.University is null ? null : new UniversityRef(v.University.Id, v.University.Name, v.University.IsPartner),
        v.NewUniversityName,
        v.Major is null ? null : new MajorChoice(v.Major.Id, v.Major.Name, v.Major.College.Name),
        v.AiSuspicious is null ? null : new AiCheckResponse(v.AiSuspicious.Value, v.AiScore, v.AiReasonList()),
        v.ProofReference is not null && v.ProofDeletedAt is null,
        v.ProofDeletedAt, v.SubmittedAt, v.ReviewedAt,
        v.ReviewedBy is null ? null : new AdminRef(v.ReviewedBy.Id, v.ReviewedBy.Name),
        v.ReviewNote);

    /// <summary>
    /// The major at <paramref name="universityId"/> for <paramref name="majorId"/> (D67): the major itself when it is
    /// that university's, otherwise that university's major with the same name, ignoring case (major names are unique
    /// within a university). Fails when there is none.
    /// </summary>
    private async Task<ServiceResult<int>> MatchMajorAsync(int majorId, int universityId, CancellationToken ct)
    {
        var major = await db.Majors.AsNoTracking().Where(m => m.Id == majorId)
            .Select(m => new { m.Id, m.Name, m.College.UniversityId }).FirstOrDefaultAsync(ct);
        if (major is null)
            return Fail<int>(ServiceError.NotFound, "Major not found.");
        if (major.UniversityId == universityId)
            return major.Id;

        var name = major.Name.ToLower();
        var same = await db.Majors.AsNoTracking()
            .Where(m => m.College.UniversityId == universityId && m.Name.ToLower() == name)
            .Select(m => (int?)m.Id).FirstOrDefaultAsync(ct);
        return same is int id
            ? id
            : Fail<int>(ServiceError.NotFound, $"This university has no major named \"{major.Name}\". Pick one of its majors.");
    }

    /// <summary>Trims and collapses spaces; null when blank.</summary>
    private static string? NormalizeName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private Task<Organization?> FindUniversityByNameAsync(string name, CancellationToken ct)
    {
        var lower = name.ToLowerInvariant();
        return db.Organizations.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Type == OrganizationType.University && o.Name.ToLower() == lower, ct);
    }

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
