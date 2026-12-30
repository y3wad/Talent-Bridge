namespace backend.Models;

/// <summary>
/// A one-time recovery code for two-factor authentication (D86). Only its SHA-256 hash is stored; a used code keeps
/// its row with <see cref="UsedAt"/> set. A new set replaces the old one.
/// </summary>
public class TwoFactorRecoveryCode
{
    private string _accountEmail = string.Empty;

    public int Id { get; set; }

    public string AccountEmail
    {
        get => _accountEmail;
        set => _accountEmail = EmailNormalizer.Normalize(value);
    }

    /// <summary>SHA-256 of the normalized code (upper case, no separators), hex encoded.</summary>
    public string CodeHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UsedAt { get; set; }

    public Account Account { get; set; } = null!;
}

/// <summary>What happened to an account's two-factor authentication (D86).</summary>
public enum TwoFactorEventKind
{
    Enabled,
    Disabled,
    RecoveryCodeUsed,
    RecoveryCodesReplaced,
    ResetByAdmin,
    ResetByServerCommand,
    /// <summary>The owner asked by email to turn it off, because phone and recovery codes are lost (D108). Nothing is off yet.</summary>
    ResetRequested,
    /// <summary>That request ended before its time: through the link in the email, a valid code, or a password reset by email.</summary>
    ResetCancelled,
    /// <summary>The request's time came, and two-factor authentication was turned off.</summary>
    ResetByOwner
}

/// <summary>
/// The record of two-factor changes and recovery code use (D86): which account, what, by which Admin for a reset,
/// and when. Kept for history; the Admin's email is plain text so the record outlives the Admin's account.
/// </summary>
public class TwoFactorEvent
{
    private string _accountEmail = string.Empty;

    public int Id { get; set; }

    public string AccountEmail
    {
        get => _accountEmail;
        set => _accountEmail = EmailNormalizer.Normalize(value);
    }

    public TwoFactorEventKind Kind { get; set; }

    /// <summary>The Admin who reset the account's 2FA; null for every other event.</summary>
    public string? ByAdminEmail { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;

    public Account Account { get; set; } = null!;
}

/// <summary>
/// A student or an evaluator lost the phone and the recovery codes and asked, with the password and a code by email, to
/// turn two-factor authentication off (D108). It happens only at <see cref="TakesEffectAt"/>, so that the real owner has
/// time to cancel it. At most one per account is waiting. Rows are deleted 30 days after they ended.
/// </summary>
public class TwoFactorReset
{
    private string _accountEmail = string.Empty;

    public int Id { get; set; }

    public string AccountEmail
    {
        get => _accountEmail;
        set => _accountEmail = EmailNormalizer.Normalize(value);
    }

    public DateTime RequestedAt { get; set; }
    public DateTime TakesEffectAt { get; set; }

    /// <summary>SHA-256 of the secret in the email's link, hex encoded.</summary>
    public string CancelTokenHash { get; set; } = string.Empty;
    public DateTime? CancelledAt { get; set; }

    /// <summary>When two-factor authentication was turned off.</summary>
    public DateTime? DoneAt { get; set; }

    public Account Account { get; set; } = null!;
}
