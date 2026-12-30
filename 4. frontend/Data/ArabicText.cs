namespace TalentBridge.Data;

public static class ArabicText
{
    /// <summary>
    /// Text as it is compared in searches: Arabic letters that are often typed for one another become one
    /// (أ إ آ → ا, ة → ه, ى → ي), so "الاردنية" also finds "الأردنية".
    /// </summary>
    public static string ForSearch(string text) =>
        text.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ة', 'ه').Replace('ى', 'ي').Trim();

    /// <summary>True when every typed word is somewhere in the text, as in the API's university search. An empty text matches all.</summary>
    public static bool Matches(string text, string typed)
    {
        var name = ForSearch(text);
        return Words(ForSearch(typed)).All(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>True for the same name written with other spaces, capitals or forms of a letter.</summary>
    public static bool Same(string a, string b) =>
        Words(ForSearch(a)).SequenceEqual(Words(ForSearch(b)), StringComparer.OrdinalIgnoreCase);

    /// <summary>The text without spaces around it and with one space between words, as the API stores names (D68).</summary>
    public static string OneLine(string text) => string.Join(' ', Words(text));

    private static string[] Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
