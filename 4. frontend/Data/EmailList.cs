using System.Text.RegularExpressions;

namespace TalentBridge.Data;

/// <summary>Email addresses that were typed or pasted into one field, one per line or with commas or spaces between them.</summary>
public static partial class EmailList
{
    private static readonly char[] Between = [' ', '\t', '\r', '\n', '\u00A0', ',', ';', '،', '؛'];

    /// <summary>The addresses, each once, and the parts that are not an address.</summary>
    public static (IReadOnlyList<string> Emails, IReadOnlyList<string> Wrong) Read(string? text)
    {
        var parts = (text ?? "").Split(Between, StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToLookup(p => Address().IsMatch(p));
        return (parts[true].ToList(), parts[false].ToList());
    }

    // Only what is surely wrong is refused here: the API looks for the student.
    [GeneratedRegex(@"^[^@]+@[^@.]+(\.[^@.]+)+$")]
    private static partial Regex Address();
}
