using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.University;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The numbers on every home page (D105), the weeks of the Admin's, and the home page of a company (D121).</summary>
public class HomeNumbersTests
{
    private const string Numbers = "api/statistics";

    /// <summary>What the boxes say: "12 Open challenges → challenges".</summary>
    private static string[] Boxes(IRenderedComponent<HomeNumbers> page) =>
        [.. page.FindAll(".number-text").Select(n => $"{n.Children[0].TextContent} {n.Children[1].TextContent} → {n.Children[1].GetAttribute("href")}")];

    private static IRenderedComponent<HomeNumbers> Open<TRig>(TRig rig, object answer) where TRig : SignedInRig<TRig>
    {
        var page = rig.Answer(Numbers, answer).Rig.Render<HomeNumbers>();
        page.WaitForAssertion(() => Assert.True(page.Has(".numbers-time")));
        return page;
    }

    [Fact]
    public void A_students_numbers()
    {
        using var rig = new StudentRig();
        var page = Open(rig, Samples.OfStudent);

        Assert.Equal(["12 Open challenges → challenges", "3 Your teams → projects", "2 Solutions waiting for a result → projects", "1 Wins → profile",
            "4 Invitations to answer → team", "5 Job offers to answer → offers"], Boxes(page));
        Assert.Contains("Counted at 1:00 pm", page.Text(".numbers-time"), StringComparison.OrdinalIgnoreCase); // 10:00 UTC, in the visitor's zone
    }

    [Fact]
    public void A_companys_numbers()
    {
        using var rig = new CompanyRig();

        Assert.Equal(["12 Open challenges → company/challenges", "3 Challenges with a winner → company/challenges", "45 Solutions received → company/challenges",
            "6 Solutions to score → company/challenges", "17 Job offers sent → company/offers", "8 Offers accepted → company/offers"], Boxes(Open(rig, Samples.OfCompany)));
    }

    [Fact]
    public void A_universitys_numbers()
    {
        using var rig = new UniversityRig();

        Assert.Equal(["12 Open challenges → university/challenges", "3 Challenges with a winner → university/challenges", "45 Solutions received → university/challenges",
            "6 Solutions to score → university/challenges", "1,200 Students → university/students", "3 Collaboration requests to answer → university/collaborations",
            "2 Team requests to answer → university/requests", "1 Transfers to answer → university/transfers"], Boxes(Open(rig, Samples.OfUniversity)));

        using var college = new UniversityRig(11); // only the lead answers companies (D135)
        Assert.DoesNotContain(Boxes(Open(college, Samples.OfUniversity)), box => box.Contains("Collaboration"));
    }

    [Fact]
    public void An_evaluators_numbers()
    {
        using var rig = new EvaluatorRig();

        Assert.Equal(["6 Solutions to score → evaluator/challenges", "21 Solutions you scored → evaluator/challenges", "2 Challenges ended without a result → evaluator/challenges"],
            Boxes(Open(rig, Samples.OfEvaluator)));
    }

    [Fact]
    public void An_admins_numbers_and_the_weeks()
    {
        using var rig = new AdminRig();
        var page = Open(rig, Samples.OfAdmin);

        Assert.Equal(["Waiting for review", "On the platform", "The last 12 weeks"], page.FindAll("h2").Select(h => Shown.Words(h.TextContent)));
        Assert.Equal(["4 ID applications → admin/applications", "2 Challenges to review → admin/challenges",
            "5 Collaboration requests without a lead representative → admin/challenges?show=university", "1 Conversations nobody has taken yet → admin/support?show=waiting",
            "1,200 Students → ", "14 Universities → admin/organizations", "31 Companies → admin/organizations", "88 Challenges → admin/challenges", "240 Solutions → "], Boxes(page));

        // two charts, each with its own scale, and every value in the table
        var charts = page.FindAll(".week-chart");
        Assert.Equal(["Students who registered Total: 330", "Solutions submitted Total: 12"], charts.Select(c => Shown.Words(c.QuerySelector("figcaption")!.TextContent)));
        Assert.Equal(["0", "20", "40", "60"], charts[0].QuerySelectorAll(".grid-line").Select(l => l.TextContent));
        Assert.Equal(["0", "1", "2"], charts[1].QuerySelectorAll(".grid-line").Select(l => l.TextContent));
        var bars = charts[0].QuerySelectorAll(".bar").Select(b => b.GetAttribute("style")).ToList();
        Assert.Equal(12, bars.Count);
        Assert.Equal(("height: 0%", "height: 91.67%"), (bars[0], bars[^1]));
        Assert.Equal(["0 studentsWeek of 4 October", "55 studentsThis week"], new[] { charts[0].QuerySelectorAll(".week-tip")[0], charts[0].QuerySelectorAll(".week-tip")[11] }.Select(t => Shown.Words(t.TextContent)));
        var rows = page.FindAll("tbody tr");
        Assert.Equal(12, rows.Count);
        Assert.Equal("20 December 2026 55 2", Shown.Words(string.Join(' ', rows[0].Children.Select(c => c.TextContent)))); // the newest first
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(8, 2)]
    [InlineData(9, 5)]
    [InlineData(20, 5)]
    [InlineData(21, 10)]
    [InlineData(401, 200)]
    [InlineData(int.MaxValue, 1_000_000_000)]
    public void The_lines_of_a_chart_stand_at_round_numbers(int highest, int step) => Assert.Equal(step, WeeklyCharts.Step(highest));

    [Fact]
    public void Before_the_numbers_are_there_the_boxes_stand_with_a_dash()
    {
        using var rig = new StudentRig();
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        rig.Rig.Api.OnAsync(Numbers, (_, _) => answer.Task);
        var page = rig.Rig.Render<HomeNumbers>();

        Assert.Equal(6, page.FindAll(".number strong").Count(n => n.TextContent == "–"));
        Assert.Equal("true", page.Find(".numbers").GetAttribute("aria-busy"));

        answer.SetResult(FakeApi.Json(HttpStatusCode.OK, Samples.Json(Samples.OfStudent)));
        page.WaitForAssertion(() => Assert.Equal("12", page.Find(".number strong").TextContent));
        Assert.Equal("false", page.Find(".numbers").GetAttribute("aria-busy"));
    }

    [Fact]
    public void A_failure_can_be_tried_again_and_the_rest_of_the_page_stays()
    {
        using var rig = new CompanyRig();
        rig.Refuse(Numbers, HttpStatusCode.InternalServerError, "An unexpected error occurred.");
        var page = rig.Open<CompanyDashboard>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Try again")));
        Assert.Contains("No offers are waiting for an answer.", page.Text());

        rig.Answer(Numbers, Samples.OfCompany);
        page.Button("Try again").Click();
        page.WaitForAssertion(() => Assert.Equal("12", page.Find(".number strong").TextContent));
    }

    // ---------- the home page of a company ----------

    private static IRenderedComponent<CompanyDashboard> OpenHome(CompanyRig rig)
    {
        var page = rig.Open<CompanyDashboard>();
        page.WaitForAssertion(() => Assert.Contains("Open to students", page.Text()));
        return page;
    }

    // ---------- the suggestion to turn on two-step verification (D123) ----------

    private const string TwoFactor = "api/auth/2fa", Dismiss = $"{TwoFactor}/suggestion/dismiss";

    [Fact]
    public void Representatives_see_the_suggestion_until_they_dismiss_it()
    {
        using var rig = new CompanyRig();
        rig.Answer(TwoFactor, new TwoFactorStatusResponse(false, false, 0, Suggested: true)).Refuse(Dismiss, HttpStatusCode.InternalServerError, "An unexpected error occurred.");
        var page = OpenHome(rig);
        page.WaitForAssertion(() => Assert.True(page.Has(".setup-card")));
        Assert.Equal("company/settings#two-step", page.Find(".setup-card a").GetAttribute("href"));

        page.Button("Don't show this again").Click();
        page.WaitForAssertion(() => Assert.True(page.Has(".setup-card .api-problem"))); // it stays, with the reason
        rig.On(Dismiss, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        page.Button("Don't show this again").Click();
        page.WaitForAssertion(() => Assert.False(page.Has(".setup-card")));
        Assert.Equal(2, rig.Calls(Dismiss).Count);

        using var university = new UniversityRig();
        university.Answer(TwoFactor, new TwoFactorStatusResponse(false, false, 0, Suggested: true));
        var home = university.Open<UniversityDashboard>();
        home.WaitForAssertion(() => Assert.Equal("university/settings#two-step", home.Find(".setup-card a").GetAttribute("href")));
    }

    [Fact]
    public void Without_the_suggestion_or_an_answer_nothing_is_shown()
    {
        using var rig = new CompanyRig();
        Assert.False(OpenHome(rig).Has(".setup-card")); // the API does not answer
        rig.Answer(TwoFactor, new TwoFactorStatusResponse(true, false, 10));
        Assert.False(OpenHome(rig).Has(".setup-card"));
    }

    /// <summary>The API's list of challenges, by the status that is asked for.</summary>
    private static void Challenges(CompanyRig rig, params ChallengeResponse[] all) => rig.On("api/challenges", request =>
        FakeApi.Json(HttpStatusCode.OK, Samples.Json(Samples.Page([.. all.Where(c => request.Query.Contains($"status={c.Status}"))]))));

    [Fact]
    public void A_company_without_an_evaluator_is_told()
    {
        using var rig = new CompanyRig();
        Assert.False(OpenHome(rig).Has(".notice.warn"));

        rig.Answer("api/organizations/9", rig.Sample.CompanyDetails with { Evaluators = [rig.Sample.CompanyDetails.Evaluators[0] with { IsActive = false }] });
        var page = OpenHome(rig);
        Assert.Contains("no evaluator yet", page.Text(".notice.warn"));
        Assert.Equal("company/people", page.Find(".notice.warn a").GetAttribute("href"));
    }

    [Fact]
    public void The_challenges_that_students_cannot_see_come_first()
    {
        using var rig = new CompanyRig();
        var s = rig.Sample;
        Challenges(rig, s.Challenge, s.Blocked with { Title = "Vague" }, s.Waiting with { Title = "Not checked" });
        var page = OpenHome(rig);

        var hidden = page.FindAll(".panel").First(p => p.TextContent.Contains("Challenges that students can't see"));
        Assert.Equal(["Vague", "Not checked"], hidden.QuerySelectorAll("h3").Select(h => Shown.Words(h.TextContent)));
        Assert.Contains("Blocked by the automatic check.", hidden.TextContent);
        Assert.Contains("A platform admin will check it", hidden.TextContent);
        Assert.DoesNotContain(s.Challenge.Title, hidden.TextContent);
    }

    [Fact]
    public void What_the_company_has_to_act_on_is_listed_before_what_only_waits()
    {
        using var rig = new CompanyRig();
        var s = rig.Sample;
        Challenges(rig, s.Waiting with { Title = "Not checked" }, s.Together(CollaborationStatus.Pending) with { Title = "Asked" }, s.Blocked with { Title = "Vague" }, s.Together(CollaborationStatus.Declined) with { Title = "Declined" });
        var page = OpenHome(rig);

        var hidden = page.FindAll(".panel").First(p => p.TextContent.Contains("Challenges that students can't see"));
        Assert.Equal(["Declined", "Vague", "Asked", "Not checked"], hidden.QuerySelectorAll("h3").Select(h => Shown.Words(h.TextContent)));
        Assert.Contains("The university declined it.", hidden.TextContent);
        Assert.Contains("It opens to the university's students once the university accepts it.", hidden.TextContent);

        Challenges(rig, s.Together(CollaborationStatus.Pending) with { Deadline = Samples.Now.AddDays(-1) });
        Assert.Contains("The deadline passed before the university answered.", OpenHome(rig).Text());
    }

    [Fact]
    public void Offers_and_solutions_that_wait_are_listed()
    {
        using var rig = new CompanyRig();
        var s = rig.Sample;
        rig.Answer("api/job-offers", new[] { s.Offer, s.OldOffer }).Answer($"api/challenges/{Samples.ChallengeId}/submissions", new[] { s.Solution });
        Challenges(rig, s.Challenge with { Deadline = Samples.Now.AddDays(-1), Moderation = new(0.9, null, Samples.Now, null, null, null) });
        var page = OpenHome(rig);

        var text = page.Text();
        Assert.Contains("Data engineer", text);
        Assert.Contains("No answer: 1", text);
        Assert.DoesNotContain("Systems analyst", text); // everybody has answered
        Assert.Contains("Solutions waiting for a result", text); // a company looks, its evaluators score
        Assert.Contains("1 to score", text);
    }
}
