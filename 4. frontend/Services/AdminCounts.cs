using TalentBridge.Api;

namespace TalentBridge.Services;

/// <summary>What waits for an Admin: the numbers in the sidebar (D113). They are read again on every page and after every decision.</summary>
public sealed class AdminCounts(ApiClient api)
{
    /// <summary>Challenges that a person must check, because the automatic check did not work.</summary>
    public int Challenges { get; private set; }

    public event Action? Changed;

    public async Task LoadAsync()
    {
        var waiting = await api.GetAsync<PagedResponse<ChallengeResponse>>($"api/challenges?status={nameof(ChallengeStatus.PendingReview)}&pageSize=1");
        if (waiting.Value is not { } list || list.Total == Challenges)
            return; // without an answer the last number stays
        Challenges = list.Total;
        Changed?.Invoke();
    }
}
