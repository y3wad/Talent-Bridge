using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using backend.Models;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace backend.Auth;

/// <summary>Creates access tokens (JWT) and refresh tokens (random, stored only as a hash).</summary>
public class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _options = options.Value;
    private readonly byte[] _successorKey = DeriveKey(options.Value.SigningKey, "TalentBridge.RefreshToken.Successor.v1");

    public static SymmetricSecurityKey CreateSigningKey(string key) => new(Encoding.UTF8.GetBytes(key));

    /// <summary>A key for one purpose only, derived from the signing key, which itself only signs tokens.</summary>
    public static byte[] DeriveKey(string signingKey, string purpose) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(signingKey), 32, info: Encoding.UTF8.GetBytes(purpose));

    public (string Token, DateTime ExpiresAt) CreateAccessToken(Account account)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(_options.AccessTokenMinutes);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, account.Email),
                new Claim(JwtRegisteredClaimNames.Email, account.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(AuthClaims.Role, account.Role.ToString())
            ]),
            SigningCredentials = new SigningCredentials(CreateSigningKey(_options.SigningKey), SecurityAlgorithms.HmacSha256)
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }

    /// <summary>Creates a refresh token. The plain value goes to the client; only its hash is saved.</summary>
    public (string Token, RefreshToken Entity) CreateRefreshToken(string accountEmail) =>
        WithEntity(Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32)), accountEmail);

    /// <summary>
    /// The token that replaces <paramref name="refreshToken"/>. It is computed from it with a key only the server has,
    /// so the same value can be given again within the grace window without storing it (D94). Random with the window off.
    /// </summary>
    public (string Token, RefreshToken Entity) CreateSuccessor(string refreshToken, string accountEmail) =>
        _options.RefreshReuseGraceSeconds > 0 ? WithEntity(SuccessorOf(refreshToken), accountEmail) : CreateRefreshToken(accountEmail);

    /// <summary>
    /// The successor to give again when a token is used a second time (D94), or null when that counts as reuse: the
    /// window since the swap is over, or the successor was itself swapped, ended or made with another signing key.
    /// </summary>
    public string? RepeatSuccessor(RefreshToken swapped, string refreshToken, DateTime now)
    {
        if (swapped.RevokedAt is not { } swappedAt || now - swappedAt >= TimeSpan.FromSeconds(_options.RefreshReuseGraceSeconds))
            return null;
        if (swapped.ReplacedByToken is not { } successor || !successor.IsActive(now))
            return null;
        var token = SuccessorOf(refreshToken);
        return HashRefreshToken(token) == successor.TokenHash ? token : null;
    }

    private string SuccessorOf(string refreshToken) =>
        Base64UrlEncoder.Encode(HMACSHA256.HashData(_successorKey, Encoding.UTF8.GetBytes(refreshToken)));

    private (string Token, RefreshToken Entity) WithEntity(string token, string accountEmail) => (token, new RefreshToken
    {
        AccountEmail = accountEmail,
        TokenHash = HashRefreshToken(token),
        CreatedAt = DateTime.UtcNow,
        ExpiresAt = DateTime.UtcNow.AddDays(_options.RefreshTokenDays)
    });

    public static string HashRefreshToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary>Claim names used in access tokens (inbound claim mapping is turned off).</summary>
public static class AuthClaims
{
    public const string Email = JwtRegisteredClaimNames.Sub;
    public const string Role = "role";
}
