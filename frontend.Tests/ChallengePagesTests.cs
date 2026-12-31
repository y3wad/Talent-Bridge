using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The list of challenges and the page of one challenge, for students (D101).</summary>
public class ChallengePagesTests
{
    private const string List = "api/challenges";
    private static readonly string One = $"api/challenges/{Samples.ChallengeId}";
    private static readonly string Form = $"api/challenges/{Samples.ChallengeId}/teams";

    private static StudentRig Rig(string language = LanguageState.English, int total = 1, Func<Samples, ChallengeResponse>? challenge = null)
    {
        var rig = new StudentRig(language);
        var shown = challenge?.Invoke(rig.Sample) ?? rig.Sample.Challenge;
        rig.Answer(One, shown);
        rig.Answer(List, new PagedResponse<ChallengeResponse>(total == 0 ? [] : [shown], total, 1, 12));
        rig.Answer("api/skills", new[] { new { id = 1, name = "Python" }, new { id = 2, name = "PyTorch" } });
        return rig;
    }

    // ---------- the list ----------

    [Fact]
    public void The_list_shows_what_a_student_needs_to_choose()
    {
        using var rig = Rig();
        var page = rig.Open<Challenges>();

        page.WaitForAssertion(() => Assert.Equal($"challenges/{Samples.ChallengeId}", page.Find(".ch-card h2 a").GetAttribute("href")));
        var card = page.Text(".ch-card");
        Assert.All(["Predict pump failures", "Example Company", "Data Science and Artificial Intelligence", "Intermediate", "Python", "5 January 2027", "10 days left", "For all students"],
            text => Assert.Contains(text, card));
        Assert.Equal("1 challenge", page.Text(".found"));
        Assert.False(page.Has(".pager"));
    }

    [Fact]
    public void The_filters_in_the_address_are_sent_to_the_api()
    {
        using var rig = Rig();
        rig.Nav.NavigateTo("challenges?search=pump&category=4&skill=C%2B%2B&for=university&page=3");
        var page = rig.Open<Challenges>();

        page.WaitForAssertion(() => Assert.True(page.Has(".ch-card")));
        Assert.Equal("?search=pump&categoryId=4&skill=C++&visibility=University&page=3&pageSize=12", Assert.Single(rig.Calls(List)).Query);
        Assert.Equal("pump", page.Find("#f-search").GetAttribute("value"));
        Assert.Equal("C++", page.Find("#f-skill").GetAttribute("value"));
        Assert.Contains("For my university", page.Text(".tab.active"));
    }

    [Fact]
    public void Nonsense_in_the_address_is_ignored()
    {
        using var rig = Rig();
        rig.Nav.NavigateTo("challenges?category=abc&for=everyone&page=-4");
        var page = rig.Open<Challenges>();

        page.WaitForAssertion(() => Assert.True(page.Has(".ch-card")));
        Assert.Equal("?page=1&pageSize=12", rig.Calls(List)[0].Query);
    }

    [Fact]
    public void A_filter_goes_into_the_address_and_the_list_is_loaded_once()
    {
        using var rig = Rig();
        rig.Nav.NavigateTo("challenges?for=public&page=2");
        var page = rig.Open<Challenges>();
        page.WaitForAssertion(() => Assert.True(page.Has(".ch-card")));

        page.Find("#f-search").Change("  water  ");
        page.Find("form.filters").Submit(); // Enter does both
        Assert.Equal("challenges?search=water&for=public", rig.Address); // the first page of the new list
        page.WaitForAssertion(() => Assert.Equal(2, rig.Calls(List).Count));

        page.Find("#f-category").Change("4");
        Assert.Equal("challenges?search=water&category=4&for=public", rig.Address);
        page.Find("#f-category").Change("");
        Assert.Equal("challenges?search=water&for=public", rig.Address);
        page.WaitForAssertion(() => Assert.Equal(4, rig.Calls(List).Count));

        // the tabs keep the other filters
        Assert.Equal("challenges?search=water&for=university", page.FindAll(".tab")[2].GetAttribute("href"));
    }

    [Fact]
    public void A_skill_is_picked_from_the_apis_list()
    {
        using var rig = Rig();
        var page = rig.Open<Challenges>();
        page.WaitForAssertion(() => Assert.True(page.Has(".ch-card")));

        page.Find("#f-skill").Focus();
        page.Find("#f-skill").Input("pyt");
        page.WaitForAssertion(() => Assert.True(page.Has(".search-list li.active")));
        page.Find("#f-skill").KeyDown("Enter");

        Assert.Equal("challenges?skill=Python", rig.Address);
        page.WaitForAssertion(() => Assert.Equal("?skill=Python&page=1&pageSize=12", rig.Calls(List)[^1].Query));
        Assert.Equal("Python", page.Find("#f-skill").GetAttribute("value"));
    }

    [Theory]
    [InlineData("challenges", "There are no open challenges right now", false)]
    [InlineData("challenges?search=zebra", "No challenges match these filters", true)]
    [InlineData("challenges?page=9", "No challenges match these filters", true)]
    public void An_empty_list_says_why(string address, string text, bool canClear)
    {
        using var rig = Rig(total: 0);
        rig.Nav.NavigateTo(address);
        var page = rig.Open<Challenges>();

        page.WaitForAssertion(() => Assert.Contains(text, page.Text(".empty-box")));
        Assert.Equal(canClear, page.FindAll(".empty-box a").Any(a => a.GetAttribute("href") == "challenges"));
    }

    [Fact]
    public void A_long_list_has_pages()
    {
        using var rig = Rig(total: 30);
        rig.Answer(List, new PagedResponse<ChallengeResponse>([rig.Sample.Challenge], 30, 2, 12));
        rig.Nav.NavigateTo("challenges?search=pump&page=2");
        var page = rig.Open<Challenges>();

        page.WaitForAssertion(() => Assert.Contains("Page 2 of 3", page.Text(".pager")));
        Assert.Equal(["challenges?search=pump", "challenges?search=pump&page=3"], page.FindAll(".pager a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public void A_failed_answer_can_be_asked_for_again()
    {
        using var rig = Rig();
        rig.Refuse(List, HttpStatusCode.InternalServerError, "Something broke.");
        var page = rig.Open<Challenges>();
        page.WaitForAssertion(() => Assert.Contains("on the server", page.Text(".api-problem")));

        rig.Answer(List, new PagedResponse<ChallengeResponse>([rig.Sample.Challenge], 1, 1, 12));
        page.Button("Try again").Click();

        page.WaitForAssertion(() => Assert.True(page.Has(".ch-card")));
        Assert.False(page.Has(".api-problem"));
    }

    // ---------- one challenge ----------

    [Fact]
    public void The_page_of_a_challenge_shows_all_of_it()
    {
        using var rig = Rig();
        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);

        page.WaitForAssertion(() => Assert.Equal("Predict pump failures", page.Text("h1")));
        var text = page.Text();
        Assert.All(["Example Company", "What the problem is", "What we want to reach", "The second objective", "A working model", "Accuracy", "Python",
            "2 to 4 members", "40 hours", "Intermediate", "10 days", "24 December 2026", "5 January 2027, 1:00 pm"], part => Assert.Contains(part, text));
    }

    /// <summary>Both names stand on the card and on the page once the university has accepted. An older one for one university is no collaboration (D135).</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_collaboration_shows_the_company_and_the_university(bool accepted)
    {
        using var rig = Rig(challenge: s => s.Together(CollaborationStatus.Accepted) with { Moderation = null, HasTeams = null, Collaboration = accepted ? s.Together(CollaborationStatus.Accepted).Collaboration : null });
        var list = rig.Open<Challenges>();
        list.WaitForAssertion(() => Assert.Contains("Example Company", list.Text(".ch-org")));
        Assert.Equal(accepted ? "In collaboration with Example University" : "", list.Text(".ch-org small"));

        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.Contains("Example Company", page.Text(".cd-org")));
        Assert.Equal(accepted ? "Example Company in collaboration with Example University" : "Example Company", page.Text(".cd-org"));
        Assert.Contains("Example University", page.Text(".cd-tags")); // the students that it is for
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "This challenge is not available")]
    [InlineData(HttpStatusCode.InternalServerError, "Something went wrong on the server")]
    public void A_challenge_that_cannot_be_shown_says_so(HttpStatusCode status, string text)
    {
        using var rig = Rig();
        rig.Refuse(One, status, "Challenge not found.");
        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);

        page.WaitForAssertion(() => Assert.Contains(text, page.Text()));
        Assert.False(page.Has(".join-card"));
    }

    [Fact]
    public void Forming_a_team_opens_its_page()
    {
        using var rig = Rig();
        rig.On(Form, _ => FakeApi.Json(HttpStatusCode.Created, Samples.Json(rig.Sample.Team)));
        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.True(page.Has("#team-name")));
        Assert.Contains("its leader cannot leave it", page.Text(".join-card"));

        page.Find("#team-name").Change("  The Pulse ");
        page.Find(".join-card form").Submit();

        page.WaitForAssertion(() => Assert.Equal($"team/{Samples.TeamId}", rig.Address));
        Assert.Equal("The Pulse", rig.Sent(Form, "name"));
    }

    [Fact]
    public void A_refused_team_is_explained_next_to_the_form()
    {
        using var rig = Rig(LanguageState.Arabic);
        rig.Refuse(Form, HttpStatusCode.Conflict, $"{Samples.Me} is already in a team for this challenge. A student can be in one team per challenge.");
        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.True(page.Has("#team-name")));

        page.Find("#team-name").Change("النبض");
        page.Find(".join-card form").Submit();

        page.WaitForAssertion(() => Assert.Equal($"{Samples.Me} في فريق آخر لهذا التحدي. لكل طالب فريق واحد في كل تحدٍ.", page.Text(".join-card .api-problem-title")));
        Assert.Equal("النبض", page.Find("#team-name").GetAttribute("value"));
    }

    [Fact]
    public void A_student_with_a_team_goes_to_it()
    {
        using var rig = Rig();
        rig.Answer("api/teams", new[] { rig.Sample.Team });
        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);

        page.WaitForAssertion(() => Assert.Contains("The Pulse", page.Text(".join-card")));
        Assert.Equal([$"team/{Samples.TeamId}", $"team/{Samples.TeamId}/solution"], page.FindAll(".join-card a").Select(a => a.GetAttribute("href")));
        Assert.False(page.Has("#team-name"));
        Assert.Contains(rig.Calls("api/teams"), call => call.Query == $"?challengeId={Samples.ChallengeId}");
    }

    [Fact]
    public void An_invitation_to_the_challenge_can_be_accepted_there()
    {
        using var rig = Rig();
        var elsewhere = rig.Sample.Invitation with { Id = 8, Challenge = rig.Sample.Invitation.Challenge with { Id = Guid.NewGuid() } };
        rig.Answer("api/invitations", new[] { rig.Sample.Invitation, elsewhere })
           .Answer("api/invitations/5/accept", rig.Sample.JoinedTeam);
        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.Contains("Horizon", page.Text(".invitation"))); // the other one is for another challenge

        page.Button("Accept").Click();

        page.WaitForAssertion(() => Assert.Equal($"team/{Samples.TeamId}", rig.Address));
    }

    [Fact]
    public void Declining_an_invitation_asks_first()
    {
        using var rig = Rig();
        rig.Answer("api/invitations", new[] { rig.Sample.Invitation }).Answer("api/invitations/5/decline", rig.Sample.Invitation with { Status = TeamInvitationStatus.Declined });
        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.True(page.Has(".invitation")));

        page.Button("Decline").Click();
        Assert.Empty(rig.Calls("api/invitations/5/decline"));
        page.Button("Cancel").Click();
        page.Button("Decline").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.False(page.Has(".invitation")));
        Assert.Single(rig.Calls("api/invitations/5/decline"));
    }

    [Theory]
    [InlineData(ChallengeStatus.Closed, 10)]
    [InlineData(ChallengeStatus.Open, -1)] // the deadline has passed, and nobody closed it yet
    public void No_team_is_formed_once_a_challenge_is_over(ChallengeStatus status, int days)
    {
        using var rig = Rig(challenge: s => s.Challenge with { Status = status, Deadline = Samples.Now.AddDays(days) });
        var page = rig.Open<ChallengeDetails>(Samples.ChallengeId);

        page.WaitForAssertion(() => Assert.Contains("This challenge has ended", page.Text(".join-card")));
        Assert.False(page.Has("#team-name"));
        Assert.Contains("Closed", page.Text(".cd-status"));
    }
}
