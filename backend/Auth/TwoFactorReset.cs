using System.Net;
using System.Security.Cryptography;
using System.Text;
using backend.Common;
using backend.Data;
using backend.Email;
using backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace backend.Auth;

/// <summary>Who may ask for a reset of two-factor authentication by email, and the state of a request (D108).</summary>
public class TwoFactorResetRules(AppDbContext db, IOptions<TwoFactorOptions> options, TimeProvider time)
{
    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>Not Admins and Representatives, whatever the settings say: their accounts control other people's data (D86).</summary>
    public static bool MayAsk(AccountRole role) => role is AccountRole.Student or AccountRole.Evaluator;

    /// <summary>What the page that asks for the code shows; null for a role that must go to an Admin.</summary>
    public async Task<TwoFactorSelfReset?> ForAsync(Account account, CancellationToken ct)
    {
        if (!MayAsk(account.Role))
            return null;
        var takesEffectAt = await Waiting().Where(r => r.AccountEmail == account.Email).Select(r => (DateTime?)r.TakesEffectAt).FirstOrDefaultAsync(ct);
        var possibleFrom = account.PasswordResetAt + options.Value.NoResetAfterNewPassword;
        return new TwoFactorSelfReset((int)Math.Ceiling(options.Value.ResetWait.TotalMinutes), takesEffectAt, possibleFrom > Now ? possibleFrom : null);
    }

    public IQueryable<TwoFactorReset> Waiting() => db.TwoFactorResets.Where(r => r.CancelledAt == null && r.DoneAt == null);

    /// <summary>
    /// Ends the account's request, if one waits, and a code that was sent but not used yet. True when a request waited; the
    /// caller saves its record.
    /// </summary>
    public async Task<bool> CancelWaitingAsync(string email, CancellationToken ct, int? onlyThis = null)
    {
        var now = Now;
        await db.EmailConfirmations
            .Where(c => c.Email == email && c.Purpose == EmailCodePurpose.TwoFactorReset && c.ConfirmedAt == null && c.CancelledAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.CancelledAt, now), ct);
        var cancelled = await Waiting().Where(r => r.AccountEmail == email && (onlyThis == null || r.Id == onlyThis))
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.CancelledAt, now), ct);
        if (cancelled == 0)
            return false;
        db.TwoFactorEvents.Add(new TwoFactorEvent { AccountEmail = email, Kind = TwoFactorEventKind.ResetCancelled, At = now });
        return true;
    }

    /// <summary>Marks a request as done. False when it was cancelled first: the same row decides, so only one of the two can happen.</summary>
    public async Task<bool> FinishAsync(int id, CancellationToken ct)
    {
        var now = Now;
        return await Waiting().Where(r => r.Id == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.DoneAt, now), ct) == 1;
    }
}

/// <summary>
/// Two-factor authentication for a student or an evaluator who lost the phone and the recovery codes (D108): after the
/// right password and a code by email it is turned off, but only 48 hours later. A second email goes out before the
/// request is accepted, with the time and a link to cancel.
/// </summary>
public class TwoFactorResetService(
    AppDbContext db, EmailCodeService codes, IEmailSender sender, TwoFactorResetRules rules, TwoFactorService twoFactor,
    IOptions<TwoFactorOptions> options, IOptions<EmailOptions> email, TimeProvider time, ILogger<TwoFactorResetService> logger)
{
    /// <summary>How long an ended request is kept, so that its link still says what happened.</summary>
    public static readonly TimeSpan Keep = TimeSpan.FromDays(30);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>Sends the code. The password was checked just before: the caller has the token of that step.</summary>
    public async Task<ServiceResult<EmailCodeResponse>> SendCodeAsync(string account, string language, IPAddress? address, CancellationToken ct)
    {
        if (await RefusalAsync(await db.Accounts.AsNoTracking().FirstAsync(a => a.Email == account, ct), ct) is { } refusal)
            return ServiceResult<EmailCodeResponse>.Fail(ServiceError.Conflict, refusal);
        if (!sender.CanSendTo(account))
            return ServiceResult<EmailCodeResponse>.Fail(ServiceError.Unavailable, "This is not possible yet: this site cannot send emails.");
        return await codes.SendCodeAsync(account, EmailCodePurpose.TwoFactorReset,
            (code, minutes) => EmailTexts.TwoFactorResetCode(account, code, minutes, language), address, ct);
    }

    /// <summary>
    /// The right code starts the waiting time. Whoever has the attempt's id has given the right password, so no token is
    /// needed: it would run out while the owner looks for the email.
    /// </summary>
    public async Task<ServiceResult<TwoFactorResetResponse>> ConfirmAsync(ConfirmTwoFactorResetRequest request, CancellationToken ct)
    {
        var (attempt, wrong) = await codes.CheckAsync(request.AttemptId!.Value, EmailCodePurpose.TwoFactorReset, request.Code, ct);
        if (wrong is { } no)
            return Fail(no.Error, no.Message);

        await using var locked = await AccountLock.TakeAsync(db, attempt!.Email, ct);
        if (locked is null || !locked.Account.IsActive) // disabled since the code was sent
            return Fail(ServiceError.Validation, EmailCodeService.NoLongerWorks);
        if (await RefusalAsync(locked.Account, ct) is { } refusal)
            return Fail(ServiceError.Conflict, refusal);
        if (await codes.UseAsync(attempt, ct) is { } used)
            return Fail(used.Error, used.Message);

        var now = Now;
        var account = locked.Account.Email;
        var secret = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var reset = new TwoFactorReset { AccountEmail = account, RequestedAt = now, TakesEffectAt = now + options.Value.ResetWait, CancelTokenHash = Hash(secret) };
        db.TwoFactorResets.Add(reset);
        db.TwoFactorEvents.Add(new TwoFactorEvent { AccountEmail = account, Kind = TwoFactorEventKind.ResetRequested, At = now });
        // It counts in the day's emails, but no limit stops it: the code before it did count, and without it nothing starts.
        db.OutgoingEmails.Add(new OutgoingEmail
        {
            Kind = OutgoingEmailKind.TwoFactorReset, Email = account, Language = request.Language, CreatedAt = now, NextTryAt = now, SentAt = now
        });
        await db.SaveChangesAsync(ct);
        try
        {
            await sender.SendAsync(EmailTexts.TwoFactorResetAsked(account, reset.TakesEffectAt, email.Value.KeepTwoFactorAddress(secret), request.Language));
        }
        catch (EmailNotSentException ex)
        {
            // Nothing is kept, not even that the code was used: the owner would not know about the reset and could not cancel it.
            logger.LogWarning(ex, "The email about a two-factor reset was not sent (may have arrived all the same: {MaybeSent}); the request is not accepted.", ex.MaybeSent);
            return Fail(ServiceError.Unavailable, "We could not send the email that confirms this, so nothing was changed. Try again.");
        }
        await locked.CommitAsync(CancellationToken.None); // the email is out
        logger.LogWarning("A two-factor reset by email was asked for account {AccountRef}; it takes effect at {Time:u}.", AuthAttemptLimiter.AccountRef(account), reset.TakesEffectAt);
        return new TwoFactorResetResponse(reset.TakesEffectAt);
    }

    /// <summary>The button on the page behind the email's link. Pressing it again changes nothing and says the same.</summary>
    public async Task<ServiceResult<bool>> CancelAsync(string secret, CancellationToken ct)
    {
        var hash = Hash(secret);
        var reset = await db.TwoFactorResets.AsNoTracking().FirstOrDefaultAsync(r => r.CancelTokenHash == hash, ct);
        if (reset is null)
            return ServiceResult<bool>.Fail(ServiceError.NotFound, "This link no longer works.");
        if (await rules.CancelWaitingAsync(reset.AccountEmail, ct, onlyThis: reset.Id))
        {
            await db.SaveChangesAsync(ct);
            logger.LogWarning("The two-factor reset of account {AccountRef} was cancelled with the link in the email.", AuthAttemptLimiter.AccountRef(reset.AccountEmail));
        }
        else if (await db.TwoFactorResets.AnyAsync(r => r.Id == reset.Id && r.DoneAt != null, ct))
            return ServiceResult<bool>.Fail(ServiceError.Conflict, "Two-factor authentication is already turned off.");
        return true;
    }

    /// <summary>Turns two-factor authentication off where the time has come, and deletes what ended long ago. Returns how many.</summary>
    public async Task<int> FinishDueAsync(CancellationToken ct)
    {
        var now = Now;
        var finished = 0;
        foreach (var due in await rules.Waiting().Where(r => r.TakesEffectAt <= now).OrderBy(r => r.TakesEffectAt).Select(r => new { r.Id, r.AccountEmail }).ToListAsync(ct))
            try
            {
                if (await twoFactor.FinishResetByOwnerAsync(due.AccountEmail, due.Id, ct))
                    finished++;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "The two-factor reset of account {AccountRef} could not be finished; it is tried again in a minute.", AuthAttemptLimiter.AccountRef(due.AccountEmail));
                db.ChangeTracker.Clear();
            }
        var old = now - Keep;
        await db.TwoFactorResets.Where(r => r.CancelledAt <= old || r.DoneAt <= old).ExecuteDeleteAsync(ct);
        return finished;
    }

    private async Task<string?> RefusalAsync(Account account, CancellationToken ct) =>
        await rules.ForAsync(account, ct) is not { } state ? "Only an Admin can reset two-factor authentication for your role."
        : !account.TwoFactorEnabled ? "Two-factor authentication is not on for this account. Sign in again."
        : state.TakesEffectAt is not null ? "A reset of two-factor authentication was already asked for."
        : state.PossibleFrom is not null ? "You chose a new password by email a short time ago, so two-factor authentication cannot be reset by email yet."
        : null;

    private static string Hash(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    private static ServiceResult<TwoFactorResetResponse> Fail(ServiceError error, string message) => ServiceResult<TwoFactorResetResponse>.Fail(error, message);
}

/// <summary>Looks at startup and then once a minute for resets whose time has come.</summary>
public sealed class TwoFactorResetWorker(IServiceScopeFactory scopes, ILogger<TwoFactorResetWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<TwoFactorResetService>().FinishDueAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "The two-factor resets could not be looked at; it is tried again in a minute.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
