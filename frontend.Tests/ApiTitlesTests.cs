using System.Text.RegularExpressions;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The API's error titles in Arabic (D91, D98).</summary>
public partial class ApiTitlesTests
{
    // {email}, a call on it: {type.ToString().ToLowerInvariant()}, or a list: {string.Join(", ", emails)}
    [GeneratedRegex("""\{(?:string\.Join\(", ", \w+\)|\w+(?:\.\w+\(\))*)\}""")]
    private static partial Regex FilledIn();

    [Fact]
    public void Every_title_is_still_written_in_the_backend()
    {
        var backend = string.Join('\n', Directory.EnumerateFiles(Path.Combine(RazorText.Repository, "backend"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Select(File.ReadAllText));

        backend = FilledIn().Replace(backend, "{}");

        var gone = ApiTitles.Known.Except([ApiTitles.SessionEnded, ApiTitles.OtherAccount, ApiTitles.StepExpired])
            .Where(title => !backend.Contains('"' + FilledIn().Replace(title, "{}"))).ToList();

        Assert.True(gone.Count == 0, "No longer in the backend:\n" + string.Join('\n', gone));
    }

    [Fact]
    public void Every_title_has_an_arabic_text() =>
        Assert.All(ApiTitles.Known, title => Assert.True(RazorText.HasArabic(ApiTitles.InArabic(title)!), title));

    [Theory]
    [InlineData("This email is already registered.", "هذا البريد مسجّل من قبل.")]
    [InlineData("Too many sign-in attempts for this account. Try again in 4 minutes.", "محاولات دخول كثيرة إلى هذا الحساب.")] // the page counts the wait
    [InlineData("a.b@uni.example is already a member of this team.", "\u2068a.b@uni.example\u2069 عضو في هذا الفريق.")] // the parts that the backend fills in
    [InlineData("This challenge allows at most 4 team members, and the team is full.", "اكتمل الفريق: أقصى عدد لأعضائه في هذا التحدي \u20684\u2069.")]
    [InlineData("This challenge allows at most 4 team members.", "أقصى عدد لأعضاء الفريق في هذا التحدي \u20684\u2069.")]
    [InlineData("Cancel the invitations to students from other universities first: a@x.example, b@y.example.", "ألغِ أولاً دعوات الطلاب من جامعات أخرى: \u2068a@x.example, b@y.example\u2069.")]
    [InlineData("Something the backend added later.", null)]
    [InlineData("Something else. Try again in 4 minutes.", null)]
    [InlineData(null, null)]
    public void A_title_is_found_with_or_without_the_wait(string? title, string? arabic) =>
        Assert.Equal(arabic, ApiTitles.InArabic(title));

    [Theory]
    [InlineData(LanguageState.Arabic, "Use your university email address.", "استخدم بريدك الجامعي.")]
    [InlineData(LanguageState.Arabic, "Something new.", "Something new.")]
    [InlineData(LanguageState.English, "Use your university email address.", "Use your university email address.")]
    public void The_page_shows_it_in_its_own_language(string language, string title, string shown)
    {
        using var rig = new FormRig(language);

        var problem = rig.Render<ApiProblem>(p => p.Add(c => c.Error, new ApiError(400, title, null, new Dictionary<string, string[]>(), null, default)));

        Assert.Equal(shown, problem.Find(".api-problem-title").TextContent);
    }
}
