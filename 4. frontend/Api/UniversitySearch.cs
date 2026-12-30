using TalentBridge.Data;

namespace TalentBridge.Api;

/// <summary>
/// Finds universities by name for a field that narrows while one types. The start of the list is loaded once. Usually
/// that is the whole list; then names are found in it, also when ا was typed for أ. A longer list is searched by the API.
/// </summary>
public sealed class UniversitySearch(ApiClient api)
{
    /// <summary>The most universities the API gives in one answer.</summary>
    public const int Limit = 50;

    private Task<IReadOnlyList<UniversityOption>?>? first;

    /// <summary>The names for the typed text, or null when they cannot be loaded.</summary>
    public async Task<IReadOnlyList<UniversityOption>?> FindAsync(string typed, CancellationToken ct = default)
    {
        var start = await (first ??= GetAsync("")).WaitAsync(ct);
        if (start is null)
        {
            first = null; // could not be loaded: ask again next time
            return null;
        }
        if (start.Count < Limit || string.IsNullOrWhiteSpace(typed))
            return start.Where(u => ArabicText.Matches(u.Name, typed)).ToList();

        await Task.Delay(250, ct); // the next letter may be on its way
        return await GetAsync(typed, ct);
    }

    /// <summary>Up to five universities whose name is like the typed one, the most alike first.</summary>
    public async Task<IReadOnlyList<UniversityOption>> AlikeAsync(string typed, CancellationToken ct = default)
    {
        var found = new List<UniversityOption>();
        foreach (var word in UniversityNames.Words(typed).Take(4))
            found.AddRange(await FindAsync(word, ct) ?? []);
        return found.DistinctBy(u => u.Id).Select(u => (University: u, Shared: UniversityNames.Shared(typed, u.Name)))
            .Where(u => u.Shared > 0).OrderByDescending(u => u.Shared).Take(5).Select(u => u.University).ToList();
    }

    private async Task<IReadOnlyList<UniversityOption>?> GetAsync(string typed, CancellationToken ct = default) =>
        (await api.GetAsync<List<UniversityOption>>($"api/universities?limit={Limit}&search={Uri.EscapeDataString(typed)}", ApiAuth.None, ct)).Value;
}
