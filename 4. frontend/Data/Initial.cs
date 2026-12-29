namespace TalentBridge.Data;

/// <summary>The coloured letter that stands for a person, a team or an organization.</summary>
public static class Initial
{
    private static readonly string[] Colors = ["blue", "purple", "green", "pink", "orange"];

    /// <summary>The first letter or digit of a name, without the Arabic article: ج for "الجامعة الأردنية".</summary>
    public static string Of(string? name)
    {
        var word = (name ?? "").SkipWhile(c => !char.IsLetterOrDigit(c)).TakeWhile(c => !char.IsWhiteSpace(c)).ToArray();
        if (word.Length == 0)
            return "؟";
        var letter = word is ['ا', 'ل', _, _, ..] ? word[2] : word[0];
        return char.ToUpperInvariant(letter).ToString();
    }

    /// <summary>Always the same colour for the same thing.</summary>
    public static string Color(string? key) => Colors[(key ?? "").Aggregate(0, (sum, c) => (sum * 31 + c) % 1009) % Colors.Length];
}
