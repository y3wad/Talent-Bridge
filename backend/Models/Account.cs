namespace backend.Models;

/// <summary>
/// One login for every user. <see cref="Email"/> is the primary key and is always
/// stored normalized (trimmed, lowercase). Each account has one profile that matches
/// <see cref="Role"/>. An account that is no longer used is disabled or archived; it is deleted only when its owner asks
/// for that, and then the row stays, without personal data, while shared work needs the name (D130).
/// </summary>
public class Account
{
    /// <summary>The end of the address that a permanently deleted account has instead of its email. Nobody can own it (RFC 2606).</summary>
    public const string DeletedDomain = "@deleted.invalid";

    private string _email = string.Empty;

    public string Email
    {
        get => _email;
        set => _email = EmailNormalizer.Normalize(value);
    }

    /// <summary>Hashed password. Never store plain text.</summary>
    public string PasswordHash { get; set; } = string.Empty;
    public AccountRole Role { get; set; }

    /// <summary>A disabled account (false) cannot log in. An archived or deleted one is always disabled.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>When an Admin archived it (D130): it is in no list, and everything is kept. Null: not archived. Also set when it was deleted.</summary>
    public DateTime? ArchivedAt { get; set; }

    /// <summary>When it was deleted permanently (D130): only the name is left, for the work shared with others.</summary>
    public DateTime? DeletedAt { get; set; }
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

    /// <summary>A random address for an account that is deleted. It says nothing about the person.</summary>
    public static string NewDeletedAddress() => $"deleted-{Guid.NewGuid():N}{DeletedDomain}";

    public Admin? Admin { get; set; }
    public Student? Student { get; set; }
    public Representative? Representative { get; set; }
    public Evaluator? Evaluator { get; set; }
}
