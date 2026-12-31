using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>An Admin's review of challenges: the lists, one challenge and the decision (D113).</summary>
public class AdminChallengesTests
{
    private const string All = "api/challenges";
    private static readonly string One = $"api/challenges/{Samples.ChallengeId}";
    private static readonly string Review = $"{One}/manual-review";
    private static readonly string Unblock = $"{One}/unblock";

    private static IRenderedComponent<AdminChallenge> Open(AdminRig rig, ChallengeResponse challenge)
    {
        rig.Answer(One, challenge).Answer(All, Samples.Page());
        var page = rig.Open<AdminChallenge>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.True(page.Has(".review-head")));
        return page;
    }

    // ---------- the lists ----------

    [Theory]
    [InlineData("admin/challenges", "status=PendingReview")]
    [InlineData("admin/challenges?show=nonsense", "status=PendingReview")]
    [InlineData("admin/challenges?show=blocked", "status=Blocked")]
    [InlineData("admin/challenges?show=closed&page=3", "status=Closed&page=3")]
    [InlineData("admin/challenges?show=all&search=pump", "?search=pump&page=1")]
    public void The_address_says_what_is_shown(string address, string asked)
    {
        using var rig = new AdminRig();
        rig.Answer(All, Samples.Page(rig.Sample.Waiting));

        var page = rig.OpenAt<AdminChallenges>(address);

        page.WaitForAssertion(() => Assert.Contains("Predict pump failures", page.Text(".row-card")));
        Assert.Contains(asked, Assert.Single(rig.Calls(All)).Query);
        Assert.Equal($"admin/challenges/{Samples.ChallengeId}", page.Find(".row-card h2 a").GetAttribute("href"));
    }

    [Fact]
    public void A_search_keeps_the_tab()
    {
        using var rig = new AdminRig();
        rig.Answer(All, Samples.Page());
        var page = rig.OpenAt<AdminChallenges>("admin/challenges?show=blocked");
        page.WaitForAssertion(() => Assert.Contains("No challenges here", page.Text()));

        page.Find("#c-search").Change(" water & sun ");

        page.WaitForAssertion(() => Assert.Equal("admin/challenges?show=blocked&search=water%20%26%20sun", rig.Address));
        page.WaitForAssertion(() => Assert.Contains("Nothing matches this search", page.Text()));
        Assert.Contains("show=open&search=water", page.FindAll(".pill-tabs a")[2].GetAttribute("href"));
    }

    [Theory]
    [InlineData(LanguageState.English, "The description is vague or does not seem to match the title. and 1 more")]
    [InlineData(LanguageState.Arabic, "الوصف غامض، أو لا يبدو أنه يناسب العنوان. و1 غيره")]
    public void A_blocked_challenge_says_why_in_the_list(string language, string note)
    {
        using var rig = new AdminRig(language);
        rig.Answer(All, Samples.Page(rig.Sample.Blocked));

        var page = rig.OpenAt<AdminChallenges>("admin/challenges?show=blocked");

        page.WaitForAssertion(() => Assert.Equal(note, page.Text(".row-note")));
    }

    [Fact]
    public void An_empty_queue_is_good_news()
    {
        using var rig = new AdminRig();
        rig.Answer(All, Samples.Page());

        var page = rig.OpenAt<AdminChallenges>("admin/challenges");

        page.WaitForAssertion(() => Assert.Contains("Nothing is waiting for review", page.Text(".empty-box")));
    }

    // ---------- one challenge ----------

    [Fact]
    public void The_page_shows_everything_the_decision_needs()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.Blocked);

        Assert.All(["Predict pump failures", "Example Company", "r@company.example", "Blocked"], text => Assert.Contains(text, page.Text(".review-head")));
        Assert.All(["What the problem is", "What we want to reach", "The second objective", "A working model", "A clear explanation", "31%",
            "At least 2 objectives", "Nearly identical to challenge 5f3c", "2 to 4 members", "Python"], text => Assert.Contains(text, page.Text()));
        Assert.Equal("admin/organizations/9", page.Find(".review-head a").GetAttribute("href"));
    }

    [Fact]
    public void Opening_a_waiting_challenge_sends_the_decision_and_counts_again()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.Waiting);
        Assert.Contains("a person has to review it", page.Text());
        rig.Answer(Review, rig.Sample.Challenge);

        page.Button("Open the challenge").Click();

        page.WaitForAssertion(() => Assert.Contains("open now", page.Text(".notice")));
        Assert.Equal("True", rig.Sent(Review, "approve"));
        Assert.False(page.Has(".decision"));
        page.WaitForAssertion(() => Assert.Contains("status=PendingReview", rig.Calls(All)[^1].Query)); // the number in the sidebar
    }

    [Fact]
    public void Blocking_needs_a_reason()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.Waiting);
        rig.Answer(Review, rig.Sample.Blocked);

        page.Find("#block-reason").Change("   ");
        page.Find(".decision form").Submit();
        Assert.Empty(rig.Calls(Review));

        page.Find("#block-reason").Change(" It asks students for their phone numbers. ");
        page.Find(".decision form").Submit();

        page.WaitForAssertion(() => Assert.Contains("the organization sees why", page.Text(".notice")));
        Assert.Equal("False", rig.Sent(Review, "approve"));
        Assert.Equal("It asks students for their phone numbers.", rig.Sent(Review, "reasons"));
    }

    [Fact]
    public void Unblocking_asks_first()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.Blocked);
        rig.Answer(Unblock, rig.Sample.Challenge);

        page.Button("Unblock").Click();
        Assert.Empty(rig.Calls(Unblock));
        page.Button("Open").Click();

        page.WaitForAssertion(() => Assert.Contains("Open", page.Text(".review-head .stage")));
        Assert.Single(rig.Calls(Unblock));
    }

    [Fact]
    public void When_another_admin_was_faster_the_page_shows_what_was_decided()
    {
        using var rig = new AdminRig(LanguageState.Arabic);
        var page = Open(rig, rig.Sample.Waiting);
        rig.Refuse(Review, HttpStatusCode.Conflict, "Only a challenge waiting for review can be checked by hand.").Answer(One, rig.Sample.Blocked);

        page.Button("فتح التحدي").Click();

        page.WaitForAssertion(() => Assert.Contains("محجوب", page.Text(".review-head .stage")));
        Assert.Contains("ربما قرر مشرف آخر قبلك", page.Text(".api-problem"));
        Assert.True(page.HasButton("إلغاء الحجب"));
    }

    [Fact]
    public void A_deadline_in_the_past_is_pointed_out()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.Waiting with { Deadline = Samples.Now.AddHours(-1) });

        Assert.Contains("students will not see this challenge", page.Text(".decision"));
    }

    [Fact]
    public void A_challenge_that_is_gone_is_said_so()
    {
        using var rig = new AdminRig();
        var page = rig.Refuse(One, HttpStatusCode.NotFound, "Challenge not found.").Open<AdminChallenge>(Samples.ChallengeId);

        page.WaitForAssertion(() => Assert.Contains("This challenge was not found", page.Text(".empty-box")));
    }
}
