using System.Text.RegularExpressions;

namespace backend.Challenges;

/// <summary>The template sections the rules look at. Lists are already trimmed, with blank items removed.</summary>
public record ChallengeTemplate(
    string Title,
    string Description,
    string Goals,
    IReadOnlyList<string> Objectives,
    IReadOnlyList<string> Deliverables,
    IReadOnlyList<string> EvaluationCriteria,
    IReadOnlyCollection<string> Skills);

/// <summary>
/// The deterministic template rules ("Layer A" of the AI pipeline design, made stricter by D41). The backend runs them
/// on every post and edit, even when the AI service is down; a failure blocks the challenge (D37).
/// Missing sections are refused earlier by request validation (400).
/// </summary>
public static partial class ChallengeRules
{
    public const int MinDescriptionWords = 40;
    public const int MinGoalsWords = 15;
    public const int MinObjectives = 2;
    public const int MinObjectiveWords = 5;
    public const int MinEvaluationCriteria = 2;

    /// <summary>Whole items that say nothing, such as "n/a", "-", "xxx" or "test".</summary>
    private static readonly HashSet<string> EmptyItems = new(StringComparer.OrdinalIgnoreCase)
    {
        "n/a", "na", "none", "nothing", "test", "asdf", "etc", "etc.", "...", "?", "-", "x", "xx", "xxx"
    };

    public static List<string> Check(ChallengeTemplate t)
    {
        var reasons = new List<string>();

        if (t.Skills.Count == 0)
            reasons.Add("Missing required skills");
        if (CountWords(t.Description) < MinDescriptionWords)
            reasons.Add($"Description too short (at least {MinDescriptionWords} words)");
        if (CountWords(t.Goals) < MinGoalsWords)
            reasons.Add($"Goals too short (at least {MinGoalsWords} words)");
        if (t.Objectives.Count < MinObjectives)
            reasons.Add($"At least {MinObjectives} objectives");
        for (var i = 0; i < t.Objectives.Count; i++)
            if (CountWords(t.Objectives[i]) < MinObjectiveWords)
                reasons.Add($"Objective {i + 1} too short (at least {MinObjectiveWords} words)");
        if (t.EvaluationCriteria.Count < MinEvaluationCriteria)
            reasons.Add($"At least {MinEvaluationCriteria} evaluation criteria");

        var sections = Sections(t).ToList();
        foreach (var section in sections.Where(s => IsPlaceholder(s.Text)).Select(s => s.Name).Distinct())
            reasons.Add($"Placeholder text in {section}");
        reasons.AddRange(Repeats(sections.Where(s => s.Name != "Title")));

        return reasons;
    }

    public static int CountWords(string text) => Words().Matches(text).Count;

    private static IEnumerable<(string Name, string Text)> Sections(ChallengeTemplate t)
    {
        yield return ("Title", t.Title);
        yield return ("Description", t.Description);
        yield return ("Goals", t.Goals);
        foreach (var item in t.Objectives) yield return ("Objectives", item);
        foreach (var item in t.Deliverables) yield return ("Deliverables", item);
        foreach (var item in t.EvaluationCriteria) yield return ("Evaluation criteria", item);
    }

    private static bool IsPlaceholder(string text) =>
        EmptyItems.Contains(text.Trim()) || PlaceholderWords().IsMatch(text);

    /// <summary>The same text pasted into two sections, or twice into one list.</summary>
    private static IEnumerable<string> Repeats(IEnumerable<(string Name, string Text)> sections)
    {
        var seen = new Dictionary<string, string>();
        var reported = new HashSet<string>();
        foreach (var (name, text) in sections)
        {
            var key = Normalize(text);
            if (key.Length == 0)
                continue;
            if (!seen.TryAdd(key, name))
            {
                var first = seen[key];
                var reason = first == name ? $"Repeated item in {name}" : $"Same text in {first} and {name}";
                if (reported.Add(reason))
                    yield return reason;
            }
        }
    }

    private static string Normalize(string text) =>
        string.Join(' ', NonWord().Replace(text.ToLowerInvariant(), " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex(@"\S+")]
    private static partial Regex Words();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NonWord();

    [GeneratedRegex(@"\b(lorem ipsum|tbd|tba|todo|to be (determined|decided|announced|confirmed)|placeholder|coming soon)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex PlaceholderWords();
}
