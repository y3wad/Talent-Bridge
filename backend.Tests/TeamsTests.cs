using System.Text.Json;
using System.Text.Json.Nodes;
using backend.Tests.Infrastructure;

namespace backend.Tests;

/// <summary>
/// Teams and submissions (UC12–UC15, D42–D47): forming a team for one challenge, invitations, members fixed from
/// submission to result, team size, submitting and editing the link, and representing a university.
/// </summary>
public class TeamsTests(ApiFactory api) : ApiTest(api)
{
    private record World(Session Rep, int UniA, string DomainA, int UniB, string DomainB, Session A1, Session A2, Session A3, Session B1);

    private async Task<World> SetUp()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var (uniA, domainA) = await CreatePartnerUniversity();
        var (uniB, domainB) = await CreatePartnerUniversity();
        return new World(rep, uniA, domainA, uniB, domainB,
            await RegisterStudent(uniA, domainA, "Lina Haddad"), await RegisterStudent(uniA, domainA, "Omar Saleh"),
            await RegisterStudent(uniA, domainA, "Rami Aziz"), await RegisterStudent(uniB, domainB, "Sara Khalil"));
    }

    private object Body(Action<JsonObject> change)
    {
        var body = JsonSerializer.SerializeToNode(ChallengeBody(), JsonOptions)!.AsObject();
        change(body);
        return body;
    }

    private async Task<Answer> Invite(Session leader, Guid teamId, Session student) =>
        await Post($"/api/teams/{teamId}/invitations", new { email = student.Email }, leader);

    private static string[] Members(Answer team) =>
        team["members"].EnumerateArray().Select(m => m.GetProperty("email").GetString()!).Order().ToArray();

    // ---------- forming ----------

    [Fact]
    public async Task A_student_forms_one_team_per_challenge()
    {
        var w = await SetUp();
        var challenge = await CreateOpenChallenge(w.Rep);
        var other = await CreateOpenChallenge(w.Rep);

        var team = await Post($"/api/challenges/{challenge}/teams", new { name = "  Byte Me  " }, w.A1);
        Expect(team, 201);
        Assert.Equal("Byte Me", team["name"].GetString());
        Assert.Equal("Forming", team["stage"].GetString());
        Assert.Equal(w.A1.Email, team["leaderEmail"].GetString());
        Assert.Equal("Leader", Assert.Single(team["members"].EnumerateArray()).GetProperty("role").GetString());
        var teamId = team["id"].GetGuid();

        Expect(await Post($"/api/challenges/{challenge}/teams", new { name = "Second" }, w.A1), 409, "one team per challenge");
        Expect(await Post($"/api/challenges/{other}/teams", new { name = "Other" }, w.A1), 201);
        Expect(await Post($"/api/challenges/{challenge}/teams", new { name = "  " }, w.A2), 400);
        Expect(await Post($"/api/challenges/{challenge}/teams", new { name = new string('n', 101) }, w.A2), 400);
        Expect(await Post($"/api/challenges/{Guid.NewGuid()}/teams", new { name = "Nowhere" }, w.A2), 404);
        Expect(await Post($"/api/challenges/{challenge}/teams", new { name = "Rep" }, w.Rep), 403);

        // Rename: the leader only.
        var renamed = await Put($"/api/teams/{teamId}", new { name = "Bytes" }, w.A1);
        Expect(renamed, 200);
        Assert.Equal("Bytes", renamed["name"].GetString());
        await AcceptInvitation(w.A2, await Invite(w.A1, teamId, w.A2));
        Expect(await Put($"/api/teams/{teamId}", new { name = "Mine now" }, w.A2), 403, "Only the team leader");

        // My teams, optionally for one challenge; other students do not see the team.
        Assert.Equal(2, (await Get("/api/teams", w.A1)).Json.GetArrayLength());
        Assert.Equal(teamId, Assert.Single((await Get($"/api/teams?challengeId={challenge}", w.A1)).Json.EnumerateArray()).GetProperty("id").GetGuid());
        Expect(await Get($"/api/teams/{teamId}", w.A2), 200);
        Expect(await Get($"/api/teams/{teamId}", w.A3), 404);
        Expect(await Get($"/api/teams/{teamId}", w.Rep), 404);
        Expect(await Get($"/api/teams/{teamId}", await Admin()), 200);
    }

    [Fact]
    public async Task Only_challenges_the_student_can_browse_get_teams()
    {
        var w = await SetUp();
        var forB = await CreateOpenChallenge(w.Rep, ChallengeBody(visibility: "University", targetUniversityId: w.UniB));
        var blocked = (await PostChallenge(w.Rep, Body(b => b["goals"] = "Too short.")))["id"].GetGuid();
        var ended = await CreateOpenChallenge(w.Rep);
        await EndByDeadline(ended);

        Expect(await Post($"/api/challenges/{forB}/teams", new { name = "T" }, w.A1), 404);
        Expect(await Post($"/api/challenges/{blocked}/teams", new { name = "T" }, w.A1), 404);
        Expect(await Post($"/api/challenges/{ended}/teams", new { name = "T" }, w.A1), 404);

        // A University challenge's team takes only students of that university.
        var team = await Post($"/api/challenges/{forB}/teams", new { name = "B team" }, w.B1);
        Expect(team, 201);
        Expect(await Invite(w.B1, team["id"].GetGuid(), w.A1), 400, "only for students of its university");
    }

    // ---------- invitations ----------

    private async Task<Answer> AcceptInvitation(Session student, Answer invitation)
    {
        Expect(invitation, 201);
        var accepted = await Post($"/api/invitations/{invitation["id"].GetInt32()}/accept", null, student);
        Expect(accepted, 200);
        return accepted;
    }

    [Fact]
    public async Task Invitations_are_accepted_declined_or_cancelled_once()
    {
        var w = await SetUp();
        var challenge = await CreateOpenChallenge(w.Rep);
        var teamId = await CreateTeam(w.A1, challenge);

        Expect(await Post($"/api/teams/{teamId}/invitations", new { email = "nobody@" + w.DomainA }, w.A1), 404, "No student with that email");
        Expect(await Post($"/api/teams/{teamId}/invitations", new { email = "not-an-email" }, w.A1), 400);
        Expect(await Invite(w.A1, teamId, w.A1), 409, "already a member");

        var toA2 = await Invite(w.A1, teamId, w.A2);
        Expect(toA2, 201);
        Assert.Equal("Pending", toA2["status"].GetString());
        Expect(await Invite(w.A1, teamId, w.A2), 409, "pending invitation");

        // The invitee sees it, with the challenge.
        var mine = Assert.Single((await Get("/api/invitations", w.A2)).Json.EnumerateArray());
        Assert.Equal(challenge, mine.GetProperty("challenge").GetProperty("id").GetGuid());
        Expect(await Post($"/api/invitations/{toA2["id"].GetInt32()}/accept", null, w.A3), 404);

        var joined = await AcceptInvitation(w.A2, toA2);
        Assert.Equal(new[] { w.A1.Email, w.A2.Email }.Order(), Members(joined));
        Expect(await Post($"/api/invitations/{toA2["id"].GetInt32()}/accept", null, w.A2), 409, "already answered");

        // Declined and cancelled invitations cannot be accepted.
        var toA3 = await Invite(w.A1, teamId, w.A3);
        var declined = await Post($"/api/invitations/{toA3["id"].GetInt32()}/decline", null, w.A3);
        Expect(declined, 200);
        Assert.Equal("Declined", declined["status"].GetString());
        Expect(await Post($"/api/invitations/{toA3["id"].GetInt32()}/accept", null, w.A3), 409);

        var again = await Invite(w.A1, teamId, w.A3);
        Expect(await Delete($"/api/teams/{teamId}/invitations/{again["id"].GetInt32()}", w.A2), 403);
        var cancelled = await Delete($"/api/teams/{teamId}/invitations/{again["id"].GetInt32()}", w.A1);
        Expect(cancelled, 200);
        Assert.Equal("Cancelled", cancelled["status"].GetString());
        Expect(await Delete($"/api/teams/{teamId}/invitations/{again["id"].GetInt32()}", w.A1), 409, "Only a pending invitation");
        Expect(await Post($"/api/invitations/{again["id"].GetInt32()}/accept", null, w.A3), 409);

        // A student already in another team for the challenge cannot be invited or join.
        var otherTeam = await CreateTeam(w.B1, challenge);
        Expect(await Invite(w.B1, otherTeam, w.A2), 409, "already in a team for this challenge");
        var toA3FromB = await Invite(w.B1, otherTeam, w.A3);
        await AcceptInvitation(w.A3, await Invite(w.A1, teamId, w.A3));
        Expect(await Post($"/api/invitations/{toA3FromB["id"].GetInt32()}/accept", null, w.A3), 409, "already in a team");
    }

    [Fact]
    public async Task Team_size_limits_count_pending_invitations()
    {
        var w = await SetUp();
        var challenge = await CreateOpenChallenge(w.Rep, ChallengeBody(minTeamSize: 2, maxTeamSize: 2));
        var teamId = await CreateTeam(w.A1, challenge);

        Expect(await Post($"/api/challenges/{challenge}/submissions", new { teamId, solutionUrl = "https://example.com/x" }, w.A1), 400, "at least 2 members");
        var toA2 = await Invite(w.A1, teamId, w.A2);
        Expect(await Invite(w.A1, teamId, w.A3), 400, "counting pending invitations");
        await AcceptInvitation(w.A2, toA2);
        Expect(await Invite(w.A1, teamId, w.A3), 400, "at most 2");
        Expect(await Post($"/api/challenges/{challenge}/submissions", new { teamId, solutionUrl = "https://example.com/x" }, w.A2), 201);
    }

    // ---------- members ----------

    [Fact]
    public async Task The_leader_removes_members_and_members_leave_while_forming()
    {
        var w = await SetUp();
        var challenge = await CreateOpenChallenge(w.Rep);
        var teamId = await CreateTeam(w.A1, challenge, w.A2, w.A3);

        Expect(await Delete($"/api/teams/{teamId}/members/{w.A3.Email}", w.A2), 403);
        var removed = await Delete($"/api/teams/{teamId}/members/{w.A3.Email}", w.A1);
        Expect(removed, 200);
        Assert.Equal(new[] { w.A1.Email, w.A2.Email }.Order(), Members(removed));
        Expect(await Delete($"/api/teams/{teamId}/members/{w.A3.Email}", w.A1), 404, "not a member");
        Expect(await Delete($"/api/teams/{teamId}/members/{w.A1.Email}", w.A1), 409, "leader cannot be removed");

        Expect(await Post($"/api/teams/{teamId}/leave", null, w.A1), 409, "leader cannot leave");
        Expect(await Post($"/api/teams/{teamId}/leave", null, w.A3), 404);
        Expect(await Post($"/api/teams/{teamId}/leave", null, w.A2), 204);

        // Having left, a student may join another team for the same challenge.
        await CreateTeam(w.B1, challenge, w.A2, w.A3);
    }

    // ---------- submitting (D43, D44, D46) ----------

    [Fact]
    public async Task Submitting_fixes_the_members_until_the_result()
    {
        var w = await SetUp();
        var challenge = await CreateOpenChallenge(w.Rep);
        var otherChallenge = await CreateOpenChallenge(w.Rep);
        var teamId = await CreateTeam(w.A1, challenge, w.A2);
        var pending = await Invite(w.A1, teamId, w.A3);
        var otherTeam = await CreateTeam(w.B1, otherChallenge);

        Expect(await Post($"/api/challenges/{challenge}/submissions", new { teamId, solutionUrl = "ftp://example.com/x" }, w.A1), 400, "full http or https");
        Expect(await Post($"/api/challenges/{challenge}/submissions", new { teamId, solutionUrl = "example.com" }, w.A1), 400);
        Expect(await Post($"/api/challenges/{challenge}/submissions", new { teamId = otherTeam, solutionUrl = "https://example.com/x" }, w.B1), 400, "formed for another challenge");
        Expect(await Post($"/api/challenges/{challenge}/submissions", new { teamId, solutionUrl = "https://example.com/x" }, w.A3), 404);

        var submitted = await Post($"/api/challenges/{challenge}/submissions", new { teamId, solutionUrl = "  https://github.com/team/app  " }, w.A2);
        Expect(submitted, 201);
        Assert.Equal("Submitted", submitted["status"].GetString());
        Assert.Equal("https://github.com/team/app", submitted["solutionUrl"].GetString());
        Assert.Equal(2, submitted["team"].GetProperty("members").GetArrayLength());
        var submissionId = submitted["id"].GetInt32();
        Expect(await Post($"/api/challenges/{challenge}/submissions", new { teamId, solutionUrl = "https://example.com/y" }, w.A1), 409, "already submitted");

        // Members are fixed; the pending invitation was cancelled.
        var team = await Get($"/api/teams/{teamId}", w.A1);
        Assert.Equal("Submitted", team["stage"].GetString());
        Assert.Equal(submissionId, team["submissionId"].GetInt32());
        Assert.Empty(team["pendingInvitations"].EnumerateArray());
        Expect(await Post($"/api/invitations/{pending["id"].GetInt32()}/accept", null, w.A3), 409);
        Expect(await Invite(w.A1, teamId, w.A3), 409, "members are fixed");
        Expect(await Post($"/api/teams/{teamId}/leave", null, w.A2), 409, "members are fixed");
        Expect(await Put($"/api/teams/{teamId}", new { name = "New" }, w.A1), 409);

        // The link can change until the deadline, by any member.
        var updated = await Put($"/api/submissions/{submissionId}", new { solutionUrl = "https://github.com/team/app-v2" }, w.A2);
        Expect(updated, 200);
        Assert.Equal("https://github.com/team/app-v2", updated["solutionUrl"].GetString());
        Expect(await Put($"/api/submissions/{submissionId}", new { solutionUrl = "nope" }, w.A1), 400);
        Expect(await Put($"/api/submissions/{submissionId}", new { solutionUrl = "https://x.test" }, w.A3), 404);

        await EndByDeadline(challenge);
        Expect(await Put($"/api/submissions/{submissionId}", new { solutionUrl = "https://github.com/team/app-v3" }, w.A1), 400, "challenge is closed");
        var late = await CreateTeam(w.A3, otherChallenge);
        await EndByDeadline(otherChallenge);
        Expect(await Post($"/api/challenges/{otherChallenge}/submissions", new { teamId = late, solutionUrl = "https://example.com/z" }, w.A3), 400, "closed to new submissions");
        Assert.Equal("Missed", (await Get($"/api/teams/{late}", w.A3))["stage"].GetString());
    }

    [Fact]
    public async Task Submissions_are_listed_for_the_team_the_organization_and_Admins()
    {
        var w = await SetUp();
        var challenge = await CreateOpenChallenge(w.Rep);
        var a = await Submit(w.A1, challenge, await CreateTeam(w.A1, challenge, w.A2));
        var b = await Submit(w.B1, challenge, await CreateTeam(w.B1, challenge));

        var mine = await Get("/api/submissions/mine", w.A2);
        Expect(mine, 200);
        var item = Assert.Single(mine.Json.EnumerateArray());
        Assert.Equal(a, item.GetProperty("id").GetInt32());
        Assert.Equal(challenge, item.GetProperty("challenge").GetProperty("id").GetGuid());

        var list = await Get($"/api/challenges/{challenge}/submissions", w.Rep);
        Expect(list, 200);
        Assert.Equal(new[] { a, b }, list.Json.EnumerateArray().Select(s => s.GetProperty("id").GetInt32()).ToArray());
        Assert.Equal(2, (await Get($"/api/challenges/{challenge}/submissions", await Admin())).Json.GetArrayLength());
        Expect(await Get($"/api/challenges/{challenge}/submissions?status=Winner", w.Rep), 200);
        Expect(await Get($"/api/challenges/{challenge}/submissions", await AddRepresentative(await CreateCompany())), 403, "Only the posting organization");
        Expect(await Get($"/api/challenges/{challenge}/submissions", w.A1), 403);
        Expect(await Get($"/api/challenges/{Guid.NewGuid()}/submissions", w.Rep), 404);

        Expect(await Get($"/api/submissions/{b}", w.A1), 404);
        Expect(await Get($"/api/submissions/{b}", w.B1), 200);
        Expect(await Get($"/api/submissions/{b}", w.Rep), 200);
    }

    // ---------- representing a university (D47) ----------

    [Fact]
    public async Task A_team_represents_its_university_once_a_representative_approves()
    {
        var w = await SetUp();
        var challenge = await CreateOpenChallenge(w.Rep);
        // The team leader studies a major of college X (D66).
        var collegeX = await CreateCollege(w.UniA);
        var major = await Post($"/api/colleges/{collegeX}/majors", new { name = "Software Engineering", categoryId = (int?)null }, await Admin());
        Expect(major, 201);
        Expect(await Put("/api/students/me/major", new { majorId = major["id"].GetInt32() }, w.A1), 200);
        var repA = await AddRepresentative(w.UniA, collegeId: collegeX);
        var repOtherCollege = await AddRepresentative(w.UniA, collegeId: await CreateCollege(w.UniA));
        var leadA = await AddRepresentative(w.UniA, isLead: true);
        var repB = await AddRepresentative(w.UniB, isLead: true);
        var teamId = await CreateTeam(w.A1, challenge, w.A2);

        // Every member and pending invitation must be from the leader's university.
        var outside = await Invite(w.A1, teamId, w.B1);
        Expect(await Post($"/api/teams/{teamId}/representation", null, w.A1), 400, "Cancel the invitations to students from other universities");
        await AcceptInvitation(w.B1, outside);
        Expect(await Post($"/api/teams/{teamId}/representation", null, w.A1), 400, "Every member must be from your university");
        Expect(await Delete($"/api/teams/{teamId}/members/{w.B1.Email}", w.A1), 200);

        Expect(await Post($"/api/teams/{teamId}/representation", null, w.A2), 403);
        var requested = await Post($"/api/teams/{teamId}/representation", null, w.A1);
        Expect(requested, 200);
        Assert.Equal("Pending", requested["representation"].GetProperty("status").GetString());
        Assert.Equal(w.UniA, requested["representation"].GetProperty("university").GetProperty("id").GetInt32());
        Expect(await Post($"/api/teams/{teamId}/representation", null, w.A1), 409, "already asked");
        Expect(await Invite(w.A1, teamId, w.B1), 400, "represents its university");

        // The lead and the leader's college see and decide it (D66); other colleges and universities cannot.
        var requests = await Get("/api/representation-requests", repA);
        Assert.Equal(teamId, Assert.Single(requests.Json.EnumerateArray()).GetProperty("teamId").GetGuid());
        Assert.Single((await Get("/api/representation-requests", leadA)).Json.EnumerateArray());
        Assert.Empty((await Get("/api/representation-requests", repOtherCollege)).Json.EnumerateArray());
        Assert.Empty((await Get("/api/representation-requests", repB)).Json.EnumerateArray());
        Expect(await Get($"/api/teams/{teamId}", repA), 200);
        Expect(await Get($"/api/teams/{teamId}", leadA), 200);
        Expect(await Get($"/api/teams/{teamId}", repOtherCollege), 404);
        Expect(await Get($"/api/teams/{teamId}", repB), 404);
        Expect(await Post($"/api/teams/{teamId}/representation/approve", null, repOtherCollege), 404);
        Expect(await Post($"/api/teams/{teamId}/representation/approve", null, repB), 404);
        Expect(await Post($"/api/teams/{teamId}/representation/approve", null, w.A1), 403);

        var approved = await Post($"/api/teams/{teamId}/representation/approve", null, repA);
        Expect(approved, 200);
        Assert.Equal("Approved", approved["representation"].GetProperty("status").GetString());
        Assert.Equal(repA.Email, approved["representation"].GetProperty("decidedByEmail").GetString());
        Expect(await Post($"/api/teams/{teamId}/representation/decline", null, repA), 409, "already decided");
        Assert.Single((await Get("/api/representation-requests?status=Approved", repA)).Json.EnumerateArray());

        // The leader can give it up while forming.
        var withdrawn = await Delete($"/api/teams/{teamId}/representation", w.A1);
        Expect(withdrawn, 200);
        Assert.Equal(JsonValueKind.Null, withdrawn["representation"].ValueKind);
        Expect(await Delete($"/api/teams/{teamId}/representation", w.A1), 409);
        Expect(await Invite(w.A1, teamId, w.B1), 201);
    }

    [Fact]
    public async Task A_declined_request_lets_the_team_take_students_from_anywhere()
    {
        var w = await SetUp();
        var challenge = await CreateOpenChallenge(w.Rep);
        var lead = await AddRepresentative(w.UniA, isLead: true);
        var collegeRep = await AddRepresentative(w.UniA, collegeId: await CreateCollege(w.UniA));
        var teamId = await CreateTeam(w.A1, challenge);
        Expect(await Post($"/api/teams/{teamId}/representation", null, w.A1), 200);

        // The leader has no major yet, so only the lead decides (D66).
        Assert.Empty((await Get("/api/representation-requests", collegeRep)).Json.EnumerateArray());
        Expect(await Post($"/api/teams/{teamId}/representation/decline", null, collegeRep), 404);

        var declined = await Post($"/api/teams/{teamId}/representation/decline", null, lead);
        Expect(declined, 200);
        Assert.Equal("Declined", declined["representation"].GetProperty("status").GetString());
        Expect(await Invite(w.A1, teamId, w.B1), 201);

        // After the result, pending requests cannot be decided.
        var other = await CreateTeam(w.A2, challenge);
        Expect(await Post($"/api/teams/{other}/representation", null, w.A2), 200);
        await EndByDeadline(challenge);
        Expect(await Post($"/api/teams/{other}/representation/approve", null, lead), 409, "The team is closed");
    }
}
