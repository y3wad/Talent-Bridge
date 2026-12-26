namespace backend.Models;

/// <summary>
/// A refresh token issued at login. Only its SHA-256 hash is stored. Each refresh replaces the
/// token with a new one (rotation). Using a swapped token again revokes every token of the account, except within a
/// few seconds of the swap, when it gets the same successor (D94).
/// </summary>
public class RefreshToken
{
    private string _accountEmail = string.Empty;

    public int Id { get; set; }

    public string AccountEmail
    {
        get => _accountEmail;
        set => _accountEmail = EmailNormalizer.Normalize(value);
    }

    /// <summary>SHA-256 of the token sent to the client, hex encoded. Unique.</summary>
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; private set; }

    /// <summary>The token that replaced this one on refresh, if any.</summary>
    public int? ReplacedByTokenId { get; private set; }

    public Account Account { get; set; } = null!;
    public RefreshToken? ReplacedByToken { get; private set; }

    public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;

    /// <summary>Revokes the token, optionally recording the token that replaced it (rotation).</summary>
    public void Revoke(RefreshToken? replacement = null)
    {
        if (RevokedAt is not null)
            return;

        RevokedAt = DateTime.UtcNow;
        ReplacedByToken = replacement;
    }
}
