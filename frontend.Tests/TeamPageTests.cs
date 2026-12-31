using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>A student's team: its members, its invitations and the university it represents (D101).</summary>
public class TeamPageTests
{
    private static readonly string One = $"api/teams/{Samples.TeamId}";
    private static readonly string Invite = $"{One}/invitations";
    private static readonly string Represent = $"{One}/representation";
    private static readonly string OtherMember = $"{One}/members/{Uri.EscapeDataString(Samples.Friend)}";

    private static StudentRig Rig(Func<Samples, TeamResponse>? team = null, string language = LanguageState.English)
    {
        var rig = new StudentRig(language);
        var mine = team?.Invoke(rig.Sample) ?? rig.Sample.Team;
        return rig.Answer("api/teams", new[] { mine }).Answer(One, mine)
            .Answer($"api/challenges/{Samples.ChallengeId}", rig.Sample.Challenge);
    }

    private static IRenderedComponent<Team> Open(StudentRig rig, Guid? id = null)
    {
        var page = rig.Open<Team>(id);
        page.WaitForAssertion(() => Assert.True(page.Has(".tm-head")));
        page.WaitForAssertion(() => Assert.Contains("Example Company", page.Text(".cur-project"))); // the challenge is there too
        return page;
    }

    [Fact]
    public void The_page_shows_the_team_and_its_challenge()
    {
        using var rig = Rig();
        var page = Open(rig, Samples.TeamId);

        Assert.All(["The Pulse", "You lead this team", "Predict pump failures", "In progress"], text => Assert.Contains(text, page.Text(".tm-head")));
        Assert.All(["Sara Ahmad", "You", "Team leader", "Laith Omar", "Example University"], text => Assert.Contains(text, page.Text(".members")));
        Assert.Contains("2 / 4", page.Text(".count"));
        Assert.Contains("10 days left", page.Text(".due"));
    }

    [Fact]
    public void A_collaboration_names_the_university_too()
    {
        using var rig = Rig();
        rig.Answer($"api/challenges/{Samples.ChallengeId}", rig.Sample.Together(CollaborationStatus.Accepted));

        Assert.Contains("Example Company in collaboration with Example University", Open(rig, Samples.TeamId).Text(".cur-project small"));
    }

    [Fact]
    public void Without_an_id_the_newest_team_that_still_works_is_shown()
    {
        using var rig = Rig();
        var finished = rig.Sample.FinishedTeam with { Id = Samples.OtherTeamId, Name = "Old Team" };
        rig.Answer("api/teams", new[] { finished, rig.Sample.Team });
        var page = Open(rig);

        Assert.Contains("The Pulse", page.Text(".tm-head"));
        Assert.Contains("Old Team", page.Text(".other-teams"));
        Assert.Equal($"team/{Samples.OtherTeamId}", page.Find(".other-teams a").GetAttribute("href"));
    }

    [Fact]
    public void Another_address_shows_another_team()
    {
        using var rig = Rig();
        rig.Answer("api/teams", new[] { rig.Sample.Team, rig.Sample.FinishedTeam with { Id = Samples.OtherTeamId, Name = "Old Team" } });
        var page = Open(rig, Samples.TeamId);

        page.Render(p => p.Add(c => c.Id, Samples.OtherTeamId));

        page.WaitForAssertion(() => Assert.Contains("Old Team", page.Text(".tm-head")));
        Assert.Contains("View the result", page.Text(".tm-side"));
        Assert.Single(rig.Calls("api/teams")); // they were all there
    }

    [Theory]
    [InlineData(false, "You are not in a team yet")]
    [InlineData(true, "You are not a member of this team")]
    public void A_student_without_the_team_is_told(bool withId, string text)
    {
        using var rig = Rig();
        rig.Answer("api/teams", Array.Empty<object>()).Answer("api/invitations", new[] { rig.Sample.Invitation });
        var page = rig.Open<Team>(withId ? Guid.NewGuid() : null);

        page.WaitForAssertion(() => Assert.Contains(text, page.Text(".empty-box")));
        Assert.Contains("Horizon", page.Text(".invitation"));
    }

    // ---------- who may do what ----------

    [Fact]
    public void A_member_can_only_leave()
    {
        using var rig = Rig(s => s.JoinedTeam);
        var page = Open(rig, Samples.TeamId);

        Assert.True(page.HasButton("Leave the team"));
        Assert.False(page.Has("#invite-email"));
        Assert.All(["Rename the team", "Remove from the team", "Ask your university"], button => Assert.False(page.HasButton(button)));
    }

    [Fact]
    public void The_leader_cannot_leave_or_be_removed()
    {
        using var rig = Rig();
        var page = Open(rig, Samples.TeamId);

        Assert.False(page.HasButton("Leave the team"));
        Assert.Single(page.FindAll("button"), b => b.GetAttribute("aria-label") == "Remove from the team"); // the other member's
    }

    [Theory]
    [InlineData(TeamStage.Submitted, "Under review", "Your solution")]
    [InlineData(TeamStage.Finished, "Result available", "View the result")]
    [InlineData(TeamStage.Missed, "Ended without a solution", null)]
    public void Nothing_changes_once_the_team_has_finished_its_work(TeamStage stage, string label, string? link)
    {
        using var rig = Rig(s => s.Team with { Stage = stage, SubmissionId = stage == TeamStage.Missed ? null : 70 });
        var page = Open(rig, Samples.TeamId);

        Assert.Contains(label, page.Text(".tm-head"));
        Assert.Empty(page.FindAll(".tm-main button, .tm-head button"));
        Assert.Equal(link, page.FindAll(".tm-side .btn").Select(b => Shown.Words(b.TextContent)).SingleOrDefault());
    }

    // ---------- the leader's actions ----------

    [Fact]
    public void An_invitation_is_sent_by_email()
    {
        using var rig = Rig();
        rig.On(Invite, _ => FakeApi.Json(HttpStatusCode.Created, Samples.Json(rig.Sample.Sent)));
        var page = Open(rig, Samples.TeamId);

        page.Find("#invite-email").Change(" third@uni.example ");
        page.Find(".invite-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Rana Sami", page.Text(".members .waiting")));
        Assert.Equal("third@uni.example", rig.Sent(Invite, "email"));
        Assert.True(string.IsNullOrEmpty(page.Find("#invite-email").GetAttribute("value")));
    }

    [Theory]
    [InlineData(LanguageState.English, "No student with that email.", "No student with that email.")]
    [InlineData(LanguageState.Arabic, "No student with that email.", "لا يوجد حساب طالب بهذا البريد.")]
    [InlineData(LanguageState.Arabic, "a@b.example already has a pending invitation to this team.", "لدى a@b.example دعوة إلى هذا الفريق لم يرد عليها بعد.")]
    public void A_refused_invitation_is_explained_and_the_email_stays(string language, string title, string shown)
    {
        using var rig = Rig(language: language);
        rig.Refuse(Invite, HttpStatusCode.Conflict, title);
        var page = rig.Open<Team>(Samples.TeamId);
        page.WaitForAssertion(() => Assert.True(page.Has("#invite-email")));

        page.Find("#invite-email").Change("a@b.example");
        page.Find(".invite-form").Submit();

        page.WaitForAssertion(() => Assert.Equal(shown, page.Text(".tm-card .api-problem-title")));
        Assert.Equal("a@b.example", page.Find("#invite-email").GetAttribute("value"));
    }

    [Fact]
    public void A_full_team_invites_nobody_else()
    {
        using var rig = Rig(s => s.Team with { PendingInvitations = [s.Sent, s.Sent with { Id = 7 }] });
        var page = Open(rig, Samples.TeamId);

        Assert.Contains("The team is full: this challenge allows 4 members at most", page.Text(".notice"));
        Assert.False(page.Has("#invite-email"));
    }

    [Fact]
    public void An_invitation_can_be_cancelled()
    {
        using var rig = Rig(s => s.Team with { PendingInvitations = [s.Sent] });
        rig.Answer($"{Invite}/6", rig.Sample.Sent with { Status = TeamInvitationStatus.Cancelled });
        var page = Open(rig, Samples.TeamId);

        page.Button("Cancel the invitation").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.False(page.Has(".members .waiting")));
        Assert.Equal(HttpMethod.Delete, Assert.Single(rig.Calls($"{Invite}/6")).Method);
    }

    [Fact]
    public void An_invitation_that_was_answered_in_the_meantime_shows_the_team_as_it_is_now()
    {
        using var rig = Rig(s => s.Team with { PendingInvitations = [s.Sent] });
        rig.Refuse($"{Invite}/6", HttpStatusCode.Conflict, "Only a pending invitation can be cancelled.");
        var third = new TeamMemberResponse("third@uni.example", "Rana Sami", rig.Sample.University, MemberRole.Member, Samples.Now);
        rig.Answer(One, rig.Sample.Team with { Members = [.. rig.Sample.Team.Members, third] });
        var page = Open(rig, Samples.TeamId);

        page.Button("Cancel the invitation").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("3 / 4", page.Text(".count")));
        Assert.Contains("This invitation has already been answered or cancelled.", page.Text(".api-problem"));
        Assert.False(page.Has(".members .waiting"));
    }

    [Fact]
    public void Removing_a_member_asks_first()
    {
        using var rig = Rig();
        rig.Answer(OtherMember, rig.Sample.Team with { Members = [rig.Sample.Leader] });
        var page = Open(rig, Samples.TeamId);

        page.Button("Remove from the team").Click();
        Assert.Contains("Remove this member?", page.Text(".members"));
        Assert.Empty(rig.Calls(OtherMember));
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.DoesNotContain("Laith Omar", page.Text(".members")));
        Assert.Equal(HttpMethod.Delete, Assert.Single(rig.Calls(OtherMember)).Method);
        Assert.Contains("needs at least 2 members", page.Text(".tm-side .notice")); // one is not enough for this challenge
    }

    [Fact]
    public void The_team_can_be_renamed()
    {
        using var rig = Rig();
        rig.On(One, _ => FakeApi.Json(HttpStatusCode.OK, Samples.Json(rig.Sample.Team with { Name = "New Pulse" })));
        var page = Open(rig, Samples.TeamId);

        page.Button("Rename the team").Click();
        Assert.Equal("The Pulse", page.Find("#new-name").GetAttribute("value"));
        page.Find("#new-name").Change("New Pulse ");
        page.Find(".rename").Submit();

        page.WaitForAssertion(() => Assert.Contains("New Pulse", page.Text(".tm-head h2")));
        Assert.Equal((HttpMethod.Put, "New Pulse"), (rig.Calls(One)[^1].Method, rig.Sent(One, "name")));
    }

    // ---------- the university ----------

    [Fact]
    public void The_team_asks_its_university_and_can_take_it_back()
    {
        using var rig = Rig();
        var asked = rig.Sample.Team with { Representation = new RepresentationResponse(rig.Sample.University, RepresentationStatus.Pending, Samples.Now, null) };
        rig.On(Represent, r => FakeApi.Json(HttpStatusCode.OK, Samples.Json(r.Method == HttpMethod.Post ? asked : rig.Sample.Team)));
        var page = Open(rig, Samples.TeamId);

        page.Button("Ask your university").Click();
        page.WaitForAssertion(() => Assert.Contains("is waiting for an answer from Example University", page.Text(".tm-main")));

        page.Button("Withdraw the request").Click();
        page.Find(".confirm-yes").Click();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Ask your university")));
        Assert.Equal([HttpMethod.Post, HttpMethod.Delete], rig.Calls(Represent).Select(c => c.Method));
    }

    [Theory]
    [InlineData(RepresentationStatus.Approved, "The team represents Example University", "Stop representing the university")]
    [InlineData(RepresentationStatus.Declined, "The request was declined by Example University", "Ask again")]
    public void The_universitys_answer_is_shown(RepresentationStatus status, string text, string button)
    {
        using var rig = Rig(s => s.Team with { Representation = new RepresentationResponse(s.University, status, Samples.Now, Samples.Now) });
        var page = Open(rig, Samples.TeamId);

        Assert.Contains(text, page.Text(".tm-main"));
        Assert.True(page.HasButton(button));
    }

    // ---------- joining and leaving ----------

    [Fact]
    public void Leaving_asks_first_and_then_shows_the_other_teams()
    {
        using var rig = Rig(s => s.JoinedTeam);
        rig.On($"{One}/leave", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var page = Open(rig);

        page.Button("Leave the team").Click();
        Assert.Empty(rig.Calls($"{One}/leave"));
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("You left the team The Pulse", page.Text(".notice")));
        Assert.Contains("You are not in a team yet", page.Text(".empty-box"));
    }

    [Fact]
    public void Leaving_the_team_of_the_address_goes_back_to_the_list()
    {
        using var rig = Rig(s => s.JoinedTeam);
        rig.On($"{One}/leave", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        rig.Nav.NavigateTo($"team/{Samples.TeamId}");
        var page = Open(rig, Samples.TeamId);

        page.Button("Leave the team").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Equal("team", rig.Address));
    }

    [Fact]
    public void Accepting_an_invitation_opens_the_new_team()
    {
        using var rig = Rig();
        rig.Answer("api/teams", Array.Empty<object>()).Answer("api/invitations", new[] { rig.Sample.Invitation })
            .Answer("api/invitations/5/accept", rig.Sample.JoinedTeam with { Id = Samples.OtherTeamId });
        var page = rig.Open<Team>();
        page.WaitForAssertion(() => Assert.True(page.Has(".invitation")));

        page.Button("Accept").Click();

        page.WaitForAssertion(() => Assert.Equal($"team/{Samples.OtherTeamId}", rig.Address));
        Assert.Equal(2, rig.Calls("api/teams").Count); // the new team is in the list
    }
}
