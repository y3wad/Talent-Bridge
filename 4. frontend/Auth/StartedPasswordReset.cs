namespace TalentBridge.Auth;

/// <summary>A code for a new password is on its way to this address (D103), if it has an account: the API does not say.</summary>
public sealed record StartedPasswordReset(string Email, Guid AttemptId, DateTime CodeExpiresAt, DateTime ResendAt) : IKeptInTab
{
    public static string StorageKey => "tb-password-reset";
}
