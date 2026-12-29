using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.Evaluator;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Pages.University;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The profile page of every role, the menus that lead to it, and the page for an address that does not exist (D121).</summary>
public class ProfileTests
{
    private const string Me = "api/auth/me", Mine = "api/submissions/mine";

    /// <summary>The numbers under the name: "Wins 1".</summary>
    private static string[] Numbers<T>(IRenderedComponent<T> page) where T : IComponent =>
        [.. page.FindAll(".head-numbers div").Select(n => $"{n.Children[0].TextContent} {n.Children[1].TextContent}")];

    /// <summary>The rows of the box with the details: "Email s@uni.example".</summary>
    private static string[] Facts<T>(IRenderedComponent<T> page, int box = 0) where T : IComponent =>
        [.. page.FindAll("dl.facts")[box].QuerySelectorAll("dt").Select(t => Shown.Words($"{t.TextContent} {t.NextElementSibling!.TextContent}"))];

    private static IRenderedComponent<T> Ready<T>(IRenderedComponent<T> page) where T : IComponent
    {
        page.WaitForAssertion(() => Assert.True(page.Has(".profile-head")));
        return page;
    }

    // ---------- a student ----------

    private static StudentRig Student(string language = LanguageState.English)
    {
        var rig = new StudentRig(language);
        var s = rig.Sample;
        return rig.Answer(Me, new MeResponse(Samples.Me, Roles.Student, s.Leader.FullName, 1, true, new(110, s.Colleges[0].Majors[0].Name), s.Engineering, false))
            .Answer("api/teams", new[] { s.FinishedTeam, s.JoinedTeam })
            .Answer(Mine, new[] { s.Win, s.Solution with { Id = 71, SubmittedAt = Samples.Now } });
    }

    [Fact]
    public void A_students_profile()
    {
        using var rig = Student();
        var page = Ready(rig.Open<Profile>());

        Assert.Equal("Sara Ahmad", Shown.Words(page.Find("h1").TextContent));
        Assert.Equal(["Challenges joined 2", "Solutions sent 2", "With a result 1", "Wins 1"], Numbers(page));
        Assert.Equal(["Name Sara Ahmad", "Email s@uni.example", "University Example University", "College Engineering", $"Major {rig.Sample.Colleges[0].Majors[0].Name}"], Facts(page));
        Assert.Equal($"team/{Samples.TeamId}/solution", page.Find(".win h3 a").GetAttribute("href"));
        Assert.Contains("500", page.Text(".win"));
        Assert.Equal(2, page.FindAll(".row-card").Count);
        Assert.Contains("Your college's representatives can change your major.", page.Text());
    }

    [Theory]
    [InlineData(true, "Choose your major on the home page")]
    [InlineData(false, "Your major is checked against your student ID.")]
    public void Without_a_major_the_profile_says_how_to_get_one(bool mayChoose, string text)
    {
        using var rig = new StudentRig().Answer(Me, new MeResponse(Samples.Me, Roles.Student, "Sara Ahmad", 1, true, MayChooseMajor: mayChoose))
            .Answer("api/universities", new[] { new UniversityOption(1, "Example University", true, "uni.example") });
        var page = Ready(rig.Open<Profile>());

        Assert.Contains(text, page.Text());
        Assert.Contains("University Example University", Facts(page)); // no team knows it yet, the public list does
        Assert.Contains("You have not sent a solution yet.", page.Text());
    }

    [Fact]
    public void A_profile_without_an_answer_can_try_again()
    {
        using var rig = Student().Refuse(Mine, HttpStatusCode.InternalServerError, "An unexpected error occurred.");
        var page = rig.Open<Profile>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Try again")));

        rig.Answer(Mine, Array.Empty<object>());
        page.Button("Try again").Click();

        Ready(page);
    }

    // ---------- an organization ----------

    [Fact]
    public void A_companys_profile()
    {
        using var rig = new CompanyRig();
        var s = rig.Sample;
        var closed = s.Challenge with { Id = Guid.NewGuid(), Status = ChallengeStatus.Closed, CompletedByTeamId = Samples.TeamId, Moderation = new(0.9, null, Samples.Now, null, null, null) };
        rig.On("api/challenges", request => FakeApi.Json(HttpStatusCode.OK, Samples.Json(Samples.Page(request.Query.Contains("status=Closed") ? closed : s.Challenge))))
            .Answer($"api/challenges/{closed.Id}/submissions", new[] { s.Win, s.Solution with { Id = 72 } });
        var page = Ready(rig.Open<CompanyProfile>());

        Assert.Equal(["Open challenges 12", "With a winner 3", "Solutions received 45", "Job offers accepted 8"], Numbers(page));
        Assert.Equal(["Name Example Company", "Type Company", "City Amman", "Here since 26 November 2026"], Facts(page));
        Assert.Equal(["company/new-challenge", "company/challenges", $"company/challenges/{Samples.ChallengeId}", "company/solutions/70", "company/support/new", "company/people"],
            page.FindAll("main a").Select(a => a.GetAttribute("href"))); // no colleges, and only the solution that won
        Assert.Contains("Samer Ali", page.Text(".plain-list"));
    }

    [Fact]
    public void A_universitys_profile()
    {
        using var rig = new UniversityRig();
        var page = Ready(rig.Open<UniversityProfile>());

        Assert.Contains("Students 1,200", Numbers(page));
        Assert.Contains("Email domain uni.example", Facts(page));
        Assert.Contains("Partner university", page.Text(".verified"));
        Assert.Equal(["Engineering 25 students", "Science 1 student"], Facts(page, 1));
        Assert.Contains("Nour Hasan", page.Text(".plain-list"));
        Assert.DoesNotContain("Rami Zaid", page.Text(".plain-list")); // disabled

        using var college = new UniversityRig(college: 11);
        Assert.Contains("Students of your college 1,200", Numbers(Ready(college.Open<UniversityProfile>())));
    }

    /// <summary>The numbers are extra: without them the profile still stands.</summary>
    [Fact]
    public void Without_the_numbers_the_profile_shows_a_dash()
    {
        using var rig = new CompanyRig().Refuse("api/statistics", HttpStatusCode.InternalServerError, "Oops");
        Assert.Equal(["Open challenges –", "With a winner –", "Solutions received –", "Job offers accepted –"], Numbers(Ready(rig.Open<CompanyProfile>())));

        rig.Refuse("api/organizations/9", HttpStatusCode.InternalServerError, "Oops");
        var page = rig.Open<CompanyProfile>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Try again")));
    }

    // ---------- an evaluator and an Admin ----------

    [Fact]
    public void An_evaluators_profile()
    {
        using var rig = new EvaluatorRig();
        rig.Answer("api/challenges", Samples.Page(rig.Sample.Challenge));
        var page = Ready(rig.Open<EvaluatorProfile>());

        Assert.Equal("Dana Faris", Shown.Words(page.Find("h1").TextContent));
        Assert.Equal(["Solutions scored 21", "Waiting to be scored 6"], Numbers(page));
        Assert.Contains("Organization Example Company", Facts(page));

        rig.Answer("api/challenges", Samples.Page()); // before the first challenge the API does not tell the name
        Assert.DoesNotContain(Facts(Ready(rig.Open<EvaluatorProfile>())), f => f.StartsWith("Organization"));
    }

    [Fact]
    public void An_admins_profile()
    {
        using var rig = new AdminRig();
        var s = rig.Sample;
        rig.Answer("api/admin/staff", s.Staff).Answer(ThreadSummaryResponse.List, new[] { s.Talk, s.Report, s.OldTalk });
        var page = Ready(rig.Open<AdminProfile>());

        Assert.Equal("Huda Salem", Shown.Words(page.Find("h1").TextContent));
        Assert.Equal(["Your open conversations 1", "Closed ones 1", "Admins 2"], Numbers(page)); // Report is nobody's, one Admin is disabled
        Assert.Equal(["Name Huda Salem", "Job title Moderator", $"Email {Samples.Admin}", "Account type Platform admin"], Facts(page));
        Assert.Equal("admin/support/61", Assert.Single(page.FindAll(".row-card a")).GetAttribute("href"));
    }

    // ---------- the menus ----------

    public static TheoryData<Type, string> Menus => new()
    {
        { typeof(AppLayout), "" }, { typeof(CompanyLayout), "company/" }, { typeof(UniversityLayout), "university/" },
        { typeof(EvaluatorLayout), "evaluator/" }, { typeof(AdminLayout), "admin/" },
    };

    [Theory]
    [MemberData(nameof(Menus))]
    public void Every_menu_leads_to_the_profile_and_the_settings(Type layout, string path)
    {
        using IDisposable rig = layout.Name switch
        {
            nameof(AppLayout) => new StudentRig(),
            nameof(CompanyLayout) => new CompanyRig(),
            nameof(UniversityLayout) => new UniversityRig(),
            nameof(EvaluatorLayout) => new EvaluatorRig(),
            _ => new AdminRig(),
        };
        var form = (FormRig)rig.GetType().GetProperty("Rig")!.GetValue(rig)!;
        form.AddDesignData();
        var page = form.Render(builder =>
        {
            builder.OpenComponent(0, layout);
            builder.CloseComponent();
        });

        Assert.NotNull(page.Find($".side-nav a[href='{path}profile']"));
        Assert.NotNull(page.Find($".side-nav a[href='{path}settings']"));
        Assert.Equal($"{path}profile", page.Find(".topbar .user-chip").GetAttribute("href"));
    }

    // ---------- an address that does not exist ----------

    [Fact]
    public void An_unknown_address_leads_a_visitor_home_and_an_account_to_its_own_page()
    {
        using var visitor = new FormRig(LanguageState.English);
        var page = visitor.Render<NotFound>();
        Assert.Equal(("Page not found", "", "Back to the home page"), (page.Find("h1").TextContent, page.Find(".btn").GetAttribute("href"), page.Find(".btn").TextContent));

        using var rig = new UniversityRig();
        Assert.Equal("university", rig.Open<NotFound>().Find(".btn").GetAttribute("href"));
    }

    // ---------- both languages ----------

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Nothing_on_the_pages_is_in_the_other_language(string language)
    {
        var texts = new List<string>();
        void Read<T>(IRenderedComponent<T> page) where T : IComponent => texts.AddRange(PageRig.Texts(page.Markup));

        using (var rig = Student(language))
        {
            Read(Ready(rig.Open<Profile>()));
            Read(rig.Open<NotFound>());
        }
        using (var rig = new CompanyRig(language))
        {
            var s = rig.Sample;
            rig.Answer("api/challenges", Samples.Page(s.Challenge, s.Blocked)).Answer("api/job-offers", new[] { s.Offer });
            Read(Ready(rig.Open<CompanyProfile>()));
            var home = rig.Open<CompanyDashboard>();
            home.WaitForAssertion(() => Assert.True(home.Has(".numbers-time") && home.Has(".row-card")));
            Read(home);
        }
        using (var rig = new UniversityRig(language: language))
        {
            Read(Ready(rig.Open<UniversityProfile>()));
            var home = rig.Open<UniversityDashboard>();
            home.WaitForAssertion(() => Assert.True(home.Has(".numbers-time")));
            Read(home);
        }
        using (var rig = new EvaluatorRig(language))
        {
            rig.Answer("api/challenges", Samples.Page(rig.Sample.Challenge));
            Read(Ready(rig.Open<EvaluatorProfile>()));
            var home = rig.Open<EvaluatorDashboard>();
            home.WaitForAssertion(() => Assert.True(home.Has(".numbers-time")));
            Read(home);
        }
        using (var rig = new AdminRig(language))
        {
            var s = rig.Sample;
            rig.Answer("api/admin/staff", s.Staff).Answer(ThreadSummaryResponse.List, new[] { s.Talk, s.Report }).Answer("api/verifications", new[] { s.Application })
                .Answer("api/challenges", Samples.Page(s.Waiting));
            Read(Ready(rig.Open<AdminProfile>()));
            var home = rig.Open<AdminDashboard>();
            home.WaitForAssertion(() => Assert.True(home.Has(".week-chart") && home.Has(".row-card")));
            Read(home);
        }

        var other = texts.Where(text => language == LanguageState.English
            ? RazorText.HasArabic(text)
            : text.Any(char.IsAsciiLetter) && !RazorText.HasArabic(text) && text is not "Python" && !text.Contains('@') && !text.Contains(".example")).Distinct().ToList();
        Assert.True(other.Count == 0, "In the other language:\n" + string.Join('\n', other));
    }
}
