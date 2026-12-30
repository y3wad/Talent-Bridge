using System.Globalization;
using System.Net;
using backend.Common;
using backend.Data;
using backend.Email;
using backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Auth;

/// <summary>
/// Confirms that an email address belongs to the person who wants to register or apply (D100): sends a code to it, and
/// gives a signed proof for the right code. Nobody gets an account or sends an ID application without that proof.
/// The codes themselves, with their limits, are also those of a forgotten password (D103, <see cref="PasswordResetService"/>)
/// and of a lost phone (D108, <see cref="TwoFactorResetService"/>).
/// </summary>
public class EmailCodeService(
    AppDbContext db, IEmailSender sender, EmailProofs proofs, EmailCodeLimiter limiter,
    IOptions<EmailCodeOptions> options, IOptions<EmailOptions> emailOptions, TimeProvider time, ILogger<EmailCodeService> logger)
{
    /// <summary>How long an attempt is kept. The daily limits are counted from the rows, so it is their window too.</summary>
    public static readonly TimeSpan Keep = EmailsOfTheDay.Window;

    private readonly EmailCodeOptions _o = options.Value;
    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<ServiceResult<EmailCodeResponse>> SendAsync(EmailCodeRequest request, IPAddress? address, CancellationToken ct)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        if (await RefusalAsync(email, request.UniversityId, ct) is { } refusal)
            return refusal;
        if (!sender.CanSendTo(email))
            return Fail<EmailCodeResponse>(ServiceError.Unavailable, "Registration is not possible yet: this site cannot send emails.");
        return await SendCodeAsync(email, EmailCodePurpose.Registration, (code, minutes) => EmailTexts.Code(email, code, minutes, request.Language), address, ct);
    }

    /// <summary>Makes a code within the limits and sends it. The caller has checked that emails can be sent to the address.</summary>
    internal async Task<ServiceResult<EmailCodeResponse>> SendCodeAsync(
        string email, EmailCodePurpose purpose, Func<string, int, EmailMessage> text, IPAddress? address, CancellationToken ct)
    {
        var code = EmailProofs.NewCode();
        var (attempt, limit) = await ReserveAsync(email, code, purpose, sendsEmail: true, address, ct);
        if (attempt is null)
            return limit!;

        try
        {
            await sender.SendAsync(text(code, _o.LifetimeMinutes));
        }
        catch (EmailNotSentException ex)
        {
            logger.LogWarning(ex, "An email with a code was not sent (may have arrived all the same: {MaybeSent}).", ex.MaybeSent);
            // What certainly did not go out does not count, so the visitor can try again at once.
            if (!ex.MaybeSent)
            {
                await db.EmailConfirmations.Where(c => c.Id == attempt.Id).ExecuteDeleteAsync(CancellationToken.None);
                limiter.Release(address);
            }
            return Fail<EmailCodeResponse>(ServiceError.Unavailable, "We could not send the email. Check the address and try again.");
        }

        // Only now: when the new email could not be sent, the last code still works.
        await CancelOlderAsync(attempt, CancellationToken.None);
        return AnswerFor(attempt);
    }

    /// <summary>What the browser gets for an attempt.</summary>
    internal EmailCodeResponse AnswerFor(EmailConfirmation attempt) =>
        new(attempt.Id, attempt.Email, attempt.ExpiresAt, attempt.CreatedAt.AddSeconds(Math.Max(0, _o.SecondsBetweenCodes)));

    /// <summary>A newer code for the same address and purpose takes the place of the ones before it.</summary>
    internal Task CancelOlderAsync(EmailConfirmation attempt, CancellationToken ct) => db.EmailConfirmations
        .Where(c => c.Email == attempt.Email && c.Purpose == attempt.Purpose && c.Id != attempt.Id && c.CreatedAt <= attempt.CreatedAt
            && c.ConfirmedAt == null && c.CancelledAt == null)
        .ExecuteUpdateAsync(s => s.SetProperty(c => c.CancelledAt, Now), ct);

    public async Task<ServiceResult<EmailProofResponse>> ConfirmAsync(Guid attemptId, string code, CancellationToken ct)
    {
        var (attempt, refusal) = await CheckAsync(attemptId, EmailCodePurpose.Registration, code, ct);
        refusal ??= await UseAsync(attempt!, ct);
        if (refusal is { } no)
            return Fail<EmailProofResponse>(no.Error, no.Message);
        var (token, expiresAt) = proofs.Create(attempt!.Email);
        return new EmailProofResponse(token, attempt.Email, expiresAt);
    }

    /// <summary>
    /// Counts a try and compares the code. Returns the attempt when it is the right one, which still has to be used with
    /// <see cref="UseAsync"/>, or why it is refused. An attempt for another purpose is one that does not exist.
    /// </summary>
    internal async Task<(EmailConfirmation? Attempt, (ServiceError Error, string Message)? Refusal)> CheckAsync(
        Guid attemptId, EmailCodePurpose purpose, string code, CancellationToken ct)
    {
        var now = Now;
        var tries = Math.Max(1, _o.WrongTries);
        // Counted before the code is looked at, in one statement: requests at the same moment get no extra tries.
        var counted = await db.EmailConfirmations
            .Where(c => c.Id == attemptId && c.Purpose == purpose && c.ConfirmedAt == null && c.CancelledAt == null && c.ExpiresAt > now && c.Tries < tries)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Tries, c => c.Tries + 1), ct);
        var attempt = await db.EmailConfirmations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == attemptId && c.Purpose == purpose, ct);
        if (attempt is null)
            return (null, (ServiceError.NotFound, NoLongerWorks));
        if (counted == 0)
            return (null, Refuse(attempt, now));
        if (!proofs.IsCode(attempt, DigitsOf(code)))
            return (null, attempt.Tries >= tries ? Refuse(attempt, now) : (ServiceError.Validation, "The code is not correct. Check it and try again."));
        return (attempt, null);
    }

    /// <summary>Uses the code up. Refused when it was used, or a newer one was sent, at the same moment.</summary>
    internal async Task<(ServiceError Error, string Message)?> UseAsync(EmailConfirmation attempt, CancellationToken ct)
    {
        var now = Now;
        var used = await db.EmailConfirmations
            .Where(c => c.Id == attempt.Id && c.ConfirmedAt == null && c.CancelledAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ConfirmedAt, now), ct);
        return used > 0 ? null : Refuse(await db.EmailConfirmations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == attempt.Id, ct) ?? attempt, now);
    }

    internal const string NoLongerWorks = "This code no longer works. Ask for a new one.";

    private static (ServiceError, string) Refuse(EmailConfirmation attempt, DateTime now) => (ServiceError.Validation,
        attempt.ConfirmedAt is not null ? "This code was already used. Ask for a new one."
        : attempt.CancelledAt is not null ? "A newer code was sent. Use the one in the newest email."
        : attempt.ExpiresAt <= now ? "This code has expired. Ask for a new one."
        : "Too many wrong codes. Ask for a new one.");

    /// <summary>What registration and the ID application would refuse anyway for this address, before an email goes out.</summary>
    private async Task<ServiceResult<EmailCodeResponse>?> RefusalAsync(string email, int? universityId, CancellationToken ct)
    {
        Organization? university = null;
        if (universityId is not null)
        {
            university = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == universityId && o.Type == OrganizationType.University, ct);
            if (university is null)
                return Fail<EmailCodeResponse>(ServiceError.Validation, RegistrationProblems.UniversityNotFound);
        }
        var domain = email[(email.LastIndexOf('@') + 1)..];
        if (university is { IsPartner: true })
        {
            if (!string.Equals(domain, university.EmailDomain?.Trim(), StringComparison.OrdinalIgnoreCase))
                return Fail<EmailCodeResponse>(ServiceError.Validation, RegistrationProblems.UniversityEmailNeeded);
        }
        else if (await db.Organizations.AnyAsync(o => o.IsPartner && o.EmailDomain != null && o.EmailDomain.ToLower() == domain, ct))
            return Fail<EmailCodeResponse>(ServiceError.Validation, RegistrationProblems.PartnerEmail);

        if (await db.Accounts.AnyAsync(a => a.Email == email, ct))
            return Fail<EmailCodeResponse>(ServiceError.Conflict, RegistrationProblems.EmailTaken);
        if (await db.StudentVerifications.AnyAsync(v => v.Email == email && v.Status == VerificationStatus.Pending, ct))
            return Fail<EmailCodeResponse>(ServiceError.Conflict, RegistrationProblems.ApplicationPending);
        return null; // a rejected applicant may try again
    }

    /// <summary>
    /// Checks every limit and takes a place in them for this code, before anything is sent. When no email will go out
    /// (<paramref name="sendsEmail"/>, D103), the attempt has a code that nobody can know, and leaves the day's total alone.
    /// </summary>
    internal async Task<(EmailConfirmation? Attempt, ServiceResult<EmailCodeResponse>? Limit)> ReserveAsync(
        string email, string code, EmailCodePurpose purpose, bool sendsEmail, IPAddress? address, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await EmailsOfTheDay.LockAsync(db, ct);

        var now = Now;
        var since = now - Keep;
        var own = await db.EmailConfirmations.Where(c => c.Email == email && c.CreatedAt > since)
            .OrderBy(c => c.CreatedAt).Select(c => c.CreatedAt).ToListAsync(ct);
        if (own.Count > 0 && own[^1].AddSeconds(_o.SecondsBetweenCodes) is var next && next > now)
            return (null, TooMany("A code was just sent to this address.", next - now));
        if ((Wait(own, _o.PerEmailPerDay, Keep, now) ?? Wait(own, _o.PerEmailPerHour, TimeSpan.FromHours(1), now)) is { } emailWait)
            return (null, TooMany("Too many codes for this email address.", emailWait));
        if (limiter.AddressBlocked(address) is { } addressWait)
            return (null, TooMany("Too many codes requested from this network.", addressWait));

        var total = Math.Max(1, _o.DailyTotal);
        var counts = EmailsOfTheDay.Counts(email, emailOptions.Value);
        var sent = await EmailsOfTheDay.SentAfter(db, since, emailOptions.Value).CountAsync(ct);
        if (counts && sent >= total)
        {
            limiter.WarnAboutTotal(sent, total);
            var frees = await EmailsOfTheDay.SentAfter(db, since, emailOptions.Value).OrderBy(sentAt => sentAt).Skip(sent - total).FirstAsync(ct);
            return (null, TooMany("The site has sent all the emails it can send today.", frees + Keep - now));
        }

        var attempt = new EmailConfirmation
        {
            Id = new Guid(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)),
            Email = email,
            Purpose = purpose,
            SendsEmail = sendsEmail,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(Math.Max(1, _o.LifetimeMinutes))
        };
        attempt.CodeHash = proofs.HashCode(attempt.Id, code);
        db.EmailConfirmations.Add(attempt);
        await db.SaveChangesAsync(ct);
        limiter.Take(address); // still inside the lock, so two requests cannot take the last place
        await transaction.CommitAsync(ct);
        if (sendsEmail && counts && sent + 1 >= Math.Ceiling(total * 0.8))
            limiter.WarnAboutTotal(sent + 1, total);
        return (attempt, null);
    }

    /// <summary>How long until fewer than <paramref name="limit"/> of these (oldest first) lie in the window; null when it is so now.</summary>
    private static TimeSpan? Wait(List<DateTime> sent, int limit, TimeSpan window, DateTime now)
    {
        limit = Math.Max(1, limit);
        if (sent.Count < limit)
            return null;
        var wait = sent[^limit] + window - now;
        return wait > TimeSpan.Zero ? wait : null;
    }

    /// <summary>The digits of what was typed, also from an Arabic keyboard (٠ to ٩); spaces and dashes are left out.</summary>
    private static string DigitsOf(string typed) => string.Concat(typed
        .Where(c => !char.IsWhiteSpace(c) && c != '-')
        .Select(c => CharUnicodeInfo.GetDecimalDigitValue(c) is >= 0 and var digit ? digit.ToString(CultureInfo.InvariantCulture) : c.ToString()));

    private static ServiceResult<EmailCodeResponse> TooMany(string reason, TimeSpan wait) =>
        new(default, ServiceError.TooManyRequests, $"{reason} {RateLimitAnswers.TryAgainIn(wait)}", wait);

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);

    /// <summary>Deletes the attempts older than <see cref="Keep"/>. Returns how many.</summary>
    public static Task<int> DeleteOldAsync(AppDbContext db, DateTime now, CancellationToken ct) =>
        db.EmailConfirmations.Where(c => c.CreatedAt <= now - Keep).ExecuteDeleteAsync(ct);
}

/// <summary>
/// The part of the limits that is not in the database: codes a day per IP address, in a bounded in-memory store like the
/// other limits per address (D82), and when the last warning about the daily total was logged.
/// </summary>
public sealed class EmailCodeLimiter(
    IOptions<EmailCodeOptions> options, IOptions<AuthRateLimitOptions> limits, TimeProvider time, ILogger<EmailCodeLimiter> logger)
{
    private readonly RateLimitCounterStore _perAddress = new(TimeSpan.FromDays(1), limits.Value.MaxTrackedKeys, time);
    private readonly IReadOnlyList<IPNetwork> _trusted = limits.Value.ParseTrustedNetworks();
    private readonly Lock _lock = new();
    private DateTimeOffset? _warnedAt;

    public TimeSpan? AddressBlocked(IPAddress? address)
    {
        var limit = address is not null && _trusted.Any(n => n.Contains(address)) ? options.Value.PerTrustedIpPerDay : options.Value.PerIpPerDay;
        var (count, wait) = _perAddress.Peek(Key(address));
        return count >= Math.Max(1, limit) ? wait : null;
    }

    public void Take(IPAddress? address) => _perAddress.Increment(Key(address));

    /// <summary>Gives a place back: that email did not go out.</summary>
    public void Release(IPAddress? address) => _perAddress.Decrement(Key(address));

    /// <summary>Logged at 80% of the daily total and above it, at most once an hour.</summary>
    public void WarnAboutTotal(int sent, int total)
    {
        lock (_lock)
        {
            var now = time.GetUtcNow();
            if (_warnedAt is { } last && now - last < TimeSpan.FromHours(1))
                return;
            _warnedAt = now;
        }
        logger.LogWarning("{Sent} of the {Total} emails allowed in 24 hours are sent (EmailCodes:DailyTotal). At {Total} nobody can register or get a password code until older ones leave the count.",
            sent, total, total);
    }

    private static string Key(IPAddress? address) => address?.ToString() ?? "unknown";
}

/// <summary>Deletes old attempts at startup and then every hour.</summary>
public sealed class EmailCodeCleanup(IServiceScopeFactory scopes, TimeProvider time, ILogger<EmailCodeCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await EmailCodeService.DeleteOldAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), time.GetUtcNow().UtcDateTime, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Old email confirmations could not be deleted; it is tried again in an hour.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
