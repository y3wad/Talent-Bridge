using System.Text.RegularExpressions;
using backend.Auth;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Organizations;

/// <summary>
/// Organizations and their representatives (UC33, D22, D55).
/// - Admins add and change companies and universities, add any representative, and appoint a university's lead.
/// - A university's lead adds its college representatives, moves them between colleges, and disables or enables them.
/// - Representatives see their own organization with its representatives, colleges and evaluators.
/// - Evaluators: Admins, a company's representatives, and a university college's representatives (the lead while
///   the college has none) add, rename, disable and enable them (D63, D64).
/// Whenever a representative's access changes, their live support connections follow at once.
/// </summary>
public partial class OrganizationService(AppDbContext db, PasswordService passwords, StaffService staff, SupportService support)
{
    public async Task<IReadOnlyList<OrganizationSummaryResponse>> ListAsync(OrganizationType? type, string? search, CancellationToken ct)
    {
        var query = db.Organizations.AsNoTracking();
        if (type is not null)
            query = query.Where(o => o.Type == type);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(o => EF.Functions.ILike(o.Name, pattern, "\\"));
        }
        return await Summaries(query.OrderBy(o => o.Name)).ToListAsync(ct);
    }

    /// <summary>Admins: any organization. Representatives: their own.</summary>
    public async Task<ServiceResult<OrganizationDetailResponse>> GetAsync(Viewer viewer, int id, CancellationToken ct)
    {
        if (!viewer.IsAdmin && !(viewer.Role == AccountRole.Representative && viewer.OrganizationId == id))
            return Fail<OrganizationDetailResponse>(ServiceError.NotFound, "Organization not found.");
        var summary = await Summaries(db.Organizations.AsNoTracking().Where(o => o.Id == id)).FirstOrDefaultAsync(ct);
        if (summary is null)
            return Fail<OrganizationDetailResponse>(ServiceError.NotFound, "Organization not found.");

        var representatives = await db.Representatives.AsNoTracking()
            .Where(r => r.OrganizationId == id && r.Account.ArchivedAt == null) // D130
            .OrderByDescending(r => r.IsLead).ThenBy(r => r.College == null ? "" : r.College.Name).ThenBy(r => r.Name)
            .Select(r => new RepresentativeResponse(
                r.Id, r.Email, r.Name, r.IsLead,
                r.College == null ? null : new CollegeRef(r.College.Id, r.College.Name),
                r.Account.IsActive))
            .ToListAsync(ct);
        var colleges = await db.Colleges.AsNoTracking()
            .Where(c => c.UniversityId == id)
            .OrderBy(c => c.Name)
            .Select(c => new CollegeSummaryResponse(
                c.Id, c.Name, c.Majors.Count, c.Representatives.Count(r => r.Account.ArchivedAt == null),
                db.Students.Count(s => s.Major != null && s.Major.CollegeId == c.Id && s.Account.ArchivedAt == null)))
            .ToListAsync(ct);
        var evaluators = await db.Evaluators.AsNoTracking()
            .Where(e => e.OrganizationId == id && e.Account.ArchivedAt == null)
            .OrderBy(e => e.College == null ? "" : e.College.Name).ThenBy(e => e.Name)
            .Select(EvaluatorProjection)
            .ToListAsync(ct);
        return new OrganizationDetailResponse(summary, representatives, colleges, evaluators);
    }

    public async Task<ServiceResult<OrganizationSummaryResponse>> CreateAsync(CreateOrganizationRequest request, CancellationToken ct)
    {
        var fields = await ValidateAsync(null, request.Name, request.Type, request.City, request.IsPartner, request.EmailDomain, ct);
        if (!fields.Succeeded)
            return Fail<OrganizationSummaryResponse>(fields.Error, fields.Message!);

        var organization = new Organization { Type = request.Type };
        Apply(organization, fields.Value!);
        db.Organizations.Add(organization);
        await db.SaveChangesAsync(ct);
        return (await Summaries(db.Organizations.AsNoTracking().Where(o => o.Id == organization.Id)).FirstAsync(ct));
    }

    public async Task<ServiceResult<OrganizationSummaryResponse>> UpdateAsync(int id, UpdateOrganizationRequest request, CancellationToken ct)
    {
        var organization = await db.Organizations.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (organization is null)
            return Fail<OrganizationSummaryResponse>(ServiceError.NotFound, "Organization not found.");
        var fields = await ValidateAsync(id, request.Name, organization.Type, request.City, request.IsPartner, request.EmailDomain, ct);
        if (!fields.Succeeded)
            return Fail<OrganizationSummaryResponse>(fields.Error, fields.Message!);

        Apply(organization, fields.Value!);
        await db.SaveChangesAsync(ct);
        return (await Summaries(db.Organizations.AsNoTracking().Where(o => o.Id == id)).FirstAsync(ct));
    }

    /// <summary>
    /// Adds a representative account (D55). Admins add any; a university's lead adds college representatives to it.
    /// </summary>
    public async Task<ServiceResult<RepresentativeResponse>> AddRepresentativeAsync(
        Viewer viewer, int organizationId, CreateRepresentativeRequest request, CancellationToken ct)
    {
        var organization = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == organizationId, ct);
        if (organization is null || !CanSee(viewer, organizationId))
            return Fail<RepresentativeResponse>(ServiceError.NotFound, "Organization not found.");
        if (!viewer.IsAdmin && !IsLeadOf(viewer, organization))
            return Fail<RepresentativeResponse>(ServiceError.Forbidden,
                "Only Admins and the university's lead representative add representatives.");

        if (organization.Type == OrganizationType.Company)
        {
            if (request.IsLead || request.CollegeId is not null)
                return Fail<RepresentativeResponse>(ServiceError.Validation, "A company's representatives have no lead or college.");
        }
        else
        {
            if (request.IsLead == (request.CollegeId is not null))
                return Fail<RepresentativeResponse>(ServiceError.Validation,
                    "A university representative is either its lead or in one of its colleges.");
            if (request.IsLead)
            {
                if (!viewer.IsAdmin)
                    return Fail<RepresentativeResponse>(ServiceError.Forbidden, "Only Admins appoint a university's lead.");
                if (await db.Representatives.AnyAsync(r => r.OrganizationId == organizationId && r.IsLead, ct))
                    return Fail<RepresentativeResponse>(ServiceError.Conflict,
                        "This university already has a lead. Appoint a new one to replace them.");
            }
            else if (!await db.Colleges.AnyAsync(c => c.Id == request.CollegeId && c.UniversityId == organizationId, ct))
            {
                return Fail<RepresentativeResponse>(ServiceError.NotFound, "College not found at this university.");
            }
        }

        var name = NameText.Clean(request.Name);
        if (name.Length == 0)
            return Fail<RepresentativeResponse>(ServiceError.Validation, "Enter the representative's name.");
        string email;
        try { email = EmailNormalizer.Normalize(request.Email); }
        catch (ArgumentException) { return Fail<RepresentativeResponse>(ServiceError.Validation, "Enter a valid email."); }
        if (await db.Accounts.AnyAsync(a => a.Email == email, ct))
            return Fail<RepresentativeResponse>(ServiceError.Conflict, "This email is already registered.");

        db.Accounts.Add(new Account { Email = email, PasswordHash = passwords.Hash(request.Password), Role = AccountRole.Representative });
        var representative = new Representative
        {
            OrganizationId = organizationId,
            Email = email,
            Name = name,
            IsLead = request.IsLead,
            CollegeId = request.CollegeId
        };
        db.Representatives.Add(representative);
        // A parallel request may have taken the email or the lead place first.
        if (!await DbErrors.TrySaveAsync(db, ct))
            return Fail<RepresentativeResponse>(ServiceError.Conflict, "This email is already registered, or the university already has a lead.");
        return (await RepresentativeAsync(representative.Id, ct))!;
    }

    /// <summary>Those who may add a representative also rename them: Admins, and a university's lead for its college representatives (D107).</summary>
    public async Task<ServiceResult<RepresentativeResponse>> RenameRepresentativeAsync(
        Viewer viewer, int organizationId, int representativeId, RenameRepresentativeRequest request, CancellationToken ct)
    {
        var representative = await db.Representatives.Include(r => r.Organization)
            .FirstOrDefaultAsync(r => r.Id == representativeId && r.OrganizationId == organizationId && r.Account.ArchivedAt == null, ct);
        if (representative is null || !CanSee(viewer, organizationId))
            return Fail<RepresentativeResponse>(ServiceError.NotFound, "Representative not found.");
        if (!viewer.IsAdmin && !IsLeadOf(viewer, representative.Organization))
            return Fail<RepresentativeResponse>(ServiceError.Forbidden,
                "Only Admins and the university's lead representative rename representatives.");
        if (!viewer.IsAdmin && representative.IsLead)
            return Fail<RepresentativeResponse>(ServiceError.Forbidden, "Only an Admin renames the lead representative.");

        var name = NameText.Clean(request.Name);
        if (name.Length == 0)
            return Fail<RepresentativeResponse>(ServiceError.Validation, "Enter the representative's name.");
        representative.Name = name;
        await db.SaveChangesAsync(ct);
        return (await RepresentativeAsync(representativeId, ct))!;
    }

    /// <summary>Admins or the university's lead: move a college representative to another college (D55).</summary>
    public async Task<ServiceResult<RepresentativeResponse>> SetCollegeAsync(
        Viewer viewer, int organizationId, int representativeId, int collegeId, CancellationToken ct)
    {
        var representative = await db.Representatives.Include(r => r.Organization)
            .FirstOrDefaultAsync(r => r.Id == representativeId && r.OrganizationId == organizationId && r.Account.ArchivedAt == null, ct);
        if (representative is null || !CanSee(viewer, organizationId))
            return Fail<RepresentativeResponse>(ServiceError.NotFound, "Representative not found.");
        if (!viewer.IsAdmin && !IsLeadOf(viewer, representative.Organization))
            return Fail<RepresentativeResponse>(ServiceError.Forbidden,
                "Only Admins and the university's lead representative move representatives.");
        if (representative.Organization.Type != OrganizationType.University)
            return Fail<RepresentativeResponse>(ServiceError.Validation, "A company's representatives have no college.");
        if (representative.IsLead)
            return Fail<RepresentativeResponse>(ServiceError.Validation,
                "The lead has no college. Appoint another lead first; this one then moves to a college.");
        if (representative.CollegeId == collegeId)
            return Fail<RepresentativeResponse>(ServiceError.Conflict, "The representative is already in that college.");
        if (!await db.Colleges.AnyAsync(c => c.Id == collegeId && c.UniversityId == organizationId, ct))
            return Fail<RepresentativeResponse>(ServiceError.NotFound, "College not found at this university.");

        representative.CollegeId = collegeId;
        await db.SaveChangesAsync(ct);
        await support.RefreshAccessAsync(representative.Email, ct);
        return (await RepresentativeAsync(representative.Id, ct))!;
    }

    /// <summary>
    /// Admin: make a representative the university's lead (D55). The current lead, if any, moves to the given college,
    /// or is removed: no lead role, no college, account disabled, history kept (D56).
    /// </summary>
    public async Task<ServiceResult<RepresentativeResponse>> AppointLeadAsync(
        Viewer admin, int organizationId, AppointLeadRequest request, CancellationToken ct)
    {
        var university = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == organizationId, ct);
        if (university is null)
            return Fail<RepresentativeResponse>(ServiceError.NotFound, "Organization not found.");
        if (university.Type != OrganizationType.University)
            return Fail<RepresentativeResponse>(ServiceError.Validation, "Only a university has a lead representative.");

        var target = await db.Representatives.FirstOrDefaultAsync(r => r.Id == request.RepresentativeId && r.OrganizationId == organizationId && r.Account.ArchivedAt == null, ct);
        if (target is null)
            return Fail<RepresentativeResponse>(ServiceError.NotFound, "Representative not found at this university.");
        if (target.IsLead)
            return Fail<RepresentativeResponse>(ServiceError.Conflict, "This representative is already the lead.");

        var current = await db.Representatives.FirstOrDefaultAsync(r => r.OrganizationId == organizationId && r.IsLead, ct);
        if (current is not null)
        {
            if (request.RemoveFormerLead == (request.FormerLeadCollegeId is not null))
                return Fail<RepresentativeResponse>(ServiceError.Validation,
                    "Choose the college the current lead moves to, or remove them (not both).");
            if (request.FormerLeadCollegeId is not null
                && !await db.Colleges.AnyAsync(c => c.Id == request.FormerLeadCollegeId && c.UniversityId == organizationId, ct))
                return Fail<RepresentativeResponse>(ServiceError.NotFound, "College not found at this university.");
        }

        // Two saves in one transaction: the old lead steps down before the new one takes the single lead place.
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            // Held, so that the account is not archived or deleted while it becomes the lead (D130).
            await using var held = await AccountLock.TakeAsync(db, target.Email, ct);
            if (held is null || held.Account.ArchivedAt is not null)
                return Fail<RepresentativeResponse>(ServiceError.NotFound, "Representative not found at this university.");
            if (current is not null)
            {
                current.IsLead = false;
                current.CollegeId = request.FormerLeadCollegeId;
                await db.SaveChangesAsync(ct);
            }
            target.IsLead = true;
            target.CollegeId = null;
            if (!await DbErrors.TrySaveAsync(db, ct))
                return Fail<RepresentativeResponse>(ServiceError.Conflict, "Another lead was appointed at the same time. Try again.");
            // A lead who left the university: disabled (sessions end at once, D30), not deleted, so history stays.
            if (current is not null && request.RemoveFormerLead)
                await staff.SetActiveAsync(current.Email, false, admin.Email, ct);
            await tx.CommitAsync(ct);
        }

        await support.RefreshAccessAsync(target.Email, ct);
        if (current is not null)
            await support.RefreshAccessAsync(current.Email, ct);
        return (await RepresentativeAsync(target.Id, ct))!;
    }

    /// <summary>
    /// Admins, or the university's lead for its college representatives: disable or enable a representative's
    /// account. Disabling takes effect at once (D30).
    /// </summary>
    public async Task<ServiceResult<RepresentativeResponse>> SetActiveAsync(
        Viewer viewer, int organizationId, int representativeId, bool isActive, CancellationToken ct)
    {
        var representative = await db.Representatives.AsNoTracking().Include(r => r.Organization)
            .FirstOrDefaultAsync(r => r.Id == representativeId && r.OrganizationId == organizationId && r.Account.ArchivedAt == null, ct);
        if (representative is null || !CanSee(viewer, organizationId))
            return Fail<RepresentativeResponse>(ServiceError.NotFound, "Representative not found.");
        if (!viewer.IsAdmin)
        {
            if (!IsLeadOf(viewer, representative.Organization))
                return Fail<RepresentativeResponse>(ServiceError.Forbidden,
                    "Only Admins and the university's lead representative disable representatives.");
            if (representative.IsLead)
                return Fail<RepresentativeResponse>(ServiceError.Validation, "The lead cannot disable their own account.");
        }

        var (result, _) = await staff.SetActiveAsync(representative.Email, isActive, viewer.Email, ct);
        if (result == AccountChange.SelfChange)
            return Fail<RepresentativeResponse>(ServiceError.Validation, "You cannot disable your own account.");
        if (result == AccountChange.NotFound)
            return Fail<RepresentativeResponse>(ServiceError.NotFound, "Representative not found.");
        return (await RepresentativeAsync(representativeId, ct))!;
    }

    /// <summary>
    /// Adds an evaluator account (D63, D64). A company's evaluators: Admins and the company's representatives. A
    /// university's evaluators belong to a college: Admins, that college's representatives, and the lead while the
    /// college has no active representative.
    /// </summary>
    public async Task<ServiceResult<EvaluatorResponse>> AddEvaluatorAsync(
        Viewer viewer, int organizationId, CreateEvaluatorRequest request, CancellationToken ct)
    {
        var organization = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == organizationId, ct);
        if (organization is null || !CanSee(viewer, organizationId))
            return Fail<EvaluatorResponse>(ServiceError.NotFound, "Organization not found.");

        int? collegeId = null;
        if (organization.Type == OrganizationType.Company)
        {
            if (request.CollegeId is not null)
                return Fail<EvaluatorResponse>(ServiceError.Validation, "A company's evaluators have no college.");
        }
        else
        {
            collegeId = request.CollegeId ?? (viewer.IsAdmin ? null : viewer.CollegeId);
            if (collegeId is null)
                return Fail<EvaluatorResponse>(ServiceError.Validation, "Choose the evaluator's college.");
            if (!await db.Colleges.AnyAsync(c => c.Id == collegeId && c.UniversityId == organizationId, ct))
                return Fail<EvaluatorResponse>(ServiceError.NotFound, "College not found at this university.");
        }
        var denied = await CheckEvaluatorManagerAsync(viewer, organization, collegeId, ct);
        if (denied is not null)
            return Fail<EvaluatorResponse>(denied.Value.Error, denied.Value.Message);

        var name = NameText.Clean(request.Name);
        if (name.Length == 0)
            return Fail<EvaluatorResponse>(ServiceError.Validation, "Enter the evaluator's name.");
        string email;
        try { email = EmailNormalizer.Normalize(request.Email); }
        catch (ArgumentException) { return Fail<EvaluatorResponse>(ServiceError.Validation, "Enter a valid email."); }
        if (await db.Accounts.AnyAsync(a => a.Email == email, ct))
            return Fail<EvaluatorResponse>(ServiceError.Conflict, "This email is already registered.");

        db.Accounts.Add(new Account { Email = email, PasswordHash = passwords.Hash(request.Password), Role = AccountRole.Evaluator });
        var evaluator = new Evaluator { OrganizationId = organizationId, Email = email, Name = name, CollegeId = collegeId };
        db.Evaluators.Add(evaluator);
        // A parallel request may have taken the email first.
        if (!await DbErrors.TrySaveAsync(db, ct))
            return Fail<EvaluatorResponse>(ServiceError.Conflict, "This email is already registered.");
        return (await EvaluatorAsync(evaluator.Id, ct))!;
    }

    /// <summary>The evaluator's managers (see <see cref="AddEvaluatorAsync"/>) and Admins rename an evaluator (D64).</summary>
    public async Task<ServiceResult<EvaluatorResponse>> RenameEvaluatorAsync(
        Viewer viewer, int organizationId, int evaluatorId, RenameEvaluatorRequest request, CancellationToken ct)
    {
        var evaluator = await db.Evaluators.Include(e => e.Organization)
            .FirstOrDefaultAsync(e => e.Id == evaluatorId && e.OrganizationId == organizationId && e.Account.ArchivedAt == null, ct);
        if (evaluator is null || !CanSee(viewer, organizationId))
            return Fail<EvaluatorResponse>(ServiceError.NotFound, "Evaluator not found.");
        var denied = await CheckEvaluatorManagerAsync(viewer, evaluator.Organization, evaluator.CollegeId, ct);
        if (denied is not null)
            return Fail<EvaluatorResponse>(denied.Value.Error, denied.Value.Message);

        var name = NameText.Clean(request.Name);
        if (name.Length == 0)
            return Fail<EvaluatorResponse>(ServiceError.Validation, "Enter the evaluator's name.");
        evaluator.Name = name;
        await db.SaveChangesAsync(ct);
        return (await EvaluatorAsync(evaluatorId, ct))!;
    }

    /// <summary>The evaluator's managers and Admins disable or enable an evaluator (D63, D64). Disabling takes effect at once (D30).</summary>
    public async Task<ServiceResult<EvaluatorResponse>> SetEvaluatorActiveAsync(
        Viewer viewer, int organizationId, int evaluatorId, bool isActive, CancellationToken ct)
    {
        var evaluator = await db.Evaluators.AsNoTracking().Include(e => e.Organization)
            .FirstOrDefaultAsync(e => e.Id == evaluatorId && e.OrganizationId == organizationId && e.Account.ArchivedAt == null, ct);
        if (evaluator is null || !CanSee(viewer, organizationId))
            return Fail<EvaluatorResponse>(ServiceError.NotFound, "Evaluator not found.");
        var denied = await CheckEvaluatorManagerAsync(viewer, evaluator.Organization, evaluator.CollegeId, ct);
        if (denied is not null)
            return Fail<EvaluatorResponse>(denied.Value.Error, denied.Value.Message);

        var (result, _) = await staff.SetActiveAsync(evaluator.Email, isActive, viewer.Email, ct);
        if (result != AccountChange.Success)
            return Fail<EvaluatorResponse>(ServiceError.NotFound, "Evaluator not found.");
        return (await EvaluatorAsync(evaluatorId, ct))!;
    }

    /// <summary>
    /// Who manages an evaluator (D63, D64): Admins; a company's representatives for its evaluators; for a university,
    /// the college's representatives, and the lead only while that college has no active representative.
    /// </summary>
    private async Task<(ServiceError Error, string Message)?> CheckEvaluatorManagerAsync(
        Viewer viewer, Organization organization, int? collegeId, CancellationToken ct)
    {
        if (viewer.IsAdmin)
            return null;
        if (viewer.Role != AccountRole.Representative || viewer.OrganizationId != organization.Id)
            return (ServiceError.Forbidden, "Only Admins and the organization's representatives manage evaluators.");
        if (organization.Type == OrganizationType.Company)
            return null;
        if (viewer.CollegeId is { } own)
            return own == collegeId ? null : (ServiceError.Forbidden, "College representatives manage their own college's evaluators.");
        if (viewer.IsLead && await db.Representatives.AnyAsync(r => r.CollegeId == collegeId && r.Account.IsActive, ct))
            return (ServiceError.Forbidden, "This college has its own representatives; they manage its evaluators.");
        return viewer.IsLead ? null : (ServiceError.Forbidden, "Only Admins and the organization's representatives manage evaluators.");
    }

    private Task<EvaluatorResponse?> EvaluatorAsync(int id, CancellationToken ct) =>
        db.Evaluators.AsNoTracking().Where(e => e.Id == id).Select(EvaluatorProjection).FirstOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Evaluator, EvaluatorResponse>> EvaluatorProjection =
        e => new EvaluatorResponse(e.Id, e.Email, e.Name, e.College == null ? null : new CollegeRef(e.College.Id, e.College.Name), e.Account.IsActive);

    private static bool CanSee(Viewer viewer, int organizationId) =>
        viewer.IsAdmin || (viewer.Role == AccountRole.Representative && viewer.OrganizationId == organizationId);

    private static bool IsLeadOf(Viewer viewer, Organization organization) =>
        organization.Type == OrganizationType.University
        && viewer.Role == AccountRole.Representative && viewer.IsLead && viewer.OrganizationId == organization.Id;

    private Task<RepresentativeResponse?> RepresentativeAsync(int id, CancellationToken ct) =>
        db.Representatives.AsNoTracking().Where(r => r.Id == id)
            .Select(r => new RepresentativeResponse(
                r.Id, r.Email, r.Name, r.IsLead,
                r.College == null ? null : new CollegeRef(r.College.Id, r.College.Name),
                r.Account.IsActive))
            .FirstOrDefaultAsync(ct);

    private static IQueryable<OrganizationSummaryResponse> Summaries(IQueryable<Organization> organizations) =>
        organizations.Select(o => new OrganizationSummaryResponse(
            o.Id, o.Name, o.Type, o.IsPartner, o.City, o.EmailDomain,
            o.Representatives.Count(r => r.Account.ArchivedAt == null), o.Colleges.Count, o.CreatedAt));

    private record OrganizationFields(string Name, string? City, bool IsPartner, string? EmailDomain);

    private static void Apply(Organization organization, OrganizationFields fields)
    {
        organization.Name = fields.Name;
        organization.City = fields.City;
        organization.IsPartner = fields.IsPartner;
        organization.EmailDomain = fields.EmailDomain;
    }

    private async Task<ServiceResult<OrganizationFields>> ValidateAsync(
        int? id, string? rawName, OrganizationType type, string? rawCity, bool isPartner, string? rawDomain, CancellationToken ct)
    {
        if (!Enum.IsDefined(type))
            return Fail<OrganizationFields>(ServiceError.Validation, "Choose Company or University.");
        var name = NameText.Clean(rawName);
        if (name.Length == 0)
            return Fail<OrganizationFields>(ServiceError.Validation, "Enter the organization's name.");
        var city = NameText.Clean(rawCity);
        var domain = rawDomain?.Trim().TrimStart('@').ToLowerInvariant();
        if (string.IsNullOrEmpty(domain))
            domain = null;
        if (domain is not null && !DomainPattern().IsMatch(domain))
            return Fail<OrganizationFields>(ServiceError.Validation, "Enter an email domain such as example.edu.jo.");
        if (isPartner && type != OrganizationType.University)
            return Fail<OrganizationFields>(ServiceError.Validation, "Only a university can be a partner.");
        if (isPartner && domain is null)
            return Fail<OrganizationFields>(ServiceError.Validation, "A partner university needs its email domain.");

        var lower = name.ToLower();
        if (await db.Organizations.AnyAsync(o => o.Id != id && o.Type == type && o.Name.ToLower() == lower, ct))
            return Fail<OrganizationFields>(ServiceError.Conflict, $"A {type.ToString().ToLowerInvariant()} with this name already exists.");
        // A student's email domain must point to one partner university (flow 1).
        if (isPartner && await db.Organizations.AnyAsync(o => o.Id != id && o.IsPartner && o.EmailDomain != null && o.EmailDomain.ToLower() == domain, ct))
            return Fail<OrganizationFields>(ServiceError.Conflict, "Another partner university uses this email domain.");

        return new OrganizationFields(name, city.Length == 0 ? null : city, isPartner, domain);
    }

    [GeneratedRegex("^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+$")]
    private static partial Regex DomainPattern();

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}

/// <summary>Trims a name and turns runs of spaces into one, so "  Faculty   of IT " is stored as "Faculty of IT".</summary>
public static class NameText
{
    public static string Clean(string? text) =>
        string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
