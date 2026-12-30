namespace TalentBridge.Data;

/// <summary>
/// Finds the university of the list that a student may have meant with a typed name ("Univ. of Jordan", "الاردنيه"): names
/// that share a word, except the words that most universities have. A person decides (D116).
/// </summary>
public static class UniversityNames
{
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "جامعه", "جامعيه", "كليه", "كليات", "معهد", "university", "univ", "uni", "college", "institute", "the", "and", "for",
    };

    /// <summary>The words that tell one university from another, without the Arabic article.</summary>
    public static IReadOnlyList<string> Words(string name) =>
        new string(name.Select(c => char.IsLetter(c) ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(WithoutArticle).Where(word => word.Length > 2 && !Common.Contains(ArabicText.ForSearch(word))).Distinct().ToList();

    /// <summary>How many words of <paramref name="typed"/> are also in <paramref name="listed"/>.</summary>
    public static int Shared(string typed, string listed)
    {
        var words = Words(listed).Select(ArabicText.ForSearch).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Words(typed).Select(ArabicText.ForSearch).Count(words.Contains);
    }

    private static string WithoutArticle(string word) => word.StartsWith("ال") && word.Length > 4 ? word[2..] : word;
}
