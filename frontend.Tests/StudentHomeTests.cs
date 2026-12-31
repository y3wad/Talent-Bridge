using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The student's home page, the list of projects and the search field on every page (D101).</summary>
public class StudentHomeTests
{
    private const string Recommended = "api/challenges/recommended";

    private static SubmissionResponse Won(Samples s) => s.Solution with { Status = SubmissionStatus.Winner, Rewards = [new RewardResponse(1, RewardType.Cash, s.T("للفريق", "For the team"), 100)] };

    /// <summary>One team that works, one that waits for its review, one that won and one that missed the deadline.</summary>
    private static StudentRig Rig(string language = LanguageState.English)
    {
        var rig = new StudentRig(language);
        var s = rig.Sample;
        TeamResponse Numbered(TeamResponse team, int number, int? submission) => team with { Id = new Guid(number, 0, 0, new byte[8]), SubmissionId = submission };
        return rig
            .Answer("api/teams", new[]
            {
                s.Team, Numbered(s.SubmittedTeam, 1, 71), Numbered(s.FinishedTeam, 2, 72), Numbered(s.Team with { Stage = TeamStage.Missed }, 3, null),
                Numbered(s.Team with { Challenge = s.Team.Challenge with { Title = s.T("تحدٍ عاجل", "Urgent challenge"), Deadline = Samples.Now.AddHours(30) } }, 4, null),
            })
            .Answer("api/submissions/mine", new[]
            {
                s.Solution with { Id = 71, Team = s.Solution.Team with { Id = new Guid(1, 0, 0, new byte[8]) } },
                Won(s) with { Id = 72, Team = s.Solution.Team with { Id = new Guid(2, 0, 0, new byte[8]) } },
            })
            .Answer(Recommended, new RecommendationsResponse("ai", [s.Challenge]));
    }

    // ---------- projects ----------

    [Fact]
    public void Every_team_is_a_project_with_its_state()
    {
        using var rig = Rig();
        var page = rig.Open<Projects>();

        page.WaitForAssertion(() => Assert.Equal(5, page.FindAll(".pj-card").Count));
        var cards = page.FindAll(".pj-card").Select(c => (State: Shown.Words(c.QuerySelector(".stage")!.TextContent), Link: c.QuerySelector("h2 a")!.GetAttribute("href"))).ToList();
        Assert.Equal(
            [("In progress", $"team/{Samples.TeamId}"), ("Under review", $"team/{new Guid(1, 0, 0, new byte[8])}/solution"), ("Winning team", $"team/{new Guid(2, 0, 0, new byte[8])}/solution"),
             ("Ended without a solution", $"team/{new Guid(3, 0, 0, new byte[8])}"), ("In progress", $"team/{new Guid(4, 0, 0, new byte[8])}")],
            cards);
        Assert.Contains("Cash", page.Text(".pj-next"));
        Assert.Equal("Closed before its deadline", Shown.Words(page.FindAll(".pj-card")[3].QuerySelector(".due")!.TextContent)); // its deadline is still to come
    }

    [Theory]
    [InlineData("All 5", 5)]
    [InlineData("In progress 2", 2)]
    [InlineData("Under review 1", 1)]
    [InlineData("Finished 2", 2)]
    public void The_tabs_show_a_part_of_them(string tab, int projects)
    {
        using var rig = Rig();
        var page = rig.Open<Projects>();
        page.WaitForAssertion(() => Assert.True(page.Has(".pj-tabs")));

        page.Button(tab).Click();

        Assert.Equal(projects, page.FindAll(".pj-card").Count);
        Assert.Equal("true", page.Button(tab).GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Without_projects_the_page_leads_to_the_challenges()
    {
        using var rig = new StudentRig();
        var page = rig.Open<Projects>();

        page.WaitForAssertion(() => Assert.Contains("No projects yet", page.Text(".empty-box")));
        Assert.False(page.Has(".pj-tabs"));
    }

    // ---------- the home page ----------

    [Fact]
    public void The_home_page_shows_what_comes_next()
    {
        using var rig = Rig();
        rig.Answer("api/invitations", new[] { rig.Sample.Invitation });
        var page = rig.Open<Dashboard>();

        page.WaitForAssertion(() => Assert.True(page.Has(".project") && page.Has(".reco")));
        Assert.Contains("Hello, Sara Ahmad", page.Text(".welcome"));
        Assert.Contains("Saturday 26 December 2026", page.Text(".welcome"));
        Assert.Contains("Your next deadline: 27 December 2026, 7:00 pm", page.Text(".welcome"));
        page.WaitForAssertion(() => Assert.Equal(["12", "3", "2", "1", "4", "5"], page.FindAll(".number strong").Select(n => n.TextContent))); // the API's numbers (D105)
        Assert.Contains("Urgent challenge", page.FindAll(".project")[0].TextContent); // the nearest deadline first
        Assert.Contains("urgent", page.FindAll(".project .due")[0].ClassName);
        Assert.Contains("Horizon", page.Text(".invitation"));
        Assert.Contains("Winning team", page.Text(".results"));
        Assert.Equal($"team/{new Guid(2, 0, 0, new byte[8])}/solution", page.Find(".results a").GetAttribute("href"));
    }

    [Theory]
    [InlineData("ai", "Challenges recommended for you")]
    [InlineData("fallback", "Latest challenges")] // the AI service was not there
    public void The_suggestions_say_where_they_come_from(string source, string title)
    {
        using var rig = Rig();
        rig.Answer(Recommended, new RecommendationsResponse(source, [rig.Sample.Challenge, rig.Sample.Together(CollaborationStatus.Accepted) with { Id = Guid.NewGuid() }]));
        var page = rig.Open<Dashboard>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".reco").Count));
        Assert.Equal(["Example Company · Intermediate · 10 days left", "Example Company in collaboration with Example University · Intermediate · 10 days left"],
            page.FindAll(".reco-info small").Select(s => Shown.Words(s.TextContent))); // both names of a collaboration (D135)
        Assert.Contains(title, page.Text(".box-head"));
        Assert.Equal($"challenges/{Samples.ChallengeId}", page.Find(".reco").GetAttribute("href"));
    }

    [Fact]
    public void The_page_does_not_wait_for_the_suggestions()
    {
        using var rig = Rig();
        var ready = new TaskCompletionSource();
        rig.Rig.Api.OnAsync(Recommended, async (_, ct) =>
        {
            await ready.Task.WaitAsync(ct);
            return FakeApi.Problem(HttpStatusCode.InternalServerError, "The AI is away.");
        });
        var page = rig.Open<Dashboard>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".project").Count));
        Assert.Single(page.FindAll(".loading"));

        ready.SetResult();
        page.WaitForAssertion(() => Assert.True(page.Has(".loading-failed")));
        Assert.Equal(2, page.FindAll(".project").Count); // the rest stays
    }

    [Fact]
    public void A_new_student_is_led_to_the_challenges()
    {
        using var rig = new StudentRig();
        rig.Answer(Recommended, new RecommendationsResponse("fallback", []));
        var page = rig.Open<Dashboard>();

        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".empty-box").Count));
        Assert.Contains("Choose a challenge and form your team.", page.Text(".welcome"));
    }

    // ---------- the first major ----------

    private const string Me = StudentProfileResponse.Path, Colleges = "api/universities/1/colleges", MyMajor = "api/students/me/major";

    private static StudentProfileResponse Account(bool mayChoose) => Samples.Profile() with { MayChooseMajor = mayChoose };

    private static StudentRig WithoutMajor(string language = LanguageState.English)
    {
        var rig = Rig(language);
        return rig.Answer(Me, Account(mayChoose: true)).Answer(Colleges, new[]
        {
            new CollegeOption(3, rig.Sample.T("كلية العلوم", "Science"), [new MajorOption(30, rig.Sample.T("الأحياء", "Biology")), new MajorOption(31, rig.Sample.T("الكيمياء", "Chemistry"))]),
            new CollegeOption(4, rig.Sample.T("كلية الأعمال", "Business"), [new MajorOption(40, rig.Sample.T("التسويق", "Marketing"))]),
        });
    }

    private static void Choose(IRenderedComponent<Dashboard> page, string typed)
    {
        page.WaitForAssertion(() => Assert.True(page.Has(".major-card")));
        page.Find("#first-major").Input(typed);
        page.WaitForAssertion(() => Assert.Single(page.FindAll(".search-list li[role=option]")));
        page.Find(".search-list li[role=option]").MouseDown();
        page.Find(".major-card form").Submit();
    }

    [Fact]
    public void A_student_without_a_major_chooses_one()
    {
        using var rig = WithoutMajor();
        rig.Answer(MyMajor, new StudentMajorResponse(new MajorRef(31, "Chemistry"), new TalentBridge.Auth.CollegeRef(3, "Science")));
        var page = rig.Open<Dashboard>();
        page.WaitForAssertion(() => Assert.Single(rig.Calls(Recommended)));

        Choose(page, "chem");

        page.WaitForAssertion(() => Assert.Contains("Your major is saved: Chemistry, Science", page.Text(".notice")));
        Assert.Equal("31", rig.Sent(MyMajor, "majorId"));
        Assert.False(page.Has(".major-card"));
        Assert.Equal(2, rig.Calls(Recommended).Count); // the suggestions follow the major
    }

    [Fact]
    public void Nothing_is_sent_before_a_major_from_the_list_is_picked()
    {
        using var rig = WithoutMajor();
        var page = rig.Open<Dashboard>();
        page.WaitForAssertion(() => Assert.True(page.Has(".major-card")));

        page.Find("#first-major").Input("Magic");
        page.Find(".major-card form").Submit();

        Assert.Empty(rig.Calls(MyMajor));
    }

    [Fact]
    public void A_refused_major_stays_on_the_page_with_the_reason()
    {
        using var rig = WithoutMajor();
        rig.Refuse(MyMajor, HttpStatusCode.Conflict, "Your major is already set. Your college's representatives can change it.");
        var page = rig.Open<Dashboard>();

        Choose(page, "Market");

        page.WaitForAssertion(() => Assert.Contains("already set", page.Text(".api-problem")));
        Assert.True(page.Has(".major-card"));
        Assert.Single(rig.Calls(Recommended));
    }

    [Theory]
    [InlineData(false, true)] // it is set, or an Admin checks it against the ID
    [InlineData(true, false)] // the university has no list yet
    public void Otherwise_there_is_no_card(bool mayChoose, bool hasMajors)
    {
        using var rig = Rig();
        rig.Answer(Me, Account(mayChoose)).Answer(Colleges, new[] { new CollegeOption(3, "Science", hasMajors ? [new MajorOption(30, "Biology")] : []) });
        var page = rig.Open<Dashboard>();

        page.WaitForAssertion(() => Assert.True(page.Has(".project") && page.Has(".reco") && rig.Calls(Me).Count == 1));
        Assert.False(page.Has(".major-card"));
        Assert.Equal(mayChoose ? 1 : 0, rig.Calls(Colleges).Count);
    }

    [Theory]
    [InlineData(LanguageState.Arabic, "اختر تخصصك", "الكيمياء")]
    [InlineData(LanguageState.English, "Choose your major", "Chemistry")]
    public void The_card_is_in_both_languages(string language, string title, string major)
    {
        using var rig = WithoutMajor(language);
        var page = rig.Open<Dashboard>();
        page.WaitForAssertion(() => Assert.True(page.Has(".major-card")));
        page.Find("#first-major").Focus();
        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".search-list li[role=option]").Count));

        Assert.Contains(title, page.Text(".major-card"));
        Assert.Contains(major, page.Text(".search-list"));
        Assert.DoesNotContain(PageRig.Texts(page.Find(".major-card").OuterHtml), text => language == LanguageState.English ? RazorText.HasArabic(text) : text.Any(char.IsAsciiLetter));
    }

    // ---------- the search field of the layout ----------

    [Fact]
    public void The_search_field_opens_the_challenges()
    {
        using var rig = new StudentRig();
        rig.Nav.NavigateTo("settings");
        var layout = rig.Rig.Render<AppLayout>();

        layout.Find(".topbar-search input").Change(" C++ ");
        layout.Find(".topbar-search").Submit();

        Assert.Equal("challenges?search=C%2B%2B", rig.Address);
        Assert.True(string.IsNullOrEmpty(layout.Find(".topbar-search input").GetAttribute("value")));
    }

    // ---------- both languages ----------

    public static TheoryData<Type, string> PagesWithData()
    {
        var data = new TheoryData<Type, string>();
        foreach (var page in new[] { typeof(Dashboard), typeof(Projects), typeof(Challenges), typeof(ChallengeDetails), typeof(Team), typeof(SubmitSolution) })
        {
            data.Add(page, LanguageState.Arabic);
            data.Add(page, LanguageState.English);
        }
        return data;
    }

    /// <summary>The pages with their data, whose people write in the language of the page: nothing is left in the other one.</summary>
    [Theory]
    [MemberData(nameof(PagesWithData))]
    public void A_page_with_data_is_in_one_language(Type page, string language)
    {
        using var rig = Rig(language);
        var s = rig.Sample;
        var asked = s.SubmittedTeam with { Representation = new RepresentationResponse(s.University, RepresentationStatus.Approved, Samples.Now, Samples.Now) };
        rig.Answer("api/invitations", new[] { s.Invitation })
            .Answer("api/challenges", new PagedResponse<ChallengeResponse>([s.Challenge with { Visibility = ChallengeVisibility.University }], 30, 2, 12))
            .Answer($"api/challenges/{Samples.ChallengeId}", s.Challenge)
            .Answer($"api/teams/{Samples.TeamId}", asked)
            .Answer("api/submissions/70", Won(s))
            .Answer("api/submissions/70/feedback", new TeamFeedbackResponse(70, SubmissionStatus.Winner, true, null, [new FeedbackItem(s.T("واضح", "Clear"), s.T("المزيد", "More"))]));
        rig.Nav.NavigateTo("challenges?page=2");

        using var html = page.Name switch
        {
            nameof(Dashboard) => (IDisposable)Check(rig.Open<Dashboard>(), ".reco"),
            nameof(Projects) => Check(rig.Open<Projects>(), ".pj-card"),
            nameof(Challenges) => Check(rig.Open<Challenges>(), ".ch-card"),
            nameof(ChallengeDetails) => Check(rig.Open<ChallengeDetails>(Samples.ChallengeId), ".cd-hero"),
            nameof(Team) => Check(rig.Open<Team>(Samples.TeamId), ".tm-head"),
            _ => Check(rig.Open<SubmitSolution>(Samples.TeamId), ".feedback"),
        };

        IRenderedComponent<T> Check<T>(IRenderedComponent<T> shown, string part) where T : Microsoft.AspNetCore.Components.IComponent
        {
            shown.WaitForAssertion(() => Assert.True(shown.Has(part)));
            shown.WaitForAssertion(() => Assert.False(shown.Has(".loading, .api-problem")));
            var other = PageRig.Texts(shown.Markup).Where(text => language == LanguageState.English
                ? RazorText.HasArabic(text)
                : text.Any(char.IsAsciiLetter) && !RazorText.HasArabic(text) && text is not "Python" && !text.Contains('@') && !text.Contains("://")).ToList();
            Assert.True(other.Count == 0, "In the other language:\n" + string.Join('\n', other));
            return shown;
        }
    }
}
