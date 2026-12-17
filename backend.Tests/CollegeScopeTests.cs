using System.Text.Json;
using System.Text.Json.Nodes;
using backend.Tests.Infrastructure;

namespace backend.Tests;

/// <summary>
/// A university's challenges and evaluators belong to its colleges (D64): who posts, manages and reviews a college's
/// challenge, and who manages a college's evaluators.
/// </summary>
public class CollegeScopeTests(ApiFactory api) : ApiTest(api)
{
    /// <summary>A partner university with a lead, colleges A and B with a representative and an evaluator each, and college C with nobody.</summary>
    private record University(int Id, string Domain, Session Lead, int CollegeA, int CollegeB, int CollegeC,
        Session RepA, Session RepB, Session EvaluatorA, Session EvaluatorB);

    private async Task<University> SetUp()
    {
        var (id, domain) = await CreatePartnerUniversity();
        var lead = await AddRepresentative(id, isLead: true);
        var a = await CreateCollege(id, "Engineering");
        var b = await CreateCollege(id, "Business");
        var c = await CreateCollege(id, "Arts");
        var repA = await AddRepresentative(id, collegeId: a);
        var repB = await AddRepresentative(id, collegeId: b);
        return new University(id, domain, lead, a, b, c, repA, repB, await AddEvaluator(id, repA), await AddEvaluator(id, repB));
    }

    private JsonObject Body(Action<JsonObject>? change = null, string? title = null)
    {
        var body = JsonSerializer.SerializeToNode(ChallengeBody(title), JsonOptions)!.AsObject();
        change?.Invoke(body);
        return body;
    }

    private static int? College(Answer challenge) =>
        challenge["college"].ValueKind == JsonValueKind.Null ? null : challenge["college"].GetProperty("id").GetInt32();

    private async Task<int> EvaluatorId(int universityId, string email) =>
        (await Get($"/api/organizations/{universityId}", await Admin()))["evaluators"].EnumerateArray()
            .First(e => e.GetProperty("email").GetString() == email).GetProperty("id").GetInt32();

    // ---------- posting and managing ----------

    [Fact]
    public async Task Every_university_challenge_belongs_to_a_college()
    {
        var u = await SetUp();
        var other = await CreatePartnerUniversity();
        var otherCollege = await CreateCollege(other.Id);

        // The lead chooses the college.
        Expect(await PostChallenge(u.Lead), 400, "Choose the college");
        Expect(await PostChallenge(u.Lead, Body(b => b["collegeId"] = otherCollege)), 400, "College not found at this university");
        var byLead = await PostChallenge(u.Lead, Body(b => b["collegeId"] = u.CollegeA));
        Expect(byLead, 201);
        Assert.Equal(u.CollegeA, College(byLead));
        Assert.Equal("Engineering", byLead["college"].GetProperty("name").GetString());

        // College representatives and evaluators post for their own college.
        var byRep = await PostChallenge(u.RepA);
        Assert.Equal(u.CollegeA, College(byRep));
        Expect(await PostChallenge(u.RepA, Body(b => b["collegeId"] = u.CollegeB)), 400, "your own college only");
        Assert.Equal(u.CollegeB, College(await PostChallenge(u.EvaluatorB, Body(b => b["collegeId"] = u.CollegeB))));

        // Company challenges have no college.
        var companyRep = await AddRepresentative(await CreateCompany());
        var company = await PostChallenge(companyRep);
        Assert.Null(College(company));
        Expect(await PostChallenge(companyRep, Body(b => b["collegeId"] = u.CollegeA)), 400, "company's challenge has no college");
    }

    [Fact]
    public async Task Only_the_challenges_college_the_lead_and_Admins_manage_it()
    {
        var u = await SetUp();
        var id = await CreateOpenChallenge(u.RepA);

        Expect(await Put($"/api/challenges/{id}", ChallengeBody("By B"), u.RepB), 403, "challenge's college");
        Expect(await Put($"/api/challenges/{id}", ChallengeBody("By B"), u.EvaluatorB), 403);
        Expect(await Put($"/api/challenges/{id}/categories", new { categoryIds = new[] { 1 } }, u.RepB), 403);
        Expect(await Post($"/api/challenges/{id}/close", null, u.EvaluatorB), 403);

        // The check's details are for those who manage it.
        Assert.NotEqual(JsonValueKind.Null, (await Get($"/api/challenges/{id}", u.EvaluatorA))["moderation"].ValueKind);
        Assert.NotEqual(JsonValueKind.Null, (await Get($"/api/challenges/{id}", u.Lead))["moderation"].ValueKind);
        Assert.Equal(JsonValueKind.Null, (await Get($"/api/challenges/{id}", u.RepB))["moderation"].ValueKind);

        // A college member keeps the college; the lead may move the challenge to another college.
        var edited = await Put($"/api/challenges/{id}", ChallengeBody("By A"), u.EvaluatorA);
        Expect(edited, 200);
        Assert.Equal(u.CollegeA, College(edited));
        Expect(await Put($"/api/challenges/{id}", Body(b => b["collegeId"] = u.CollegeB), u.RepA), 400, "your own college only");
        var moved = await Put($"/api/challenges/{id}", Body(b => b["collegeId"] = u.CollegeB, "Moved"), u.Lead);
        Expect(moved, 200);
        Assert.Equal(u.CollegeB, College(moved));
        Expect(await Put($"/api/challenges/{id}", ChallengeBody("Back"), u.RepA), 403);
        Expect(await Put($"/api/challenges/{id}", ChallengeBody("Kept"), u.RepB), 200);

        // Admins keep the college unless they choose another one.
        var byAdmin = await Put($"/api/challenges/{id}", ChallengeBody("Admin"), await Admin());
        Assert.Equal(u.CollegeB, College(byAdmin));
        Expect(await Post($"/api/challenges/{id}/close", null, u.RepB), 200);
    }

    [Fact]
    public async Task Only_the_colleges_evaluators_review_its_challenges()
    {
        var u = await SetUp();
        var id = await CreateOpenChallenge(u.RepA);
        var student = await RegisterStudent(u.Id, u.Domain);
        var submission = await Submit(student, id, await CreateTeam(student, id));
        await EndByDeadline(id);

        Expect(await Post($"/api/submissions/{submission}/review", null, u.EvaluatorB), 403, "evaluators of the challenge's college");
        Expect(await Post($"/api/submissions/{submission}/review", null, u.EvaluatorA), 200);
        var evaluation = await Post($"/api/submissions/{submission}/evaluations",
            new { score = 75, whatWorkedWell = "Solid analysis.", whatToImprove = "Shorter report." }, u.EvaluatorA);
        Expect(evaluation, 201);

        // Submissions and scores: the college, the lead and Admins.
        Expect(await Get($"/api/challenges/{id}/submissions", u.RepA), 200);
        Expect(await Get($"/api/challenges/{id}/submissions", u.Lead), 200);
        Expect(await Get($"/api/challenges/{id}/submissions", u.RepB), 403, "challenge's college");
        Expect(await Get($"/api/submissions/{submission}/evaluations", u.EvaluatorA), 200);
        Expect(await Get($"/api/submissions/{submission}/evaluations", u.RepB), 404);
        Expect(await Get($"/api/submissions/{submission}", u.RepB), 404);
        Assert.Equal(1, (await Get($"/api/submissions/{submission}", u.Lead))["review"].GetProperty("evaluationCount").GetInt32());

        Expect(await Post($"/api/submissions/{submission}/winner",
            new { rewards = new[] { new { type = "Certificate", description = "Best project", amount = (decimal?)null } } }, u.EvaluatorB), 403);
        Expect(await Post($"/api/submissions/{submission}/winner",
            new { rewards = new[] { new { type = "Certificate", description = "Best project", amount = (decimal?)null } } }, u.EvaluatorA), 200);
    }

    [Fact]
    public async Task Copies_are_checked_within_the_college_only()
    {
        var u = await SetUp();
        var a1 = await CreateOpenChallenge(u.RepA);
        var a2 = await CreateOpenChallenge(u.EvaluatorA);
        await CreateOpenChallenge(u.RepB);
        await CreateOpenChallenge(u.Lead, Body(b => b["collegeId"] = u.CollegeC));

        // A new challenge of college A is compared with college A's open challenges only (D65).
        var id = await CreateOpenChallenge(u.RepA);
        var sent = Api.TextAi.QualityCalls.Last();
        Assert.Equal(u.Id, sent.OrganizationId);
        Assert.Equal(new[] { a1, a2 }.Order(), sent.OpenChallengeIds!.Order());

        // Moved to college B by the lead, it is compared with college B's.
        Expect(await Put($"/api/challenges/{id}", Body(b => b["collegeId"] = u.CollegeB), u.Lead), 200);
        Assert.Single(Api.TextAi.QualityCalls.Last().OpenChallengeIds!);
        Assert.DoesNotContain(id, Api.TextAi.QualityCalls.Last().OpenChallengeIds!);

        // The same text: a copy of the moved challenge in college B blocks, in college A it does not.
        Api.TextAi.Quality = t => t.OpenChallengeIds!.Contains(id)
            ? new(0.1, "low_effort", ["This challenge is nearly identical to another open challenge of your organization."])
            : new(0.95, "ok", []);
        Assert.Equal("Blocked", (await PostChallenge(u.RepB))["status"].GetString());
        Assert.Equal("Open", (await PostChallenge(u.RepA))["status"].GetString());
    }

    // ---------- the college's evaluators ----------

    [Fact]
    public async Task College_representatives_manage_their_colleges_evaluators()
    {
        var u = await SetUp();
        var admin = await Admin();

        var added = await Post($"/api/organizations/{u.Id}/evaluators", new { email = "new.a@uni.test", password = Password, name = "New A" }, u.RepA);
        Expect(added, 201);
        Assert.Equal(u.CollegeA, added["college"].GetProperty("id").GetInt32());
        Expect(await Post($"/api/organizations/{u.Id}/evaluators", new { email = "x@uni.test", password = Password, name = "X", collegeId = u.CollegeB }, u.RepA), 403, "their own college's evaluators");

        var idA = added["id"].GetInt32();
        Expect(await Put($"/api/organizations/{u.Id}/evaluators/{idA}", new { name = "Renamed A" }, u.RepA), 200);
        Expect(await Put($"/api/organizations/{u.Id}/evaluators/{idA}", new { name = "Not yours" }, u.RepB), 403);
        Expect(await Put($"/api/organizations/{u.Id}/evaluators/{idA}/active", new { isActive = false }, u.RepB), 403);
        Expect(await Put($"/api/organizations/{u.Id}/evaluators/{idA}/active", new { isActive = false }, u.RepA), 200);
        Expect(await LoginRaw("new.a@uni.test", Password), 403);

        // Admins name the college; it must be one of the university's.
        Expect(await Post($"/api/organizations/{u.Id}/evaluators", new { email = "y@uni.test", password = Password, name = "Y" }, admin), 400, "Choose the evaluator's college");
        var other = await CreatePartnerUniversity();
        Expect(await Post($"/api/organizations/{u.Id}/evaluators", new { email = "y@uni.test", password = Password, name = "Y", collegeId = await CreateCollege(other.Id) }, admin), 404, "College not found");
        Expect(await Post($"/api/organizations/{u.Id}/evaluators", new { email = "y@uni.test", password = Password, name = "Y", collegeId = u.CollegeB }, admin), 201);

        var detail = await Get($"/api/organizations/{u.Id}", u.Lead);
        Assert.Equal(4, detail["evaluators"].GetArrayLength());
    }

    [Fact]
    public async Task The_lead_manages_a_colleges_evaluators_only_while_it_has_no_representative()
    {
        var u = await SetUp();

        // College C has no representative: the lead manages its evaluators.
        Expect(await Post($"/api/organizations/{u.Id}/evaluators", new { email = "c1@uni.test", password = Password, name = "C One" }, u.Lead), 400, "Choose the evaluator's college");
        var inC = await Post($"/api/organizations/{u.Id}/evaluators", new { email = "c1@uni.test", password = Password, name = "C One", collegeId = u.CollegeC }, u.Lead);
        Expect(inC, 201);
        Expect(await Put($"/api/organizations/{u.Id}/evaluators/{inC["id"].GetInt32()}", new { name = "C Prime" }, u.Lead), 200);

        // College A has one: the lead cannot.
        Expect(await Post($"/api/organizations/{u.Id}/evaluators", new { email = "a2@uni.test", password = Password, name = "A Two", collegeId = u.CollegeA }, u.Lead), 403, "has its own representatives");
        var evaluatorA = await EvaluatorId(u.Id, u.EvaluatorA.Email);
        Expect(await Put($"/api/organizations/{u.Id}/evaluators/{evaluatorA}", new { name = "By lead" }, u.Lead), 403);
        Expect(await Put($"/api/organizations/{u.Id}/evaluators/{evaluatorA}/active", new { isActive = false }, u.Lead), 403);

        // Once college A's only representative is disabled, the lead takes over.
        var repA = (await Get($"/api/organizations/{u.Id}", u.Lead))["representatives"].EnumerateArray()
            .First(r => r.GetProperty("email").GetString() == u.RepA.Email).GetProperty("id").GetInt32();
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{repA}/active", new { isActive = false }, u.Lead), 200);
        var renamed = await Put($"/api/organizations/{u.Id}/evaluators/{evaluatorA}", new { name = "By lead" }, u.Lead);
        Expect(renamed, 200);
        Assert.Equal("By lead", renamed["name"].GetString());
        Expect(await Post($"/api/organizations/{u.Id}/evaluators", new { email = "a2@uni.test", password = Password, name = "A Two", collegeId = u.CollegeA }, u.Lead), 201);
    }
}
