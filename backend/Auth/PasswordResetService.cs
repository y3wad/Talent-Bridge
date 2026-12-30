using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using backend.Common;
using backend.Data;
using backend.Email;
using backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Auth;

/// <summary>
/// A forgotten password (D103): a code by email, then a new password. Nobody can find out here who has an account: for an
/// address without an active one the answer is the same, takes the same time, and counts in the same limits, but no email
/// goes out and no code fits. Two-factor authentication stays on.
/// </summary>
public class PasswordResetService(
    AppDbContext db, IEmailSender sender, BackgroundEmails emails, EmailCodeService codes, PasswordService passwords, AuthService auth,
    TwoFactorResetRules twoFactorResets, IOptions<EmailCodeOptions> options, TimeProvider time, ILogger<PasswordResetService> logger)
{
    private readonly EmailCodeOptions _o = options.Value;

    public async Task<ServiceResult<EmailCodeResponse>> SendAsync(PasswordResetRequest request, IPAddress? address, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        var answer = await PrepareAsync(request, address, ct);
        // Both ways do the same work, and the email goes out after the answer. What little difference is left is hidden here.
        var rest = TimeSpan.FromMilliseconds(Math.Max(0, _o.ResetAnswerMilliseconds)) - Stopwatch.GetElapsedTime(started);
        if (rest > TimeSpan.Zero)
            await Task.Delay(rest, ct);
        return answer;
    }

    private async Task<ServiceResult<EmailCodeResponse>> PrepareAsync(PasswordResetRequest request, IPAddress? address, CancellationToken ct)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        if (!sender.CanSendTo(email))
            return ServiceResult<EmailCodeResponse>.Fail(ServiceError.Unavailable, "A new password cannot be set yet: this site cannot send emails.");

        var hasAccount = await db.Accounts.AnyAsync(a => a.Email == email && a.IsActive, ct);
        // Without an account, the row holds the hash of something that is no code.
        var code = hasAccount ? EmailProofs.NewCode() : Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var (attempt, limit) = await codes.ReserveAsync(email, code, EmailCodePurpose.PasswordReset, hasAccount, address, ct);
        if (attempt is null)
            return limit!;
        await codes.CancelOlderAsync(attempt, ct);
        if (hasAccount)
            emails.Queue(EmailTexts.PasswordCode(email, code, _o.LifetimeMinutes, request.Language));
        return codes.AnswerFor(attempt);
    }

    /// <summary>Sets the new password with the right code, and ends every session of the account. Returns the account's email.</summary>
    public async Task<ServiceResult<string>> ConfirmAsync(ConfirmPasswordResetRequest request, CancellationToken ct)
    {
        var (attempt, refusal) = await codes.CheckAsync(request.AttemptId!.Value, EmailCodePurpose.PasswordReset, request.Code, ct);
        if (refusal is { } wrong)
            return ServiceResult<string>.Fail(wrong.Error, wrong.Message);
        // Only after the right code, or this would tell strangers the name. The code still works for another password.
        if (NewPassword.PersonalProblem(request.NewPassword, attempt!.Email, await db.NameOfAsync(attempt.Email, ct)) is { } personal)
            return ServiceResult<string>.Fail(ServiceError.Validation, personal);

        var newHash = passwords.Hash(request.NewPassword);
        await using var locked = await AccountLock.TakeAsync(db, attempt.Email, ct);
        if (locked is null || !locked.Account.IsActive) // disabled since the code was sent
            return ServiceResult<string>.Fail(ServiceError.Validation, EmailCodeService.NoLongerWorks);
        if (await codes.UseAsync(attempt, ct) is { } used) // together with the password: a code is not lost when that fails
            return ServiceResult<string>.Fail(used.Error, used.Message);
        locked.Account.PasswordHash = newHash;
        // D108: whoever has only the mailbox must not get past the password and the second step. A request that waits ends too.
        locked.Account.PasswordResetAt = time.GetUtcNow().UtcDateTime;
        await twoFactorResets.CancelWaitingAsync(locked.Account.Email, ct);
        await auth.RevokeAllAsync(locked, ct);
        await db.SaveChangesAsync(ct);
        await locked.CommitAsync(ct);
        logger.LogInformation("Password reset by email for account {AccountRef}; its sessions were ended.", AuthAttemptLimiter.AccountRef(attempt.Email));
        return attempt.Email;
    }
}
