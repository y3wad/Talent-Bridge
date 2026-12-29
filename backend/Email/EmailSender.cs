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

/// <summary>Sends to the mail server, or writes to a folder in development and for a test site's invented addresses (D100).</summary>
public sealed class EmailSender(IOptions<EmailOptions> options, IHostEnvironment environment, TimeProvider time) : IEmailSender
{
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
        return !string.IsNullOrWhiteSpace(_o.TestFolder) && address.Trim().EndsWith(EmailOptions.TestEnding, StringComparison.OrdinalIgnoreCase)
            ? _o.TestFolder
            : null;
    }

    private async Task SendToServerAsync(EmailMessage message)
    {
        // Not the request's token: a visitor who leaves must not stop an email that is already counted.
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(1, _o.TimeoutSeconds)));
        using var client = new SmtpClient(); // without a protocol log: it would hold the login and the codes
        var sending = false;
        try
        {
            using var mail = ToMime(message);
            await client.ConnectAsync(_o.Server.Trim(), _o.Port, Security(_o.Port), limit.Token);
            await client.AuthenticateAsync(_o.Login.Trim(), _o.Key.Trim(), limit.Token);
            sending = true;
            await client.SendAsync(mail, limit.Token);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A numbered answer is a clear no. Anything else after the start may have come too late.
            throw new EmailNotSentException(Explain(ex, _o.TimeoutSeconds), maybeSent: sending && ex is not CommandException, ex);
        }
        try { await client.DisconnectAsync(quit: true, limit.Token); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { } // the email is already there
    }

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
