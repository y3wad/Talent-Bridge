namespace backend.Models;

/// <summary>One message in a support thread, written by a representative of the organization or an Admin.</summary>
public class SupportMessage
{
    private string _senderEmail = string.Empty;

    public int Id { get; set; }
    public int ThreadId { get; set; }

    /// <summary>Longest message body, in characters.</summary>
    public const int MaxBodyLength = 4000;

    /// <summary>Representative or Admin who wrote it.</summary>
    public string SenderEmail
    {
        get => _senderEmail;
        set => _senderEmail = EmailNormalizer.Normalize(value);
    }

    public string Body { get; set; } = string.Empty;
    public DateTime SentAt { get; set; } = DateTime.UtcNow;

    public SupportThread Thread { get; set; } = null!;
    public Account Sender { get; set; } = null!;
}
