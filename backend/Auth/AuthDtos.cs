using System.ComponentModel.DataAnnotations;
using backend.Organizations;
using backend.Support;

namespace backend.Auth;

/// <summary>
/// Asks for a code to confirm an email address (D100): the address, the university picked from the list (empty when it
/// is not listed), and the language of the email, <c>ar</c> or <c>en</c>.
/// </summary>
public record EmailCodeRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Range(1, int.MaxValue)] int? UniversityId,
    [Required, AllowedValues("ar", "en")] string Language);

/// <summary>The attempt that the code belongs to, until when it works, and from when a new one can be asked for.</summary>
public record EmailCodeResponse(Guid AttemptId, string Email, DateTime ExpiresAt, DateTime ResendAt);

public record ConfirmEmailCodeRequest([Required] Guid? AttemptId, [Required, MaxLength(32)] string Code);

/// <summary>The proof that this address was confirmed: registration and the ID application ask for it.</summary>
public record EmailProofResponse(string EmailProof, string Email, DateTime ExpiresAt);

/// <summary>Asks for a code to choose a new password (D103): the account's address and the language of the email, <c>ar</c> or <c>en</c>.</summary>
public record PasswordResetRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, AllowedValues("ar", "en")] string Language);

public record ConfirmPasswordResetRequest(
    [Required] Guid? AttemptId,
    [Required, MaxLength(32)] string Code,
    [Required, NewPassword, MaxLength(PasswordRules.MaxLength)] string NewPassword);

public record RegisterStudentRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, NewPassword, MaxLength(PasswordRules.MaxLength)] string Password,
    [Required, MaxLength(200)] string FullName,
    [Range(1, int.MaxValue)] int OrganizationId,
    [Required, MaxLength(EmailProofRules.MaxLength)] string EmailProof,
    [Range(1, int.MaxValue)] int? MajorId = null);

public record LoginRequest(
    [Required, MaxLength(256)] string Email,
    [Required, MaxLength(PasswordRules.MaxLength)] string Password);

public record RefreshRequest([Required] string RefreshToken);

/// <summary>The tokens of a session. <c>FirstSignIn</c> is true only for the first sign-in of an account: the website then starts a student's setup (D102).</summary>
public record TokenResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    string Email,
    string Role,
    bool FirstSignIn = false);

/// <summary>Returned (with 403) when an applicant with no account yet logs in with the application's password.</summary>
public record ApplicationStatusResponse(string Status, string? ReviewNote, DateTime SubmittedAt);

/// <summary>
/// The answer to a correct password when a code is needed (<c>Required</c>) or 2FA must be set up first
/// (<c>SetupRequired</c>, D86). The token works only on the 2FA endpoints. <c>SelfReset</c> is there when a code is asked from
/// a student or an evaluator.
/// </summary>
public record TwoFactorChallengeResponse(string TwoFactor, string TwoFactorToken, DateTime ExpiresAt, string Email, string Role,
    TwoFactorSelfReset? SelfReset = null);

/// <summary>
/// For somebody who lost the phone and the recovery codes (D108): how long a reset by email takes, when one that was asked
/// for takes effect (null: none waits), and from when one can be asked for after a password reset by email (null: now).
/// </summary>
public record TwoFactorSelfReset(int WaitMinutes, DateTime? TakesEffectAt, DateTime? PossibleFrom);

public record TwoFactorResetRequest([Required, AllowedValues("ar", "en")] string Language);

public record ConfirmTwoFactorResetRequest(
    [Required] Guid? AttemptId,
    [Required, MaxLength(32)] string Code,
    [Required, AllowedValues("ar", "en")] string Language);

/// <summary>When two-factor authentication will be turned off.</summary>
public record TwoFactorResetResponse(DateTime TakesEffectAt);

/// <summary>The secret from the link in the email.</summary>
public record CancelTwoFactorResetRequest([Required, MaxLength(100)] string Token);

public record TwoFactorSetupResponse(string OtpAuthUri, string ManualKey, byte[] QrCodePng, string Issuer, string Account);

/// <summary>Suggested: for the home page of a Representative without it who has not dismissed the suggestion (D123).</summary>
public record TwoFactorStatusResponse(bool Enabled, bool Required, int RecoveryCodesLeft, bool Suggested);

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
    [Required, NewPassword, MaxLength(PasswordRules.MaxLength)] string NewPassword,
    [MaxLength(16)] string? Code = null);

/// <summary>
/// The logged-in account. The major, its college and whether the student may still choose a first major themselves
/// (D55, D56) are for students only; for everyone else they are null.
/// </summary>
public record MeResponse(
    string Email, string Role, string? Name, int? OrganizationId, bool? ProfileSetupCompleted,
    MajorRef? Major = null, CollegeRef? College = null, bool? MayChooseMajor = null);

public static class EmailProofRules
{
    public const int MaxLength = 2048;
}

public static class PasswordRules
{
    /// <summary>For every password that is sent; what a new one needs besides is in <see cref="PasswordStandard"/>.</summary>
    public const int MaxLength = 128;
}
