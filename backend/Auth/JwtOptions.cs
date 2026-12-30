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

    /// <summary>
    /// How long a refresh token that was just swapped still gets the same successor (D94), for two tabs or two
    /// requests that renew at once. 0 turns it off: any second use ends every session of the account.
    /// </summary>
    public int RefreshReuseGraceSeconds { get; set; } = 10;

    /// <summary>The longest grace window the startup accepts: a longer one would hide a stolen token.</summary>
    public const int MaxRefreshReuseGraceSeconds = 60;
}
