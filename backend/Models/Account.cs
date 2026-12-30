namespace backend.Models;

/// <summary>
/// One login for every user. <see cref="Email"/> is the primary key and is always
/// stored normalized (trimmed, lowercase). Each account has one profile that matches
/// <see cref="Role"/>. Accounts with history are disabled, never deleted.
/// </summary>
public class Account
{
    private string _email = string.Empty;

    public string Email
    {
        get => _email;
        set => _email = EmailNormalizer.Normalize(value);
    }

    /// <summary>Hashed password. Never store plain text.</summary>
    public string PasswordHash { get; set; } = string.Empty;
    public AccountRole Role { get; set; }

    /// <summary>A disabled account (false) cannot log in.</summary>
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>The last sign-in with password, and code where needed; a refresh does not count (D106). Null: never, or not since the column exists.</summary>
    public DateTime? LastSignInAt { get; set; }

    /// <summary>The last time a new password was chosen with a code by email (D103). For 7 days after it, two-factor authentication cannot be reset by email too (D108).</summary>
    public DateTime? PasswordResetAt { get; set; }

    /// <summary>The TOTP secret, encrypted with Data Protection (D86). Set when setup starts; null when 2FA is off.</summary>
    public string? TwoFactorSecret { get; set; }

    /// <summary>When 2FA was turned on by the first valid code; null while off or during setup.</summary>
    public DateTime? TwoFactorEnabledAt { get; set; }

    /// <summary>The last accepted TOTP time step; a code of this step or an earlier one is refused (replay, D86).</summary>
    public long? TwoFactorLastTimeStep { get; set; }

    /// <summary>When a representative dismissed the suggestion to turn 2FA on (D123); null while it is still shown.</summary>
    public DateTime? TwoFactorSuggestionDismissedAt { get; set; }

    public bool TwoFactorEnabled => TwoFactorEnabledAt is not null;

    public Admin? Admin { get; set; }
    public Student? Student { get; set; }
    public Representative? Representative { get; set; }
    public Evaluator? Evaluator { get; set; }
}
