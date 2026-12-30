using TalentBridge.Auth;

namespace TalentBridge.Api;

// The backend's authentication answers (backend/Auth/AuthDtos.cs). Enums arrive as strings.

public sealed record TokenResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    string Email,
    string Role,
    bool FirstSignIn = false);

/// <summary>A correct password when a code is needed ("Required") or 2FA must be set up first ("SetupRequired").</summary>
public sealed record TwoFactorChallengeResponse(string TwoFactor, string TwoFactorToken, DateTime ExpiresAt, string Email, string Role,
    TwoFactorSelfReset? SelfReset = null);

/// <summary>
/// Turning two-factor authentication off by email, for a student or an evaluator who lost everything (D108): how long it takes, when a
/// request that waits takes effect, and from when one can be made after a password reset by email.
/// </summary>
public sealed record TwoFactorSelfReset(int WaitMinutes, DateTime? TakesEffectAt, DateTime? PossibleFrom);

public sealed record TwoFactorResetResponse(DateTime TakesEffectAt);

/// <summary>The answer (403) to an applicant whose ID application is not approved yet.</summary>
public sealed record ApplicationStatusResponse(string Status, string? ReviewNote, DateTime SubmittedAt);

public sealed record TwoFactorSetupResponse(string OtpAuthUri, string ManualKey, string QrCodePng, string Issuer, string Account);

public sealed record TwoFactorEnabledResponse(IReadOnlyList<string> RecoveryCodes, TokenResponse? Tokens);

public sealed record TwoFactorStatusResponse(bool Enabled, bool Required, int RecoveryCodesLeft, bool Suggested = false);

public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);

/// <summary>The account. The last three are for students: a first major can be chosen while <paramref name="MayChooseMajor"/> is true.</summary>
public sealed record MeResponse(
    string Email, string Role, string? Name, int? OrganizationId, bool? ProfileSetupCompleted,
    MajorRef? Major = null, CollegeRef? College = null, bool? MayChooseMajor = null);

public sealed record MajorRef(int Id, string Name);

public sealed record StudentMajorResponse(MajorRef Major, CollegeRef College);

public static class TwoFactorKinds
{
    public const string Required = "Required";
    public const string SetupRequired = "SetupRequired";
}

public static class Roles
{
    public const string Student = "Student";
    public const string Representative = "Representative";
    public const string Evaluator = "Evaluator";
    public const string Admin = "Admin";
}
