using System.Diagnostics;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace backend.Email;

/// <summary>One email, as plain text and as HTML. Its text can hold a code, so <see cref="ToString"/> never shows it.</summary>
public sealed record EmailMessage(string To, string Subject, string Text, string Html, string Language)
{
    public override string ToString() => nameof(EmailMessage);
}

public interface IEmailSender
{
    /// <summary>False while email is not set up for this address. Then nobody can confirm it, and nobody skips that (D100).</summary>
    bool CanSendTo(string address);

    /// <summary>Hands the email over, or throws <see cref="EmailNotSentException"/>.</summary>
    Task SendAsync(EmailMessage message);
}

/// <summary>The email was not handed over, or the mail server did not say so in time.</summary>
public sealed class EmailNotSentException(string message, bool maybeSent, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>True when the connection broke while the email was on its way: it may arrive all the same.</summary>
    public bool MaybeSent { get; } = maybeSent;
}

/// <summary>
/// Sends to the mail server, or writes to a folder in development and for a test site's invented addresses (D100).
/// Reaching the server and signing in is tried several times within the time limit (D122); the email itself goes out once.
/// </summary>
public class EmailSender(IOptions<EmailOptions> options, IHostEnvironment environment, TimeProvider time) : IEmailSender
{
    /// <summary>How often the mail server is tried. The first two tries may each take a third of the time, the last one all that is left.</summary>
    public const int MostTries = 5;

    private readonly EmailOptions _o = options.Value;

    public bool CanSendTo(string address) => FolderFor(address) is not null || _o.Missing().Count == 0;

    public async Task SendAsync(EmailMessage message)
    {
        if (FolderFor(message.To) is { } folder)
            await EmailFolder.WriteAsync(folder, message, time.GetUtcNow());
        else if (_o.Missing().Count == 0)
            await SendToServerAsync(message);
        else
            throw new EmailNotSentException("Email is not set up.", maybeSent: false);
    }

    private string? FolderFor(string address)
    {
        if (environment.IsDevelopment() && !string.IsNullOrWhiteSpace(_o.Folder))
            return _o.Folder;
        return _o.KeepsTestEmails && address.Trim().EndsWith(EmailOptions.TestEnding, StringComparison.OrdinalIgnoreCase) ? _o.TestFolder : null;
    }

    /// <summary>Connects to the mail server and signs in, without sending anything. Returns how many tries it took.</summary>
    public async Task<int> CheckServerAsync()
    {
        if (_o.Missing() is { Count: > 0 })
            throw new EmailNotSentException("Email is not set up.", maybeSent: false);
        using var limit = NewLimit();
        var (client, tries) = await SignInAsync(limit.Token);
        using (client)
            await LeaveAsync(client, limit.Token);
        return tries;
    }

    private async Task SendToServerAsync(EmailMessage message)
    {
        // Not the request's token: a visitor who leaves must not stop an email that is already counted.
        using var limit = NewLimit();
        using var mail = Letter(message);
        var (client, _) = await SignInAsync(limit.Token);
        using (client)
        {
            try
            {
                await client.SendAsync(mail, limit.Token); // once: after a broken connection nobody knows whether it arrived
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A numbered answer is a clear no. Anything else after the start may have come too late.
                throw new EmailNotSentException(Explain(ex, _o.TimeoutSeconds), maybeSent: ex is not CommandException, ex);
            }
            await LeaveAsync(client, limit.Token);
        }
    }

    private MimeMessage Letter(EmailMessage message)
    {
        try { return ToMime(message); }
        catch (Exception ex) when (ex is not OutOfMemoryException) // for example an address the mail library refuses
        {
            throw new EmailNotSentException("The email could not be put together: " + ex.Message, maybeSent: false, ex);
        }
    }

    private CancellationTokenSource NewLimit() => new(Seconds(1));

    private TimeSpan Seconds(double share) => TimeSpan.FromSeconds(Math.Max(1, _o.TimeoutSeconds) * share);

    /// <summary>
    /// A client that is signed in. Nothing of an email is sent before that, so a lookup or connection that fails is
    /// simply tried again, with a longer pause each time. A clear refusal (a wrong key, no TLS) is not.
    /// </summary>
    private async Task<(SmtpClient Client, int Tries)> SignInAsync(CancellationToken limit)
    {
        var started = Stopwatch.GetTimestamp();
        for (var tries = 1; ; tries++)
        {
            var client = NewClient();
            try
            {
                using var one = CancellationTokenSource.CreateLinkedTokenSource(limit);
                if (tries <= 2) // one lost packet must not use up all the time
                    one.CancelAfter(Seconds(1 / 3.0));
                await client.ConnectAsync(_o.Server.Trim(), _o.Port, Security(_o.Port), one.Token);
                await client.AuthenticateAsync(_o.Login.Trim(), _o.Key.Trim(), one.Token);
                return (client, tries);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                client.Dispose();
                var pause = Seconds(0.025 * Math.Pow(2, tries - 1)); // of 20 seconds: 0.5, 1, 2 and 4
                if (tries >= MostTries || !MayWorkLater(ex) || Stopwatch.GetElapsedTime(started) + pause >= Seconds(1))
                    throw new EmailNotSentException(Explain(ex, _o.TimeoutSeconds) + (tries > 1 ? $" (tried {tries} times)" : ""), maybeSent: false, ex);
                await Task.Delay(pause, CancellationToken.None);
            }
        }
    }

    /// <summary>Whether another try can help: not when the server gave a clear no, or does not offer a safe connection.</summary>
    private static bool MayWorkLater(Exception ex) => ex switch
    {
        SmtpCommandException smtp => (int)smtp.StatusCode is >= 400 and < 500, // "busy, come back later"
        AuthenticationException or NotSupportedException => false,
        SslHandshakeException => ex.InnerException is IOException, // broken off; otherwise the certificate was not accepted
        _ => true
    };

    private static async Task LeaveAsync(SmtpClient client, CancellationToken ct)
    {
        try { await client.DisconnectAsync(quit: true, ct); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { } // everything is done already
    }

    /// <summary>Without a protocol log: it would hold the login and the codes.</summary>
    protected virtual SmtpClient NewClient() => new();

    /// <summary>TLS always: a server that does not offer it gets neither the login nor the email.</summary>
    public static SecureSocketOptions Security(int port) => port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

    /// <summary>What went wrong, for the log and the test command: the mail server's own words where there are any.</summary>
    public static string Explain(Exception ex, int timeoutSeconds) => ex switch
    {
        SmtpCommandException smtp => $"The mail server answered {(int)smtp.StatusCode}: {smtp.Message}",
        AuthenticationException => $"The mail server refused the login or the key: {ex.Message}",
        SslHandshakeException => "No secure connection to the mail server: its certificate was not accepted.",
        NotSupportedException => "The mail server offers no TLS (STARTTLS) on this port, so nothing was sent.",
        OperationCanceledException or TimeoutException => $"The mail server did not answer within {timeoutSeconds} seconds.",
        _ => $"The mail server could not be reached: {ex.Message}"
    };

    private MimeMessage ToMime(EmailMessage message)
    {
        var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(_o.SenderName, _o.SenderAddress.Trim()));
        mail.To.Add(new MailboxAddress(null, message.To));
        mail.Subject = message.Subject;
        mail.Headers.Add("Content-Language", message.Language);
        mail.Headers.Add("Auto-Submitted", "auto-generated"); // no holiday answers
        mail.Body = new BodyBuilder { TextBody = message.Text, HtmlBody = message.Html }.ToMessageBody();
        return mail;
    }
}

/// <summary>Emails as files: a .txt with the address, the subject and the text, and an .html as it would look.</summary>
public static class EmailFolder
{
    /// <summary>The codes in the files stop working long before; nobody needs older ones.</summary>
    public static readonly TimeSpan Keep = TimeSpan.FromHours(24);

    public static async Task WriteAsync(string folder, EmailMessage message, DateTimeOffset now)
    {
        try
        {
            var directory = Directory.CreateDirectory(Path.GetFullPath(folder));
            foreach (var old in directory.EnumerateFiles().Where(f => f.Extension is ".txt" or ".html" && f.LastWriteTimeUtc < DateTime.UtcNow - Keep))
                old.Delete();
            var name = Path.Combine(directory.FullName, $"{now.UtcDateTime:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString("N")[..8]}");
            await File.WriteAllTextAsync(name + ".html", message.Html);
            // Moved into place, so a script that waits for it never reads half a file.
            await File.WriteAllTextAsync(name + ".part", $"To: {message.To}\nSubject: {message.Subject}\n\n{message.Text}\n");
            File.Move(name + ".part", name + ".txt");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new EmailNotSentException("The email could not be written to its folder.", maybeSent: false, ex);
        }
    }
}
