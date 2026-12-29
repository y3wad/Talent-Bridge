using TalentBridge.Api;

namespace TalentBridge.Services;

/// <summary>What waits for an Admin: the numbers in the sidebar (D113, D116). They are read again on every page and after every decision.</summary>
public sealed class AdminCounts(ApiClient api)
{
    /// <summary>ID applications that wait for a decision.</summary>
    public int Applications { get; private set; }

    /// <summary>The one that has waited the longest.</summary>
    public int? OldestApplication { get; private set; }

    /// <summary>Challenges that a person must check, because the automatic check did not work.</summary>
    public int Challenges { get; private set; }

    public event Action? Changed;

    // Without an answer the last number stays.
    public async Task LoadAsync()
    {
        var before = (Applications, Challenges);
        var applications = api.GetAsync<List<VerificationResponse>>(VerificationResponse.ListOf(VerificationStatus.Pending));
        var challenges = api.GetAsync<PagedResponse<ChallengeResponse>>($"api/challenges?status={nameof(ChallengeStatus.PendingReview)}&pageSize=1");
        if ((await applications).Value is { } waiting)
            (Applications, OldestApplication) = (waiting.Count, waiting.FirstOrDefault()?.Id);
        if ((await challenges).Value is { } list)
            Challenges = list.Total;
        if (before != (Applications, Challenges))
            Changed?.Invoke();
    }
}
