using System.Text.Json;
using System.Text.Json.Nodes;
using backend.Ai;
using backend.Models;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace backend.Tests;

/// <summary>
/// A company's challenge for one university is a collaboration (D135): the university is asked, answers, and follows it. The
/// company can go elsewhere until the first team exists, and no edit, check or Admin replaces the university's answer.
/// </summary>
public class CollaborationTests(ApiFactory api) : ApiTest(api)
{
    /// <summary>A company with a representative and an evaluator, and a partner university with a lead and the college Engineering.</summary>
    private record World(int Company, Session Rep, Session Evaluator, int Uni, string Domain, Session Lead, int College, Session CollegeRep, int Major);

    private async Task<World> SetUp()
    {
        var company = await CreateCompany("Bright Water");
        var rep = await AddRepresentative(company);
        var (uni, domain) = await CreatePartnerUniversity("North University");
        var lead = await AddRepresentative(uni, isLead: true);
        var college = await CreateCollege(uni, "Engineering");
        return new World(company, rep, await AddEvaluator(company, rep), uni, domain, lead, college, await AddRepresentative(uni, collegeId: college), await Major(college, "Software"));
    }

    private async Task<int> Major(int college, string name)
    {
        var answer = await Post($"/api/colleges/{college}/majors", new { name }, await Admin());
        Expect(answer, 201);
        return answer["id"].GetInt32();
    }

    private JsonObject Body(int? university, string title = "Stock dashboard", Action<JsonObject>? change = null)
    {
        var body = JsonSerializer.SerializeToNode(ChallengeBody(title, university is null ? "Public" : "University", university), JsonOptions)!.AsObject();
        change?.Invoke(body);
        return body;
    }

    private static string Status(Answer challenge) => challenge["status"].GetString()!;
    private static string? CollaborationOf(Answer challenge) =>
        challenge["collaboration"].ValueKind == JsonValueKind.Null ? null : challenge["collaboration"].GetProperty("status").GetString();

    private async Task<Guid> Ask(World w, JsonObject? body = null, Session? by = null)
    {
        var asked = await PostChallenge(by ?? w.Rep, body ?? Body(w.Uni));
        Expect(asked, 201);
        Assert.Equal("PendingUniversity", Status(asked));
        return asked["id"].GetGuid();
    }

    private Task<Answer> Accept(Guid challenge, Session by, int revision = 1) => Post($"/api/challenges/{challenge}/collaboration/accept", new { revision }, by);
    private Task<Answer> Decline(Guid challenge, Session by, string reason = "It falls into our exam weeks.", int revision = 1) =>
        Post($"/api/challenges/{challenge}/collaboration/decline", new { revision, reason }, by);
    private Task<Answer> Edit(Guid challenge, JsonObject body, Session by) => Put($"/api/challenges/{challenge}", body, by);
    private Task<Answer> Withdraw(Guid challenge, Session by) => Post($"/api/challenges/{challenge}/withdraw", null, by);
    private Task<Answer> Challenge(Guid id, Session by) => Get($"/api/challenges/{id}", by);

    /// <summary>The account's notifications, the oldest first: "kind: title / name".</summary>
    private async Task<string[]> Told(Session account) => (await Get("/api/notifications?pageSize=50", account))["items"].EnumerateArray()
        .Select(n => $"{n.GetProperty("kind").GetString()}: {n.GetProperty("title").GetString()} / {n.GetProperty("name").GetString()}").Reverse().ToArray();

    private async Task DisableLead(World w)
    {
        var people = (await Get($"/api/organizations/{w.Uni}", await Admin()))["representatives"].EnumerateArray();
        var lead = people.First(r => r.GetProperty("isLead").GetBoolean()).GetProperty("id").GetInt32();
        Expect(await Put($"/api/organizations/{w.Uni}/representatives/{lead}/active", new { isActive = false }, await Admin()), 200);
    }

    // ---------- the request and the answer ----------

    [Fact]
    public async Task The_challenge_waits_for_the_university_and_opens_when_it_accepts()
    {
        var w = await SetUp();
        var student = await RegisterStudent(w.Uni, w.Domain);
        var evaluatorThere = await AddEvaluator(w.Uni, collegeId: w.College);

        var id = await Ask(w);

        // Students and the university's evaluators do not see it; its representatives read all of it, without the check's result.
        foreach (var hidden in new[] { student, evaluatorThere, await AddRepresentative(await CreateCompany()) })
            Expect(await Challenge(id, hidden), 404);
        Expect(await Post($"/api/challenges/{id}/teams", new { name = "Too early" }, student), 404);
        foreach (var reader in new[] { w.Lead, w.CollegeRep })
        {
            var read = await Challenge(id, reader);
            Expect(read, 200);
            Assert.Equal(("PendingUniversity", "Pending", 1), (Status(read), CollaborationOf(read), read["revision"].GetInt32()));
            Assert.Equal(2, read["objectives"].GetArrayLength());
            Assert.Equal(JsonValueKind.Null, read["moderation"].ValueKind);
            Assert.Equal(JsonValueKind.Null, read["hasTeams"].ValueKind);
        }
        Assert.Equal(["CollaborationRequested: Stock dashboard / Bright Water"], await Told(w.Lead));
        Assert.Empty(await Told(w.CollegeRep));

        // Only the lead answers.
        Expect(await Accept(id, w.CollegeRep), 403, "Only the lead representative");
        Expect(await Decline(id, w.CollegeRep), 403);
        foreach (var other in new[] { w.Rep, await AddRepresentative((await CreatePartnerUniversity()).Id, isLead: true) })
            Expect(await Accept(id, other), 404, "Request not found");
        foreach (var other in new[] { student, w.Evaluator })
            Expect(await Accept(id, other), 403);
        Expect(await Accept(id, await Admin()), 409, "active lead representative");
        Expect(await Post($"/api/challenges/{id}/collaboration/accept", new { }, w.Lead), 400);

        var accepted = await Accept(id, w.Lead);
        Expect(accepted, 200);
        Assert.Equal("Accepted", accepted["request"].GetProperty("status").GetString());
        Assert.Equal(w.Lead.Email, accepted["request"].GetProperty("decidedByEmail").GetString());
        Assert.Equal(0, accepted["progress"].GetProperty("teamCount").GetInt32());

        var open = await Challenge(id, student);
        Expect(open, 200);
        Assert.Equal(("Open", "Accepted"), (Status(open), CollaborationOf(open)));
        Assert.Equal("North University", open["targetUniversity"].GetProperty("name").GetString());
        Expect(await Challenge(id, evaluatorThere), 200);
        Assert.Equal(["CollaborationAccepted: Stock dashboard / North University"], await Told(w.Rep));
        Expect(await Accept(id, w.Lead), 409, "already been answered");
        Expect(await Decline(id, w.Lead), 409, "already been answered");
    }

    [Fact]
    public async Task A_challenge_that_the_check_blocks_asks_nobody()
    {
        var w = await SetUp();
        Api.TextAi.Quality = _ => new QualityResult(0.2, "low_effort", ["Too vague"]);

        var blocked = await PostChallenge(w.Rep, Body(w.Uni));

        Assert.Equal(("Blocked", null), (Status(blocked), CollaborationOf(blocked)));
        Assert.Empty(await Told(w.Lead));
        Assert.Empty((await Get("/api/collaborations", w.Lead))["items"].EnumerateArray());
        Expect(await Challenge(blocked["id"].GetGuid(), w.Lead), 404);

        // Once it is better, the university is asked.
        Api.TextAi.Quality = FakeTextAi.DefaultQuality;
        Assert.Equal("PendingUniversity", Status(await Edit(blocked["id"].GetGuid(), Body(w.Uni, "Better dashboard"), w.Rep)));
        Assert.Equal(["CollaborationRequested: Better dashboard / Bright Water"], await Told(w.Lead));
    }

    [Fact]
    public async Task A_declined_request_tells_the_company_why_and_leaves_the_university_only_the_title()
    {
        var w = await SetUp();
        var id = await Ask(w);
        Expect(await Decline(id, w.Lead, " "), 400);
        Expect(await Decline(id, w.Lead, new string('a', 1001)), 400);

        var declined = await Decline(id, w.Lead, "  It falls into our exam weeks. ");

        Expect(declined, 200);
        Assert.Equal(JsonValueKind.Null, declined["progress"].ValueKind);
        Assert.Equal(["CollaborationDeclined: Stock dashboard / North University"], await Told(w.Rep));
        var seen = await Challenge(id, w.Rep);
        Assert.Equal(("DeclinedByUniversity", "Declined"), (Status(seen), CollaborationOf(seen)));
        Assert.Equal("It falls into our exam weeks.", seen["collaboration"].GetProperty("declineReason").GetString());

        // The company goes on without this university, which does not learn how.
        Expect(await Edit(id, Body(null, "Dashboard for everyone"), w.Rep), 200);
        Expect(await Challenge(id, w.CollegeRep), 200); // open to every student, so every representative may read it
        var request = Assert.Single((await Get("/api/collaborations", w.CollegeRep))["items"].EnumerateArray());
        Assert.Equal("Stock dashboard", request.GetProperty("title").GetString());
        Assert.Equal("It falls into our exam weeks.", request.GetProperty("declineReason").GetString());
        Assert.Equal(JsonValueKind.Null, request.GetProperty("challengeStatus").ValueKind);
        Assert.Equal(JsonValueKind.Null, request.GetProperty("deadline").ValueKind);
        Assert.Null(CollaborationOf(await Challenge(id, w.Rep)));
        Assert.Single(await Told(w.Lead)); // only the request itself
    }

    [Fact]
    public async Task An_Admin_answers_only_while_the_university_has_no_active_lead()
    {
        var w = await SetUp();
        var id = await Ask(w);
        var admin = await Admin();
        Assert.False(Assert.Single((await Get("/api/collaborations", admin))["items"].EnumerateArray()).GetProperty("canAnswer").GetBoolean());
        Assert.Empty((await Get("/api/collaborations?withoutLead=true", admin))["items"].EnumerateArray());
        Expect(await Decline(id, admin), 409, "active lead representative");

        await DisableLead(w);

        Assert.True(Assert.Single((await Get("/api/collaborations?withoutLead=true", admin))["items"].EnumerateArray()).GetProperty("canAnswer").GetBoolean());
        Assert.False(Assert.Single((await Get("/api/collaborations", w.CollegeRep))["items"].EnumerateArray()).GetProperty("canAnswer").GetBoolean());
        Expect(await Accept(id, w.CollegeRep), 403);
        var accepted = await Accept(id, admin);
        Expect(accepted, 200);
        Assert.Equal(admin.Email, accepted["request"].GetProperty("decidedByEmail").GetString());
        Assert.Equal("Open", Status(await Challenge(id, w.Rep)));
        Assert.Equal(["CollaborationAccepted: Stock dashboard / North University"], await Told(w.Rep));
    }

    [Fact]
    public async Task Nobody_accepts_after_the_deadline_until_the_company_sets_a_new_one()
    {
        var w = await SetUp();
        var (first, second) = (await Ask(w), await Ask(w, Body(w.Uni, "Another dashboard")));
        await EndByDeadline(first);
        await EndByDeadline(second);

        Expect(await Accept(first, w.Lead), 409, "deadline has passed");
        Expect(await Decline(second, w.Lead), 200); // that is still possible

        // A new request needs a deadline ahead, also to another university or to every student.
        var old = (await Challenge(first, w.Rep))["deadline"].GetString();
        var other = (await CreatePartnerUniversity()).Id;
        foreach (var target in new int?[] { other, null })
            Expect(await Edit(first, Body(target, change: b => b["deadline"] = old), w.Rep), 400, "deadline must be in the future");
        Expect(await Edit(second, Body(w.Uni, "Changed title", b => b["deadline"] = (string?)null), w.Rep), 400);

        Expect(await Edit(first, Body(w.Uni), w.Rep), 200); // Body() has a new deadline
        Expect(await Accept(first, w.Lead, revision: 2), 200);
    }

    [Fact]
    public async Task A_university_that_is_no_partner_any_more_cannot_accept()
    {
        var w = await SetUp();
        var id = await Ask(w);
        await using (var db = Api.CreateDb())
            await db.Organizations.Where(o => o.Id == w.Uni).ExecuteUpdateAsync(s => s.SetProperty(o => o.IsPartner, false));

        Expect(await Accept(id, w.Lead), 409, "no longer a partner");
        Expect(await Decline(id, w.Lead), 200);
    }

    // ---------- the company changes something ----------

    [Fact]
    public async Task An_answer_is_only_for_the_text_that_was_read()
    {
        var w = await SetUp();
        var id = await Ask(w);

        // The same text again is no change.
        var same = await Challenge(id, w.Rep);
        var body = Body(w.Uni, change: b => b["deadline"] = same["deadline"].GetString());
        Assert.Equal(1, (await Edit(id, body, w.Rep))["revision"].GetInt32());
        Assert.Single(await Told(w.Lead));

        body["goals"] = "Give warehouse managers one reliable view of stock levels, prices and orders so they can plan the whole month.";
        var edited = await Edit(id, body, w.Rep);
        Assert.Equal(("PendingUniversity", 2), (Status(edited), edited["revision"].GetInt32()));
        Assert.Equal("CollaborationChanged: Stock dashboard / Bright Water", (await Told(w.Lead)).Last());

        Expect(await Accept(id, w.Lead, revision: 1), 409, "Read it again");
        Expect(await Decline(id, w.Lead, revision: 1), 409, "Read it again");
        Expect(await Accept(id, w.Lead, revision: 2), 200);
    }

    [Fact]
    public async Task While_a_change_is_checked_the_request_waits_and_the_university_does_not_see_the_text()
    {
        var w = await SetUp();
        var id = await Ask(w);
        Api.TextAi.GoDown();

        Assert.Equal("PendingReview", Status(await Edit(id, Body(w.Uni, "New title"), w.Rep)));

        Expect(await Challenge(id, w.Lead), 404);
        var request = (await Get($"/api/challenges/{id}/collaboration", w.Lead))["request"];
        Assert.Equal(("Pending", "PendingReview", "Stock dashboard", false), (request.GetProperty("status").GetString(),
            request.GetProperty("challengeStatus").GetString(), request.GetProperty("title").GetString(), request.GetProperty("canAnswer").GetBoolean()));
        Expect(await Accept(id, w.Lead, revision: 2), 409, "being checked");
        Assert.Single(await Told(w.Lead));

        // The Admin's manual check does not replace the university's answer.
        Assert.Equal("PendingUniversity", Status(await Put($"/api/challenges/{id}/manual-review", new { approve = true }, await Admin())));
        Assert.Equal(["CollaborationRequested: Stock dashboard / Bright Water", "CollaborationChanged: New title / Bright Water"], await Told(w.Lead));
        Assert.Equal(["ChallengeAtUniversity: New title / North University"], await Told(w.Rep));
        Expect(await Accept(id, w.Lead, revision: 2), 200);
    }

    [Fact]
    public async Task Other_changes_keep_the_acceptance_and_tell_the_university()
    {
        var w = await SetUp();
        var id = await CreateCollaboration(w.Rep, Body(w.Uni), w.Lead);

        var edited = await Edit(id, Body(w.Uni, "Stock and orders"), w.Rep);
        Assert.Equal(("Open", "Accepted"), (Status(edited), CollaborationOf(edited)));
        Assert.Equal("CollaborationChanged: Stock and orders / Bright Water", (await Told(w.Lead)).Last());

        // A change that the check blocks hides it. When an Admin unblocks it, it is open again: the university has accepted.
        Api.TextAi.Quality = _ => new QualityResult(0.2, "low_effort", ["Too vague"]);
        Assert.Equal("Blocked", Status(await Edit(id, Body(w.Uni, "Vague words"), w.Rep)));
        Assert.Equal("Stock and orders", (await Get($"/api/challenges/{id}/collaboration", w.Lead))["request"].GetProperty("title").GetString());
        Assert.Equal("Open", Status(await Post($"/api/challenges/{id}/unblock", null, await Admin())));
        Assert.Equal("ChallengeOpened: Vague words / ", (await Told(w.Rep)).Last());

        // An Admin's change too
        Assert.Equal("Open", Status(await Edit(id, Body(w.Uni, "Corrected by an Admin"), await Admin())));
        Assert.Equal(["CollaborationRequested: Stock dashboard / Bright Water", "CollaborationChanged: Stock and orders / Bright Water",
            "CollaborationChanged: Vague words / Bright Water", "CollaborationChanged: Corrected by an Admin / Bright Water"], await Told(w.Lead));
    }

    [Fact]
    public async Task No_Admin_skips_the_university()
    {
        var w = await SetUp();
        var admin = await Admin();
        Api.TextAi.Quality = _ => new QualityResult(0.2, "low_effort", ["Too vague"]);
        var blocked = (await PostChallenge(w.Rep, Body(w.Uni, "Unblocked")))["id"].GetGuid();
        var alsoBlocked = (await PostChallenge(w.Rep, Body(w.Uni, "Edited")))["id"].GetGuid();
        Api.TextAi.Quality = FakeTextAi.DefaultQuality;

        Assert.Equal("PendingUniversity", Status(await Post($"/api/challenges/{blocked}/unblock", null, admin)));
        Assert.Equal("PendingUniversity", Status(await Edit(alsoBlocked, Body(w.Uni, "Edited"), admin)));
        Assert.Equal(["CollaborationRequested: Unblocked / Bright Water", "CollaborationRequested: Edited / Bright Water"], await Told(w.Lead));
        Assert.Equal(["ChallengeAtUniversity: Unblocked / North University", "ChallengeAtUniversity: Edited / North University"], await Told(w.Rep));

        // While it waits, an Admin's change leaves it waiting; after a decline, it stays declined: only the company asks again.
        Assert.Equal("PendingUniversity", Status(await Edit(blocked, Body(w.Uni, "Unblocked, corrected"), admin)));
        Expect(await Decline(blocked, w.Lead, revision: 2), 200);
        Assert.Equal("DeclinedByUniversity", Status(await Edit(blocked, Body(w.Uni, "Corrected again"), admin)));
        Assert.Equal(2, (await Told(w.Lead)).Count(t => t.StartsWith("CollaborationRequested")));

        // Another university is asked like by the company, and the company hears of it.
        var (south, _) = await CreatePartnerUniversity("South University");
        var southLead = await AddRepresentative(south, isLead: true);
        Assert.Equal("PendingUniversity", Status(await Edit(blocked, Body(south, "Corrected again"), admin)));
        Assert.Equal(["CollaborationRequested: Corrected again / Bright Water"], await Told(southLead));
        Assert.Equal("ChallengeAtUniversity: Corrected again / South University", (await Told(w.Rep)).Last());
        Assert.Equal("Open", Status(await Edit(blocked, Body(null, "Corrected again"), admin)));
        Assert.Equal("ChallengeOpened: Corrected again / ", (await Told(w.Rep)).Last());
    }

    // ---------- going elsewhere ----------

    [Fact]
    public async Task While_it_waits_the_company_can_go_to_another_university_or_open_it_to_everyone()
    {
        var w = await SetUp();
        var (south, _) = await CreatePartnerUniversity("South University");
        var southLead = await AddRepresentative(south, isLead: true);
        var id = await Ask(w);

        var moved = await Edit(id, Body(south), w.Rep);

        Assert.Equal(("PendingUniversity", "Pending"), (Status(moved), CollaborationOf(moved)));
        Assert.Equal(["CollaborationRequested: Stock dashboard / Bright Water", "CollaborationCancelled: Stock dashboard / Bright Water"], await Told(w.Lead));
        Assert.Equal(["CollaborationRequested: Stock dashboard / Bright Water"], await Told(southLead));
        Expect(await Challenge(id, w.Lead), 404);
        Expect(await Accept(id, w.Lead, revision: moved["revision"].GetInt32()), 409, "taken back");
        Assert.Equal("Cancelled", (await Get($"/api/challenges/{id}/collaboration", w.Lead))["request"].GetProperty("status").GetString());

        Assert.Equal("Open", Status(await Edit(id, Body(null), w.Rep)));
        Assert.Equal("CollaborationCancelled: Stock dashboard / Bright Water", (await Told(southLead)).Last());
        Assert.Equal(["Cancelled", "Cancelled"], (await Get("/api/collaborations", await Admin()))["items"].EnumerateArray().Select(c => c.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task After_accepting_the_company_can_leave_until_the_first_team_exists()
    {
        var w = await SetUp();
        var (south, _) = await CreatePartnerUniversity("South University");
        var student = await RegisterStudent(w.Uni, w.Domain);
        var id = await CreateCollaboration(w.Rep, Body(w.Uni), w.Lead);
        Assert.False((await Challenge(id, w.Rep))["hasTeams"].GetBoolean());

        var moved = await Edit(id, Body(south), w.Rep);
        Assert.Equal("PendingUniversity", Status(moved));
        Assert.Equal("CollaborationEnded: Stock dashboard / Bright Water", (await Told(w.Lead)).Last());
        Expect(await Challenge(id, student), 404);
        var ended = (await Get($"/api/challenges/{id}/collaboration", w.Lead))["request"];
        Assert.Equal(("Ended", w.Lead.Email), (ended.GetProperty("status").GetString(), ended.GetProperty("decidedByEmail").GetString()));

        // Back again: a new request, and this time a team forms.
        var back = await Edit(id, Body(w.Uni), w.Rep);
        Assert.Equal("PendingUniversity", Status(back));
        Expect(await Accept(id, w.Lead, back["revision"].GetInt32()), 200);
        await CreateTeam(student, id);
        Assert.True((await Challenge(id, w.Rep))["hasTeams"].GetBoolean());
        Assert.Equal(JsonValueKind.Null, (await Challenge(id, student))["hasTeams"].ValueKind);
        foreach (var editor in new[] { w.Rep, await Admin() })
            foreach (var target in new int?[] { south, null })
                Expect(await Edit(id, Body(target), editor), 409, "Teams have already formed");
        Assert.Equal("Open", Status(await Edit(id, Body(w.Uni, "Only the title"), w.Rep)));

        // The same for a challenge that is open to everyone: its teams would lose it while a university thinks about it.
        var open = await CreateOpenChallenge(w.Rep, Body(null, "For everyone"));
        await CreateTeam(student, open);
        Expect(await Edit(open, Body(w.Uni, "For everyone"), w.Rep), 409, "Teams have already formed");
    }

    [Fact]
    public async Task The_same_university_is_asked_again_only_about_a_changed_challenge()
    {
        var w = await SetUp();
        var id = await Ask(w);
        Expect(await Decline(id, w.Lead), 200);
        var body = Body(w.Uni, change: b => b["deadline"] = "");
        body["deadline"] = (await Challenge(id, w.Rep))["deadline"].GetString();

        Expect(await Edit(id, body, w.Rep), 409, "Change the challenge before");
        // Nor by way of every student
        body["visibility"] = "Public";
        body["targetUniversityId"] = null;
        Expect(await Edit(id, body, w.Rep), 200);
        (body["visibility"], body["targetUniversityId"]) = ("University", w.Uni);
        Expect(await Edit(id, body, w.Rep), 409, "Change the challenge before");

        body["skills"] = new JsonArray("Web development", "Databases", "Statistics");
        var again = await Edit(id, body, w.Rep);
        Assert.Equal(("PendingUniversity", "Pending", 2), (Status(again), CollaborationOf(again), again["revision"].GetInt32()));
        Assert.Equal(2, (await Told(w.Lead)).Count(t => t.StartsWith("CollaborationRequested")));
        Assert.Equal(["Pending", "Declined"], (await Get("/api/collaborations", w.Lead))["items"].EnumerateArray().Select(c => c.GetProperty("status").GetString()));
        Expect(await Accept(id, w.Lead, revision: 2), 200);
    }

    [Fact]
    public async Task A_challenge_that_did_not_open_can_be_withdrawn_for_good()
    {
        var w = await SetUp();
        var (waiting, declined) = (await Ask(w), await Ask(w, Body(w.Uni, "Declined one")));
        Expect(await Decline(declined, w.Lead), 200);
        Expect(await Withdraw(waiting, w.Lead), 403);
        Expect(await Post($"/api/challenges/{waiting}/close", null, w.Rep), 409, "Only an open challenge can be closed");

        var withdrawn = await Withdraw(waiting, w.Rep);
        Expect(withdrawn, 200);
        Assert.Equal(("Withdrawn", null), (Status(withdrawn), CollaborationOf(withdrawn)));
        Assert.Equal("CollaborationCancelled: Stock dashboard / Bright Water", (await Told(w.Lead)).Last());
        Assert.Equal(["CollaborationDeclined: Declined one / North University"], await Told(w.Rep)); // nothing about their own action
        Assert.Equal("Withdrawn", Status(await Withdraw(declined, await Admin())));
        Assert.Equal("ChallengeWithdrawnByAdmin: Declined one / ", (await Told(w.Rep)).Last()); // but about an Admin's (D136)
        Assert.Equal(2, (await Told(w.Rep)).Length);
        Assert.Equal(3, (await Told(w.Lead)).Length); // nothing about one that it had declined

        foreach (var id in new[] { waiting, declined })
        {
            Expect(await Withdraw(id, w.Rep), 409);
            Expect(await Edit(id, Body(null), w.Rep), 409, "withdrawn challenge cannot be changed");
            Expect(await Post($"/api/challenges/{id}/close", null, await Admin()), 409);
            Expect(await Challenge(id, w.Lead), 404);
            Expect(await Challenge(id, w.Rep), 200);
        }
        Assert.Equal(2, (await Told(w.Rep)).Length); // what was refused tells nobody
        // An Admin may still correct the text, as of a closed one (D62). It stays withdrawn, and for the same students.
        Assert.Equal("Withdrawn", Status(await Edit(waiting, Body(w.Uni, "Corrected"), await Admin())));
        Expect(await Edit(waiting, Body(null, "Corrected"), await Admin()), 409, "cannot change after it has ended");

        var open = await CreateCollaboration(w.Rep, Body(w.Uni, "Open one"), w.Lead);
        Expect(await Withdraw(open, w.Rep), 409, "Only a challenge that waits");
    }

    [Fact]
    public async Task An_Admin_who_withdraws_a_waiting_challenge_tells_the_company_and_the_university()
    {
        var w = await SetUp();

        Expect(await Withdraw(await Ask(w), await Admin()), 200);

        Assert.Equal(["ChallengeWithdrawnByAdmin: Stock dashboard / "], await Told(w.Rep));
        Assert.Empty(await Told(w.Evaluator)); // did not post it
        Assert.Equal(["CollaborationRequested: Stock dashboard / Bright Water", "CollaborationCancelled: Stock dashboard / Bright Water"], await Told(w.Lead));

        // An evaluator posted it, and the university has no active lead: the company is told all the same.
        var second = await Ask(w, Body(w.Uni, "Second"), w.Evaluator);
        await DisableLead(w);
        Expect(await Withdraw(second, await Admin()), 200);
        Assert.Equal(["ChallengeWithdrawnByAdmin: Second / "], await Told(w.Evaluator));
        Assert.Equal("ChallengeWithdrawnByAdmin: Second / ", (await Told(w.Rep)).Last());
    }

    /// <summary>D136: closed early, by the company or by an Admin. The university that had accepted is told, once.</summary>
    [Fact]
    public async Task The_university_is_told_when_a_challenge_it_accepted_is_closed_before_its_deadline()
    {
        var w = await SetUp();
        var admin = await Admin();
        Task<Answer> Close(Guid challenge, Session by) => Post($"/api/challenges/{challenge}/close", null, by);
        async Task<string[]> Closed(Session account) => (await Told(account)).Where(n => n.Contains("Closed")).ToArray();

        foreach (var (title, by) in new[] { ("By a representative", w.Rep), ("By an evaluator", w.Evaluator), ("By an Admin", admin) })
        {
            var id = await CreateCollaboration(w.Rep, Body(w.Uni, title), w.Lead);
            Expect(await Close(id, by), 200);
            Expect(await Close(id, by), 409);
        }
        Assert.Equal(["CollaborationClosed: By a representative / Bright Water", "CollaborationClosed: By an evaluator / Bright Water",
            "CollaborationClosed: By an Admin / Bright Water"], await Closed(w.Lead));
        Assert.Equal(["ChallengeClosedByAdmin: By an Admin / "], await Closed(w.Rep));
        Assert.Empty(await Closed(w.Evaluator));
        Assert.Empty(await Told(w.CollegeRep)); // the lead decides about collaborations

        // After the deadline it is no news for the university. The company is still told that it was an Admin.
        var late = await CreateCollaboration(w.Rep, Body(w.Uni, "Late"), w.Lead);
        await EndByDeadline(late);
        Expect(await Close(late, admin), 200);
        Assert.Equal(3, (await Closed(w.Lead)).Length);
        Assert.Equal("ChallengeClosedByAdmin: Late / ", (await Closed(w.Rep)).Last());

        // A university that the company left, and one whose lead's account is disabled.
        var (south, _) = await CreatePartnerUniversity("South University");
        var southLead = await AddRepresentative(south, isLead: true);
        var moved = await CreateCollaboration(w.Rep, Body(south, "Moved"), southLead);
        Assert.Equal("Open", Status(await Edit(moved, Body(null, "Moved"), w.Rep)));
        Expect(await Close(moved, w.Rep), 200);
        Assert.Empty(await Closed(southLead));
        var alone = await CreateCollaboration(w.Rep, Body(w.Uni, "Nobody there"), w.Lead);
        await DisableLead(w);
        Expect(await Close(alone, w.Rep), 200);
        await using var db = Api.CreateDb();
        Assert.Equal(0, await db.Notifications.CountAsync(n => n.Title == "Nobody there" && n.Kind == NotificationKind.CollaborationClosed));
    }

    [Fact]
    public async Task Waiting_challenges_count_as_copies_and_declined_and_withdrawn_ones_do_not()
    {
        var w = await SetUp();
        var (waiting, declined, withdrawn) = (await Ask(w), await Ask(w, Body(w.Uni, "Two")), await Ask(w, Body(w.Uni, "Three")));
        Expect(await Decline(declined, w.Lead), 200);
        Expect(await Withdraw(withdrawn, w.Rep), 200);
        Api.TextAi.QualityCalls.Clear();

        await Ask(w, Body(w.Uni, "Four"));

        Assert.Equal([waiting], Assert.Single(Api.TextAi.QualityCalls).OpenChallengeIds!);
    }

    // ---------- following ----------

    [Fact]
    public async Task The_university_follows_the_teams_the_submissions_and_the_winner()
    {
        var w = await SetUp();
        var business = await CreateCollege(w.Uni, "Business");
        var businessRep = await AddRepresentative(w.Uni, collegeId: business);
        var finance = await Major(business, "Finance");
        var id = await CreateCollaboration(w.Rep, Body(w.Uni), w.Lead);
        var lina = await RegisterStudent(w.Uni, w.Domain, "Lina Haddad", w.Major);
        var omar = await RegisterStudent(w.Uni, w.Domain, "Omar Saleh", finance);
        var rana = await RegisterStudent(w.Uni, w.Domain, "Rana Odeh"); // no major yet
        var teamA = await CreateTeam(lina, id);
        var teamB = await CreateTeam(omar, id);
        await CreateTeam(rana, id);
        var first = await Submit(lina, id, teamA);
        var second = await Submit(omar, id, teamB);

        async Task<(string Numbers, string[] Teams, string Json)> Follow(Session who)
        {
            var answer = await Get($"/api/challenges/{id}/collaboration", who);
            Expect(answer, 200);
            var p = answer["progress"];
            return ($"{p.GetProperty("teamCount")}/{p.GetProperty("submittedCount")}/{p.GetProperty("winnerTeam")}",
                p.GetProperty("teams").EnumerateArray().Select(t => $"{t.GetProperty("members")[0].GetProperty("fullName").GetString()} "
                    + $"{(t.GetProperty("college").ValueKind == JsonValueKind.Null ? "-" : t.GetProperty("college").GetProperty("name").GetString())} "
                    + $"{t.GetProperty("hasSubmitted").GetBoolean()} {t.GetProperty("isWinner").GetBoolean()}").ToArray(), answer.Text);
        }

        var lead = await Follow(w.Lead);
        Assert.Equal("3/2/", lead.Numbers);
        Assert.Equal(["Lina Haddad Engineering True False", "Omar Saleh Business True False", "Rana Odeh - False False"], lead.Teams);
        Assert.Equal(["Lina Haddad Engineering True False"], (await Follow(w.CollegeRep)).Teams);
        Assert.Equal(3, (await Follow(await Admin())).Teams.Length);
        Assert.DoesNotContain("example.com/solution", lead.Json);
        foreach (var other in new[] { lina, w.Evaluator })
            Expect(await Get($"/api/challenges/{id}/collaboration", other), 403);
        Expect(await Get($"/api/challenges/{id}/collaboration", w.Rep), 404);

        // The company's evaluators score and choose, as before (D14); the university still reads no solution.
        Expect(await Get($"/api/submissions/{first}", w.Lead), 404);
        await EndByDeadline(id);
        foreach (var submission in new[] { first, second })
        {
            Expect(await Post($"/api/submissions/{submission}/review", null, w.Evaluator), 200);
            Expect(await Post($"/api/submissions/{submission}/evaluations", new { score = 80, whatWorkedWell = "Clear work.", whatToImprove = "More tests." }, w.Evaluator), 201);
        }
        Expect(await Post($"/api/submissions/{second}/winner", new { rewards = new[] { new { type = "Certificate", description = "Best solution", amount = (decimal?)null } } }, w.Evaluator), 200);

        var (numbers, teams, json) = await Follow(w.CollegeRep);
        Assert.StartsWith("3/2/Team ", numbers); // the winner is for everybody, although it is another college's team
        Assert.Equal(["Lina Haddad Engineering True False"], teams);
        Assert.DoesNotContain("Omar Saleh", json);
        Assert.DoesNotContain("score", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Omar Saleh Business True True", (await Follow(businessRep)).Teams);
    }

    [Fact]
    public async Task The_list_and_the_numbers_show_what_waits()
    {
        var w = await SetUp();
        async Task<int> Waiting(Session who, params string[] path)
        {
            Api.ForgetKept();
            var numbers = (await Get("/api/statistics", who)).Json;
            foreach (var part in path)
                numbers = numbers.GetProperty(part);
            return numbers.GetProperty("collaborations").GetInt32();
        }
        await CreateCollaboration(w.Rep, Body(w.Uni, "Accepted one"), w.Lead);
        var waiting = await Ask(w);
        Expect(await Decline(await Ask(w, Body(w.Uni, "Declined one")), w.Lead), 200);

        async Task<string[]> Titles(Session who, string query = "")
        {
            var answer = await Get("/api/collaborations" + query, who);
            Expect(answer, 200);
            return answer["items"].EnumerateArray().Select(c => c.GetProperty("title").GetString()!).ToArray();
        }
        Assert.Equal(["Declined one", "Stock dashboard", "Accepted one"], await Titles(w.CollegeRep));
        Assert.Equal(["Stock dashboard"], await Titles(w.Lead, "?status=Pending"));
        Assert.Equal(["Stock dashboard"], await Titles(w.Lead, "?page=2&pageSize=1"));
        Assert.Empty(await Titles(w.Rep));
        Expect(await Get("/api/collaborations", w.Evaluator), 403);

        Assert.Equal((1, 0, 0), (await Waiting(w.Lead, "representative", "university"), await Waiting(w.CollegeRep, "representative", "university"), await Waiting(await Admin(), "admin", "waiting")));
        await DisableLead(w);
        Assert.Equal(1, await Waiting(await Admin(), "admin", "waiting"));
        Expect(await Accept(waiting, await Admin()), 200);
        Assert.Equal(0, await Waiting(await Admin(), "admin", "waiting"));
    }

    // ---------- at the same moment ----------

    [Fact]
    public async Task An_answer_and_a_change_at_the_same_moment_do_not_contradict_each_other()
    {
        var w = await SetUp();
        var (south, _) = await CreatePartnerUniversity("South University");
        for (var round = 0; round < 6; round++)
        {
            var id = await Ask(w, Body(w.Uni, $"Round {round}"));
            var company = round % 2 == 0 ? Edit(id, Body(south, $"Round {round}"), w.Rep) : Withdraw(id, w.Rep);
            var answers = await Task.WhenAll(Accept(id, w.Lead), company);

            Assert.All(answers, a => Assert.True(a.Code is 200 or 409, a.ToString()));
            Assert.Contains(answers, a => a.Code == 200);
            await using var db = Api.CreateDb();
            var challenge = await db.Challenges.AsNoTracking().Include(c => c.Collaborations).FirstAsync(c => c.Id == id);
            var expected = challenge.Status switch
            {
                ChallengeStatus.Open => CollaborationStatus.Accepted,
                ChallengeStatus.PendingUniversity => CollaborationStatus.Pending,
                _ => (CollaborationStatus?)null
            };
            Assert.Equal(expected, challenge.CurrentCollaboration?.Status);
        }
    }

    [Fact]
    public async Task Two_changes_at_the_same_moment_do_not_overwrite_each_other()
    {
        var w = await SetUp();
        var id = await Ask(w);

        // Both have read the challenge before the first one is saved: the AI holds them up.
        using var both = new Barrier(2);
        Api.TextAi.Quality = c => { both.SignalAndWait(TimeSpan.FromSeconds(10)); return FakeTextAi.DefaultQuality(c); };
        var answers = await Task.WhenAll(Task.Run(() => Edit(id, Body(w.Uni, "By the representative"), w.Rep)), Task.Run(() => Edit(id, Body(w.Uni, "By the evaluator"), w.Evaluator)));

        Assert.Equal([200, 409], answers.Select(a => a.Code).Order());
        Assert.Contains("somebody else", answers.Single(a => a.Code == 409).Title);
        Assert.Equal(2, (await Challenge(id, w.Rep))["revision"].GetInt32());
    }

    // ---------- what was there before ----------

    [Fact]
    public async Task Challenges_that_were_open_before_stay_open_and_others_ask_their_university()
    {
        var w = await SetUp();
        var student = await RegisterStudent(w.Uni, w.Domain);
        var (open, closed, waiting, publicOne) = (await CreateCollaboration(w.Rep, Body(w.Uni, "Open"), w.Lead), await CreateCollaboration(w.Rep, Body(w.Uni, "Closed"), w.Lead),
            await Ask(w, Body(w.Uni, "Waiting")), await CreateOpenChallenge(w.Rep, Body(null, "Public")));
        Expect(await Post($"/api/challenges/{closed}/close", null, w.Rep), 200);
        Api.TextAi.Quality = _ => new QualityResult(0.2, "low_effort", ["Too vague"]);
        var blocked = (await PostChallenge(w.Rep, Body(w.Uni, "Blocked")))["id"].GetGuid();
        Api.TextAi.Quality = FakeTextAi.DefaultQuality;
        var own = (await PostChallenge(w.CollegeRep, Body(null, "The university's own", b => b["visibility"] = "University")))["id"].GetGuid();

        await using (var db = Api.CreateDb())
        {
            var migrator = db.GetService<IMigrator>();
            try
            {
                await migrator.MigrateAsync("ArchivedAccounts");
                // The version before does not know the new states. What waited is hidden there.
                Assert.Equal(["Archived", "Blocked", "Closed", "Open"], await db.Database.SqlQuery<string>($"""SELECT DISTINCT "Status" AS "Value" FROM "Challenges" ORDER BY "Value" """).ToListAsync());
            }
            finally
            {
                await migrator.MigrateAsync();
            }
            Assert.Equal([open], await db.Challenges.Where(c => c.OpenedBeforeCollaborations).Select(c => c.Id).ToListAsync());
        }

        var before = await Challenge(open, student);
        Assert.Equal(("Open", null), (Status(before), CollaborationOf(before)));
        Assert.Equal("Closed", Status(await Challenge(closed, w.Rep)));
        Assert.Equal("Archived", Status(await Challenge(waiting, w.Rep)));
        Assert.Equal("Open", Status(await Challenge(publicOne, student)));
        Assert.Equal("Open", Status(await Challenge(own, student)));

        // It stays open after a change, by the company or an Admin, without a request.
        Assert.Equal("Open", Status(await Edit(open, Body(w.Uni, "Open, changed"), w.Rep)));
        Assert.Equal("Open", Status(await Edit(open, Body(w.Uni, "Open, changed again"), await Admin())));
        Assert.Equal("PendingUniversity", Status(await Post($"/api/challenges/{blocked}/unblock", null, await Admin())));
        Assert.Equal(["Blocked"], (await Get("/api/collaborations", w.Lead))["items"].EnumerateArray().Select(c => c.GetProperty("title").GetString()));

        // For another university, or for this one again, it is a request like any other.
        Assert.Equal("Open", Status(await Edit(open, Body(null, "Open, changed again"), w.Rep)));
        Assert.Equal("PendingUniversity", Status(await Edit(open, Body(w.Uni, "Open, changed again"), w.Rep)));
    }

    [Fact]
    public async Task A_universitys_own_challenge_asks_nobody()
    {
        var w = await SetUp();

        var own = await PostChallenge(w.CollegeRep, Body(null, change: b => b["visibility"] = "University"));

        Expect(own, 201);
        Assert.Equal(("Open", null), (Status(own), CollaborationOf(own)));
        Assert.Empty(await Told(w.Lead));
        Expect(await Withdraw(own["id"].GetGuid(), w.CollegeRep), 409);
        Assert.Equal("Open", Status(await Edit(own["id"].GetGuid(), Body(null), w.CollegeRep)));
    }
}
