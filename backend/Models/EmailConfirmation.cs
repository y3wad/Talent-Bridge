namespace backend.Models;

/// <summary>What a code from an email is for. A code for one thing never works for another (D103).</summary>
public enum EmailCodePurpose
{
    /// <summary>Confirms a new address before a registration or an ID application (D100).</summary>
    Registration,
    /// <summary>Lets the owner of an account choose a new password (D103).</summary>
    PasswordReset,
    /// <summary>Asks to turn two-factor authentication off, after the right password (D108).</summary>
    TwoFactorReset
}

/// <summary>
/// One code sent to an email address: before a registration or an ID application (D100), for a forgotten password (D103),
/// or for a lost phone (D108). The code itself is never stored, only a keyed hash that also covers the attempt's id. Rows are deleted 24
/// hours after they were made; until then they are also what the limits per address and for the whole site are counted from.
/// </summary>
public class EmailConfirmation
{
    private string _email = string.Empty;

    /// <summary>Random, from the secure generator: only the browser that asked for the code knows it.</summary>
    public Guid Id { get; set; }

    public EmailCodePurpose Purpose { get; set; }

    /// <summary>
    /// False when a password was asked for with an address that has no active account: the answer is the same, but no
    /// email goes out, so the row does not count in the site's emails of the day (D103). No code fits it.
    /// </summary>
    public bool SendsEmail { get; set; } = true;

    /// <summary>A plain column, not a foreign key: most addresses have no account yet.</summary>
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
