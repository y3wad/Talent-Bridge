using System.Text.Json;
using System.Text.Json.Nodes;
using backend.Ai;
using backend.Models;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>
/// Challenges (UC7, UC8, UC35, D35–D41, D58–D60): posting and editing with the template rules and the AI checks,
/// moderation, visibility per role, browsing, categories, skills and recommendations.
/// </summary>
public class ChallengesTests(ApiFactory api) : ApiTest(api)
{
    private FakeTextAi Ai => Api.TextAi;

    /// <summary>A valid challenge body as JSON, changed by <paramref name="change"/>.</summary>
    private JsonObject Body(Action<JsonObject>? change = null, string? title = null)
    {
        var body = JsonSerializer.SerializeToNode(ChallengeBody(title), JsonOptions)!.AsObject();
        change?.Invoke(body);
        return body;
    }

    private static string[] Names(JsonElement items) => items.EnumerateArray().Select(c => c.GetProperty("name").GetString()!).ToArray();

    private async Task<int> CategoryId(string name)
    {
        var list = await Get("/api/categories", await Admin());
        Expect(list, 200);
        return list.Json.EnumerateArray().First(c => c.GetProperty("name").GetString() == name).GetProperty("id").GetInt32();
    }

    private async Task<string[]> ListTitles(Session viewer, string query = "")
    {
        var answer = await Get("/api/challenges" + query, viewer);
        Expect(answer, 200);
        return answer["items"].EnumerateArray().Select(c => c.GetProperty("title").GetString()!).ToArray();
    }

    // ---------- posting ----------

    [Fact]
    public async Task Posting_a_good_challenge_opens_it_with_the_classifier_categories()
    {
        Ai.Classify = _ => new ClassifyResult([new("Software Engineering", 0.9), new("Information Systems", 0.7)], false);
        var rep = await AddRepresentative(await CreateCompany());

        var answer = await PostChallenge(rep, ChallengeBody(skills: ["Web development", "web  DEVELOPMENT", "Databases"]));

        Expect(answer, 201);
        Assert.Equal("Open", answer["status"].GetString());
        Assert.Equal("Public", answer["visibility"].GetString());
        Assert.Equal(["Software Engineering", "Information Systems"], Names(answer["categories"]));
        Assert.Equal(0.9, answer["categories"][0].GetProperty("score").GetDouble(), 3);
        Assert.Equal(["Databases", "Web development"], answer["skills"].EnumerateArray().Select(s => s.GetString()!).Order());
        Assert.Equal(rep.Email, answer["postedByEmail"].GetString());
        Assert.Equal(0.95, answer["moderation"].GetProperty("qualityScore").GetDouble(), 3);
        Assert.Equal(JsonValueKind.Null, answer["moderation"].GetProperty("adminNotes").ValueKind);

        // The classifier gets the category names (D58), and /quality gets the organization (D60).
        Assert.Contains("Marketing", Assert.Single(Ai.ClassifyCalls).Categories!);
        var quality = Assert.Single(Ai.QualityCalls);
        Assert.Equal(answer["postedByOrganization"].GetProperty("id").GetInt32(), quality.OrganizationId);
        Assert.Empty(quality.OpenChallengeIds!);
    }

    [Fact]
    public async Task Only_representatives_and_evaluators_post()
    {
        var (uniId, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uniId, domain);
        Expect(await PostChallenge(student), 403);
        Expect(await PostChallenge(await Admin()), 403);
        Expect(await Post("/api/challenges", ChallengeBody()), 401);
    }

    [Fact]
    public async Task Template_rules_block_the_challenge_with_reasons_even_when_the_AI_is_down()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var weak = Body(b =>
        {
            b["description"] = "Build a dashboard.";
            b["goals"] = "Fewer shortages.";
            b["objectives"] = new JsonArray("Show stock", "TBD");
            b["evaluationCriteria"] = new JsonArray("Accuracy of stock figures");
            b["skills"] = new JsonArray();
        });

        var blocked = await PostChallenge(rep, weak);
        Expect(blocked, 201);
        Assert.Equal("Blocked", blocked["status"].GetString());
        var reasons = blocked["moderation"].GetProperty("qualityReasons").GetString()!;
        foreach (var reason in new[]
                 {
                     "Missing required skills", "Description too short (at least 40 words)", "Goals too short (at least 15 words)",
                     "Objective 1 too short (at least 5 words)", "At least 2 evaluation criteria", "Placeholder text in Objectives"
                 })
            Assert.Contains(reason, reasons);
        Assert.Equal(0, blocked["moderation"].GetProperty("qualityScore").GetDouble());
        Assert.Empty(Ai.QualityCalls); // the AI quality check is not needed

        Ai.GoDown();
        var stillBlocked = await PostChallenge(rep, weak);
        Assert.Equal("Blocked", stillBlocked["status"].GetString());
    }

    [Fact]
    public async Task Repeated_items_are_rule_failures()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var answer = await PostChallenge(rep, Body(b =>
        {
            b["deliverables"] = new JsonArray("Working web dashboard", "Working web dashboard");
            b["evaluationCriteria"] = new JsonArray("Show live stock levels for each warehouse", "Ease of use for managers");
        }));
        Assert.Equal("Blocked", answer["status"].GetString());
        var reasons = answer["moderation"].GetProperty("qualityReasons").GetString()!;
        Assert.Contains("Repeated item in Deliverables", reasons);
        Assert.Contains("Same text in Objectives and Evaluation criteria", reasons);
    }

    [Fact]
    public async Task Invalid_bodies_are_refused()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var university = await CreatePartnerUniversity();

        Expect(await PostChallenge(rep, Body(b => b["deadline"] = DateTime.UtcNow.AddMinutes(-5).ToString("O"))), 400, "deadline must be in the future");
        Expect(await PostChallenge(rep, Body(b => b["targetUniversityId"] = university.Id)), 400, "Public challenge has no target");
        Expect(await PostChallenge(rep, Body(b => b["visibility"] = "University")), 400, "Choose the partner university");
        Expect(await PostChallenge(rep, Body(b => { b["minTeamSize"] = 4; b["maxTeamSize"] = 2; })), 400, "maximum team size");
        Expect(await PostChallenge(rep, Body(b => b["maxTeamSize"] = 21)), 400);
        Expect(await PostChallenge(rep, Body(b => b["deliverables"] = new JsonArray(" ", ""))), 400, "Deliverables must have at least one item");
        Expect(await PostChallenge(rep, Body(b => b["objectives"] = new JsonArray(new string('a', 501), "Warn the team before an item runs out"))), 400, "at most 500 characters");
        Expect(await PostChallenge(rep, Body(b => b["skills"] = new JsonArray(new string('s', 101)))), 400, "at most 100 characters");
        Expect(await PostChallenge(rep, Body(b => b.Remove("title"))), 400);
        Expect(await PostChallenge(rep, Body(b => b["visibility"] = "Secret")), 400);

        var nonPartner = await CreateOrganization("University", false, Unique("np") + ".test");
        Expect(await PostChallenge(rep, Body(b => { b["visibility"] = "University"; b["targetUniversityId"] = nonPartner; })), 400, "must be a partner university");
        var company = await CreateCompany();
        Expect(await PostChallenge(rep, Body(b => { b["visibility"] = "University"; b["targetUniversityId"] = company; })), 400, "must be a partner university");

        Assert.Empty(Ai.ClassifyCalls); // nothing reached the checks
    }

    [Fact]
    public async Task A_university_posts_University_challenges_for_itself_only()
    {
        var (uniId, _) = await CreatePartnerUniversity();
        var other = await CreatePartnerUniversity();
        var rep = await AddRepresentative(uniId, collegeId: await CreateCollege(uniId));

        var own = await PostChallenge(rep, Body(b => b["visibility"] = "University"));
        Expect(own, 201);
        Assert.Equal(uniId, own["targetUniversity"].GetProperty("id").GetInt32());
        Expect(await PostChallenge(rep, Body(b => { b["visibility"] = "University"; b["targetUniversityId"] = other.Id; })), 400, "targets the university itself");

        var nonPartner = await CreateOrganization("University", false, Unique("np") + ".test");
        var nonPartnerRep = await AddRepresentative(nonPartner, collegeId: await CreateCollege(nonPartner));
        Expect(await PostChallenge(nonPartnerRep, Body(b => b["visibility"] = "University")), 400, "Only partner universities");
        Expect(await PostChallenge(nonPartnerRep), 201); // a Public challenge is fine
    }

    // ---------- AI outcomes ----------

    [Fact]
    public async Task An_unsure_classifier_leaves_the_categories_to_the_poster()
    {
        Ai.Classify = _ => new ClassifyResult([new("Marketing", 0.6), new("Economics", 0.58)], true);
        var rep = await AddRepresentative(await CreateCompany());

        var answer = await PostChallenge(rep);
        Assert.Equal("Open", answer["status"].GetString());
        Assert.Empty(answer["categories"].EnumerateArray());
        var id = answer["id"].GetGuid();

        var marketing = await CategoryId("Marketing");
        var set = await Put($"/api/challenges/{id}/categories", new { categoryIds = new[] { marketing, marketing } }, rep);
        Expect(set, 200);
        var category = Assert.Single(set["categories"].EnumerateArray());
        Assert.Equal("Marketing", category.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, category.GetProperty("score").ValueKind);

        Expect(await Put($"/api/challenges/{id}/categories", new { categoryIds = new[] { marketing, 99999 } }, rep), 400, "do not exist");
        Expect(await Put($"/api/challenges/{id}/categories", new { categoryIds = Array.Empty<int>() }, rep), 400);
        Expect(await Put($"/api/challenges/{id}/categories", new { categoryIds = new[] { 1, 2, 3, 4, 5, 6 } }, rep), 400);

        var otherRep = await AddRepresentative(await CreateCompany());
        Expect(await Put($"/api/challenges/{id}/categories", new { categoryIds = new[] { marketing } }, otherRep), 403);
    }

    [Fact]
    public async Task Unknown_category_names_are_ignored_and_at_most_five_are_kept()
    {
        Ai.Classify = _ => new ClassifyResult(
        [
            new("No Such Category", 0.99), new("marketing", 0.9), new("Economics", 0.8), new("Law", 0.7),
            new("Biology", 0.6), new("Chemistry", 0.5), new("Pharmacy", 0.4)
        ], false);
        var rep = await AddRepresentative(await CreateCompany());

        var answer = await PostChallenge(rep);
        Assert.Equal(["Marketing", "Economics", "Law", "Biology", "Chemistry"], Names(answer["categories"]));
    }

    [Fact]
    public async Task When_the_AI_is_unavailable_the_challenge_waits_for_review()
    {
        var rep = await AddRepresentative(await CreateCompany());

        Ai.Classify = _ => null;
        var noClassifier = await PostChallenge(rep);
        Assert.Equal("PendingReview", noClassifier["status"].GetString());
        Assert.Empty(Ai.QualityCalls); // quality is skipped when classification failed

        Ai.Reset();
        Ai.Quality = _ => null;
        var noQuality = await PostChallenge(rep);
        Assert.Equal("PendingReview", noQuality["status"].GetString());
        Assert.Equal(["Software Engineering"], Names(noQuality["categories"])); // categories are still applied
    }

    [Fact]
    public async Task Low_effort_blocks_and_warnings_open_with_reasons()
    {
        var rep = await AddRepresentative(await CreateCompany());

        Ai.Quality = _ => new QualityResult(0.2, "low_effort", ["The description is vague or does not seem to match the title."]);
        var blocked = await PostChallenge(rep);
        Assert.Equal("Blocked", blocked["status"].GetString());
        Assert.Equal(0.2, blocked["moderation"].GetProperty("qualityScore").GetDouble(), 3);
        Assert.Contains("vague", blocked["moderation"].GetProperty("qualityReasons").GetString());

        Ai.Quality = _ => new QualityResult(0.5, "low_effort", []);
        var noReason = await PostChallenge(rep);
        Assert.Equal("Low-effort challenge", noReason["moderation"].GetProperty("qualityReasons").GetString());

        Ai.Quality = _ => new QualityResult(0.7, "warning", ["Deliverables are not concrete."]);
        var warned = await PostChallenge(rep);
        Assert.Equal("Open", warned["status"].GetString());
        Assert.Equal("Deliverables are not concrete.", warned["moderation"].GetProperty("qualityReasons").GetString());
    }

    [Fact]
    public async Task Copies_are_checked_against_the_same_organizations_open_challenges_only()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var openA = await CreateOpenChallenge(rep);
        var openB = await CreateOpenChallenge(rep);
        var closed = await CreateOpenChallenge(rep);
        Expect(await Post($"/api/challenges/{closed}/close", null, rep), 200);
        Ai.Quality = _ => new QualityResult(0.1, "low_effort", ["x"]);
        var blocked = await PostChallenge(rep);
        Assert.Equal("Blocked", blocked["status"].GetString());
        Ai.Reset();
        await CreateOpenChallenge(await AddRepresentative(await CreateCompany())); // another organization

        var answer = await PostChallenge(rep);
        var sent = Ai.QualityCalls.Last();
        Assert.Equal(company, sent.OrganizationId);
        Assert.Equal(new[] { openA, openB }.Order(), sent.OpenChallengeIds!.Order());

        // On edit the challenge itself is left out.
        var id = answer["id"].GetGuid();
        Expect(await Put($"/api/challenges/{id}", ChallengeBody(), rep), 200);
        Assert.DoesNotContain(id, Ai.QualityCalls.Last().OpenChallengeIds!);
        Assert.Equal(new[] { openA, openB }.Order(), Ai.QualityCalls.Last().OpenChallengeIds!.Order());
    }

    [Fact]
    public async Task Admin_notes_are_shown_to_Admins_only()
    {
        Ai.Quality = _ => new QualityResult(0.9, "ok", [], ["Nearly identical to challenge 123 of another organization."]);
        var rep = await AddRepresentative(await CreateCompany());
        var id = await CreateOpenChallenge(rep);

        var asAdmin = await Get($"/api/challenges/{id}", await Admin());
        Assert.Contains("Nearly identical", asAdmin["moderation"].GetProperty("adminNotes").GetString());

        var asPoster = await Get($"/api/challenges/{id}", rep);
        Assert.Equal(JsonValueKind.Null, asPoster["moderation"].GetProperty("adminNotes").ValueKind);
        Assert.Equal(0.9, asPoster["moderation"].GetProperty("qualityScore").GetDouble(), 3);

        var other = await Get($"/api/challenges/{id}", await AddRepresentative(await CreateCompany()));
        Assert.Equal(JsonValueKind.Null, other["moderation"].ValueKind);

        var (uniId, domain) = await CreatePartnerUniversity();
        var student = await Get($"/api/challenges/{id}", await RegisterStudent(uniId, domain));
        Assert.Equal(JsonValueKind.Null, student["moderation"].ValueKind);
    }

    // ---------- edit and close ----------

    [Fact]
    public async Task Editing_reruns_the_checks()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var blocked = await PostChallenge(rep, Body(b => b["goals"] = "Too short."));
        Assert.Equal("Blocked", blocked["status"].GetString());
        var id = blocked["id"].GetGuid();

        var fixedAnswer = await Put($"/api/challenges/{id}", ChallengeBody("Fixed title"), rep);
        Expect(fixedAnswer, 200);
        Assert.Equal("Open", fixedAnswer["status"].GetString());
        Assert.Equal("Fixed title", fixedAnswer["title"].GetString());
        Assert.Equal(JsonValueKind.Null, fixedAnswer["moderation"].GetProperty("qualityReasons").ValueKind);

        Ai.GoDown();
        var pending = await Put($"/api/challenges/{id}", ChallengeBody("Fixed title"), rep);
        Assert.Equal("PendingReview", pending["status"].GetString());
    }

    [Fact]
    public async Task Edits_keep_a_past_deadline_only_if_it_is_unchanged()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var id = await CreateOpenChallenge(rep);
        var past = DateTime.SpecifyKind(DateTime.UtcNow.AddDays(-2).Date, DateTimeKind.Utc);
        await using (var db = Api.CreateDb())
            await db.Challenges.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Deadline, past));

        Expect(await Put($"/api/challenges/{id}", ChallengeBody(deadline: past), rep), 200);
        Expect(await Put($"/api/challenges/{id}", ChallengeBody(deadline: past.AddDays(1)), rep), 400, "deadline must be in the future");
    }

    /// <summary>A closed Public challenge is read by every company and university (D36), and nobody approved this text (D118).</summary>
    [Fact]
    public async Task A_challenge_that_is_blocked_or_waits_for_a_review_cannot_be_closed()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var admin = await Admin();
        var blocked = await PostChallenge(rep, Body(b => b["goals"] = "Too short.", "Blocked one"));
        Api.TextAi.GoDown();
        var waiting = await PostChallenge(rep, ChallengeBody("Waiting one"));

        foreach (var (challenge, status) in new[] { (blocked, "Blocked"), (waiting, "PendingReview") })
        {
            Assert.Equal(status, challenge["status"].GetString());
            var url = $"/api/challenges/{challenge["id"].GetGuid()}";
            Expect(await Post(url + "/close", null, rep), 409, "Only an open challenge can be closed.");
            Expect(await Post(url + "/close", null, admin), 409, "Only an open challenge can be closed.");
            Assert.Equal(status, (await Get(url, rep))["status"].GetString());
            Expect(await Get(url, await AddRepresentative(await CreateCompany())), 404);
        }

        // Once an Admin has opened it, it can be closed.
        Expect(await Post($"/api/challenges/{blocked["id"].GetGuid()}/unblock", null, admin), 200);
        Expect(await Post($"/api/challenges/{blocked["id"].GetGuid()}/close", null, rep), 200);
    }

    [Fact]
    public async Task Only_the_posting_organization_changes_a_challenge_and_not_after_closing()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var colleague = await AddRepresentative(company);
        var outsider = await AddRepresentative(await CreateCompany());
        var id = await CreateOpenChallenge(rep);

        Expect(await Put($"/api/challenges/{id}", ChallengeBody(), outsider), 403, "Only the posting organization");
        Expect(await Post($"/api/challenges/{id}/close", null, outsider), 403);
        Expect(await Put($"/api/challenges/{Guid.NewGuid()}", ChallengeBody(), rep), 404, "Challenge not found");
        Expect(await Post($"/api/challenges/{Guid.NewGuid()}/close", null, rep), 404);

        var closed = await Post($"/api/challenges/{id}/close", null, colleague);
        Expect(closed, 200);
        Assert.Equal("Closed", closed["status"].GetString());

        Expect(await Put($"/api/challenges/{id}", ChallengeBody(), rep), 409, "closed or archived");
        Expect(await Post($"/api/challenges/{id}/close", null, rep), 409);
        Expect(await Put($"/api/challenges/{id}/categories", new { categoryIds = new[] { 1 } }, rep), 409);
    }

    // ---------- Admin moderation ----------

    [Fact]
    public async Task Admins_edit_close_and_categorize_any_challenge_without_checks()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var admin = await Admin();
        var blocked = await PostChallenge(rep, Body(b => b["goals"] = "Too short."));
        Assert.Equal("Blocked", blocked["status"].GetString());
        var id = blocked["id"].GetGuid();
        var classifyCalls = Ai.ClassifyCalls.Count;
        var qualityCalls = Ai.QualityCalls.Count;

        // An Admin edit opens the challenge without the rules or the AI checks (D62), and re-sends its text.
        var edited = await Put($"/api/challenges/{id}", Body(b => b["goals"] = "Still short.", "Edited by Admin"), admin);
        Expect(edited, 200);
        Assert.Equal("Open", edited["status"].GetString());
        Assert.Equal("Edited by Admin", edited["title"].GetString());
        Assert.NotEqual(JsonValueKind.Null, edited["moderation"].GetProperty("moderatedByAdminId").ValueKind);
        Assert.Equal(classifyCalls, Ai.ClassifyCalls.Count);
        Assert.Equal(qualityCalls, Ai.QualityCalls.Count);
        var indexed = Assert.Single(Assert.Single(Ai.IndexCalls));
        Assert.Equal(id, indexed.ChallengeId);
        Assert.Equal("Edited by Admin", indexed.Title);
        Assert.Equal(edited["postedByOrganization"].GetProperty("id").GetInt32(), indexed.OrganizationId);
        Assert.Equal(rep.Email, edited["postedByEmail"].GetString()); // still the organization's challenge

        // A PendingReview challenge opens too, even with the AI service down.
        Ai.GoDown();
        var pending = (await PostChallenge(rep))["id"].GetGuid();
        Expect(await Put($"/api/challenges/{pending}", ChallengeBody("Opened by Admin"), admin), 200);
        Assert.Equal("Open", (await Get($"/api/challenges/{pending}", rep))["status"].GetString());
        Ai.Reset();

        var marketing = await CategoryId("Marketing");
        var categorized = await Put($"/api/challenges/{id}/categories", new { categoryIds = new[] { marketing } }, admin);
        Expect(categorized, 200);
        Assert.Equal(["Marketing"], Names(categorized["categories"]));

        // Admins close any challenge, and may still edit and categorize it afterwards; its status stays Closed.
        Expect(await Post($"/api/challenges/{id}/close", null, admin), 200);
        Expect(await Post($"/api/challenges/{id}/close", null, admin), 409);
        var afterClose = await Put($"/api/challenges/{id}", ChallengeBody("Fixed after closing"), admin);
        Expect(afterClose, 200);
        Assert.Equal("Closed", afterClose["status"].GetString());
        Assert.Equal("Fixed after closing", afterClose["title"].GetString());
        Expect(await Put($"/api/challenges/{id}/categories", new { categoryIds = new[] { marketing } }, admin), 200);
        Expect(await Put($"/api/challenges/{id}", ChallengeBody(), rep), 409);

        // The request is still validated, and Admins still do not post.
        Expect(await Put($"/api/challenges/{pending}", Body(b => b["deliverables"] = new JsonArray()), admin), 400);
        Expect(await Put($"/api/challenges/{Guid.NewGuid()}", ChallengeBody(), admin), 404);
        Expect(await PostChallenge(admin), 403);
    }

    [Fact]
    public async Task Admins_unblock_blocked_challenges()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var admin = await Admin();
        var blocked = await PostChallenge(rep, Body(b => b["goals"] = "Too short."));
        var id = blocked["id"].GetGuid();
        var open = await CreateOpenChallenge(rep);

        Expect(await Post($"/api/challenges/{id}/unblock", null, rep), 403);
        Expect(await Post($"/api/challenges/{open}/unblock", null, admin), 409, "Only a blocked challenge");
        Expect(await Post($"/api/challenges/{Guid.NewGuid()}/unblock", null, admin), 404);

        var unblocked = await Post($"/api/challenges/{id}/unblock", null, admin);
        Expect(unblocked, 200);
        Assert.Equal("Open", unblocked["status"].GetString());
        Assert.NotEqual(JsonValueKind.Null, unblocked["moderation"].GetProperty("moderatedByAdminId").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, unblocked["moderation"].GetProperty("moderatedAt").ValueKind);
    }

    [Fact]
    public async Task Admins_review_challenges_that_wait_for_review()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var admin = await Admin();
        Ai.GoDown();
        var first = (await PostChallenge(rep))["id"].GetGuid();
        var second = (await PostChallenge(rep))["id"].GetGuid();
        Ai.Reset();
        var open = await CreateOpenChallenge(rep);

        Expect(await Put($"/api/challenges/{first}/manual-review", new { approve = true }, rep), 403);
        Expect(await Put($"/api/challenges/{open}/manual-review", new { approve = true }, admin), 409, "waiting for review");
        Expect(await Put($"/api/challenges/{Guid.NewGuid()}/manual-review", new { approve = true }, admin), 404);
        Expect(await Put($"/api/challenges/{second}/manual-review", new { approve = false, reasons = "  " }, admin), 400, "Reasons are required");

        var approved = await Put($"/api/challenges/{first}/manual-review", new { approve = true }, admin);
        Expect(approved, 200);
        Assert.Equal("Open", approved["status"].GetString());

        var rejected = await Put($"/api/challenges/{second}/manual-review", new { approve = false, reasons = " Not a real project. " }, admin);
        Expect(rejected, 200);
        Assert.Equal("Blocked", rejected["status"].GetString());
        var seenByPoster = await Get($"/api/challenges/{second}", rep);
        Assert.Equal("Not a real project.", seenByPoster["moderation"].GetProperty("qualityReasons").GetString());
    }

    // ---------- visibility and browsing (D36, D40) ----------

    [Fact]
    public async Task Each_role_sees_the_right_challenges()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var (uniA, domainA) = await CreatePartnerUniversity();
        var (uniB, domainB) = await CreatePartnerUniversity();
        var studentA = await RegisterStudent(uniA, domainA);
        var studentB = await RegisterStudent(uniB, domainB);
        var repA = await AddRepresentative(uniA, isLead: true);
        var outsider = await AddRepresentative(await CreateCompany());

        var pub = await CreateOpenChallenge(rep, ChallengeBody("Public one"));
        var forA = await CreateCollaboration(rep, ChallengeBody("For A", "University", uniA), repA);
        var blocked = (await PostChallenge(rep, Body(b => b["goals"] = "Too short.", "Blocked one")))["id"].GetGuid();
        var closed = await CreateOpenChallenge(rep, ChallengeBody("Closed one"));
        Expect(await Post($"/api/challenges/{closed}/close", null, rep), 200);
        var expired = await CreateOpenChallenge(rep, ChallengeBody("Expired one"));
        await using (var db = Api.CreateDb())
            await db.Challenges.Where(c => c.Id == expired).ExecuteUpdateAsync(s => s.SetProperty(c => c.Deadline, DateTime.UtcNow.AddHours(-1)));

        // Students: running challenges for their audience only.
        Assert.Equal(["For A", "Public one"], (await ListTitles(studentA)).Order());
        Assert.Equal(["Public one"], await ListTitles(studentB));
        Expect(await Get($"/api/challenges/{forA}", studentA), 200);
        foreach (var hidden in new[] { forA, blocked, closed, expired })
            Expect(await Get($"/api/challenges/{hidden}", studentB), 404, "Challenge not found");
        Expect(await Get($"/api/challenges/{closed}", studentA), 404);
        Assert.Empty(await ListTitles(studentA, "?status=Closed"));

        // The target university's representatives see it; other organizations see Public Open and Closed ones.
        Assert.Equal(["Closed one", "Expired one", "For A", "Public one"], (await ListTitles(repA)).Order());
        Assert.Equal(["Closed one", "Expired one", "Public one"], (await ListTitles(outsider)).Order());
        Expect(await Get($"/api/challenges/{blocked}", outsider), 404);
        Expect(await Get($"/api/challenges/{forA}", outsider), 404);

        // The posting organization and Admins see everything.
        Assert.Equal(5, (await Get("/api/challenges", rep))["total"].GetInt32());
        Assert.Equal(5, (await Get("/api/challenges", await Admin()))["total"].GetInt32());
        Expect(await Get($"/api/challenges/{blocked}", rep), 200);

        Expect(await Get("/api/challenges"), 401);
    }

    [Fact]
    public async Task Browsing_filters_searches_and_pages()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var other = await AddRepresentative(await CreateCompany());
        Ai.Classify = _ => new ClassifyResult([new("Marketing", 0.9)], false);
        await CreateOpenChallenge(rep, ChallengeBody("Brand campaign 50%_off", skills: ["Social media", "Copywriting"]));
        Ai.Reset();
        await CreateOpenChallenge(rep, ChallengeBody("Stock tracker"));
        await CreateOpenChallenge(other, ChallengeBody("Fleet planner"));
        var (uniId, _) = await CreatePartnerUniversity();
        await CreateCollaboration(rep, ChallengeBody("Campus app", "University", uniId));
        await PostChallenge(rep, Body(b => b["goals"] = "Too short.", "Draft idea"));

        Assert.Equal(["Brand campaign 50%_off"], await ListTitles(other, $"?categoryId={await CategoryId("Marketing")}"));
        Assert.Equal(["Brand campaign 50%_off"], await ListTitles(other, "?skill=social%20%20MEDIA"));
        Assert.Equal(["Brand campaign 50%_off"], await ListTitles(other, "?search=50%25_"));
        Assert.Empty(await ListTitles(other, "?search=5_%25"));
        Assert.Equal(["Stock tracker"], await ListTitles(other, "?search=TRACKER"));
        Assert.Equal(3, (await ListTitles(other, "?search=warehouse")).Length); // matched in the description
        Assert.Equal(["Campus app"], await ListTitles(rep, "?visibility=University"));
        Assert.Equal(["Draft idea"], await ListTitles(rep, "?status=Blocked"));
        Assert.Equal(["Fleet planner"], await ListTitles(other, "?mine=true"));
        Assert.Equal(4, (await ListTitles(rep, "?mine=true")).Length);

        // Newest first, paged, page size at most 100.
        var page1 = await Get("/api/challenges?page=1&pageSize=2", rep);
        Assert.Equal(5, page1["total"].GetInt32()); // the four of its own and the other Public one
        Assert.Equal(["Draft idea", "Campus app"], page1["items"].EnumerateArray().Select(c => c.GetProperty("title").GetString()!).ToArray());
        var page3 = await Get("/api/challenges?page=3&pageSize=2", rep);
        Assert.Equal(["Brand campaign 50%_off"], page3["items"].EnumerateArray().Select(c => c.GetProperty("title").GetString()!).ToArray());
        Assert.Equal(100, (await Get("/api/challenges?pageSize=1000", rep))["pageSize"].GetInt32());
        Assert.Equal(1, (await Get("/api/challenges?page=0", rep))["page"].GetInt32());
    }

    // ---------- categories and skills ----------

    [Fact]
    public async Task Admins_manage_categories()
    {
        var admin = await Admin();
        var rep = await AddRepresentative(await CreateCompany());

        var list = await Get("/api/categories", rep);
        Expect(list, 200);
        Assert.Equal(27, list.Json.GetArrayLength());

        Expect(await Post("/api/categories", new { name = "Robotics" }, rep), 403);
        var created = await Post("/api/categories", new { name = "  Robotics " }, admin);
        Expect(created, 201);
        Assert.Equal("Robotics", created["name"].GetString());
        var id = created["id"].GetInt32();
        Expect(await Post("/api/categories", new { name = "robotics" }, admin), 409, "already exists");
        Expect(await Post("/api/categories", new { name = "" }, admin), 400);

        var renamed = await Put($"/api/categories/{id}", new { name = "Robotics and Automation" }, admin);
        Expect(renamed, 200);
        Assert.Equal("Robotics and Automation", renamed["name"].GetString());
        Expect(await Put($"/api/categories/{id}", new { name = "Marketing" }, admin), 409);
        Expect(await Put("/api/categories/99999", new { name = "Nothing" }, admin), 404);
        Expect(await Put($"/api/categories/{id}", new { name = "X" }, rep), 403);

        // A new category is sent to the classifier and can be chosen.
        Ai.Classify = _ => new ClassifyResult([new("Robotics and Automation", 0.88)], false);
        var answer = await PostChallenge(rep);
        Assert.Contains("Robotics and Automation", Ai.ClassifyCalls.Last().Categories!);
        Assert.Equal(["Robotics and Automation"], Names(answer["categories"]));
    }

    [Fact]
    public async Task Skills_are_shared_and_searchable()
    {
        var rep = await AddRepresentative(await CreateCompany());
        await CreateOpenChallenge(rep, ChallengeBody(skills: ["Machine Learning", "  python "]));
        await CreateOpenChallenge(rep, ChallengeBody(skills: ["machine learning", "Python", "SQL"]));

        var all = await Get("/api/skills", rep);
        Expect(all, 200);
        Assert.Equal(["Machine Learning", "python", "SQL"], Names(all.Json).Order());

        var found = await Get("/api/skills?search=LEARN", rep);
        Assert.Equal(["Machine Learning"], Names(found.Json));

        await using var db = Api.CreateDb();
        Assert.Equal(3, await db.Skills.CountAsync());
    }

    [Fact]
    public async Task The_same_new_skill_in_challenges_saved_at_the_same_moment_is_stored_once()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var edited = await CreateOpenChallenge(rep, ChallengeBody("An older challenge", skills: ["Python"]));

        // Every request waits in the AI check until all of them are there, so all are saved together.
        using var together = new Barrier(5);
        Ai.Quality = text =>
        {
            Assert.True(together.SignalAndWait(TimeSpan.FromSeconds(20)), "The requests did not come together.");
            return FakeTextAi.DefaultQuality(text);
        };
        var answers = await Task.WhenAll(
            Task.Run(() => PostChallenge(rep, ChallengeBody("First", skills: ["Quantum optics", "Laser safety"]))),
            Task.Run(() => PostChallenge(rep, ChallengeBody("Second", skills: ["Laser safety", "Quantum optics"]))),
            Task.Run(() => PostChallenge(rep, ChallengeBody("Third", skills: ["quantum OPTICS", "python"]))),
            Task.Run(() => PostChallenge(rep, ChallengeBody("Fourth", skills: ["Quantum optics"]))),
            Task.Run(() => Put($"/api/challenges/{edited}", ChallengeBody("An older challenge", skills: ["Quantum optics", "Python"]), rep)));

        Assert.All(answers[..4], a => Expect(a, 201));
        Expect(answers[4], 200);
        await using var db = Api.CreateDb();
        Assert.Equal(["laser safety", "python", "quantum optics"], (await db.Skills.Select(s => s.Name.ToLower()).ToListAsync()).Order());
        Assert.Equal(5, await db.ChallengeSkills.CountAsync(s => s.Skill.Name.ToLower() == "quantum optics"));
    }

    // ---------- recommendations ----------

    [Fact]
    public async Task Students_get_AI_ranked_recommendations()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var (uniId, domain) = await CreatePartnerUniversity();
        var (otherUni, _) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uniId, domain);

        var empty = await Get("/api/challenges/recommended", student);
        Expect(empty, 200);
        Assert.Equal("fallback", empty["source"].GetString());
        Assert.Empty(empty["items"].EnumerateArray());
        Assert.Empty(Ai.RecommendCalls);

        var first = await CreateOpenChallenge(rep, ChallengeBody("First"));
        var second = await CreateOpenChallenge(rep, ChallengeBody("Second"));
        var forUs = await CreateCollaboration(rep, ChallengeBody("For us", "University", uniId));
        await CreateCollaboration(rep, ChallengeBody("For others", "University", otherUni));
        var stranger = Guid.NewGuid();
        Ai.Recommend = r => [stranger, first, forUs];

        var ranked = await Get("/api/challenges/recommended", student);
        Assert.Equal("ai", ranked["source"].GetString());
        Assert.Equal(["First", "For us"], ranked["items"].EnumerateArray().Select(c => c.GetProperty("title").GetString()!).ToArray());
        Assert.All(ranked["items"].EnumerateArray(), c => Assert.Equal(JsonValueKind.Null, c.GetProperty("moderation").ValueKind));
        Assert.Equal(new[] { first, second, forUs }.Order(), Ai.RecommendCalls.Last().CandidateChallengeIds.Order());

        Ai.Recommend = _ => null;
        var fallback = await Get("/api/challenges/recommended", student);
        Assert.Equal("fallback", fallback["source"].GetString());
        Assert.Equal(["For us", "Second", "First"], fallback["items"].EnumerateArray().Select(c => c.GetProperty("title").GetString()!).ToArray());

        Expect(await Get("/api/challenges/recommended", rep), 403);
    }
}
