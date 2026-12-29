using System.Text.RegularExpressions;

namespace TalentBridge.Data;

/// <summary>
/// English texts of the backend with their Arabic. A name in braces stands for a part that the backend fills in, such as
/// an email or a number: "{email} is already a member of this team."
/// </summary>
public sealed partial class FilledTexts(IReadOnlyDictionary<string, string> arabic)
{
    private readonly List<(Regex English, string Arabic)> patterns = arabic.Where(t => FilledIn().IsMatch(t.Key))
        .Select(t => (new Regex($"^{EscapedFilledIn().Replace(Regex.Escape(t.Key), "(?<$1>.+)")}$", RegexOptions.CultureInvariant), t.Value))
        .ToList();

    /// <summary>The Arabic text, or null when this one is not known. <paramref name="translate"/> gives a filled-in part in Arabic.</summary>
    public string? InArabic(string english, Func<string, string>? translate = null)
    {
        if (arabic.TryGetValue(english, out var whole))
            return whole;
        foreach (var (pattern, text) in patterns)
        {
            // The two marks keep the direction of what is filled in.
            if (pattern.Match(english) is { Success: true } match)
                return FilledIn().Replace(text, part =>
                {
                    var value = match.Groups[part.Groups[1].Value].Value;
                    return $"\u2068{translate?.Invoke(value) ?? value}\u2069";
                });
        }
        return null;
    }

    [GeneratedRegex(@"\{(\w+)}")]
    private static partial Regex FilledIn();

    [GeneratedRegex(@"\\\{(\w+)}")]
    private static partial Regex EscapedFilledIn();
}
