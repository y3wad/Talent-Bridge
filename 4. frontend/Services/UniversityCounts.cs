using TalentBridge.Api;
using TalentBridge.Auth;

namespace TalentBridge.Services;

/// <summary>What waits for a university's representative: the numbers in the sidebar (D117). They are read again on every page and after every answer.</summary>
public sealed class UniversityCounts(ApiClient api, AuthSession session)
{
    /// <summary>Teams that asked to represent the university.</summary>
    public int Requests { get; private set; }

    /// <summary>Transfers of students that this representative may accept.</summary>
    public int Transfers { get; private set; }

    public event Action? Changed;

    // Without an answer the last number stays.
    public async Task LoadAsync()
    {
        if (session.Account is not { IsRepresentative: true, AtUniversity: true, OrganizationId: { } university } account)
            return;
        var before = (Requests, Transfers);
        var requests = api.GetAsync<List<RepresentationRequestResponse>>(RepresentationRequestResponse.List);
        var transfers = api.GetAsync<List<MajorTransferResponse>>($"api/universities/{university}/major-transfers?status={nameof(MajorTransferStatus.Pending)}");
        if ((await requests).Value is { } asked)
            Requests = asked.Count(r => r.Waits);
        if ((await transfers).Value is { } moving)
            Transfers = moving.Count(t => t.MayBeDecidedBy(account));
        if (before != (Requests, Transfers))
            Changed?.Invoke();
    }
}
