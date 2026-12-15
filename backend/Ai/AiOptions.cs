namespace backend.Ai;

/// <summary>
/// Settings for the separate AI service (FastAPI), from the "Ai" configuration section.
/// With no <see cref="BaseUrl"/>, the service counts as unavailable: new and edited challenges wait for an Admin check.
/// </summary>
public class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>For example http://localhost:8000. Empty means not configured.</summary>
    public string? BaseUrl { get; set; }

    public int TimeoutSeconds { get; set; } = 10;
}
