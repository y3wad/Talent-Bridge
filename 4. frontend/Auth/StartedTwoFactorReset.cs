namespace TalentBridge.Auth;

/// <summary>A code to turn off two-step verification is on its way to this address (D108), for somebody who lost the phone and the recovery codes.</summary>
public sealed record StartedTwoFactorReset(string Email, Guid AttemptId, DateTime CodeExpiresAt, DateTime ResendAt) : IKeptInTab
{
    public static string StorageKey => "tb-two-factor-reset";
}
