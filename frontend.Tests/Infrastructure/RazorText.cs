using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace frontend.Tests.Infrastructure;

/// <summary>
/// Reads the .razor source files as text and finds what is written outside <c>L.T("عربي", "English")</c> (D95).
/// </summary>
public static partial class RazorText
{
    public static string Repository { get; } = FindRepository();
    public static string Frontend { get; } = Path.Combine(Repository, "4. frontend");

    /// <summary>The lines with Arabic letters that are neither inside a T(...) call nor in a comment.</summary>
    public static List<string> ArabicOutsideT(string source) =>
        WithoutComments(WithoutTranslations(source)).Split('\n')
            .Select((line, index) => (Text: line.Trim(), Number: index + 1))
            .Where(line => HasArabic(line.Text))
            .Select(line => $"line {line.Number}: {line.Text}")
            .ToList();

    /// <summary>The T("…", "…") calls written with two texts, as (Arabic, English).</summary>
    public static List<(string Arabic, string English)> Translations(string source) =>
        LiteralTranslation().Matches(source).Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();

    public static bool HasArabic(string text) => ArabicLetter().IsMatch(text);

    /// <summary>Removes every T(...) call with its arguments, keeping the line breaks so line numbers stay right.</summary>
    private static string WithoutTranslations(string source)
    {
        var kept = new StringBuilder();
        var from = 0;
        foreach (Match call in TranslationCall().Matches(source))
        {
            if (call.Index < from)
                continue; // inside a call that was already removed
            var end = EndOfCall(source, call.Index + call.Length);
            kept.Append(source, from, call.Index - from).Append('\n', source[call.Index..end].Count(c => c == '\n'));
            from = end;
        }
        return kept.Append(source, from, source.Length - from).ToString();
    }

    /// <summary>The position after the bracket that closes the call; brackets inside texts do not count.</summary>
    private static int EndOfCall(string source, int position)
    {
        var open = 1;
        var inText = false;
        for (; position < source.Length && open > 0; position++)
        {
            var c = source[position];
            if (inText && c == '\\')
                position++;
            else if (c == '"')
                inText = !inText;
            else if (!inText && c == '(')
                open++;
            else if (!inText && c == ')')
                open--;
        }
        return position;
    }

    private static string WithoutComments(string source) =>
        Comment().Replace(source, m => new string('\n', m.Value.Count(c => c == '\n')));

    private static string FindRepository([CallerFilePath] string thisFile = "")
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(thisFile)!);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "4. frontend")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("The repository folder was not found.");
    }

    [GeneratedRegex(@"\p{IsArabic}")]
    private static partial Regex ArabicLetter();

    [GeneratedRegex(@"\bT\(")]
    private static partial Regex TranslationCall();

    // two plain or interpolated texts
    [GeneratedRegex("""\bT\(\s*\$?"((?:[^"\\]|\\.)*)"\s*,\s*\$?"((?:[^"\\]|\\.)*)"\s*\)""")]
    private static partial Regex LiteralTranslation();

    // @* razor *@, <!-- html -->, /* c# */ and // to the end of the line (not the // of a link)
    [GeneratedRegex(@"@\*.*?\*@|<!--.*?-->|/\*.*?\*/|(?<![:""'])//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
