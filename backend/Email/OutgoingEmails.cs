using backend.Auth;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Email;

/// <summary>Every email of the last 24 hours counts in one total, whatever it is about (D100, D104).</summary>
public static class EmailsOfTheDay
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    // One number for the whole site: whoever holds it counts the emails and adds one, so the limits are exact.
    private const long CountingLock = 0x5442_4D41_494C;

    /// <summary>Until the end of the transaction, nobody else counts or adds an email.</summary>
    public static Task LockAsync(AppDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CountingLock})", ct);

    /// <summary>
    /// When each of them went out, codes and others together. What a test site keeps in its folder is left out (D122):
    /// it never reaches the mail service, whose limit this is.
    /// </summary>
    public static IQueryable<DateTime> SentAfter(AppDbContext db, DateTime since, EmailOptions options)
    {
        var all = !options.KeepsTestEmails;
        return db.EmailConfirmations.Where(c => c.SendsEmail && c.CreatedAt > since && (all || !c.Email.EndsWith(EmailOptions.TestEnding))).Select(c => c.CreatedAt)
            .Concat(db.OutgoingEmails.Where(e => e.SentAt > since && (all || !e.Email.EndsWith(EmailOptions.TestEnding))).Select(e => e.SentAt!.Value));
    }

    /// <summary>Whether an email to this address (in its stored form) takes a place in the day's total.</summary>
    public static bool Counts(string email, EmailOptions options) => !options.KeepsTestEmails || !email.EndsWith(EmailOptions.TestEnding, StringComparison.Ordinal);
}

/// <summary>
/// Sends the emails that can wait (D104): the oldest first, only while the day's emails leave enough for codes, however
/// many applications are decided in one day. What does not go out within 7 days is dropped; the applicant sees the
/// result after signing in in any case.
/// </summary>
public class OutgoingEmailService(
    AppDbContext db, IEmailSender sender, IOptions<EmailOptions> email, IOptions<EmailCodeOptions> codes, TimeProvider time, ILogger<OutgoingEmailService> logger)
{
    public static readonly TimeSpan WaitsAtMost = TimeSpan.FromDays(7);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>Returns how many went out.</summary>
    public async Task<int> SendWaitingAsync(CancellationToken ct)
    {
        await DeleteOldAsync(ct);
        var sent = 0;
        while (await TakeNextAsync(ct) is { } next)
        {
            try
            {
                await sender.SendAsync(EmailTexts.ApplicationDecided(next.Email, email.Value.SignInAddress(), next.Language));
                sent++;
            }
            catch (EmailNotSentException ex)
            {
                logger.LogWarning(ex, "An email of the kind {Kind} was not sent (may have arrived all the same: {MaybeSent}).", next.Kind, ex.MaybeSent);
                if (ex.MaybeSent)
                    continue; // not twice
                await PostponeAsync(next, ct);
                break; // the others would fail too; the next round goes on with them
            }
        }
        return sent;
    }

    /// <summary>Takes the next email's place in the day's total, before it goes out. Null when none is due or no place is free.</summary>
    private async Task<OutgoingEmail?> TakeNextAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await EmailsOfTheDay.LockAsync(db, ct);
        var now = Now;
        var free = codes.Value.DailyTotal - codes.Value.KeptForCodes - await EmailsOfTheDay.SentAfter(db, now - EmailsOfTheDay.Window, email.Value).CountAsync(ct);
        var due = db.OutgoingEmails.AsNoTracking().Where(e => e.SentAt == null && e.NextTryAt <= now);
        if (free <= 0) // then only what a test site keeps
            due = email.Value.KeepsTestEmails ? due.Where(e => e.Email.EndsWith(EmailOptions.TestEnding)) : due.Where(e => false);
        var next = await due.OrderBy(e => e.Id).FirstOrDefaultAsync(ct);
        if (next is null)
            return null;
        if (!sender.CanSendTo(next.Email)) // email is not set up: the warning at startup says so
        {
            await PostponeAsync(next, ct);
            await transaction.CommitAsync(ct);
            return null;
        }
        await db.OutgoingEmails.Where(e => e.Id == next.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.SentAt, now), ct);
        await transaction.CommitAsync(ct);
        return next;
    }

    /// <summary>Waits longer after each failure: 5 minutes, 10, 20, up to 6 hours.</summary>
    private Task<int> PostponeAsync(OutgoingEmail failed, CancellationToken ct)
    {
        var wait = TimeSpan.FromMinutes(Math.Min(360, 5 * Math.Pow(2, Math.Min(failed.Failures, 10))));
        var next = Now + wait;
        return db.OutgoingEmails.Where(e => e.Id == failed.Id).ExecuteUpdateAsync(s => s
            .SetProperty(e => e.SentAt, (DateTime?)null).SetProperty(e => e.Failures, e => e.Failures + 1).SetProperty(e => e.NextTryAt, next), ct);
    }

    private async Task DeleteOldAsync(CancellationToken ct)
    {
        var now = Now;
        await db.OutgoingEmails.Where(e => e.SentAt <= now - EmailsOfTheDay.Window).ExecuteDeleteAsync(ct);
        var dropped = await db.OutgoingEmails.Where(e => e.SentAt == null && e.CreatedAt <= now - WaitsAtMost).ExecuteDeleteAsync(ct);
        if (dropped > 0)
            logger.LogWarning("{Count} emails with a decision waited 7 days without going out and are dropped (D104).", dropped);
    }
}

/// <summary>Looks for waiting emails once a minute.</summary>
public sealed class OutgoingEmailWorker(IServiceScopeFactory scopes, IOptions<EmailOptions> options, ILogger<OutgoingEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.WaitingInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<OutgoingEmailService>().SendWaitingAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "The waiting emails could not be sent; it is tried again in a minute.");
            }
    }
}
