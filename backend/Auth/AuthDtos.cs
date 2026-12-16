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

public record MeResponse(string Email, string Role, string? Name, int? OrganizationId, bool? ProfileSetupCompleted);

public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 128;
}
