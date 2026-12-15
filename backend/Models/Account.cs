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

    public Admin? Admin { get; set; }
    public Student? Student { get; set; }
    public Representative? Representative { get; set; }
    public Evaluator? Evaluator { get; set; }
}
