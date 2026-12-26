using System.ComponentModel.DataAnnotations;
using backend.Data;
using backend.Models;
using backend.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Auth;

public record CreateStaffRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(PasswordRules.MinLength), MaxLength(PasswordRules.MaxLength)] string Password,
    [Required, MaxLength(200)] string Name,
    [Required, MaxLength(100)] string JobTitle);

public record StaffResponse(int Id, string Email, string Name, string JobTitle, bool IsActive, DateTime CreatedAt);

public record AccountStatusResponse(string Email, string Role, bool IsActive);

public enum AccountChange { Success, NotFound, Conflict, SelfChange }

/// <summary>Admin tools: staff profiles (UC40) and disabling or enabling any account (UC39).</summary>
public class StaffService(AppDbContext db, PasswordService passwords, AuthService auth, SupportService support)
{
    public async Task<List<StaffResponse>> ListStaffAsync(CancellationToken ct) =>
        await db.Admins.AsNoTracking()
            .OrderBy(a => a.Name)
            .Select(a => new StaffResponse(a.Id, a.Email, a.Name, a.JobTitle, a.Account.IsActive, a.Account.CreatedAt))
            .ToListAsync(ct);

    public async Task<(AccountChange Result, StaffResponse? Staff)> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        if (await db.Accounts.AnyAsync(a => a.Email == email, ct))
            return (AccountChange.Conflict, null);

        var account = new Account { Email = email, PasswordHash = passwords.Hash(request.Password), Role = AccountRole.Admin };
        var admin = new Admin { Email = email, Name = request.Name.Trim(), JobTitle = request.JobTitle.Trim() };
        db.Accounts.Add(account);
        db.Admins.Add(admin);
        await db.SaveChangesAsync(ct);
        return (AccountChange.Success, new StaffResponse(admin.Id, email, admin.Name, admin.JobTitle, account.IsActive, account.CreatedAt));
    }

    /// <summary>
    /// Disables or enables an account. Disabling revokes its refresh tokens, and its access tokens stop
    /// working on the next request because every request checks IsActive.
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
        // The account's row is held, so no sign-in or refresh passes the change (D94).
        await using (var locked = await AccountLock.TakeAsync(db, normalized, ct))
        {
            if (locked is null)
                return (AccountChange.NotFound, null);
            account = locked.Account;
            changed = account.IsActive != isActive;
            if (changed)
            {
                account.IsActive = isActive;
                if (!isActive)
                    await auth.RevokeAllAsync(locked, ct);
                await db.SaveChangesAsync(ct);
                await locked.CommitAsync(ct);
            }
        }
        // Live support connections leave or rejoin their groups at once (D55).
        if (changed)
            await support.RefreshAccessAsync(normalized, ct);
        return (AccountChange.Success, new AccountStatusResponse(account.Email, account.Role.ToString(), account.IsActive));
    }
}
