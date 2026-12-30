using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using backend.Models;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace backend.Auth;

/// <summary>Settings of the codes sent to an email address (D100, D103), from the <c>EmailCodes</c> section.</summary>
public class EmailCodeOptions
{
    public const string SectionName = "EmailCodes";

    /// <summary>How long a code works.</summary>
    public int LifetimeMinutes { get; set; } = 15;

    /// <summary>Wrong tries before a code stops working.</summary>
    public int WrongTries { get; set; } = 5;

    /// <summary>How long the proof of a confirmed address can be used to register or apply.</summary>
    public int ProofMinutes { get; set; } = 60;

    public int SecondsBetweenCodes { get; set; } = 60;
    public int PerEmailPerHour { get; set; } = 5;
    public int PerEmailPerDay { get; set; } = 10;

    /// <summary>Codes a day for one IP address, so that no single one can use up <see cref="DailyTotal"/>.</summary>
    public int PerIpPerDay { get; set; } = 100;

    /// <summary>The same for an address in <c>RateLimits:TrustedNetworks</c>, for example a partner's campus.</summary>
    public int PerTrustedIpPerDay { get; set; } = 1000;

    /// <summary>
    /// The shortest time the answer to a forgotten password takes (D103), with or without an account behind the address.
    /// More than the database needs for it.
    /// </summary>
    public int ResetAnswerMilliseconds { get; set; } = 500;

    /// <summary>Emails of every kind that the whole site sends in any 24 hours. Below what the mail service allows a day.</summary>
    public int DailyTotal { get; set; } = 270;

    /// <summary>
    /// How many of <see cref="DailyTotal"/> only codes may use (D104). An email that can wait goes out only while fewer than
    /// the rest were sent, so that a day with many decisions never stops a registration.
    /// </summary>
    public int KeptForCodes { get; set; } = 100;
}

public enum EmailProofState { Valid, NotValid, Expired }

/// <summary>
/// The proof that an email address was confirmed (D100): a signed token for that one address, with its own audience, so
/// the rest of the API refuses it and it takes no other token. Registration and the ID application ask for it.
/// </summary>
public sealed class EmailProofs(IOptions<JwtOptions> jwt, IOptions<EmailCodeOptions> options, TimeProvider time)
{
    private readonly byte[] _codeKey = TokenService.DeriveKey(jwt.Value.SigningKey, "TalentBridge.EmailCode.v1");

    public static string Audience(string apiAudience) => apiAudience + ".email-proof";

    public (string Token, DateTime ExpiresAt) Create(string email)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var expiresAt = now.AddMinutes(Math.Max(1, options.Value.ProofMinutes));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Value.Issuer,
            Audience = Audience(jwt.Value.Audience),
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, EmailNormalizer.Normalize(email)),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            ]),
            SigningCredentials = new SigningCredentials(TokenService.CreateSigningKey(jwt.Value.SigningKey), SecurityAlgorithms.HmacSha256)
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }

    /// <summary>Whether <paramref name="proof"/> is a proof this server gave for exactly this address, and still works.</summary>
    public async Task<EmailProofState> CheckAsync(string? proof, string email)
    {
        if (string.IsNullOrWhiteSpace(proof))
            return EmailProofState.NotValid;
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(proof, new TokenValidationParameters
        {
            ValidIssuer = jwt.Value.Issuer,
            ValidAudience = Audience(jwt.Value.Audience),
            IssuerSigningKey = TokenService.CreateSigningKey(jwt.Value.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = false // checked below, so that "expired" can be told apart
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token
            || !string.Equals(token.Subject, EmailNormalizer.Normalize(email), StringComparison.Ordinal))
            return EmailProofState.NotValid;
        // ValidTo is DateTime.MinValue in a token without an end, which then counts as expired.
        return time.GetUtcNow().UtcDateTime < token.ValidTo ? EmailProofState.Valid : EmailProofState.Expired;
    }

    /// <summary>Six digits from the secure generator.</summary>
    public static string NewCode() => RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");

    /// <summary>What is stored of a code. It covers the attempt, so a code is worth nothing with another attempt.</summary>
    public string HashCode(Guid attemptId, string code) =>
        Convert.ToHexString(HMACSHA256.HashData(_codeKey, Encoding.UTF8.GetBytes($"{attemptId:N}:{code}")));

    public bool IsCode(EmailConfirmation attempt, string code) => CryptographicOperations.FixedTimeEquals(
        Encoding.ASCII.GetBytes(HashCode(attempt.Id, code)), Encoding.ASCII.GetBytes(attempt.CodeHash));
}

/// <summary>The answers that registration, the ID application and the email code share, so they always read the same.</summary>
public static class RegistrationProblems
{
    public const string UniversityNotFound = "University not found.";
    public const string UniversityEmailNeeded = "Use your university email address.";
    public const string PartnerEmail = "This email belongs to a TalentBridge partner university. Register with it instead of applying with an ID.";
    public const string EmailTaken = "This email is already registered.";
    public const string ApplicationPending = "An application for this email is already waiting for review.";

    public const string EmailNotConfirmed = "Confirm your email address first.";
    public const string EmailProofExpired = "The confirmation of your email address has expired. Confirm it again.";

    /// <summary>The refusal for a missing, wrong or old proof; null when it is good.</summary>
    public static string? Of(EmailProofState proof) => proof switch
    {
        EmailProofState.Valid => null,
        EmailProofState.Expired => EmailProofExpired,
        _ => EmailNotConfirmed
    };
}
