using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.Evaluator;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Pages.University;
using TalentBridge.Components.Shared;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>
/// Pages in both languages (D95). The first tests read the source files: no Arabic outside L.T(...). The others draw
/// the pages: in English nothing is Arabic, in Arabic nothing is English.
/// </summary>
public partial class TranslationTests
{
    // The languages are named in their own language in both versions.
    private static readonly string[] LanguageNames = LanguageState.Choices.SelectMany(c => new[] { c.Name, c.Short }).ToArray();

    // What stays in Latin letters on an Arabic page: names, addresses and the sample skills.
    private static readonly string[] LatinOnArabicPages =
        ["TalentBridge", "LinkedIn", "X", "Instagram", "YouTube", "Machine Learning", "UI/UX", "JavaScript", "Python", "Java", "Web Development", "AI", "Problem Solving", "Teamwork"];

    /// <summary>The marked pages, every layout and shared component, and the router's "not found" page.</summary>
    private static IEnumerable<string> TranslatedFiles()
    {
        var components = Path.Combine(RazorText.Frontend, "Components");
        var pages = Directory.EnumerateFiles(Path.Combine(components, "Pages"), "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("@attribute [Translated]"));
        return pages
            .Concat(Directory.EnumerateFiles(Path.Combine(components, "Layout"), "*.razor"))
            .Concat(Directory.EnumerateFiles(Path.Combine(components, "Shared"), "*.razor"))
            .Append(Path.Combine(components, "Routes.razor"));
    }

    public static TheoryData<string> Files() =>
        new(TranslatedFiles().Select(file => Path.GetRelativePath(RazorText.Frontend, file).Replace('\\', '/')));

    public static TheoryData<Type> Pages() => new(PageRig.TranslatedPages);

    public static TheoryData<Type> Layouts() =>
        new(typeof(PublicLayout), typeof(AppLayout), typeof(CompanyLayout), typeof(UniversityLayout), typeof(EvaluatorLayout), typeof(AdminLayout));

    // ---------- the source files ----------

    [Theory]
    [MemberData(nameof(Files))]
    public void A_translated_page_has_no_arabic_outside_T(string file)
    {
        var found = RazorText.ArabicOutsideT(File.ReadAllText(Path.Combine(RazorText.Frontend, file)));

        Assert.True(found.Count == 0, $"{file} has Arabic text outside L.T(\"عربي\", \"English\"):\n" + string.Join('\n', found));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Every_T_has_arabic_first_and_english_second(string file) =>
        Assert.All(RazorText.Translations(File.ReadAllText(Path.Combine(RazorText.Frontend, file))), t =>
        {
            Assert.True(RazorText.HasArabic(t.Arabic), $"No Arabic in the first text: {t}");
            Assert.False(RazorText.HasArabic(t.English) || string.IsNullOrWhiteSpace(t.English), $"No English in the second text: {t}");
        });

    [Fact]
    public void The_first_translated_pages_are_marked() =>
        Assert.Superset(new HashSet<Type> { typeof(Home), typeof(Login), typeof(Register), typeof(Settings), typeof(Dashboard), typeof(Challenges), typeof(ChallengeDetails), typeof(Projects), typeof(Team), typeof(SubmitSolution),
            typeof(AdminDashboard), typeof(AdminApplications), typeof(AdminApplication), typeof(AdminChallenges), typeof(AdminChallenge), typeof(AdminOrganizations), typeof(AdminOrganization), typeof(AdminUsers), typeof(CompanyPeople), typeof(UniversityPeople),
            typeof(CompanyChallenges), typeof(CompanyNewChallenge), typeof(CompanyChallenge), typeof(CompanySolution),
            typeof(UniversityChallenges), typeof(UniversityNewChallenge), typeof(UniversityChallenge), typeof(UniversitySolution),
            typeof(UniversityDashboard), typeof(UniversityRequests), typeof(UniversityStudents), typeof(UniversityTransfers), typeof(UniversityColleges), typeof(AdminStudents),
            typeof(EvaluatorDashboard), typeof(EvaluatorChallenges), typeof(EvaluatorNewChallenge), typeof(EvaluatorChallenge), typeof(EvaluatorSolution),
            typeof(Profile), typeof(CompanyProfile), typeof(UniversityProfile), typeof(EvaluatorProfile), typeof(AdminProfile), typeof(CompanyDashboard),
            typeof(CompanySettings), typeof(UniversitySettings), typeof(EvaluatorSettings), typeof(AdminSettings), typeof(TalentBridge.Components.Pages.NotFound) }, PageRig.TranslatedPages.ToHashSet());

    [Theory]
    [InlineData("<h1>مرحباً</h1>", 1)]                                                     // text
    [InlineData("<input placeholder=\"الاسم\">", 1)]                                       // an attribute
    [InlineData("@code { string s = \"طالب\"; }", 1)]                                      // code
    [InlineData("<a>@L.T(\"نعم (أ)\", \"Yes\") لا</a>", 1)]                                // after a call, with a bracket in its text
    [InlineData("@L.T(\"نعم\",\n \"Yes\")\n<p>لا</p>", 1)]                                 // after a call over two lines
    [InlineData("<a href=\"https://x.example\">لا</a>", 1)]                                // after a link
    [InlineData("<h1>@L.T(\"مرحباً\", \"Hello\")</h1>", 0)]
    [InlineData("@(on ? L.T(\"نعم\", \"Yes\") : L.T(\"لا\", \"No\"))", 0)]
    [InlineData("@* عربي *@ <!-- عربي --> @code { // عربي\n /* عربي */ }", 0)]              // comments
    public void The_check_finds_arabic_outside_T_and_only_there(string source, int expected) =>
        Assert.Equal(expected, RazorText.ArabicOutsideT(source).Count);

    // ---------- the drawn pages ----------

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task An_english_page_shows_no_arabic(Type page)
    {
        await using var rig = await RigFor(page, LanguageState.English);

        AssertEnglish(await rig.DrawPageAsync(page));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task An_arabic_page_shows_no_english(Type page)
    {
        await using var rig = await RigFor(page, LanguageState.Arabic);

        AssertArabic(await rig.DrawPageAsync(page));
    }

    [Theory]
    [MemberData(nameof(Layouts))]
    public async Task Every_layout_has_the_switch_and_both_languages(Type layout)
    {
        foreach (var language in new[] { LanguageState.Arabic, LanguageState.English })
        {
            await using var rig = new PageRig(language);
            var html = await rig.DrawLayoutAsync(layout);

            Assert.Contains("class=\"lang-switch\"", html);
            if (language == LanguageState.English)
                AssertEnglish(html);
            else
                AssertArabic(html);
        }
    }

    [Fact]
    public async Task A_page_that_is_not_translated_stays_arabic_with_its_layout_when_english_is_chosen()
    {
        await using var rig = new PageRig(LanguageState.English);
        await rig.Client.SignInAsync();

        var html = await rig.DrawPageAsync(typeof(Notifications));

        Assert.False(rig.Language.IsEnglish);
        Assert.Equal(LanguageState.English, rig.Language.Language); // the choice is kept for the pages that have it
        Assert.Contains("class=\"language-note\"", html);
        Assert.Contains("التحديات", PageRig.Texts(html)); // the layout too
        Assert.DoesNotContain("Challenges", html);
    }

    /// <summary>There is no C# without the connection, so this box holds both languages and the CSS shows one.</summary>
    [Fact]
    public async Task The_connection_lost_box_has_every_text_in_both_languages()
    {
        await using var rig = new PageRig();
        var html = await rig.DrawAsync(builder => { builder.OpenComponent<TalentBridge.Components.ReconnectBox>(0); builder.CloseComponent(); });

        var parts = ReconnectPart().Matches(html).Select(m => m.Value).ToList();
        Assert.Equal(6, parts.Count);
        Assert.All(parts, part =>
        {
            Assert.True(RazorText.HasArabic(LanguagePart("ar").Match(part).Groups[1].Value), part);
            Assert.Matches(LatinLetters(), LanguagePart("en").Match(part).Groups[1].Value);
            Assert.False(RazorText.HasArabic(LanguagePart("en").Match(part).Groups[1].Value), part);
        });

        static Regex LanguagePart(string language) => new($"<span lang=\"{language}\">([^<]+)</span>");
    }

    [GeneratedRegex("<(p|button)[ >].*?</\\1>", RegexOptions.Singleline)]
    private static partial Regex ReconnectPart();

    // The sample name on the account comes from the test, not from the page.
    private static async Task<PageRig> RigFor(Type page, string language)
    {
        var rig = new PageRig(language);
        if (page == typeof(Login) || page == typeof(Register) || page == typeof(Home))
            return rig;
        var role = page.Namespace == typeof(AdminUsers).Namespace ? Roles.Admin
            : page.Namespace == typeof(EvaluatorDashboard).Namespace ? Roles.Evaluator
            : page.Namespace == typeof(CompanyPeople).Namespace || page.Namespace == typeof(UniversityPeople).Namespace ? Roles.Representative
            : Roles.Student;
        await rig.Client.SignInAsync(name: language == LanguageState.English ? "Sara Ahmad" : "سارة أحمد", role: role);
        return rig;
    }

    private static void AssertEnglish(string html)
    {
        var arabic = PageRig.Texts(html).Where(t => RazorText.HasArabic(t) && !LanguageNames.Contains(t)).ToList();
        Assert.True(arabic.Count == 0, "Arabic on an English page:\n" + string.Join('\n', arabic));
    }

    private static void AssertArabic(string html)
    {
        var english = PageRig.Texts(html)
            .Where(t => LatinLetters().IsMatch(t) && !RazorText.HasArabic(t) && !Address().IsMatch(t)
                        && !LanguageNames.Contains(t) && !LatinOnArabicPages.Contains(t))
            .ToList();
        Assert.True(english.Count == 0, "English on an Arabic page:\n" + string.Join('\n', english));
    }

    [GeneratedRegex("[A-Za-z]")]
    private static partial Regex LatinLetters();

    // an email address, a link, or a phone pattern
    [GeneratedRegex(@"^\S+@\S+$|^https?://\S+$|^\+[\dX ]+$")]
    private static partial Regex Address();
}
