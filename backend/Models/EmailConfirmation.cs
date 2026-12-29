namespace backend.Models;

/// <summary>
/// One code sent to an email address before a registration or an ID application (D100). The code itself is never
/// stored, only a keyed hash that also covers the attempt's id. Rows are deleted 24 hours after they were made; until
/// then they are also what the limits per address and for the whole site are counted from.
/// </summary>
public class EmailConfirmation
{
    private string _email = string.Empty;

    /// <summary>Random, from the secure generator: only the browser that asked for the code knows it.</summary>
    public Guid Id { get; set; }

    /// <summary>A plain column, not a foreign key: no account exists yet.</summary>
    public string Email
    {
        get => _email;
        set => _email = EmailNormalizer.Normalize(value);
    }

    /// <summary>HMAC-SHA-256 of the attempt's id and the code, hex encoded.</summary>
    public string CodeHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }

    /// <summary>How often a code was tried with this attempt, the right one included.</summary>
    public int Tries { get; set; }

    /// <summary>When the right code came. A code works once.</summary>
    public DateTime? ConfirmedAt { get; set; }

    /// <summary>When a newer code for the same address took this one's place.</summary>
    public DateTime? CancelledAt { get; set; }
}
