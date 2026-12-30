namespace TalentBridge.Api;

/// <summary>Where this server reaches the backend API (section "Api"). See README, "Settings".</summary>
public sealed class ApiOptions
{
    public const string SectionName = "Api";

    /// <summary>
    /// The backend's address as this server reaches it, for example <c>http://127.0.0.1:8080</c> or, with Docker
    /// Compose, <c>http://backend:8080</c>. Browsers never call it: this server does, for each user (D88).
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// The API's public host name, sent as the <c>Host</c> header so the backend's <c>AllowedHosts</c> accepts the
    /// call (D74). Empty: the host of <see cref="BaseUrl"/>.
    /// </summary>
    public string? Host { get; set; }

    /// <summary>How long one call may take.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// How long a call may take that brings a file or that the AI checks. Longer, because the API answers an ID application
    /// only after the check of its image, for which it waits up to 30 seconds (its <c>IdVerificationAi:TimeoutSeconds</c>),
    /// and a new challenge only after two checks of its text (<c>Ai:TimeoutSeconds</c> each).
    /// </summary>
    public int UploadTimeoutSeconds { get; set; } = 90;
}
