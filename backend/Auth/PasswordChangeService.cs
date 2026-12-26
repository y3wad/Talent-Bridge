using backend.Data;
using Microsoft.EntityFrameworkCore;

namespace backend.Auth;

public enum PasswordChangeOutcome
{
    Success,
    SamePassword,
    CodeMissing,
    InvalidPassword,
    InvalidPasswordOrCode,
    AccountDisabled
}

public record PasswordChangeResult(PasswordChangeOutcome Outcome, TokenResponse? Tokens = null);

/// <summary>
/// Changes the password of a signed-in account (D92): the current password, and a code when two-factor authentication
/// is on. Every refresh token of the account is revoked and the caller gets a new pair, so only this session goes on.
/// </summary>
public class PasswordChangeService(
    AppDbContext db, PasswordService passwords, AuthService auth, TwoFactorService twoFactor, ILogger<PasswordChangeService> logger)
{
    public async Task<PasswordChangeResult> ChangeAsync(string email, ChangePasswordRequest request, CancellationToken ct)
    {
        // These two say nothing about the account's password, so they are answered before it is checked.
        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
            return new(PasswordChangeOutcome.SamePassword);
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null || !account.IsActive)
            return new(PasswordChangeOutcome.AccountDisabled);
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

        account.PasswordHash = passwords.Hash(request.NewPassword);
        await auth.RevokeAllAsync(account.Email, ct);
        var tokens = await auth.SignInAsync(account, ct); // one save: the hash, the revocations and the new token
        logger.LogInformation("Password changed for account {AccountRef}; its other sessions were ended.", AuthAttemptLimiter.AccountRef(account.Email));
        return new(PasswordChangeOutcome.Success, tokens);
    }
}
