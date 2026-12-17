namespace backend.Ai;

/// <summary>
/// The text AI service contract (see Documentation/DECISIONS.md, D38). ID image checks use a separate service
/// (<see cref="IIdVerificationAi"/>, D53). Every method returns null when the
/// service is not configured, does not answer in time, or answers with an error, so callers can fall back.
/// </summary>
public interface IAiService
{
    Task<ClassifyResult?> ClassifyAsync(ChallengeText challenge, CancellationToken ct);
    Task<QualityResult?> CheckQualityAsync(ChallengeText challenge, CancellationToken ct);
    Task<IReadOnlyList<Guid>?> RecommendAsync(RecommendRequest request, CancellationToken ct);

    /// <summary>Which of these challenges the service has no stored vector for (D58).</summary>
    Task<IReadOnlyList<Guid>?> FindMissingAsync(IReadOnlyList<Guid> challengeIds, CancellationToken ct);

    /// <summary>Stores the vectors of these challenges (at most 200 per call, D58). Returns how many were indexed.</summary>
    Task<int?> IndexAsync(IReadOnlyList<ChallengeText> challenges, CancellationToken ct);
}

/// <summary>
/// Template fields sent for classification and the quality check. The id lets the service keep the challenge's vector.
/// <list type="bullet">
/// <item><see cref="Categories"/> is sent with /classify only: the current category names, so categories that Admins
/// add are known to the classifier (D58).</item>
/// <item><see cref="OrganizationId"/> is the posting organization, kept with the vector (D60).</item>
/// <item><see cref="OpenChallengeIds"/> is sent with /quality only: the same organization's other challenges that are
/// currently Open. Only these can make the challenge a blocked copy (D60).</item>
/// </list>
/// </summary>
public record ChallengeText(
    Guid ChallengeId,
    string Title,
    string Description,
    string Goals,
    IReadOnlyList<string> Objectives,
    IReadOnlyList<string> Deliverables,
    IReadOnlyList<string> EvaluationCriteria,
    IReadOnlyList<string> Skills,
    DateTime Deadline,
    string? Difficulty,
    int? EstimatedHours,
    IReadOnlyList<string>? Categories = null,
    int? OrganizationId = null,
    IReadOnlyList<Guid>? OpenChallengeIds = null);

public record CategoryScore(string Name, double Score);

/// <summary><see cref="Unclear"/> is true when the classifier is unsure; the poster then chooses the categories.</summary>
public record ClassifyResult(IReadOnlyList<CategoryScore> Categories, bool Unclear);

/// <summary>
/// <see cref="Level"/> is "ok", "warning" or "low_effort". Only "low_effort" blocks a challenge. <see cref="AdminNotes"/>
/// are for Admins only, such as a near match with another organization's challenge (D60).
/// </summary>
public record QualityResult(double Score, string Level, IReadOnlyList<string> Reasons, IReadOnlyList<string>? AdminNotes = null)
{
    public bool IsLowEffort => string.Equals(Level, "low_effort", StringComparison.OrdinalIgnoreCase);
}

/// <summary>The student's profile, the categories they contributed to, and the challenges they may see.</summary>
public record RecommendRequest(
    string? Major,
    IReadOnlyList<string> Skills,
    IReadOnlyList<string> Categories,
    IReadOnlyList<Guid> CandidateChallengeIds,
    int Limit);
