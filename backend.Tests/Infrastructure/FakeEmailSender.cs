using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using backend.Email;

namespace backend.Tests.Infrastructure;

/// <summary>In-process stand-in for the mail server (D100): keeps every email, and fails when a test asks for it.</summary>
public sealed partial class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public bool SetUp { get; set; } = true;
    /// <summary>Thrown instead of taking the email, once it is set.</summary>
    public EmailNotSentException? Failure { get; set; }
    /// <summary>While it is set, no email goes out before it is finished: a slow mail server.</summary>
    public Task? Slow { get; set; }
    public IReadOnlyList<EmailMessage> Sent => [.. _sent];

    public void Reset() { _sent.Clear(); (SetUp, Failure, Slow) = (true, null, null); }

    public bool CanSendTo(string address) => SetUp;

    public async Task SendAsync(EmailMessage message)
    {
        await Task.Yield();
        if (Slow is { } slow)
            await slow;
        if (Failure is { } failure)
            throw failure;
        _sent.Enqueue(message);
    }

    /// <summary>The code in the newest email to the address.</summary>
    public string CodeFor(string address) => CodeIn(_sent.Last(m => m.To == address));

    /// <summary>Waits until <paramref name="count"/> emails to the address went out after the answer (D103), and returns the newest.</summary>
    public async Task<EmailMessage> WaitFor(string address, int count = 1)
    {
        for (var i = 0; i < 200; i++, await Task.Delay(25))
            if (_sent.Where(m => m.To == address).ToList() is { } mails && mails.Count >= count)
                return mails[^1];
        throw new Xunit.Sdk.XunitException($"No email number {count} to this address went out.");
    }

    public static string CodeIn(EmailMessage message) => SixDigits().Match(message.Text).Value;

    [GeneratedRegex(@"(?<!\d)\d{6}(?!\d)")]
    private static partial Regex SixDigits();
}
