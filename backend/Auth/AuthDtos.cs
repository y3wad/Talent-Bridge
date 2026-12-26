using System.ComponentModel.DataAnnotations;

namespace backend.Auth;

public record RegisterStudentRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(PasswordRules.MinLength), MaxLength(PasswordRules.MaxLength)] string Password,
    [Required, MaxLength(200)] string FullName,
    [Range(1, int.MaxValue)] int OrganizationId,
    [Range(1, int.MaxValue)] int? MajorId = null);

public record LoginRequest(
    [Required, MaxLength(256)] string Email,
    [Required, MaxLength(PasswordRules.MaxLength)] string Password);

public record RefreshRequest([Required] string RefreshToken);

public record TokenResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    string Email,
    string Role);

/// <summary>Returned (with 403) when an applicant with no account yet logs in with the application's password.</summary>
public record ApplicationStatusResponse(string Status, string? ReviewNote, DateTime SubmittedAt);

/// <summary>
/// The answer to a correct password when a code is needed (<c>Required</c>) or 2FA must be set up first
/// (<c>SetupRequired</c>, D86). The token works only on the 2FA endpoints.
/// </summary>
public record TwoFactorChallengeResponse(string TwoFactor, string TwoFactorToken, DateTime ExpiresAt, string Email, string Role);

public record TwoFactorSetupResponse(string OtpAuthUri, string ManualKey, byte[] QrCodePng, string Issuer, string Account);

public record TwoFactorStatusResponse(bool Enabled, bool Required, int RecoveryCodesLeft);

/// <summary>Recovery codes are shown once; tokens are included when setup finished a sign-in.</summary>
public record TwoFactorEnabledResponse(IReadOnlyList<string> RecoveryCodes, TokenResponse? Tokens);

public record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);

/// <summary>The password is needed only when setup starts with a normal access token (D87).</summary>
public record TwoFactorSetupRequest([MaxLength(PasswordRules.MaxLength)] string? Password);

public record TwoFactorCodeRequest([Required, MaxLength(16)] string Code);

/// <summary>A code from the app, or one recovery code (not both).</summary>
public record TwoFactorVerifyRequest([MaxLength(16)] string? Code, [MaxLength(32)] string? RecoveryCode);

public record TwoFactorDisableRequest(
    [Required, MaxLength(PasswordRules.MaxLength)] string Password,
    [Required, MaxLength(16)] string Code);

/// <summary>The code from the authenticator app is needed only when the account has two-factor authentication on (D92).</summary>
public record ChangePasswordRequest(
    [Required, MaxLength(PasswordRules.MaxLength)] string CurrentPassword,
    [Required, MinLength(PasswordRules.MinLength), MaxLength(PasswordRules.MaxLength)] string NewPassword,
    [MaxLength(16)] string? Code = null);

public record MeResponse(string Email, string Role, string? Name, int? OrganizationId, bool? ProfileSetupCompleted);

public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 128;
}
