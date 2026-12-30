using System.ComponentModel.DataAnnotations;
using backend.Challenges;
using backend.Data;
using backend.Models;
using backend.Pictures;
using backend.Organizations;
using backend.Support;
using Microsoft.EntityFrameworkCore;
using OrganizationRef = backend.Support.OrganizationRef; // with its type

namespace backend.Auth;

public record CreateStaffRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, NewPassword, MaxLength(PasswordRules.MaxLength)] string Password,
    [Required, MaxLength(200)] string Name,
    [Required, MaxLength(100)] string JobTitle);

/// <summary>Change an Admin's name and job title (D107). The email is the account's key and stays.</summary>
public record UpdateStaffRequest(
    [Required, MaxLength(200)] string Name,
    [Required, MaxLength(100)] string JobTitle);

public record StaffResponse(int Id, string Email, string Name, string JobTitle, bool IsActive, DateTime CreatedAt) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(Email);
}

public record AccountStatusResponse(string Email, string Role, bool IsActive, bool IsArchived)
{
    public static AccountStatusResponse Of(Account account) => new(account.Email, account.Role.ToString(), account.IsActive, account.ArchivedAt is not null);
}

/// <summary>
/// One account in the Admin's list (D106). <c>Organization</c> is null for an Admin; <c>LastSignInAt</c> is null when no sign-in
/// is known. <c>HasPictures</c>: it has a photo or a background that an Admin can look at and remove (D124). <c>ArchivedAt</c>:
/// since when it is archived (D130), or null.
/// </summary>
public record AccountSummaryResponse(
    string Email,
    string Role,
    string Name,
    OrganizationRef? Organization,
    bool IsActive,
    bool TwoFactorEnabled,
    DateTime CreatedAt,
    DateTime? LastSignInAt,
    bool HasPictures,
    DateTime? ArchivedAt) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(Email);
}

/// <summary>
/// The filters of the list of all accounts. <c>Active</c>: true or false for one kind only, left out for both. <c>Archived</c>:
/// true for the archived accounts only; otherwise none of them is in the list (D130).
/// </summary>
public record AccountListQuery(
    [MaxLength(256)] string? Search = null,
    AccountRole? Role = null,
    int? OrganizationId = null,
    bool? Active = null,
    bool Archived = false,
    int Page = 1,
    int PageSize = AccountListQuery.MaxPageSize)
{
    public const int MaxPageSize = 50;
}

public enum AccountChange { Success, NotFound, Conflict, SelfChange, Archived, LastAdmin, UniversityLead }

/// <summary>Admin tools: staff profiles (UC40), the list of all accounts (D106) and disabling or enabling any of them (UC39).</summary>
public class StaffService(AppDbContext db, PasswordService passwords, AuthService auth, SupportService support)
{
    /// <summary>Every account, the newest first (D106), without the archived ones unless they are asked for. The search looks in names and email addresses.</summary>
    public async Task<PagedResponse<AccountSummaryResponse>> ListAccountsAsync(AccountListQuery query, CancellationToken ct)
    {
        var accounts = db.Accounts.AsNoTracking().Where(a => a.DeletedAt == null && a.ArchivedAt != null == query.Archived);
        if (query.Role is { } role)
            accounts = accounts.Where(a => a.Role == role);
        if (query.Active is { } active)
            accounts = accounts.Where(a => a.IsActive == active);
        if (query.OrganizationId is { } organization)
            accounts = accounts.Where(a => a.Student!.OrganizationId == organization
                || a.Representative!.OrganizationId == organization || a.Evaluator!.OrganizationId == organization);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = "%" + query.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            accounts = accounts.Where(a => EF.Functions.ILike(a.Email, pattern, "\\")
                || EF.Functions.ILike(a.Student!.FullName, pattern, "\\") || EF.Functions.ILike(a.Representative!.Name, pattern, "\\")
                || EF.Functions.ILike(a.Evaluator!.Name, pattern, "\\") || EF.Functions.ILike(a.Admin!.Name, pattern, "\\"));
        }

        var (page, pageSize) = (Math.Clamp(query.Page, 1, 100_000), Math.Clamp(query.PageSize, 1, AccountListQuery.MaxPageSize));
        var items = await accounts
            .OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Email)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new
            {
                a.Email,
                a.Role,
                Name = a.Student!.FullName ?? a.Representative!.Name ?? a.Evaluator!.Name ?? a.Admin!.Name,
                Organization = a.Student != null ? a.Student.University
                    : a.Representative != null ? a.Representative.Organization
                    : a.Evaluator != null ? a.Evaluator.Organization : null,
                a.IsActive,
                a.TwoFactorEnabledAt,
                a.CreatedAt,
                a.LastSignInAt,
                a.ArchivedAt,
                HasPictures = db.AccountPictures.Any(p => p.AccountEmail == a.Email)
            })
            .ToListAsync(ct);
        return new PagedResponse<AccountSummaryResponse>(
            items.Select(a => new AccountSummaryResponse(
                a.Email, a.Role.ToString(), a.Name ?? a.Email,
                a.Organization is { } o ? new OrganizationRef(o.Id, o.Name, o.Type) : null,
                a.IsActive, a.TwoFactorEnabledAt is not null, a.CreatedAt, a.LastSignInAt, a.HasPictures, a.ArchivedAt)).ToList(),
            await accounts.CountAsync(ct), page, pageSize);
    }

    public async Task<List<StaffResponse>> ListStaffAsync(CancellationToken ct) =>
        await db.Admins.AsNoTracking()
            .Where(a => a.Account.ArchivedAt == null)
            .OrderBy(a => a.Name)
            .Select(a => new StaffResponse(a.Id, a.Email, a.Name, a.JobTitle, a.Account.IsActive, a.Account.CreatedAt))
            .ToListAsync(ct);

    public async Task<(AccountChange Result, StaffResponse? Staff)> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        if (await db.Accounts.AnyAsync(a => a.Email == email, ct))
            return (AccountChange.Conflict, null);

        var account = new Account { Email = email, PasswordHash = passwords.Hash(request.Password), Role = AccountRole.Admin };
        var admin = new Admin { Email = email, Name = NameText.Clean(request.Name), JobTitle = NameText.Clean(request.JobTitle) };
        db.Accounts.Add(account);
        db.Admins.Add(admin);
        await db.SaveChangesAsync(ct);
        return (AccountChange.Success, new StaffResponse(admin.Id, email, admin.Name, admin.JobTitle, account.IsActive, account.CreatedAt));
    }

    /// <summary>Changes the name and job title of any Admin, the own ones included (D107). Null when there is no such Admin.</summary>
    public async Task<StaffResponse?> UpdateStaffAsync(int id, UpdateStaffRequest request, CancellationToken ct)
    {
        var admin = await db.Admins.Include(a => a.Account).FirstOrDefaultAsync(a => a.Id == id && a.Account.ArchivedAt == null, ct);
        if (admin is null)
            return null;
        (admin.Name, admin.JobTitle) = (NameText.Clean(request.Name), NameText.Clean(request.JobTitle));
        await db.SaveChangesAsync(ct);
        return new StaffResponse(admin.Id, admin.Email, admin.Name, admin.JobTitle, admin.Account.IsActive, admin.Account.CreatedAt);
    }

    /// <summary>
    /// Disables or enables an account. Disabling revokes its refresh tokens, and its access tokens stop
    /// working on the next request because every request checks IsActive. An archived account is restored instead (D130), and
    /// the last Admin stays.
    /// </summary>
    public async Task<(AccountChange Result, AccountStatusResponse? Account)> SetActiveAsync(
        string email, bool isActive, string currentAdminEmail, CancellationToken ct)
    {
        string normalized;
        try { normalized = EmailNormalizer.Normalize(email); }
        catch (ArgumentException) { return (AccountChange.NotFound, null); }

        if (normalized == EmailNormalizer.Normalize(currentAdminEmail))
            return (AccountChange.SelfChange, null);

        Account account;
        bool changed;
        // Appointing a new lead disables the old one inside its own transaction.
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        if (!isActive && !await AccountArchiveService.OtherAdminStaysAsync(db, normalized, ct))
            return (AccountChange.LastAdmin, null);
        // The account's row is held, so no sign-in or refresh passes the change (D94).
        await using (var locked = await AccountLock.TakeAsync(db, normalized, ct))
        {
            if (locked is null || locked.Account.DeletedAt is not null)
                return (AccountChange.NotFound, null);
            account = locked.Account;
            if (account.ArchivedAt is not null)
                return (AccountChange.Archived, null);
            changed = account.IsActive != isActive;
            if (changed)
            {
                account.IsActive = isActive;
                if (!isActive)
                    await auth.RevokeAllAsync(locked, ct);
                await db.SaveChangesAsync(ct);
            }
        }
        if (transaction is not null)
            await transaction.CommitAsync(ct);
        // Live support connections leave or rejoin their groups at once (D55).
        if (changed)
            await support.RefreshAccessAsync(normalized, ct);
        return (AccountChange.Success, AccountStatusResponse.Of(account));
    }
}
