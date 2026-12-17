namespace backend.Ai;

/// <summary>
/// Settings for the text AI service (FastAPI; classify, quality, recommend), from the "Ai" configuration section.
/// ID image checks use a separate service (<see cref="IdVerificationAiOptions"/>).
/// With no <see cref="BaseUrl"/>, the service counts as unavailable: new and edited challenges wait for an Admin check.
/// </summary>
public class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>For example http://localhost:8000. Empty means not configured.</summary>
    public string? BaseUrl { get; set; }

    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>How often the backend re-sends challenges whose vectors the service is missing (D58).</summary>
    public TimeSpan IndexSyncInterval { get; set; } = TimeSpan.FromHours(6);

    /// <summary>Wait after startup before the first re-sync, so the AI service has time to load its model.</summary>
    public TimeSpan IndexSyncStartupDelay { get; set; } = TimeSpan.FromSeconds(30);
}
