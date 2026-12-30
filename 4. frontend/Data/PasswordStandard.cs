using System.Buffers;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace TalentBridge.Data;

/// <summary>One rule of the password standard (D129), in the order in which the pages show them.</summary>
public enum PasswordRule { Length, CapitalLetter, SmallLetter, Number, EnglishLetters, NotCommon, NotPersonal }

/// <summary>
/// The standard for every new password (D129). Passwords from before it keep working. This file and common-passwords.gz are
/// in the backend, which decides, and in the website, which ticks the rules off while somebody types: PasswordStandardTests
/// in frontend.Tests fails when they differ.
/// </summary>
public static partial class PasswordStandard
{
    public const int MinLength = 8;

    // A shorter part of a name is in too many words.
    private const int ShortestNamePart = 3;

    private static readonly SearchValues<char> SmallLetters = SearchValues.Create("abcdefghijklmnopqrstuvwxyz");
    private static readonly Lazy<HashSet<string>> Common = new(ReadCommon);

    /// <summary>The rules that this password breaks for the person with this email address and name; empty when it is fine.</summary>
    public static IReadOnlyList<PasswordRule> Broken(string? password, string? email, string? name)
    {
        password ??= "";
        var broken = new List<PasswordRule>();
        void Check(PasswordRule rule, bool kept) { if (!kept) broken.Add(rule); }

        Check(PasswordRule.Length, password.Length >= MinLength);
        Check(PasswordRule.CapitalLetter, password.Any(char.IsAsciiLetterUpper));
        Check(PasswordRule.SmallLetter, password.Any(char.IsAsciiLetterLower));
        Check(PasswordRule.Number, password.Any(char.IsAsciiDigit));
        Check(PasswordRule.EnglishLetters, password.All(c => char.IsAsciiLetter(c) || !char.IsLetter(c)));
        Check(PasswordRule.NotCommon, !IsCommon(password));
        Check(PasswordRule.NotPersonal, !IsPersonal(password, email, name));
        return broken;
    }

    /// <summary>True also when only capitals, or numbers and symbols at the end, make the difference: "Password2026!".</summary>
    public static bool IsCommon(string password)
    {
        var small = password.ToLowerInvariant();
        return Common.Value.Contains(small) || Word(small) is { Length: > 0 } word && Common.Value.Contains(word);
    }

    /// <summary>True when it holds a part of the name, or the address, what is before its @, or a word in there.</summary>
    public static bool IsPersonal(string password, string? email, string? name)
    {
        var mailbox = email?.Trim().Split('@')[0] ?? "";
        return NotLetters().Split($"{name} {mailbox}").Append(mailbox)
            .Any(part => part.Length >= ShortestNamePart && password.Contains(part, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>What is left without the numbers and symbols at the end.</summary>
    private static string Word(string small) => small[..(small.AsSpan().LastIndexOfAny(SmallLetters) + 1)];

    /// <summary>
    /// The 10,000 most common passwords of published leaks, and their words without the numbers and symbols at the end.
    /// Source: Pwdb-Public by Ata Hakçıl (MIT licence), as in SecLists ("Pwdb_top-10000.txt"), in small letters.
    /// </summary>
    private static HashSet<string> ReadCommon()
    {
        var assembly = typeof(PasswordStandard).Assembly;
        using var file = assembly.GetManifestResourceStream("common-passwords.gz")
            ?? throw new InvalidOperationException("The list of common passwords is missing from the program.");
        using var reader = new StreamReader(new GZipStream(file, CompressionMode.Decompress));
        var found = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            found.Add(line);
            if (Word(line) is { Length: > 0 } word)
                found.Add(word);
        }
        return found;
    }

    [GeneratedRegex(@"[^\p{L}\p{M}]+")]
    private static partial Regex NotLetters();
}
