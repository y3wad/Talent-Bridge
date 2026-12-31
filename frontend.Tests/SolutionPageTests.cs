using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>A team's solution, from sending it to the result (D101).</summary>
public class SolutionPageTests
{
    private const string One = "api/submissions/70";
    private static readonly string Send = $"api/challenges/{Samples.ChallengeId}/submissions";

    private static StudentRig Rig(Func<Samples, TeamResponse>? team = null, Func<Samples, SubmissionResponse>? solution = null, string language = LanguageState.English)
    {
        var rig = new StudentRig(language);
        rig.Answer($"api/teams/{Samples.TeamId}", team?.Invoke(rig.Sample) ?? (solution is null ? rig.Sample.Team : rig.Sample.SubmittedTeam))
            .Answer($"api/challenges/{Samples.ChallengeId}", rig.Sample.Challenge);
        if (solution is not null)
            rig.Answer(One, solution(rig.Sample));
        return rig;
    }

    private static IRenderedComponent<SubmitSolution> Open(StudentRig rig)
    {
        var page = rig.Open<SubmitSolution>(Samples.TeamId);
        page.WaitForAssertion(() => Assert.True(page.Has(".ss-head")));
        return page;
    }

    // ---------- sending ----------

    [Fact]
    public void A_solution_is_sent_as_a_link()
    {
        using var rig = Rig();
        rig.On(Send, _ => FakeApi.Json(HttpStatusCode.Created, Samples.Json(rig.Sample.Solution)));
        var page = Open(rig);
        Assert.Contains("A working model", page.Text(".ss-side"));
        Assert.Contains("the team's members cannot change until the result", page.Text(".ss-form"));

        page.Find("#solution-link").Change(" https://code.example/pulse ");
        page.Find(".ss-form form").Submit();

        page.WaitForAssertion(() => Assert.Equal("https://code.example/pulse", page.Find(".sent-link a").GetAttribute("href")));
        Assert.Equal(("https://code.example/pulse", Samples.TeamId.ToString()), (rig.Sent(Send, "solutionUrl"), rig.Sent(Send, "teamId")));
        Assert.Contains("We have received your solution", page.Text(".notice"));
        Assert.Equal(["done", "", ""], page.FindAll(".review-steps li").Select(li => li.ClassName ?? ""));
    }

    [Fact]
    public void A_refused_link_is_explained_and_stays()
    {
        using var rig = Rig(language: LanguageState.Arabic);
        rig.Refuse(Send, HttpStatusCode.BadRequest, "The solution link must be a full http or https address.");
        var page = Open(rig);

        page.Find("#solution-link").Change("ftp://code.example");
        page.Find(".ss-form form").Submit();

        page.WaitForAssertion(() => Assert.Equal("يجب أن يكون الرابط كاملاً ويبدأ بـ http أو https.", page.Text(".api-problem-title")));
        Assert.Equal("ftp://code.example", page.Find("#solution-link").GetAttribute("value"));
    }

    [Fact]
    public void A_team_that_is_too_small_cannot_send_yet()
    {
        using var rig = Rig(s => s.Team with { Members = [s.Leader] });
        var page = Open(rig);

        Assert.Contains("This challenge needs at least 2 members, and your team has fewer.", page.Text(".notice"));
        Assert.True(page.Button("Submit the solution").HasAttribute("disabled"));
        page.Find("#solution-link").Change("https://code.example/pulse");
        page.Find(".ss-form form").Submit(); // Enter in the field
        Assert.Empty(rig.Calls(Send));
    }

    [Fact]
    public void A_challenge_that_ended_takes_no_solution()
    {
        using var rig = Rig(s => s.Team with { Stage = TeamStage.Missed });
        rig.Refuse($"api/challenges/{Samples.ChallengeId}", HttpStatusCode.NotFound, "Challenge not found."); // closed for students without a solution
        var page = Open(rig);

        Assert.Contains("The challenge ended before a solution was submitted", page.Text(".empty-box"));
        Assert.False(page.Has("#solution-link"));
    }

    [Fact]
    public void Only_the_team_can_open_the_page()
    {
        using var rig = Rig();
        rig.Refuse($"api/teams/{Samples.TeamId}", HttpStatusCode.NotFound, "Team not found.");
        var page = rig.Open<SubmitSolution>(Samples.TeamId);

        page.WaitForAssertion(() => Assert.Contains("Only the members of a team can open its solution.", page.Text(".empty-box")));
    }

    // ---------- changing the link ----------

    [Fact]
    public void The_link_can_be_replaced_before_the_review()
    {
        using var rig = Rig(solution: s => s.Solution);
        var page = Open(rig);
        rig.On(One, r => FakeApi.Json(HttpStatusCode.OK, Samples.Json(rig.Sample.Solution with { SolutionUrl = "https://code.example/v2" })));

        page.Button("Replace the link").Click();
        Assert.Equal("https://code.example/pulse", page.Find("#solution-link").GetAttribute("value"));
        page.Find("#solution-link").Change("https://code.example/v2");
        page.Find(".ss-form form").Submit();

        page.WaitForAssertion(() => Assert.Equal("https://code.example/v2", page.Find(".sent-link a").GetAttribute("href")));
        Assert.Equal((HttpMethod.Put, "https://code.example/v2"), (rig.Calls(One)[^1].Method, rig.Sent(One, "solutionUrl")));
    }

    [Theory]
    [InlineData(SubmissionStatus.UnderReview, ChallengeStatus.Closed, 10)]
    [InlineData(SubmissionStatus.Submitted, ChallengeStatus.Closed, 10)]
    [InlineData(SubmissionStatus.Submitted, ChallengeStatus.Open, -1)]
    public void The_link_stays_once_the_challenge_is_closed_or_the_review_started(SubmissionStatus status, ChallengeStatus challenge, int days)
    {
        using var rig = Rig(solution: s => s.Solution with { Status = status, Challenge = s.Solution.Challenge with { Status = challenge, Deadline = Samples.Now.AddDays(days) } });
        var page = Open(rig);

        Assert.True(page.Has(".sent-link"));
        Assert.False(page.HasButton("Replace the link"));
    }

    // ---------- the result ----------

    [Fact]
    public void Until_the_result_a_score_is_not_mentioned()
    {
        using var rig = Rig(solution: s => s.Solution with { Status = SubmissionStatus.Evaluated });
        var page = Open(rig);

        Assert.Equal(["done", "now", ""], page.FindAll(".review-steps li").Select(li => li.ClassName ?? ""));
        Assert.DoesNotContain("valuated", page.Text(".review-steps"));
        Assert.Empty(rig.Calls($"{One}/feedback"));
    }

    [Fact]
    public void The_winner_sees_the_rewards_and_the_feedback()
    {
        using var rig = Rig(s => s.FinishedTeam, s => s.Solution with
        {
            Status = SubmissionStatus.Winner,
            Rewards = [new RewardResponse(1, RewardType.Cash, "For the team", 1500.5m), new RewardResponse(2, RewardType.Internship, "Three months", null)],
        });
        rig.Answer($"{One}/feedback", new TeamFeedbackResponse(70, SubmissionStatus.Winner, true, null, [new FeedbackItem("A clear model.", "More tests.")]));
        var page = Open(rig);

        Assert.Contains("Your team won the challenge", page.Text(".result.won"));
        Assert.Equal(["Cash · 1,500.5 For the team", "Internship Three months"], page.FindAll(".rewards li").Select(li => Shown.Words(string.Join(' ', li.QuerySelectorAll("strong, small").Select(e => e.TextContent)))));
        page.WaitForAssertion(() => Assert.Contains("What worked well A clear model. What to improve More tests.", page.Text(".feedback")));
        Assert.All(page.FindAll(".review-steps li"), li => Assert.Equal("done", li.ClassName));
    }

    [Theory]
    [InlineData(SubmissionStatus.Rejected, "The solution was not accepted", "The link does not open.", "does not count as participation")]
    [InlineData(SubmissionStatus.NotSelected, "Your solution was not selected this time", null, "counts as participation")]
    public void The_other_results_say_what_they_mean(SubmissionStatus status, string title, string? reason, string meaning)
    {
        using var rig = Rig(s => s.FinishedTeam, s => s.Solution with { Status = status, RejectionFeedback = reason });
        var page = Open(rig);

        Assert.All([title, meaning, reason ?? ""], text => Assert.Contains(text, page.Text(".ss-form")));
        Assert.Equal(reason is not null, page.Text(".ss-form").Contains("Reason for the decision"));
    }
}
