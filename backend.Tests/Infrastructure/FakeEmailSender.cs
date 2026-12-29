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
    public IReadOnlyList<EmailMessage> Sent => [.. _sent];

    public void Reset() { _sent.Clear(); (SetUp, Failure) = (true, null); }

    public bool CanSendTo(string address) => SetUp;

    public async Task SendAsync(EmailMessage message)
    {
        await Task.Yield();
        if (Failure is { } failure)
            throw failure;
        _sent.Enqueue(message);
    }

    /// <summary>The code in the newest email to the address.</summary>
    public string CodeFor(string address) => CodeIn(_sent.Last(m => m.To == address));

    public static string CodeIn(EmailMessage message) => SixDigits().Match(message.Text).Value;

    [GeneratedRegex(@"(?<!\d)\d{6}(?!\d)")]
    private static partial Regex SixDigits();
}
