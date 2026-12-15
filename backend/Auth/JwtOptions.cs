namespace backend.Auth;

/// <summary>
/// Settings for access and refresh tokens, from the "Jwt" configuration section.
/// <see cref="SigningKey"/> is a secret: keep it in user secrets or an environment variable, never in the repo.
/// </summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;

    /// <summary>HMAC-SHA256 key, at least 32 bytes (UTF-8).</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
}
