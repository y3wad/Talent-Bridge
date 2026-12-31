using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.University;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>
/// A company's request to run a challenge together with a university, as the university and the Admins see it: reading it, answering it,
/// and following what comes of it (UC68 to UC70, D135). The company's side is in <see cref="PostedChallengesTests"/>.
/// </summary>
public class CollaborationPagesTests
{
    private const int Engineering = 11;
    private const string List = CollaborationResponse.List;
    private static readonly string One = $"api/challenges/{Samples.ChallengeId}", Request = $"{One}/collaboration", Accept = $"{Request}/accept", Decline = $"{Request}/decline";

    /// <summary>What the API gives the university: the request, and the challenge without the result of the check.</summary>
    private static UniversityRig Rig(CollaborationStatus answer = CollaborationStatus.Pending, int? college = null, string language = LanguageState.English)
    {
        var rig = new UniversityRig(college, language);
        return Show(rig, rig.Sample.Asking(answer, canAnswer: college is null), Read(rig.Sample, answer));
    }

    private static UniversityRig Show(UniversityRig rig, CollaborationResponse request, ChallengeResponse? challenge)
    {
        rig.Answer(Request, new CollaborationDetailResponse(request, request.Status == CollaborationStatus.Accepted ? rig.Sample.Progress : null));
        return challenge is null ? rig.Refuse(One, HttpStatusCode.NotFound, "Challenge not found.") : rig.Answer(One, challenge);
    }

    private static ChallengeResponse? Read(Samples sample, CollaborationStatus answer) =>
        answer is CollaborationStatus.Pending or CollaborationStatus.Accepted ? sample.Together(answer) with { Moderation = null, HasTeams = null } : null;

    private static IRenderedComponent<UniversityCollaboration> Open(UniversityRig rig)
    {
        var page = rig.Open<UniversityCollaboration>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.True(page.Has(".review-head")));
        return page;
    }

    // ---------- the list ----------

    [Theory]
    [InlineData("university/collaborations", "?status=Pending&page=1&pageSize=20")]
    [InlineData("university/collaborations?show=nonsense&page=x", "?status=Pending&page=1&pageSize=20")]
    [InlineData("university/collaborations?show=accepted&page=2", "?status=Accepted&page=2&pageSize=20")]
    [InlineData("university/collaborations?show=declined", "?status=Declined&page=1&pageSize=20")]
    [InlineData("university/collaborations?show=all", "?page=1&pageSize=20")]
    public void The_address_says_which_requests_are_shown(string address, string asked)
    {
        using var rig = Rig();

        var page = rig.OpenAt<UniversityCollaborations>(address);

        page.WaitForAssertion(() => Assert.True(page.Has(".row-card")));
        Assert.Equal(asked, Assert.Single(rig.Calls(List)).Query);
        Assert.All(["Predict pump failures", "Example Company", "Requested on 25 December 2026", "10 days left", "Waiting for an answer"], text => Assert.Contains(text, page.Text(".row-card")));
        Assert.Equal($"university/collaborations/{Samples.ChallengeId}", page.Find(".row-card h2 a").GetAttribute("href"));
    }

    [Fact]
    public void An_empty_list_says_so()
    {
        using var rig = Rig();
        rig.Answer(List, Samples.Requests());
        var page = rig.OpenAt<UniversityCollaborations>("university/collaborations");
        page.WaitForAssertion(() => Assert.Contains("No requests are waiting for an answer", page.Text(".empty-box")));

        rig.Nav.NavigateTo("university/collaborations?show=declined");
        page.WaitForAssertion(() => Assert.Contains("No requests here", page.Text(".empty-box")));
    }

    // ---------- the answer ----------

    [Fact]
    public void The_lead_reads_the_whole_challenge_and_accepts_it()
    {
        using var rig = Rig();
        var page = Open(rig);
        Assert.Contains("requests a collaboration with your university", page.Text(".notice"));
        page.WaitForAssertion(() => Assert.All(["What the problem is", "What we want to reach", "The second objective", "A working model", "Accuracy"], text => Assert.Contains(text, page.Text())));
        Assert.Contains("The university cannot cancel the collaboration by itself afterwards. If it needs to, it contacts support, and a platform admin can close the challenge.", page.Text(".decision .notice"));
        Assert.False(page.Has(".team-followed"));

        page.Button("Accept the challenge").Click();
        Assert.Empty(rig.Calls(Accept)); // it asks first
        var accepted = new CollaborationDetailResponse(rig.Sample.Asking(CollaborationStatus.Accepted), rig.Sample.Progress with { TeamCount = 0, SubmittedCount = 0, Teams = [] });
        rig.Answer(Accept, accepted).Answer(Request, accepted).Answer(One, Read(rig.Sample, CollaborationStatus.Accepted)!);
        page.Button("Accept").Click();

        page.WaitForAssertion(() => Assert.Contains("The university accepted this challenge, and it is open to its students.", page.Text(".notice")));
        Assert.Equal("3", rig.Sent(Accept, "revision")); // the text that was read
        Assert.False(page.Has(".decision"));
        Assert.Contains("No team has formed for this challenge yet.", page.Text());
        Assert.Contains("Answered by lead@uni.example", page.Text(".notice"));
        Assert.Equal("university/support/new", page.Find("aside .btn").GetAttribute("href"));
        Assert.Contains("the university cannot cancel the collaboration by itself", page.Text("aside"));
        Assert.Contains(rig.Rig.JSInterop.Invocations, i => i.Identifier == "tb.showResult");
        page.WaitForAssertion(() => Assert.NotEmpty(rig.Calls(List))); // the number in the sidebar
    }

    [Fact]
    public void Declining_needs_a_reason()
    {
        using var rig = Rig();
        var page = Open(rig);
        page.WaitForAssertion(() => Assert.True(page.Has("#decline-reason")));
        Assert.Equal("1000", page.Find("#decline-reason").GetAttribute("maxlength"));
        page.Find("#decline-reason").Change("   ");
        page.Find(".decision form").Submit();
        Assert.Empty(rig.Calls(Decline));

        page.Find("#decline-reason").Change(" It falls into our exam weeks ");
        var declined = new CollaborationDetailResponse(rig.Sample.Asking(CollaborationStatus.Declined), null);
        rig.Answer(Decline, declined).Answer(Request, declined).Refuse(One, HttpStatusCode.NotFound, "Challenge not found.");
        page.Find(".decision form").Submit();

        page.WaitForAssertion(() => Assert.Contains("The university declined this challenge.", page.Text(".notice")));
        Assert.Contains("Reason: It falls into our exam weeks", page.Text(".notice"));
        Assert.Equal(("It falls into our exam weeks", "3"), (rig.Sent(Decline, "reason"), rig.Sent(Decline, "revision")));
        Assert.False(page.Has(".decision"));
        Assert.DoesNotContain("What the problem is", page.Text()); // the university keeps only the title and its answer
    }

    [Fact]
    public void A_colleges_representative_reads_it_and_cannot_answer()
    {
        using var rig = Rig(college: Engineering);
        var page = Open(rig);

        page.WaitForAssertion(() => Assert.Contains("What the problem is", page.Text()));
        Assert.Contains("This request is waiting for the university's lead representative.", page.Text(".notice"));
        Assert.False(page.Has(".decision"));
    }

    [Fact]
    public void After_the_deadline_it_can_only_be_declined()
    {
        using var rig = Rig();
        Show(rig, rig.Sample.Asking() with { Deadline = Samples.Now.AddDays(-1) }, Read(rig.Sample, CollaborationStatus.Pending)! with { Deadline = Samples.Now.AddDays(-1) });
        var page = Open(rig);

        page.WaitForAssertion(() => Assert.Contains("it cannot be accepted until the company sets a new one", page.Text(".decision")));
        Assert.False(page.HasButton("Accept the challenge"));
        Assert.True(page.HasButton("Decline the challenge"));
    }

    /// <summary>The company saved a change between reading and answering: the new text is shown, with the reason why nothing was sent.</summary>
    [Fact]
    public void A_text_that_changed_meanwhile_is_shown_before_it_can_be_answered()
    {
        using var rig = Rig();
        rig.Refuse(Accept, HttpStatusCode.Conflict, "The company has changed this challenge. Read it again before you answer.");
        var page = Open(rig);
        page.WaitForAssertion(() => Assert.True(page.HasButton("Accept the challenge")));
        rig.Answer(One, Read(rig.Sample, CollaborationStatus.Pending)! with { Description = "What the problem is now", Revision = 4 });

        page.Button("Accept the challenge").Click();
        page.Button("Accept").Click();

        page.WaitForAssertion(() => Assert.Contains("What the problem is now", page.Text()));
        Assert.Contains("Read it again before you answer.", page.Text(".decision .api-problem"));
        page.Button("Accept the challenge").Click();
        page.Button("Accept").Click();
        page.WaitForAssertion(() => Assert.Equal("4", rig.Sent(Accept, "revision")));
    }

    [Theory]
    [InlineData(CollaborationStatus.Pending, "The company has edited this challenge, and the change is being reviewed.")]
    [InlineData(CollaborationStatus.Cancelled, "The company withdrew this request before it was answered.")]
    [InlineData(CollaborationStatus.Ended, "The company ended the collaboration before any team had formed.")]
    public void Without_the_challenge_the_page_says_what_became_of_it(CollaborationStatus status, string said)
    {
        using var rig = Rig();
        var request = rig.Sample.Asking(status, canAnswer: false);
        Show(rig, status == CollaborationStatus.Pending ? request with { ChallengeStatus = ChallengeStatus.Blocked } : request, null);

        var page = Open(rig);

        Assert.Contains(said, page.Text(".notice"));
        Assert.False(page.Has(".decision"));
        Assert.False(page.Has(".page-cols"));
    }

    [Fact]
    public void Another_universitys_request_is_not_found_and_a_failure_can_be_tried_again()
    {
        using var rig = Rig();
        rig.Refuse(Request, HttpStatusCode.NotFound, "Request not found.");
        var page = rig.Open<UniversityCollaboration>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.Contains("This request was not found", page.Text(".empty-box")));

        rig.Refuse(Request, HttpStatusCode.InternalServerError, "An unexpected error occurred.");
        page = rig.Open<UniversityCollaboration>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.True(page.HasButton("Try again")));
        Show(rig, rig.Sample.Asking(), Read(rig.Sample, CollaborationStatus.Pending));
        page.Button("Try again").Click();
        page.WaitForAssertion(() => Assert.True(page.Has(".decision")));
    }

    // ---------- following it ----------

    [Fact]
    public void The_lead_follows_every_team_without_changing_anything()
    {
        using var rig = Rig(CollaborationStatus.Accepted);
        var page = Open(rig);

        page.WaitForAssertion(() => Assert.Equal(["The Pulse", "Horizon"], page.FindAll(".team-followed h3").Select(h => Shown.Words(h.TextContent))));
        Assert.Equal(["Submitted", "No solution submitted"], page.FindAll(".team-followed .stage").Select(s => Shown.Words(s.TextContent)));
        Assert.All(["Engineering", "Sara Ahmad", "friend@uni.example"], text => Assert.Contains(text, page.Text(".team-followed")));
        Assert.Contains("2 teams", page.Text());
        Assert.Contains("Submitted: 1", page.Text());
        Assert.DoesNotContain("These numbers are for all teams", page.Text());
        Assert.Empty(page.FindAll("main button"));
        Assert.DoesNotContain("https://code.example", page.Markup); // the solutions are for the company's evaluators
    }

    [Fact]
    public void A_college_sees_its_own_teams_the_numbers_of_all_and_the_winner()
    {
        using var rig = Rig(CollaborationStatus.Accepted, Engineering);
        var over = rig.Sample.Asking(CollaborationStatus.Accepted) with { ChallengeStatus = ChallengeStatus.Closed, Deadline = Samples.Now.AddDays(-3) };
        rig.Answer(Request, new CollaborationDetailResponse(over, rig.Sample.Progress with { WinnerTeam = "Horizon", Teams = [rig.Sample.Progress.Teams[0]] }));
        var page = Open(rig);

        Assert.Contains("the company has chosen the winning team", page.Text(".notice"));
        Assert.Contains("Winner: Horizon", page.Text());
        Assert.Contains("Below you see only the teams whose leader studies in your college.", page.Text());
        Assert.Equal("The Pulse", page.Text(".team-followed h3"));
        Assert.DoesNotContain("Ending the collaboration", page.Text()); // it has ended
    }

    // ---------- the home page ----------

    [Fact]
    public void The_leads_home_page_lists_the_companies_that_wait()
    {
        using var rig = Rig();
        rig.Answer(List, Samples.Requests(rig.Sample.Asking(), rig.Sample.Asking(canAnswer: false) with { ChallengeId = Guid.NewGuid(), Title = "Being checked" }));
        var page = rig.Open<UniversityDashboard>();

        page.WaitForAssertion(() => Assert.Contains("Companies that request a collaboration", page.Text()));
        Assert.Equal("Predict pump failures", Shown.Words(page.Find($"a[href='university/collaborations/{Samples.ChallengeId}']").TextContent));
        Assert.DoesNotContain("Being checked", page.Text());

        using var college = Rig(college: Engineering);
        var other = college.Open<UniversityDashboard>();
        other.WaitForAssertion(() => Assert.Contains("Major transfers", other.Text()));
        Assert.DoesNotContain("Companies that request a collaboration", other.Text());
        Assert.Empty(college.Calls(List));
    }

    // ---------- the Admins ----------

    private static AdminRig Admins(CollaborationStatus answer, bool canAnswer = true, string language = LanguageState.English)
    {
        var rig = new AdminRig(language);
        return rig.Answer(One, rig.Sample.Together(answer)).Answer($"{One}/submissions", Array.Empty<object>()).Answer("api/categories", Array.Empty<object>())
            .Answer(Request, new CollaborationDetailResponse(rig.Sample.Asking(answer, canAnswer), null));
    }

    private static IRenderedComponent<AdminChallenge> Review(AdminRig rig)
    {
        var page = rig.Open<AdminChallenge>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.True(page.Has(".solutions") || page.Has(".facts")));
        return page;
    }

    [Fact]
    public void An_admin_answers_for_a_university_without_a_lead()
    {
        using var rig = Admins(CollaborationStatus.Pending);
        var page = Review(rig);
        page.WaitForAssertion(() => Assert.Contains("no active lead representative, so a platform admin answers instead", page.Text(".decision")));
        rig.Answer(Accept, new CollaborationDetailResponse(rig.Sample.Asking(CollaborationStatus.Accepted), rig.Sample.Progress)).Answer(One, rig.Sample.Together(CollaborationStatus.Accepted));

        page.Button("Accept the challenge").Click();
        page.Button("Accept").Click();

        page.WaitForAssertion(() => Assert.Contains("Accepted for the university.", page.Text(".notice")));
        Assert.Contains("In collaboration with Example University", page.Text(".review-head"));
        Assert.True(page.HasButton("Close the challenge")); // how a collaboration ends when the university asks for it
    }

    [Fact]
    public void With_an_active_lead_an_admin_only_reads_and_can_withdraw_it()
    {
        using var rig = Admins(CollaborationStatus.Pending, canAnswer: false);
        rig.Answer($"{One}/withdraw", rig.Sample.Together(CollaborationStatus.Pending) with { Status = ChallengeStatus.Withdrawn, Collaboration = null });
        var page = Review(rig);

        page.WaitForAssertion(() => Assert.Contains("A platform admin answers only while the university has no active lead representative.", page.Text("aside")));
        Assert.False(page.Has(".decision"));
        Assert.Contains("does not replace the university's answer", page.Text("aside"));

        page.Button("Withdraw the challenge").Click();
        page.Button("Withdraw").Click();
        page.WaitForAssertion(() => Assert.Contains("The challenge is withdrawn and will not open.", page.Text(".notice")));
        Assert.Contains("It stays withdrawn.", page.Text("aside"));
    }

    [Theory]
    [InlineData(ChallengeStatus.PendingReview, "Approve it and ask the university", null, "manual-review")]
    [InlineData(ChallengeStatus.Blocked, "Unblock", "Send", "unblock")]
    public void Approving_a_text_asks_the_university_and_says_so(ChallengeStatus status, string press, string? confirm, string sent)
    {
        using var rig = Admins(CollaborationStatus.Pending, canAnswer: false);
        rig.Answer(One, rig.Sample.Together(CollaborationStatus.Pending) with { Status = status, Collaboration = null }).Answer($"{One}/{sent}", rig.Sample.Together(CollaborationStatus.Pending));
        var page = Review(rig);
        Assert.Contains("the university gets a request", page.Text(".decision"));

        page.Button(press).Click();
        if (confirm is not null)
            page.Button(confirm).Click();

        page.WaitForAssertion(() => Assert.Contains("The text is approved, and the university has a request.", page.Text(".notice")));
        page.WaitForAssertion(() => Assert.Contains("Waiting for the university's answer", page.Text("aside")));
    }

    [Theory]
    [InlineData(CollaborationStatus.Pending, "The change is saved, and the challenge waits for the university's answer.")]
    [InlineData(CollaborationStatus.Declined, "The change is saved. The challenge is still declined by the university.")]
    [InlineData(CollaborationStatus.Accepted, "The change is saved, and the challenge is open to students.")]
    public void An_admins_change_says_what_it_did_not_replace(CollaborationStatus answer, string said)
    {
        using var rig = Admins(answer);
        rig.Answer(One, rig.Sample.Together(answer) with
        {
            Description = string.Join(' ', Enumerable.Repeat("pump", 40)), Goals = string.Join(' ', Enumerable.Repeat("reach", 15)), Objectives = ["Warn one day before a failure", "Show the warnings on one page"],
        }).Answer("api/universities", new[] { new UniversityOption(1, "Example University", true, "uni.example") }).Answer("api/skills", Array.Empty<object>());
        var page = Review(rig);
        Assert.Equal(answer == CollaborationStatus.Declined, page.Text("aside").Contains("It falls into our exam weeks"));

        page.Button("Edit").Click();
        Assert.Equal(answer != CollaborationStatus.Accepted, page.Text(".form-end").Contains("does not replace the university's answer"));
        if (answer == CollaborationStatus.Declined)
            Assert.Contains("Only those who posted it can send it another request.", page.Text("form .hint"));
        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Contains(said, page.Text(".notice")));
    }

    [Fact]
    public void The_admins_home_page_lists_only_what_no_lead_can_answer()
    {
        using var rig = new AdminRig();
        rig.Answer("api/verifications", Array.Empty<object>()).Answer(ThreadSummaryResponse.List, Array.Empty<object>()).Answer("api/challenges", Samples.Page());
        var page = rig.Open<AdminDashboard>();
        page.WaitForAssertion(() => Assert.Contains("No conversations are waiting", page.Text()));
        Assert.DoesNotContain("Collaboration requests to universities", page.Text());
        Assert.Equal("?withoutLead=true&pageSize=5", Assert.Single(rig.Calls(List)).Query);

        rig.Answer(List, Samples.Requests(rig.Sample.Asking()));
        page = rig.Open<AdminDashboard>();
        page.WaitForAssertion(() => Assert.Contains("Collaboration requests to universities without a lead representative", page.Text()));
        Assert.All(["Predict pump failures", "Example Company", "Example University", "10 days left"], text => Assert.Contains(text, page.Text(".row-card")));
        Assert.Equal($"admin/challenges/{Samples.ChallengeId}", page.Find(".row-card a").GetAttribute("href"));
    }

    // ---------- both languages ----------

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Nothing_on_the_pages_is_in_the_other_language(string language)
    {
        var texts = new List<string>();
        void Read<T>(IRenderedComponent<T> page) where T : IComponent => texts.AddRange(PageRig.Texts(page.Markup));

        foreach (int? college in new int?[] { null, Engineering })
            foreach (var answer in Enum.GetValues<CollaborationStatus>())
            {
                using var rig = Rig(answer, college, language);
                var s = rig.Sample;
                var list = rig.Answer(List, Samples.Requests(s.Asking(answer))).OpenAt<UniversityCollaborations>("university/collaborations?show=all");
                list.WaitForAssertion(() => Assert.True(list.Has(".row-card")));
                Read(list);
                Read(Open(rig));
                if (answer is not (CollaborationStatus.Pending or CollaborationStatus.Accepted))
                    continue;
                foreach (var status in Enum.GetValues<ChallengeStatus>())
                {
                    var request = s.Asking(answer) with { ChallengeStatus = status, Deadline = Samples.Now.AddDays(-1), CanAnswer = false };
                    rig.Answer(Request, new CollaborationDetailResponse(request, answer == CollaborationStatus.Accepted ? s.Progress with { WinnerTeam = s.Team.Name, Teams = [s.Progress.Teams[0] with { IsWinner = true }] } : null));
                    Read(Open(rig));
                }
            }
        foreach (var answer in new[] { CollaborationStatus.Pending, CollaborationStatus.Declined, CollaborationStatus.Accepted })
            foreach (var canAnswer in new[] { true, false })
            {
                using var rig = Admins(answer, canAnswer, language);
                Read(Review(rig));
                foreach (var status in new[] { ChallengeStatus.PendingReview, ChallengeStatus.Blocked, ChallengeStatus.Withdrawn })
                {
                    rig.Answer(One, rig.Sample.Together(answer) with { Status = status, Collaboration = null, Moderation = new(null, null, null, null, null, null) });
                    var page = Review(rig);
                    Read(page);
                    page.Button(rig.Sample.T("تعديل", "Edit")).Click();
                    Read(page);
                }
            }

        var english = language == LanguageState.English;
        var wrong = texts.Where(t => english ? RazorText.HasArabic(t) : t.Any(char.IsAsciiLetter) && !RazorText.HasArabic(t)
            && !t.Contains('@') && !DateTime.TryParse(t, out _) && t is not ("Python" or "TalentBridge")).Distinct().ToList();
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }
}
