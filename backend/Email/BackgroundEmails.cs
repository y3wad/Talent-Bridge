using System.Threading.Channels;

namespace backend.Email;

/// <summary>
/// Sends an email after the request that caused it was answered (D103), so that the answer does not take longer when an
/// email goes out. A failure is only logged: the visitor can ask for another email. What has not gone out when the server
/// stops is lost; the limits per address, network and day keep it few.
/// </summary>
public sealed class BackgroundEmails(IEmailSender sender, ILogger<BackgroundEmails> logger) : BackgroundService
{
    private readonly Channel<EmailMessage> _waiting = Channel.CreateUnbounded<EmailMessage>();

    public void Queue(EmailMessage message) => _waiting.Writer.TryWrite(message);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // A few at a time, so that one slow answer of the mail server does not hold up the others.
            await Parallel.ForEachAsync(_waiting.Reader.ReadAllAsync(stoppingToken),
                new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = stoppingToken },
                async (message, _) => await SendAsync(message));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task SendAsync(EmailMessage message)
    {
        try
        {
            await sender.SendAsync(message);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogWarning(ex, "An email with a password code was not sent.");
        }
    }
}
