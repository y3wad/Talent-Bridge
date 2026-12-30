using backend.Data;
using Microsoft.EntityFrameworkCore;

namespace backend.Auth;

public enum PasswordChangeOutcome
{
    Success,
    SamePassword,
    PersonalPassword,
    CodeMissing,
    InvalidPassword,
    InvalidPasswordOrCode,
    AccountDisabled
}

public record PasswordChangeResult(PasswordChangeOutcome Outcome, TokenResponse? Tokens = null);

/// <summary>
/// Changes the password of a signed-in account (D92): the current password, and a code when two-factor authentication
/// is on. Every refresh token of the account is revoked and the caller gets a new pair, so only this session goes on.
/// The account's row is held for the change (D94): no refresh or sign-in with the old password can pass it.
/// </summary>
public class PasswordChangeService(
    AppDbContext db, PasswordService passwords, AuthService auth, TwoFactorService twoFactor, ILogger<PasswordChangeService> logger)
{
    public async Task<PasswordChangeResult> ChangeAsync(string email, ChangePasswordRequest request, CancellationToken ct)
    {
        // These three say nothing about the account's password, so they are answered before it is checked.
        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
            return new(PasswordChangeOutcome.SamePassword);
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null || !account.IsActive)
            return new(PasswordChangeOutcome.AccountDisabled);
        if (NewPassword.PersonalProblem(request.NewPassword, account.Email, await db.NameOfAsync(account.Email, ct)) is not null)
            return new(PasswordChangeOutcome.PersonalPassword);
        if (account.TwoFactorEnabled && string.IsNullOrWhiteSpace(request.Code))
            return new(PasswordChangeOutcome.CodeMissing);

        var passwordOk = passwords.Verify(account.PasswordHash, request.CurrentPassword, out _);
        if (account.TwoFactorEnabled)
        {
            // Both are checked every time, so the answer does not say which one was wrong (as for turning 2FA off).
            var codeOk = await twoFactor.UseCodeAsync(account, request.Code, ct);
            if (!passwordOk || !codeOk)
                return new(PasswordChangeOutcome.InvalidPasswordOrCode);
        }
        else if (!passwordOk)
            return new(PasswordChangeOutcome.InvalidPassword);

        var newHash = passwords.Hash(request.NewPassword);
        await using var locked = await AccountLock.TakeAsync(db, account.Email, ct);
        if (locked is null || !locked.Account.IsActive)
            return new(PasswordChangeOutcome.AccountDisabled);
        // Another change was faster: the current password sent here is now an old one.
        if (!auth.IsStillThePassword(locked.Account, account.PasswordHash, request.CurrentPassword))
            return new(account.TwoFactorEnabled ? PasswordChangeOutcome.InvalidPasswordOrCode : PasswordChangeOutcome.InvalidPassword);

        locked.Account.PasswordHash = newHash;
        await auth.RevokeAllAsync(locked, ct);
        var tokens = await auth.StartSessionAsync(locked, ct); // one save: the hash, the revocations and the new token
        logger.LogInformation("Password changed for account {AccountRef}; its other sessions were ended.", AuthAttemptLimiter.AccountRef(account.Email));
        return new(PasswordChangeOutcome.Success, tokens);
    }
}
