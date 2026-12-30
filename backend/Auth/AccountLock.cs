using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace backend.Auth;

/// <summary>
/// Holds an account's row (<c>SELECT … FOR UPDATE</c>) while its sessions change (D94). Everything that starts, renews
/// or ends a session takes it first (sign-in, refresh, logout, password change, disable, 2FA reset), so these run one
/// after another for one account and each sees what the one before it did. Slow or one-time work (checking a password,
/// using up a code) is done before the lock; what was checked then is compared again with <see cref="Account"/>.
/// Without <see cref="CommitAsync"/> the changes are rolled back. Inside a caller's transaction it joins that one.
/// </summary>
public sealed class AccountLock : IAsyncDisposable
{
    private readonly IDbContextTransaction? _transaction;

    private AccountLock(Account account, IDbContextTransaction? transaction)
    {
        Account = account;
        _transaction = transaction;
    }

    /// <summary>The account as it is now that the row is held.</summary>
    public Account Account { get; }

    /// <summary>Waits for the row and holds it, or returns null when no account has the email.</summary>
    public static async Task<AccountLock?> TakeAsync(AppDbContext db, string email, CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            // EF keeps the old values of an account this request has already loaded, so that one is read again.
            var loadedBefore = db.Accounts.Local.Any(a => a.Email == email);
            var account = (await db.Accounts
                .FromSqlInterpolated($"SELECT * FROM \"Accounts\" WHERE \"Email\" = {email} FOR UPDATE")
                .ToListAsync(ct)).SingleOrDefault();
            if (account is not null)
            {
                if (loadedBefore)
                    await db.Entry(account).ReloadAsync(ct);
                return new AccountLock(account, transaction);
            }
        }
        catch
        {
            if (transaction is not null)
                await transaction.DisposeAsync();
            throw;
        }
        if (transaction is not null)
            await transaction.DisposeAsync();
        return null;
    }

    /// <summary>Keeps the saved changes and lets the row go (a caller's own transaction is left to the caller).</summary>
    public Task CommitAsync(CancellationToken ct) => _transaction?.CommitAsync(ct) ?? Task.CompletedTask;

    public ValueTask DisposeAsync() => _transaction?.DisposeAsync() ?? ValueTask.CompletedTask;
}
