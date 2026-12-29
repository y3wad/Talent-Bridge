using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;
using TalentBridge.Data;

namespace frontend.Tests;

/// <summary>What the ID check noticed, in Arabic (D116), compared with the texts in the service's source.</summary>
public partial class IdCheckReasonsTests
{
    private static readonly string Sources = string.Join('\n', Directory.EnumerateFiles(Path.Combine(RazorText.Repository, "ai", "id-service", "app"), "*.py", SearchOption.AllDirectories)
        .Select(File.ReadAllText));

    [GeneratedRegex(@"\{[^{}]+\}")]
    private static partial Regex Parts();

    // soft("..."), hard(f"..."), Finding("..."), notes.append("..."), the MRZ's message and what is added to it, and the detector's own line
    [GeneratedRegex("""(?:(?:soft|hard|Finding|notes\.append)\(|message = |message \+ |over = \[\s*)f?"([^"]+)["]""")]
    private static partial Regex Written();

    private static string Same(string text) => Parts().Replace(text, "{}");

    private static List<string> InTheService()
    {
        var written = Written().Matches(Sources).Select(m => Same(m.Groups[1].Value)).Distinct().ToList();
        var added = Assert.Single(written, t => t.StartsWith(' ')); // "... The MRZ was hard to read"
        written.Remove(added);
        written.Add(Assert.Single(written, t => t.StartsWith("MRZ")) + added);
        return written;
    }

    [Fact]
    public void Every_reason_has_an_arabic_text_and_none_is_left_over()
    {
        var known = IdCheckReasons.Known.Select(Same).ToHashSet();
        var written = InTheService();

        Assert.True(written.Count >= 25, string.Join('\n', written));
        Assert.Equal([], written.Except(known));
        Assert.Equal([], known.Except(written));
    }

    [Fact]
    public void Every_part_that_is_named_is_the_services()
    {
        foreach (var part in IdCheckReasons.KnownParts)
            Assert.Contains($"\"{part}\"", Sources);
        Assert.Equal(Regex.Matches(Sources, @"Crop\(""([^""]+)""").Select(m => m.Groups[1].Value).ToHashSet(),
            IdCheckReasons.KnownParts.Take(3).ToHashSet());
        Assert.Equal(Regex.Matches(Sources, @"failures\.append\(""([^""]+)""").Select(m => m.Groups[1].Value).ToHashSet(),
            IdCheckReasons.KnownParts.Skip(3).ToHashSet());
    }

    [Theory]
    [InlineData("The full card looks AI-generated or edited (detector score 0.93).", "يبدو \u2068شكل البطاقة كاملة\u2069 مولَّداً بالذكاء الاصطناعي أو معدَّلاً (درجة الكاشف \u20680.93\u2069).")]
    [InlineData("MRZ check digits do not match (birth date, overall).", "أرقام التحقق في السطر المقروء آلياً (MRZ) غير متطابقة (\u2068تاريخ الميلاد، الرقم الإجمالي\u2069).")]
    [InlineData("MRZ check digits do not match (birth date). The MRZ was hard to read, so this may be a reading error.", "أرقام التحقق في السطر المقروء آلياً (MRZ) غير متطابقة (\u2068تاريخ الميلاد\u2069). كانت قراءته صعبة، فقد يكون خطأ في القراءة.")]
    [InlineData("A QRCode code links to id.uni.example; the Admin can open it to confirm the card.", "رمز \u2068QRCode\u2069 على البطاقة يفتح موقع \u2068id.uni.example\u2069، ويمكنك فتحه للتأكد من البطاقة.")]
    [InlineData("A new reason.", "A new reason.")]
    public void What_is_filled_in_stays(string reason, string arabic)
    {
        Assert.Equal(arabic, IdCheckReasons.Of(reason, english: false));
        Assert.Equal(reason, IdCheckReasons.Of(reason, english: true));
    }
}
