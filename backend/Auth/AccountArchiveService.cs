using backend.Data;
using backend.Models;
using backend.Pictures;
using backend.Storage;
using backend.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace backend.Auth;

/// <summary>
/// The two ways in which an Admin closes an account (D130).
/// - Archive: nobody signs in with it and no list shows it. Everything is kept, and an Admin can restore it.
/// - Delete, when the person asks for it: what the site stores about the person is removed. Work shared with others stays,
///   with the name; the row it hangs on keeps a random address in place of the email. Without shared work nothing stays.
/// Never for the Admin's own account, the last Admin, or the lead of a university.
/// </summary>
public class AccountArchiveService(
    AppDbContext db, AuthService auth, SupportService support, PictureFiles pictures, IFileStorage files, ILogger<AccountArchiveService> logger)
{
    public Task<(AccountChange Result, AccountStatusResponse? Account)> ArchiveAsync(string email, string admin, CancellationToken ct) =>
        CloseAsync(email, admin, async locked =>
        {
            var account = locked.Account;
            if (account.ArchivedAt is not null)
                return;
            (account.IsActive, account.ArchivedAt) = (false, DateTime.UtcNow);
            await auth.RevokeAllAsync(locked, ct);
            await db.SaveChangesAsync(ct);
        }, ct);

    /// <summary>Back in the lists, and its owner signs in with the same password as before, also when it was disabled earlier.</summary>
    public async Task<(AccountChange Result, AccountStatusResponse? Account)> RestoreAsync(string email, CancellationToken ct)
    {
        if (EmailNormalizer.TryNormalize(email) is not { } address)
            return (AccountChange.NotFound, null);
        AccountStatusResponse answer;
        await using (var locked = await AccountLock.TakeAsync(db, address, ct))
        {
            if (locked is null || locked.Account.DeletedAt is not null)
                return (AccountChange.NotFound, null);
            if (locked.Account.ArchivedAt is not null)
            {
                (locked.Account.IsActive, locked.Account.ArchivedAt) = (true, null);
                await db.SaveChangesAsync(ct);
                await locked.CommitAsync(ct);
            }
            answer = AccountStatusResponse.Of(locked.Account);
        }
        await support.RefreshAccessAsync(address, ct);
        return (AccountChange.Success, answer);
    }

    public async Task<AccountChange> DeleteAsync(string email, string admin, CancellationToken ct)
    {
        List<string> photos = [];
        var (result, _) = await CloseAsync(email, admin, async locked =>
        {
            var account = locked.Account;
            var address = account.Email;
            if (account.Role == AccountRole.Student)
            {
                await LeaveTeamsAsync(address, ct);
                await RemoveStudentDataAsync(address, ct);
            }
            photos = await RemovePersonalDataAsync(address, ct);
            var replacement = Account.NewDeletedAddress();
            await LetGoOfWorkAsync(address, replacement, ct);
            if (!await TryRemoveRowsAsync(address, ct))
                await KeepOnlyNameAsync(address, replacement, ct);
            logger.LogWarning("An account with the role {Role} was deleted permanently by Admin {AdminRef}.", account.Role, AuthAttemptLimiter.AccountRef(admin));
        }, ct);
        // What the database no longer names is unused: the clean-up of pictures finds a file that could not be deleted now.
        foreach (var name in photos)
            pictures.Delete(name);
        return result;
    }

    // ---------- the rules, for both ----------

    private async Task<(AccountChange Result, AccountStatusResponse? Account)> CloseAsync(
        string email, string admin, Func<AccountLock, Task> close, CancellationToken ct)
    {
        if (EmailNormalizer.TryNormalize(email) is not { } address)
            return (AccountChange.NotFound, null);
        if (address == EmailNormalizer.Normalize(admin))
            return (AccountChange.SelfChange, null);

        AccountStatusResponse answer;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            if (!await OtherAdminStaysAsync(db, address, ct))
                return (AccountChange.LastAdmin, null);
            await using var locked = await AccountLock.TakeAsync(db, address, ct);
            if (locked is null || locked.Account.DeletedAt is not null)
                return (AccountChange.NotFound, null);
            if (await db.Representatives.AnyAsync(r => r.Email == address && r.IsLead, ct))
                return (AccountChange.UniversityLead, null);
            await close(locked);
            answer = AccountStatusResponse.Of(locked.Account);
            await transaction.CommitAsync(ct);
        }
        // Live support connections leave their groups at once (D55).
        await support.RefreshAccessAsync(address, ct);
        return (AccountChange.Success, answer);
    }

    /// <summary>
    /// False when no Admin could sign in without this account. The rows of all active Admins are held until the end of the
    /// caller's transaction, so two Admins cannot close each other's accounts at the same moment.
    /// </summary>
    public static async Task<bool> OtherAdminStaysAsync(AppDbContext db, string email, CancellationToken ct)
    {
        if (!await db.Accounts.AnyAsync(a => a.Email == email && a.Role == AccountRole.Admin, ct))
            return true;
        var active = await db.Database
            .SqlQuery<string>($"""SELECT "Email" AS "Value" FROM "Accounts" WHERE "Role" = 'Admin' AND "IsActive" ORDER BY "Email" FOR UPDATE""")
            .ToListAsync(ct);
        return active.Any(other => other != email);
    }

    // ---------- permanent deletion ----------

    /// <summary>
    /// A team without a result goes on without the person: the member who joined first leads it. The person leaves it, unless
    /// it has submitted: then the work is shared and keeps the name. A team that was only this person's is deleted.
    /// </summary>
    private async Task LeaveTeamsAsync(string email, CancellationToken ct)
    {
        // The rows are held, so that nobody joins or submits meanwhile.
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT t."Id" AS "Value" FROM "Teams" t
            WHERE EXISTS (SELECT 1 FROM "TeamMembers" m WHERE m."TeamId" = t."Id" AND m."StudentEmail" = {email}) FOR UPDATE
            """).ToListAsync(ct);
        foreach (var team in await db.Teams.Include(t => t.Members).Include(t => t.Submissions).Where(t => ids.Contains(t.Id)).ToListAsync(ct))
        {
            var submission = team.Submissions.SingleOrDefault();
            if (submission is not null && Submission.Decided.Contains(submission.Status))
                continue;
            var hasOthers = team.HandOverFrom(email);
            if (submission is not null)
                continue;
            if (hasOthers)
                team.RemoveMember(email);
            else
                db.Teams.Remove(team);
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task RemoveStudentDataAsync(string email, CancellationToken ct)
    {
        foreach (var offer in await db.JobOfferRecipients.Where(r => r.StudentEmail == email && r.Status == JobOfferStatus.Pending).ToListAsync(ct))
            offer.MarkWithdrawn(); // nobody can answer it any more
        await db.SaveChangesAsync(ct);
        await db.TeamInvitations.Where(i => i.StudentEmail == email).ExecuteDeleteAsync(ct);
        await db.MajorTransfers.Where(t => t.StudentEmail == email).ExecuteDeleteAsync(ct);
        await db.StudentSkills.Where(s => s.StudentEmail == email).ExecuteDeleteAsync(ct);
    }

    /// <summary>Everything that belongs to the person alone, for every role. Returns the pictures whose files are to be deleted.</summary>
    private async Task<List<string>> RemovePersonalDataAsync(string email, CancellationToken ct)
    {
        // The ID images go first: when one cannot be deleted, nothing is, and the Admin sees that it failed.
        var proofs = await db.StudentVerifications.Where(v => v.Email == email && v.ProofReference != null && v.ProofDeletedAt == null)
            .Select(v => v.ProofReference!).ToListAsync(ct);
        foreach (var proof in proofs)
            await files.DeleteAsync(proof, ct);
        await db.StudentVerifications.Where(v => v.Email == email).ExecuteDeleteAsync(ct);

        var photos = await db.AccountPictures.Where(p => p.AccountEmail == email).Select(p => p.Name).ToListAsync(ct);
        await db.AccountPictures.Where(p => p.AccountEmail == email).ExecuteDeleteAsync(ct);
        await db.Notifications.Where(n => n.AccountEmail == email).ExecuteDeleteAsync(ct);
        await db.RefreshTokens.Where(t => t.AccountEmail == email).ExecuteDeleteAsync(ct);
        await db.TwoFactorRecoveryCodes.Where(c => c.AccountEmail == email).ExecuteDeleteAsync(ct);
        await db.TwoFactorResets.Where(r => r.AccountEmail == email).ExecuteDeleteAsync(ct);
        await db.TwoFactorEvents.Where(e => e.AccountEmail == email).ExecuteDeleteAsync(ct);
        await db.EmailConfirmations.Where(c => c.Email == email).ExecuteDeleteAsync(ct);
        await db.OutgoingEmails.Where(m => m.Email == email).ExecuteDeleteAsync(ct);
        return photos;
    }

    /// <summary>An Admin's open support conversations wait for another Admin, and the record of who reset a two-factor sign-in loses the address.</summary>
    private async Task LetGoOfWorkAsync(string email, string replacement, CancellationToken ct)
    {
        await db.SupportThreads.Where(t => t.AssignedAdmin!.Email == email && t.Status == SupportThreadStatus.Open)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.AssignedAdminId, (int?)null), ct);
        await db.TwoFactorEvents.Where(e => e.ByAdminEmail == email).ExecuteUpdateAsync(s => s.SetProperty(e => e.ByAdminEmail, replacement), ct);
    }

    /// <summary>False when somebody else's work still points to the person: then the row stays, for the name.</summary>
    private async Task<bool> TryRemoveRowsAsync(string email, CancellationToken ct)
    {
        const string before = "before_rows";
        var transaction = db.Database.CurrentTransaction!;
        await transaction.CreateSavepointAsync(before, ct);
        try
        {
            await db.Students.Where(s => s.Email == email).ExecuteDeleteAsync(ct);
            await db.Representatives.Where(r => r.Email == email).ExecuteDeleteAsync(ct);
            await db.Evaluators.Where(e => e.Email == email).ExecuteDeleteAsync(ct);
            await db.Admins.Where(a => a.Email == email).ExecuteDeleteAsync(ct);
            await db.Accounts.Where(a => a.Email == email).ExecuteDeleteAsync(ct);
            return true;
        }
        catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation)
        {
            await transaction.RollbackToSavepointAsync(before, ct);
            return false;
        }
    }

    /// <summary>The row stays with the name, the organization and the role. Every key that points to the email follows it (ON UPDATE CASCADE).</summary>
    private async Task KeepOnlyNameAsync(string email, string replacement, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        await db.Students.Where(s => s.Email == email).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.PhoneNumber, (string?)null).SetProperty(x => x.MajorId, (int?)null).SetProperty(x => x.ProfileSetupCompleted, false), ct);
        await db.Representatives.Where(r => r.Email == email).ExecuteUpdateAsync(s => s.SetProperty(x => x.CollegeId, (int?)null), ct);
        await db.Evaluators.Where(e => e.Email == email).ExecuteUpdateAsync(s => s.SetProperty(x => x.CollegeId, (int?)null), ct);
        await db.Admins.Where(a => a.Email == email).ExecuteUpdateAsync(s => s.SetProperty(x => x.JobTitle, string.Empty), ct);
        await db.Accounts.Where(a => a.Email == email).ExecuteUpdateAsync(s => s
            .SetProperty(a => a.IsActive, false).SetProperty(a => a.ArchivedAt, now).SetProperty(a => a.DeletedAt, now)
            .SetProperty(a => a.PasswordHash, string.Empty).SetProperty(a => a.LastSignInAt, (DateTime?)null).SetProperty(a => a.PasswordResetAt, (DateTime?)null)
            .SetProperty(a => a.TwoFactorSecret, (string?)null).SetProperty(a => a.TwoFactorEnabledAt, (DateTime?)null)
            .SetProperty(a => a.TwoFactorLastTimeStep, (long?)null).SetProperty(a => a.TwoFactorSuggestionDismissedAt, (DateTime?)null), ct);
        await db.Database.ExecuteSqlAsync($"""UPDATE "Accounts" SET "Email" = {replacement} WHERE "Email" = {email}""", ct); // EF does not change a key
    }
}
