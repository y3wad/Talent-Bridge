using System.Net;
using System.Text.Json;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Evaluator;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>Evaluators score solutions, reject them and choose the winner (UC19 to UC23, UC36, UC41, D48 to D50, D115).</summary>
public class EvaluatorTests
{
    private const string One = "api/submissions/70", Scores = $"{One}/evaluations";
    private static readonly string Others = $"api/challenges/{Samples.ChallengeId}/submissions";

    /// <summary>The solution of the samples, with its deadline an hour ago.</summary>
    private static SubmissionResponse Solution(EvaluatorRig rig, SubmissionStatus status = SubmissionStatus.UnderReview, double? average = null) => rig.Sample.Solution with
    {
        Status = status, Review = new(average is null ? 0 : 1, average),
        Challenge = rig.Sample.Solution.Challenge with { Deadline = Samples.Now.AddHours(-1) },
    };

    private static SubmissionResponse Other(EvaluatorRig rig, int id, string name, SubmissionStatus status, double? average = null) =>
        Solution(rig, status, average) with { Id = id, Team = rig.Sample.Solution.Team with { Name = name } };

    private static EvaluationResponse Score(int id, int evaluator, string name, int score) =>
        new(id, 70, new EvaluatorRef(evaluator, name), score, "The demo worked", "Shorter text", Samples.Now, null);

    private static IRenderedComponent<EvaluatorSolution> Open(EvaluatorRig rig, SubmissionResponse solution, params EvaluationResponse[] scores)
    {
        var page = rig.Answer(One, solution).Answer(Scores, scores).Open<EvaluatorSolution>(70);
        page.WaitForAssertion(() => Assert.True(page.Has(".evaluation, .panel-empty")));
        return page;
    }

    private static void Fill(IRenderedComponent<EvaluatorSolution> page, string score = "91", string worked = " Clear demo ", string improve = "Shorter text")
    {
        page.Find("#s-score").Change(score);
        page.Find("#s-worked").Change(worked);
        page.Find("#s-improve").Change(improve);
        page.Find(".decision-form").Submit();
    }

    // ---------- scoring ----------

    [Fact]
    public void Before_the_deadline_nothing_can_be_done()
    {
        using var rig = new EvaluatorRig();
        var page = Open(rig, rig.Sample.Solution);

        Assert.Contains("Scoring starts after the deadline:", page.Text(".notice"));
        Assert.False(page.Has("#s-score"));
        Assert.False(page.HasButton("Start the review"));
        Assert.False(page.HasButton("Reject the solution"));
    }

    [Fact]
    public void A_challenge_that_was_closed_early_can_be_scored()
    {
        using var rig = new EvaluatorRig();
        var solution = rig.Sample.Solution;
        var page = Open(rig, solution with { Challenge = solution.Challenge with { Status = ChallengeStatus.Closed } });

        Assert.True(page.HasButton("Start the review"));
    }

    [Fact]
    public void The_review_is_started_and_the_score_is_saved()
    {
        using var rig = new EvaluatorRig();
        rig.Answer($"api/challenges/{Samples.ChallengeId}", rig.Sample.Challenge);
        var page = Open(rig, Solution(rig, SubmissionStatus.Submitted));
        rig.On($"{One}/review", _ =>
        {
            rig.Answer(One, Solution(rig));
            return FakeApi.Json(HttpStatusCode.OK, Samples.Json(Solution(rig)));
        });
        page.Button("Start the review").Click();
        page.WaitForAssertion(() => Assert.True(page.Has("#s-score")));
        Assert.Equal(["Accuracy", "A clear explanation"], page.FindAll(".criteria li").Select(c => Shown.Words(c.TextContent)));
        Assert.Equal(("0", "100"), (page.Find("#s-score").GetAttribute("min"), page.Find("#s-score").GetAttribute("max")));

        var mine = Score(5, 31, rig.Sample.CompanyDetails.Evaluators[0].Name, 91);
        rig.On(Scores, call => // the list, and the new score
        {
            if (call.Method == HttpMethod.Get)
                return FakeApi.Json(HttpStatusCode.OK, rig.Calls(Scores).Any(c => c.Method == HttpMethod.Post) ? Samples.Json(new[] { mine }) : "[]");
            rig.Answer(One, Solution(rig, SubmissionStatus.Evaluated, 91)).Answer(Others, new[] { Solution(rig, SubmissionStatus.Evaluated, 91) });
            return FakeApi.Json(HttpStatusCode.Created, Samples.Json(mine));
        });
        Fill(page);

        page.WaitForAssertion(() => Assert.Contains("91/100", page.Text(".own-score")));
        Assert.Equal(["91", "Clear demo", "Shorter text"], new[] { "score", "whatWorkedWell", "whatToImprove" }.Select(f => rig.Sent(Scores, f)));
        page.WaitForAssertion(() => Assert.True(page.HasButton("Choose this solution as the winner")));
    }

    [Fact]
    public void Texts_of_spaces_are_not_sent()
    {
        using var rig = new EvaluatorRig();
        var page = Open(rig, Solution(rig));

        Fill(page, improve: "   ");

        Assert.Equal("true", page.Find("#s-improve").GetAttribute("aria-invalid"));
        Assert.Null(page.Find("#s-worked").GetAttribute("aria-invalid"));
        Assert.DoesNotContain(rig.Calls(Scores), c => c.Method == HttpMethod.Post);
        Assert.Contains(rig.Rig.JSInterop.Invocations, i => i.Identifier == "tb.focusProblem");
    }

    [Fact]
    public void The_own_score_can_be_changed_and_that_of_a_colleague_cannot()
    {
        using var rig = new EvaluatorRig();
        var name = rig.Sample.CompanyDetails.Evaluators[0].Name;
        var page = Open(rig.Answer(Others, Array.Empty<object>()), Solution(rig, SubmissionStatus.Evaluated, 80), Score(4, 30, "Omar Zaid", 70), Score(5, 31, name, 90));
        Assert.Contains("90/100", page.Text(".own-score"));

        page.Button("Edit my score").Click();
        Assert.Equal(("90", "The demo worked"), (page.Find("#s-score").GetAttribute("value"), page.Find("#s-worked").GetAttribute("value") ?? page.Find("#s-worked").TextContent));
        rig.Answer("api/evaluations/5", Score(5, 31, name, 60));
        Fill(page, score: "60");

        page.WaitForAssertion(() => Assert.False(page.Has("#s-score")));
        Assert.Equal(HttpMethod.Put, Assert.Single(rig.Calls("api/evaluations/5")).Method);
        Assert.Equal("60", rig.Sent("api/evaluations/5", "score"));
    }

    /// <summary>The API names the evaluators of the scores only: a colleague with the same name is told apart by its refusal.</summary>
    [Fact]
    public void A_colleague_with_the_same_name_does_not_stand_in_the_way()
    {
        using var rig = new EvaluatorRig();
        var name = rig.Sample.CompanyDetails.Evaluators[0].Name;
        var page = Open(rig.Answer(Others, Array.Empty<object>()), Solution(rig, SubmissionStatus.Evaluated, 80), Score(4, 30, name, 80));
        page.Button("Edit my score").Click();
        rig.Refuse("api/evaluations/4", HttpStatusCode.Forbidden, "Only the evaluator who wrote it can change an evaluation.");
        Fill(page);

        page.WaitForAssertion(() => Assert.Contains("This score is from a colleague with the same name.", page.Text(".api-problem")));
        Assert.Contains("Clear demo", page.Find("#s-worked").GetAttribute("value") ?? page.Find("#s-worked").TextContent); // still there
        rig.On(Scores, call => call.Method == HttpMethod.Get
            ? FakeApi.Json(HttpStatusCode.OK, Samples.Json(new[] { Score(4, 30, name, 80), Score(6, 31, name, 91) }))
            : FakeApi.Json(HttpStatusCode.Created, Samples.Json(Score(6, 31, name, 91))));
        page.Find(".decision-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("91/100", page.Text(".own-score")));
    }

    [Fact]
    public void An_evaluator_with_a_new_name_finds_the_own_score_again()
    {
        using var rig = new EvaluatorRig();
        var page = Open(rig.Answer(Others, Array.Empty<object>()), Solution(rig, SubmissionStatus.Evaluated, 80), Score(5, 31, "Dana F. Saad", 80));
        rig.Answer("api/auth/me", new MeResponse("eva@company.example", "Evaluator", "Dana F. Saad", 9, null));
        rig.On(Scores, call => call.Method == HttpMethod.Get
            ? FakeApi.Json(HttpStatusCode.OK, Samples.Json(new[] { Score(5, 31, "Dana F. Saad", 80) }))
            : FakeApi.Problem(HttpStatusCode.Conflict, "You already evaluated this submission. Change your evaluation instead."));
        Fill(page);

        page.WaitForAssertion(() => Assert.Contains("80/100", page.Text(".own-score")));
    }

    // ---------- rejecting ----------

    [Fact]
    public void A_solution_is_rejected_with_a_reason_that_can_be_changed()
    {
        using var rig = new EvaluatorRig();
        var page = Open(rig, Solution(rig));
        page.Button("Reject the solution").Click();
        page.Find("#r-reason").Change(" The link is empty ");
        var rejected = Solution(rig, SubmissionStatus.Rejected) with { RejectionFeedback = "The link is empty" };
        rig.On($"{One}/reject", _ =>
        {
            rig.Answer(One, rejected);
            return FakeApi.Json(HttpStatusCode.OK, Samples.Json(rejected));
        });
        page.FindAll(".decision-form").Last().Submit();

        page.WaitForAssertion(() => Assert.Contains("The link is empty", page.Text(".long-text")));
        Assert.Equal("The link is empty", rig.Sent($"{One}/reject", "feedback"));
        Assert.Contains(rig.Rig.JSInterop.Invocations, i => i.Identifier == "tb.showResult");
        Assert.False(page.Has("#s-score"));

        page.Button("Edit the reason").Click();
        page.Find("#r-reason").Change("   ");
        rig.Answer($"{One}/rejection-feedback", rejected with { RejectionFeedback = null }).Answer(One, rejected with { RejectionFeedback = null });
        page.Find(".decision-form").Submit();
        page.WaitForAssertion(() => Assert.Contains("The evaluator gave no reason.", page.Text(".panel-empty")));
        Assert.Null(rig.Sent($"{One}/rejection-feedback", "feedback"));
    }

    // ---------- the winner ----------

    [Fact]
    public void The_winner_waits_for_the_other_solutions()
    {
        using var rig = new EvaluatorRig();
        var mine = Solution(rig, SubmissionStatus.Evaluated, 80);
        rig.Answer(Others, new[] { mine, Other(rig, 71, "Horizon", SubmissionStatus.Submitted), Other(rig, 72, "Delta", SubmissionStatus.UnderReview), Other(rig, 73, "Bad link", SubmissionStatus.Rejected) });
        var page = Open(rig, mine, Score(4, 30, "Omar Zaid", 80));

        page.WaitForAssertion(() => Assert.Equal(["evaluator/solutions/71", "evaluator/solutions/72"], page.FindAll(".waiting a").Select(a => a.GetAttribute("href"))));
        Assert.False(page.HasButton("Choose this solution as the winner"));
    }

    [Fact]
    public void The_winner_is_chosen_with_its_rewards()
    {
        using var rig = new EvaluatorRig();
        var mine = Solution(rig, SubmissionStatus.Evaluated, 80);
        rig.Answer(Others, new[] { mine, Other(rig, 71, "Horizon", SubmissionStatus.Evaluated, 92.5) });
        var page = Open(rig, mine, Score(4, 30, "Omar Zaid", 80));
        page.WaitForAssertion(() => Assert.Contains("This solution has a higher average: Horizon · 92.5/100", page.Text(".notice")));
        page.Button("Choose this solution as the winner").Click();

        page.Find("#w-0-type").Change("Cash");
        Assert.True(page.Find("#w-0-amount").HasAttribute("required"));
        page.Find("#w-0-amount").Change("1500.5");
        page.Find("#w-0-text").Change(" For the team ");
        page.Button("Add another reward").Click();
        page.Find("#w-1-type").Change("Prize");
        page.Find("#w-1-amount").Change("20");
        page.Find("#w-1-type").Change("Internship"); // has no amount, so the typed one is not sent
        Assert.False(page.Has("#w-1-amount"));
        page.Find("#w-1-text").Change("Three months");
        page.Button("Add another reward").Click();
        page.Button("Remove reward 3").Click();
        Assert.Contains("cannot be undone", page.Text(".notice.error, .notice"));
        var winner = mine with { Status = SubmissionStatus.Winner, Rewards = [new RewardResponse(1, RewardType.Cash, "For the team", 1500.5m)] };
        rig.On($"{One}/winner", _ =>
        {
            rig.Answer(One, winner);
            return FakeApi.Json(HttpStatusCode.OK, Samples.Json(new WinnerResponse(winner, 1, ChallengeStatus.Closed)));
        });
        page.FindAll(".decision-form").Last(f => f.InnerHtml.Contains("w-0-type")).Submit();

        page.WaitForAssertion(() => Assert.Contains("Cash · 1,500.5", page.Text(".rewards")));
        var sent = JsonDocument.Parse(Assert.Single(rig.Calls($"{One}/winner")).Body).RootElement.GetProperty("rewards");
        Assert.Equal(["Cash", "Internship"], sent.EnumerateArray().Select(r => r.GetProperty("type").GetString()));
        Assert.Equal(["For the team", "Three months"], sent.EnumerateArray().Select(r => r.GetProperty("description").GetString()));
        Assert.Equal(1500.5m, sent[0].GetProperty("amount").GetDecimal());
        Assert.True(!sent[1].TryGetProperty("amount", out var none) || none.ValueKind == JsonValueKind.Null);
        Assert.False(page.HasButton("Edit my score"));
        Assert.Contains(rig.Rig.JSInterop.Invocations, i => i.Identifier == "tb.showResult");
    }

    [Fact]
    public void A_refused_winner_shows_what_is_new()
    {
        using var rig = new EvaluatorRig();
        var mine = Solution(rig, SubmissionStatus.Evaluated, 80);
        var page = Open(rig.Answer(Others, new[] { mine }), mine, Score(4, 30, "Omar Zaid", 80));
        page.WaitForAssertion(() => Assert.True(page.HasButton("Choose this solution as the winner")));
        page.Button("Choose this solution as the winner").Click();
        page.Find("#w-0-text").Change("A certificate");
        rig.Refuse($"{One}/winner", HttpStatusCode.Conflict, "This challenge already has a winner.").Answer(One, mine with { Status = SubmissionStatus.NotSelected });

        page.FindAll(".decision-form").Last(f => f.InnerHtml.Contains("w-0-type")).Submit();

        page.WaitForAssertion(() => Assert.Contains("Not selected", page.Text(".review-head")));
        Assert.False(page.HasButton("Confirm the winner"));
    }

    // ---------- the challenge and the home page ----------

    [Fact]
    public void On_the_challenge_the_solutions_to_score_come_first()
    {
        using var rig = new EvaluatorRig();
        rig.Answer($"api/challenges/{Samples.ChallengeId}", rig.Sample.Challenge with { Deadline = Samples.Now.AddHours(-1), Moderation = new(0.8, null, Samples.Now, null, null, null) })
            .Answer(Others, new[] { Other(rig, 71, "Scored", SubmissionStatus.Evaluated, 92), Other(rig, 72, "Rejected", SubmissionStatus.Rejected), Other(rig, 73, "New", SubmissionStatus.Submitted) });
        var page = rig.Open<EvaluatorChallenge>(Samples.ChallengeId);

        page.WaitForAssertion(() => Assert.Equal(["New", "Scored", "Rejected"], page.FindAll(".solutions .person-who a").Select(a => Shown.Words(a.TextContent))));
        Assert.Contains("Score or reject every solution", page.Text(".notice"));
        Assert.Equal("evaluator/solutions/73", page.Find(".solutions .person-who a").GetAttribute("href"));
    }

    private static EvaluatorRig WithChallenges(string language = LanguageState.English)
    {
        var rig = new EvaluatorRig(language);
        ChallengeResponse Of(int id, string title, ChallengeStatus status, int hours, Guid? winner = null) => rig.Sample.Challenge with
        {
            Id = Numbered(id), Title = rig.Sample.T("تحدٍ ", "") + title, Status = status, Deadline = Samples.Now.AddHours(hours), CompletedByTeamId = winner, Moderation = new(0.8, null, Samples.Now, null, null, null),
        };
        ChallengeResponse[] open = [Of(1, "1", ChallengeStatus.Open, 48), Of(2, "2", ChallengeStatus.Open, -2), Of(3, "3", ChallengeStatus.Open, -5), Of(4, "4", ChallengeStatus.Open, -9) with { Moderation = null }, Of(5, "5", ChallengeStatus.Open, -1)],
            closed = [Of(6, "6", ChallengeStatus.Closed, 24), Of(7, "7", ChallengeStatus.Closed, -90, Guid.NewGuid())];
        rig.On("api/challenges", call => FakeApi.Json(HttpStatusCode.OK, Samples.Json(Samples.Page(call.Query.Contains("status=Closed") ? closed : open))));
        void Solutions(int id, params SubmissionStatus[] statuses) => rig.Answer($"api/challenges/{Numbered(id)}/submissions", statuses.Select((s, i) => Other(rig, i, "Team", s)));
        Solutions(2, SubmissionStatus.Submitted, SubmissionStatus.UnderReview, SubmissionStatus.Evaluated);
        Solutions(3, SubmissionStatus.Evaluated, SubmissionStatus.Rejected);
        Solutions(5, SubmissionStatus.Rejected); // nothing left to do
        Solutions(6, SubmissionStatus.Submitted);
        return rig;
    }

    private static Guid Numbered(int id) => new(id, 0, 0, new byte[8]);

    [Fact]
    public void The_home_page_shows_what_to_score_now()
    {
        using var rig = WithChallenges();
        var page = rig.Open<EvaluatorDashboard>();

        page.WaitForAssertion(() => Assert.Equal(["3", "2", "6", "1"], page.FindAll(".row-card h3").Select(h => Shown.Words(h.TextContent)))); // another college's, a finished and a won one are not there
        Assert.Equal(["Ready to choose the winner", "2 to score", "1 to score"], page.FindAll(".row-card .stage").Select(s => Shown.Words(s.TextContent)));
        // The third was closed a day before its deadline
        Assert.Equal(["Ended on", "Ended on", "Closed before its deadline"], page.FindAll(".row-card .row-facts span:nth-child(2)").Take(3)
            .Select(s => Shown.Words(s.TextContent)).Select(s => s.StartsWith("Ended on ") ? "Ended on" : s));
        Assert.Equal("?mine=true&status=Open&pageSize=100", rig.Calls("api/challenges").Single(c => c.Query.Contains("Open")).Query);
        Assert.Equal($"evaluator/challenges/{Numbered(3)}", page.Find(".row-card h3 a").GetAttribute("href"));
    }

    [Fact]
    public void Without_challenges_it_says_so()
    {
        using var rig = new EvaluatorRig();
        var page = rig.Answer("api/challenges", Samples.Page()).Open<EvaluatorDashboard>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".panel-empty").Count));
        Assert.Contains("Nothing is waiting for you.", page.Text(".panel-empty"));
    }

    [Fact]
    public void The_search_at_the_top_searches_the_own_challenges()
    {
        using var rig = new EvaluatorRig();
        var layout = rig.Rig.Render<EvaluatorLayout>();
        layout.Find(".topbar-search input").Change("pump");

        layout.Find(".topbar-search").Submit();

        Assert.Equal("evaluator/challenges?search=pump", rig.Address);
    }

    /// <summary>An evaluator may not read the organization, so the public list of colleges tells a university from a company.</summary>
    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.NotFound, false)]
    public async Task The_sign_in_finds_out_whether_it_is_a_university(HttpStatusCode colleges, bool university)
    {
        using var rig = new EvaluatorRig();
        rig.Answer("api/auth/me", new MeResponse("eva@company.example", "Evaluator", "Dana Faris", 9, null));
        rig.On("api/universities/9/colleges", _ => colleges == HttpStatusCode.OK ? FakeApi.Json(colleges, "[{\"id\":11,\"name\":\"Engineering\",\"majors\":[]}]") : FakeApi.Problem(colleges, "University not found."));

        var account = await new SignInService(rig.Rig.Client.Client, rig.Rig.Client.Session).LoadAccountAsync();

        Assert.Equal((university, !university, "evaluator"), (account.Value!.AtUniversity, account.Value.AtCompany, account.Value.HomePath));
    }

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Nothing_on_the_pages_is_in_the_other_language(string language)
    {
        using var rig = WithChallenges(language);
        var (sample, texts) = (rig.Sample, new List<string>());
        void Read<T>(IRenderedComponent<T> page) where T : IComponent => texts.AddRange(PageRig.Texts(page.Markup));

        var home = rig.Open<EvaluatorDashboard>();
        home.WaitForAssertion(() => Assert.Equal(4, home.FindAll(".row-card").Count));
        Read(home);
        var team = sample.Solution.Team.Name;
        EvaluationResponse mine = Score(5, 31, sample.CompanyDetails.Evaluators[0].Name, 90) with { WhatWorkedWell = sample.T("جيد", "Good"), WhatToImprove = sample.T("أقصر", "Shorter") };
        foreach (var status in Enum.GetValues<SubmissionStatus>())
        {
            rig.Answer(Others, new[] { Other(rig, 71, team, status == SubmissionStatus.Evaluated ? SubmissionStatus.Evaluated : SubmissionStatus.Submitted, 95) });
            var page = Open(rig, Solution(rig, status, 90), status is SubmissionStatus.Submitted or SubmissionStatus.UnderReview ? [] : [mine]);
            Read(page);
            foreach (var press in new[] { sample.T("تعديل تقييمي", "Edit my score"), sample.T("رفض الحل", "Reject the solution"), sample.T("تعديل السبب", "Edit the reason"), sample.T("اختيار هذا الحل فائزاً", "Choose this solution as the winner") })
            {
                if (press == sample.T("اختيار هذا الحل فائزاً", "Choose this solution as the winner") && status == SubmissionStatus.Evaluated)
                    page.WaitForAssertion(() => Assert.True(page.HasButton(press)));
                if (page.HasButton(press))
                    page.Button(press).Click();
            }
            Read(page);
        }
        Read(Open(rig, sample.Solution));

        var english = language == LanguageState.English;
        var wrong = texts.Where(t => english ? RazorText.HasArabic(t) : t.Any(char.IsAsciiLetter) && !RazorText.HasArabic(t)
            && !t.Contains('@') && !t.StartsWith("https://") && t is not "TalentBridge").Distinct().ToList();
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }
}
