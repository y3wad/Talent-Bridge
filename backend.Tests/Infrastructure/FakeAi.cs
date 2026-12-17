using System.Collections.Concurrent;
using backend.Ai;

namespace backend.Tests.Infrastructure;

/// <summary>
/// In-process stand-in for the text AI (D61). Each test sets the answers it needs; null means "unavailable", which
/// is how the real client reports a timeout or an error. Every call is recorded.
/// </summary>
public sealed class FakeTextAi : IAiService
{
    public Func<ChallengeText, ClassifyResult?> Classify { get; set; } = DefaultClassify;
    public Func<ChallengeText, QualityResult?> Quality { get; set; } = DefaultQuality;
    public Func<RecommendRequest, IReadOnlyList<Guid>?> Recommend { get; set; } = r => r.CandidateChallengeIds.Take(r.Limit).ToList();
    public Func<IReadOnlyList<Guid>, IReadOnlyList<Guid>?> Missing { get; set; } = ids => [];
    public Func<IReadOnlyList<ChallengeText>, int?> Index { get; set; } = c => c.Count;

    public ConcurrentQueue<ChallengeText> ClassifyCalls { get; } = new();
    public ConcurrentQueue<ChallengeText> QualityCalls { get; } = new();
    public ConcurrentQueue<RecommendRequest> RecommendCalls { get; } = new();
    public ConcurrentQueue<IReadOnlyList<ChallengeText>> IndexCalls { get; } = new();

    public static ClassifyResult DefaultClassify(ChallengeText _) => new([new CategoryScore("Software Engineering", 0.86)], false);
    public static QualityResult DefaultQuality(ChallengeText _) => new(0.95, "ok", []);

    /// <summary>Makes the service look down for every call.</summary>
    public void GoDown()
    {
        Classify = _ => null;
        Quality = _ => null;
        Recommend = _ => null;
        Missing = _ => null;
        Index = _ => null;
    }

    public void Reset()
    {
        Classify = DefaultClassify;
        Quality = DefaultQuality;
        Recommend = r => r.CandidateChallengeIds.Take(r.Limit).ToList();
        Missing = _ => [];
        Index = c => c.Count;
        ClassifyCalls.Clear();
        QualityCalls.Clear();
        RecommendCalls.Clear();
        IndexCalls.Clear();
    }

    public Task<ClassifyResult?> ClassifyAsync(ChallengeText challenge, CancellationToken ct)
    {
        ClassifyCalls.Enqueue(challenge);
        return Task.FromResult(Classify(challenge));
    }

    public Task<QualityResult?> CheckQualityAsync(ChallengeText challenge, CancellationToken ct)
    {
        QualityCalls.Enqueue(challenge);
        return Task.FromResult(Quality(challenge));
    }

    public Task<IReadOnlyList<Guid>?> RecommendAsync(RecommendRequest request, CancellationToken ct)
    {
        RecommendCalls.Enqueue(request);
        return Task.FromResult(Recommend(request));
    }

    public Task<IReadOnlyList<Guid>?> FindMissingAsync(IReadOnlyList<Guid> challengeIds, CancellationToken ct) =>
        Task.FromResult(Missing(challengeIds));

    public Task<int?> IndexAsync(IReadOnlyList<ChallengeText> challenges, CancellationToken ct)
    {
        IndexCalls.Enqueue(challenges);
        return Task.FromResult(Index(challenges));
    }
}

/// <summary>In-process stand-in for the ID verification AI (D61). Null means unavailable.</summary>
public sealed class FakeIdAi : IIdVerificationAi
{
    public Func<IdApplicant, IdCheckResult?> Check { get; set; } = DefaultCheck;
    public ConcurrentQueue<(IdApplicant Applicant, string ContentType, int Bytes)> Calls { get; } = new();

    public static IdCheckResult DefaultCheck(IdApplicant _) => new(false, 0.02, []);

    public void Reset()
    {
        Check = DefaultCheck;
        Calls.Clear();
    }

    public Task<IdCheckResult?> CheckIdImageAsync(byte[] image, string contentType, string fileName, IdApplicant applicant, CancellationToken ct)
    {
        Calls.Enqueue((applicant, contentType, image.Length));
        return Task.FromResult(Check(applicant));
    }
}
