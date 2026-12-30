using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>
/// How far a student's registration is (D100): the address a code was sent to, and once the code was right, the proof
/// that registration asks for. <paramref name="Listed"/> is null for a university that is not in the list.
/// </summary>
public sealed record StartedRegistration(
    string Email,
    string UniversityName,
    UniversityOption? Listed,
    Guid AttemptId,
    DateTime CodeExpiresAt,
    DateTime ResendAt,
    string? Proof = null,
    DateTime? ProofExpiresAt = null) : IKeptInTab
{
    public static string StorageKey => "tb-registration";

    public bool IsConfirmed(DateTime now) => Proof is not null && ProofExpiresAt > now;
    public bool AwaitsCode(DateTime now) => Proof is null && CodeExpiresAt > now;
}
