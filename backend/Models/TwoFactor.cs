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
    ResetByServerCommand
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
