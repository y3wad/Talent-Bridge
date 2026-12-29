using TalentBridge.Data;
using TalentBridge.Services;

namespace TalentBridge.Api;

/// <summary>
/// Finds skills for a field that narrows while one types, by their names in both languages (D102). The skills the list
/// starts with are known here with their Arabic names (<see cref="SkillNames"/>); the API finds those that challenges added.
/// The result has the stored names.
/// </summary>
public sealed class SkillSearch(ApiClient api, LanguageState language)
{
    /// <summary>The most skills in one answer, here and in the API.</summary>
    public const int Limit = 50;

    private Task<IReadOnlyList<string>?>? inUse;

    /// <summary>Every skill of the list, or null when it cannot be loaded.</summary>
    public async Task<IReadOnlyList<string>?> FindAsync(string typed, CancellationToken ct = default)
    {
        await Task.Delay(200, ct); // the next letter may be on its way
        return await GetAsync(new() { ["search"] = typed.Trim() }, ct) is { } names ? InOrder(names.Concat(SkillNames.Find(typed)), typed) : null;
    }

    /// <summary>Only the skills that open challenges ask for: for a filter. They are loaded once.</summary>
    public async Task<IReadOnlyList<string>?> FindInUseAsync(string typed, CancellationToken ct = default)
    {
        var names = await (inUse ??= GetAsync(new() { ["inUse"] = true }, default)).WaitAsync(ct);
        if (names is null)
        {
            inUse = null; // could not be loaded: ask again next time
            return null;
        }
        return InOrder(names.Where(name => ArabicText.Matches($"{name} {SkillNames.InArabic(name)}", typed)), typed);
    }

    private async Task<IReadOnlyList<string>?> GetAsync(Dictionary<string, object?> query, CancellationToken ct) =>
        (await api.GetAsync<List<NamedOption>>(Query.Of("api/skills", query), ct: ct)).Value?.Select(s => s.Name).ToList();

    // Names that start with the typed text come first. A challenge's own Arabic name of a skill the list has already is left out.
    private List<string> InOrder(IEnumerable<string> names, string typed) => names
        .Where(name => SkillNames.Stored(name).Equals(name, StringComparison.OrdinalIgnoreCase))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(name => typed.Trim().Length > 0 && !Starts(name, typed) && !Starts(SkillNames.InArabic(name), typed))
        .ThenBy(language.Skill, StringComparer.Create(language.Culture, ignoreCase: true))
        .Take(Limit).ToList();

    private static bool Starts(string name, string typed) =>
        ArabicText.ForSearch(name).StartsWith(ArabicText.ForSearch(typed), StringComparison.OrdinalIgnoreCase);
}
