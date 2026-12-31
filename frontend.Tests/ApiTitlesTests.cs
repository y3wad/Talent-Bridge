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
    // The parts of a text that the backend fills in while it runs
    [GeneratedRegex(@"\{\w*\}")]
    private static partial Regex FilledIn();

    /// <summary>What the English pages call differently (D134): solution, conversation, two-step verification, platform admin, lead representative.</summary>
    [GeneratedRegex(@"\b(submissions?|threads?|[Tt]wo-factor|ID image|TalentBridge staff|University challenges?|Public challenges?)\b|\bAdmins?\b|\blead\b(?! representative)")]
    public static partial Regex OldWord();

    private static readonly string[] Own = [ApiTitles.SessionEnded, ApiTitles.OtherAccount, ApiTitles.StepExpired];

    /// <summary>A new error in the backend needs its Arabic text in Api/ApiTitles.cs (D110).</summary>
    [Fact]
    public void Every_title_of_the_backend_has_an_arabic_text()
    {
        var missing = BackendTexts.Titles.Where(t => t.Text != ApiTitles.ServerError && !IsInArabic(t.Text)).Select(t => $"{t.Text}   [{t.Where}]").ToList();

        Assert.True(missing.Count == 0, "Add the Arabic text to Api/ApiTitles.cs:\n" + string.Join('\n', missing));
        Assert.True(BackendTexts.Titles.Count > 300, $"Only {BackendTexts.Titles.Count} titles were found: does the reader still understand the backend?");

        static bool IsInArabic(string title) => ApiTitles.InArabic(FilledIn().Replace(title, "7")) is { } arabic && RazorText.HasArabic(arabic);
    }

    [Fact]
    public void Every_title_is_still_written_in_the_backend()
    {
        var written = BackendTexts.Titles.Select(t => t.Text).ToHashSet();

        var gone = ApiTitles.Known.Except(Own).Where(title => !written.Contains(FilledIn().Replace(title, BackendText.Value))).ToList();

        Assert.True(gone.Count == 0, "No longer in the backend:\n" + string.Join('\n', gone));
        Assert.Contains(BackendTexts.Titles, t => t.Text == ApiTitles.ServerError);
    }

    /// <summary>What the reader of the backend's source finds, and what it leaves out.</summary>
    [Fact]
    public void The_reader_finds_a_title_however_it_is_written()
    {
        const string source = """
            class Service
            {
                const string Kept = "A title in a constant.";
                object A(bool many, int max) => many ? Fail(ServiceError.Conflict, "One of two.") : Fail(ServiceError.Conflict, $"At most {max} of them.");
                object B(string[] emails) => Fail(ServiceError.Validation, "No full stop here");
                object C(string[] emails) => Fail(ServiceError.Validation, $"Not these: {string.Join(", ", emails)}.");
                object D(TimeSpan wait) => Problem(statusCode: 429, title: "Too many of them. " + TryAgainIn(wait));
                object E() => (ServiceError.Forbidden, "Returned with its kind.");
                object F() => new ProblemDetails { Title = "Written in the body" };
                object G() => throw new HubException("closed");
                void H() => logger.LogWarning("Only for the log. {Id}", 1);
                void I() => throw new InvalidOperationException("Only for the programmer.");
                [Obsolete("Only for the compiler.")] void J() => context.Fail("Only inside sign-in.");
            }
            """;

        Assert.Equal(["A title in a constant.", "One of two.", "At most {} of them.", "No full stop here", "Not these: {}.", "Too many of them.", "Returned with its kind.",
            "Written in the body", "closed"], BackendTexts.TitlesIn("Teams/Service.cs", source).Select(t => t.Text));
        Assert.Equal(["Only a pending one."], BackendTexts.TitlesIn("Models/Team.cs", """class Team { void A() => throw new InvalidOperationException("Only a pending one."); }""").Select(t => t.Text));
        Assert.Empty(BackendTexts.TitlesIn("Email/EmailTexts.cs", """class Texts { string A = "Your code is here."; }"""));
    }

    [Fact]
    public void Every_title_has_an_arabic_text() =>
        Assert.All(ApiTitles.Known, title => Assert.True(RazorText.HasArabic(ApiTitles.InArabic(title)!), title));

    [Fact]
    public void Every_english_text_belongs_to_a_title() => Assert.Empty(ApiTitles.OwnEnglish.Keys.Except(ApiTitles.Known));

    /// <summary>A new title with such a word needs its text in Api/ApiTitles.English.cs.</summary>
    [Fact]
    public void An_english_page_shows_every_title_in_its_own_words()
    {
        var shown = BackendTexts.Titles.Select(t => FilledIn().Replace(t.Text, "7")).Select(t => ApiTitles.InEnglish(t) ?? t).Distinct();

        Assert.Empty(shown.Where(t => OldWord().IsMatch(t)));
        Assert.Matches(OldWord(), "Only an Admin can do this.");
        Assert.DoesNotMatch(OldWord(), "Only a platform admin or the lead representative can do this.");
    }

    [Theory]
    [InlineData("This email is already registered.", "هذا البريد مسجّل من قبل.")]
    [InlineData("Too many sign-in attempts for this account. Try again in 4 minutes.", "محاولات دخول كثيرة إلى هذا الحساب.")] // the page counts the wait
    [InlineData("a.b@uni.example is already a member of this team.", "\u2068a.b@uni.example\u2069 عضو في هذا الفريق.")] // the parts that the backend fills in
    [InlineData("This challenge allows at most 4 team members, and the team is full.", "اكتمل الفريق: أقصى عدد لأعضائه في هذا التحدي \u20684\u2069.")]
    [InlineData("This challenge allows at most 4 team members.", "أقصى عدد لأعضاء الفريق في هذا التحدي \u20684\u2069.")]
    [InlineData("Cancel the invitations to students from other universities first: a@x.example, b@y.example.", "ألغِ أولاً دعوات الطلاب من جامعات أخرى: \u2068a@x.example, b@y.example\u2069.")]
    [InlineData("Too many two-factor attempts from this network. Try again later.", "محاولات كثيرة لرمز التحقق من هذه الشبكة.")]
    [InlineData("Reward 2: A cash reward needs an amount above zero.", "الجائزة رقم \u20682\u2069: \u2068تحتاج الجائزة النقدية إلى مبلغ أكبر من صفر.\u2069")] // an error in an error
    [InlineData("Evaluation criteria must have at least one item.", "اكتب بنداً واحداً على الأقل في: \u2068معايير التقييم\u2069.")] // the name of a section
    [InlineData("This university has no major named \"Law\". Pick one of its majors.", "لا يوجد في هذه الجامعة تخصص باسم \u2068Law\u2069. اختر أحد تخصصاتها.")]
    [InlineData("Something the backend added later.", null)]
    [InlineData("Something else. Try again in 4 minutes.", null)]
    [InlineData(null, null)]
    public void A_title_is_found_with_or_without_the_wait(string? title, string? arabic) =>
        Assert.Equal(arabic, ApiTitles.InArabic(title));

    [Theory]
    [InlineData(LanguageState.Arabic, "Use your university email address.", "استخدم بريدك الجامعي.")]
    [InlineData(LanguageState.Arabic, "Something new.", "Something new.")]
    [InlineData(LanguageState.English, "Use your university email address.", "Use your university email address.")]
    [InlineData(LanguageState.English, "Submission not found.", "This solution was not found.")]
    public void The_page_shows_it_in_its_own_language(string language, string title, string shown)
    {
        using var rig = new FormRig(language);

        var problem = rig.Render<ApiProblem>(p => p.Add(c => c.Error, new ApiError(400, title, null, new Dictionary<string, string[]>(), null, default)));

        Assert.Equal(shown, problem.Find(".api-problem-title").TextContent);
    }

    /// <summary>"Not Found" under "This item was not found." says nothing more, and in Arabic it would be the only English word.</summary>
    [Theory]
    [InlineData(400, "Bad Request")]
    [InlineData(400, "One or more validation errors occurred.")]
    [InlineData(401, "Unauthorized")]
    [InlineData(403, "Forbidden")]
    [InlineData(404, "Not Found")]
    [InlineData(415, "Unsupported Media Type")]
    [InlineData(429, "Too Many Requests")]
    [InlineData(500, "Something went wrong on our side. Try again later.")]
    [InlineData(500, "An error occurred while processing your request.")]
    [InlineData(502, "Bad Gateway")]
    public void A_title_that_only_names_the_status_is_left_out(int status, string title)
    {
        foreach (var language in new[] { LanguageState.Arabic, LanguageState.English })
        {
            using var rig = new FormRig(language);
            var error = new ApiError(status, title, null, new Dictionary<string, string[]>(), null, default);

            var problem = rig.Render<ApiProblem>(p => p.Add(c => c.Error, error));

            Assert.Empty(problem.FindAll(".api-problem-title"));
            Assert.Equal(error.Message(rig.Language), problem.Find("strong").TextContent);
        }
    }
}
