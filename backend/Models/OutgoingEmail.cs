namespace backend.Models;

/// <summary>The emails that hold no code (D104).</summary>
public enum OutgoingEmailKind
{
    /// <summary>An Admin has decided on an ID application. The email does not say how: the applicant sees it after signing in.</summary>
    ApplicationDecided
}

/// <summary>
/// An email that may wait for its turn (D104): it goes out only while enough of the day's emails are left for codes.
/// Deleted 24 hours after it went out, until when it counts in the day's emails, or 7 days after it was made.
/// </summary>
public class OutgoingEmail
{
    private string _email = string.Empty;

    public int Id { get; set; }
    public OutgoingEmailKind Kind { get; set; }

    /// <summary>A plain column, not a foreign key: a rejected applicant has no account.</summary>
    public string Email
    {
        get => _email;
        set => _email = EmailNormalizer.Normalize(value);
    }

    /// <summary>"ar" or "en".</summary>
    public string Language { get; set; } = "ar";

    public DateTime CreatedAt { get; set; }

    /// <summary>How often sending it failed.</summary>
    public int Failures { get; set; }

    /// <summary>Not before this time: later after each failure.</summary>
    public DateTime NextTryAt { get; set; }

    public DateTime? SentAt { get; set; }
}
