namespace TalentBridge.Api;

/// <summary>Finds companies and universities by name for a field that narrows while one types. Admins only.</summary>
public sealed class OrganizationSearch(ApiClient api)
{
    /// <summary>The most names in one list; the API sends all that match.</summary>
    public const int Limit = 30;

    /// <summary>The names for the typed text, or null when they cannot be loaded.</summary>
    public async Task<IReadOnlyList<OrganizationSummaryResponse>?> FindAsync(string typed, CancellationToken ct = default)
    {
        if (typed.Length > 0)
            await Task.Delay(250, ct); // the next letter may be on its way
        return (await api.GetAsync<List<OrganizationSummaryResponse>>(Query.Of("api/organizations", new() { ["search"] = typed.Trim() }), ct: ct)).Value?.Take(Limit).ToList();
    }
}
