using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using backend.Auth;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace backend.Tests;

/// <summary>
/// Who may call what (D125). The table below is the whole API: a new endpoint, or a changed rule, fails here until it is
/// written down on purpose. The other tests call every endpoint without a token, with each wrong role, and with the right
/// role from another organization, college or team.
/// </summary>
public class AccessRulesTests(ApiFactory api) : ApiTest(api)
{
    private const string Everybody = "Student, Representative, Evaluator, Admin";

    /// <summary>"anyone" needs no token; "limited" also has a rate limit per address.</summary>
    private const string Rules = """
        GET api/account/pictures | signed in
        DELETE api/account/pictures/{kind} | signed in
        PUT api/account/pictures/{kind} | signed in
        GET api/admin/accounts | Admin
        DELETE api/admin/accounts/{email} | Admin
        POST api/admin/accounts/{email}/2fa/reset | Admin
        POST api/admin/accounts/{email}/archive | Admin
        POST api/admin/accounts/{email}/disable | Admin
        POST api/admin/accounts/{email}/enable | Admin
        GET api/admin/accounts/{email}/pictures | Admin
        DELETE api/admin/accounts/{email}/pictures/{kind} | Admin
        POST api/admin/accounts/{email}/restore | Admin
        GET api/admin/staff | Admin
        POST api/admin/staff | Admin
        PUT api/admin/staff/{id} | Admin
        POST api/ai/index-sync | Admin
        GET api/auth/2fa | signed in
        POST api/auth/2fa/confirm | signed in or two-factor token
        POST api/auth/2fa/disable | signed in
        POST api/auth/2fa/recovery-codes | signed in
        POST api/auth/2fa/reset | two-factor token
        POST api/auth/2fa/reset/cancel | anyone, limited
        POST api/auth/2fa/reset/confirm | anyone, limited
        POST api/auth/2fa/setup | signed in or two-factor token
        POST api/auth/2fa/suggestion/dismiss | signed in
        POST api/auth/2fa/verify | two-factor token
        POST api/auth/email-code | anyone, limited
        POST api/auth/email-code/confirm | anyone, limited
        POST api/auth/login | anyone, limited
        POST api/auth/logout | anyone
        GET api/auth/me | signed in
        POST api/auth/password | signed in
        POST api/auth/password-reset | anyone, limited
        POST api/auth/password-reset/confirm | anyone, limited
        POST api/auth/refresh | anyone, limited
        POST api/auth/register | anyone, limited
        GET api/categories | signed in
        POST api/categories | Admin
        PUT api/categories/{id} | Admin
        GET api/challenges | signed in
        POST api/challenges | Representative, Evaluator
        GET api/challenges/{challengeId}/submissions | Representative, Evaluator, Admin
        POST api/challenges/{challengeId}/submissions | Student
        POST api/challenges/{challengeId}/teams | Student
        GET api/challenges/{id} | signed in
        PUT api/challenges/{id} | Representative, Evaluator, Admin
        PUT api/challenges/{id}/categories | Representative, Evaluator, Admin
        POST api/challenges/{id}/close | Representative, Evaluator, Admin
        GET api/challenges/{id}/collaboration | Representative, Admin
        POST api/challenges/{id}/collaboration/accept | Representative, Admin
        POST api/challenges/{id}/collaboration/decline | Representative, Admin
        PUT api/challenges/{id}/manual-review | Admin
        POST api/challenges/{id}/unblock | Admin
        POST api/challenges/{id}/withdraw | Representative, Evaluator, Admin
        GET api/challenges/recommended | Student
        GET api/collaborations | Representative, Admin
        POST api/colleges/{collegeId}/majors | Representative, Admin
        DELETE api/colleges/{collegeId}/majors/{majorId} | Representative, Admin
        PUT api/colleges/{collegeId}/majors/{majorId} | Representative, Admin
        PUT api/evaluations/{evaluationId} | Evaluator
        GET api/invitations | Student
        POST api/invitations/{id}/accept | Student
        POST api/invitations/{id}/decline | Student
        GET api/job-offers | Representative, Evaluator, Admin
        POST api/job-offers | Representative, Evaluator
        GET api/job-offers/{id} | Representative, Evaluator, Admin
        PUT api/job-offers/{id}/response | Student
        POST api/job-offers/{id}/withdraw | Representative, Evaluator, Admin
        GET api/job-offers/received | Student
        GET api/notifications | Student, Representative, Evaluator
        POST api/notifications/{id}/read | Student, Representative, Evaluator
        POST api/notifications/read | Student, Representative, Evaluator
        GET api/notifications/unread | Student, Representative, Evaluator
        GET api/organizations | Admin
        POST api/organizations | Admin
        GET api/organizations/{id} | Representative, Admin
        PUT api/organizations/{id} | Admin
        POST api/organizations/{id}/evaluators | Representative, Admin
        PUT api/organizations/{id}/evaluators/{evaluatorId} | Representative, Admin
        PUT api/organizations/{id}/evaluators/{evaluatorId}/active | Representative, Admin
        PUT api/organizations/{id}/lead | Admin
        POST api/organizations/{id}/representatives | Representative, Admin
        PUT api/organizations/{id}/representatives/{representativeId} | Representative, Admin
        PUT api/organizations/{id}/representatives/{representativeId}/active | Representative, Admin
        PUT api/organizations/{id}/representatives/{representativeId}/college | Representative, Admin
        GET api/pictures/{ticket} | signed in
        GET api/representation-requests | Representative
        DELETE api/rewards/{rewardId} | Admin
        PUT api/rewards/{rewardId} | Admin
        GET api/skills | signed in
        GET api/statistics | signed in
        PUT api/students/me/major | Student
        GET api/students/me/profile | Student
        POST api/students/me/setup/finish | Student
        GET api/students/me/skill-suggestions | Student
        PUT api/students/me/skills | Student
        GET api/submissions/{id} | signed in
        PUT api/submissions/{id} | Student
        GET api/submissions/{id}/evaluations | Representative, Evaluator, Admin
        POST api/submissions/{id}/evaluations | Evaluator
        GET api/submissions/{id}/feedback | Student
        POST api/submissions/{id}/reject | Evaluator
        PUT api/submissions/{id}/rejection-feedback | Evaluator
        POST api/submissions/{id}/review | Evaluator
        POST api/submissions/{id}/winner | Evaluator
        GET api/submissions/mine | Student
        GET api/support/threads | Representative, Admin
        POST api/support/threads | Representative, Admin
        GET api/support/threads/{id} | Representative, Admin
        PUT api/support/threads/{id}/assign | Admin
        PUT api/support/threads/{id}/close | Admin
        POST api/support/threads/{id}/messages | Representative, Admin
        PUT api/support/threads/{id}/reopen | Admin
        PUT api/support/threads/{id}/scope | Representative, Admin
        GET api/teams | Student
        GET api/teams/{id} | Student, Representative, Admin
        PUT api/teams/{id} | Student
        POST api/teams/{id}/invitations | Student
        DELETE api/teams/{id}/invitations/{invitationId} | Student
        POST api/teams/{id}/leave | Student
        DELETE api/teams/{id}/members/{email} | Student
        DELETE api/teams/{id}/representation | Student
        POST api/teams/{id}/representation | Student
        POST api/teams/{id}/representation/approve | Representative
        POST api/teams/{id}/representation/decline | Representative
        GET api/universities | anyone
        GET api/universities/{universityId}/colleges | anyone
        POST api/universities/{universityId}/colleges | Representative, Admin
        PUT api/universities/{universityId}/colleges/{collegeId} | Representative, Admin
        GET api/universities/{universityId}/major-transfers | Representative, Admin
        POST api/universities/{universityId}/major-transfers | Representative, Admin
        PUT api/universities/{universityId}/major-transfers/{id}/accept | Representative, Admin
        PUT api/universities/{universityId}/major-transfers/{id}/cancel | Representative, Admin
        PUT api/universities/{universityId}/major-transfers/{id}/decline | Representative, Admin
        GET api/universities/{universityId}/students | Representative, Admin
        PUT api/universities/{universityId}/students/{email}/major | Representative, Admin
        GET api/verifications | Admin
        POST api/verifications | anyone, limited
        GET api/verifications/{id} | Admin
        GET api/verifications/{id}/proof | Admin
        PUT api/verifications/{id}/review | Admin
        DELETE api/verifications/{id} | Admin
        GET health | anyone, limited
        HUB hubs/support | Representative, Admin
        HUB hubs/support/negotiate | Representative, Admin
        """;

    private sealed record Rule(string Method, string Path, string Who)
    {
        public bool Anonymous => Who.StartsWith("anyone");
        public bool WithToken => !Anonymous && !Who.Contains("two-factor token");
        public IEnumerable<string> Roles => (Who == "signed in" ? Everybody : Who).Split(", ");
        public override string ToString() => $"{Method} {Path}";
    }

    /// <summary>The rules as the running API applies them.</summary>
    private List<Rule> Actual() =>
    [
        .. from endpoint in Api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
           from method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["HUB"]
           let path = Regex.Replace(endpoint.RoutePattern.RawText!.TrimStart('/'), ":[a-z]+", "")
           where path.StartsWith("api/") || path.StartsWith("hubs/") || path == "health" // Swagger is there in development only
           select new Rule(method, path, Who(endpoint))
    ];

    private static string Who(RouteEndpoint endpoint)
    {
        var limited = endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>() is null ? "" : ", limited";
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            return "anyone" + limited;
        var rules = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
        if (rules.Count == 0)
            return "NO RULE";
        var roles = rules.Where(r => r.Roles is not null).Select(r => r.Roles!.Split(',').Select(role => role.Trim())).ToList();
        var schemes = rules.Select(r => r.AuthenticationSchemes).LastOrDefault(s => s is not null);
        return schemes is null
            ? roles.Count == 0 ? "signed in" : string.Join(", ", Everybody.Split(", ").Where(role => roles.All(r => r.Contains(role))))
            : schemes == TwoFactorTokens.Scheme ? "two-factor token" : "signed in or two-factor token";
    }

    [Fact]
    public void Every_endpoint_has_the_rule_that_is_written_here()
    {
        var actual = Actual().Select(r => $"{r.Method} {r.Path} | {r.Who}").Distinct().ToList();
        var expected = Rules.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        Assert.True(expected.ToHashSet().SetEquals(actual), $"New or changed:\n{string.Join('\n', actual.Except(expected))}\nNo longer there:\n{string.Join('\n', expected.Except(actual))}");
    }

    private static string Url(Rule rule, IReadOnlyDictionary<string, string>? values = null) => "/" + Regex.Replace(rule.Path, @"\{(\w+)\}", m =>
        values is not null && values.TryGetValue(m.Groups[1].Value, out var value) ? Uri.EscapeDataString(value)
        : m.Groups[1].Value switch { "kind" => "Photo", "email" => "nobody@uni.test", "ticket" => "x", "id" when Regex.IsMatch(rule.Path, "api/(challenges|teams)/") => Guid.Empty.ToString(), "challengeId" => Guid.Empty.ToString(), _ => "999999" });

    /// <summary>A body of the right kind, but empty.</summary>
    private static object? Nothing(Rule rule) => rule.Method == "GET" ? null
        : $"{rule}" is "PUT api/account/pictures/{kind}" ? new MultipartFormDataContent { { new StringContent(""), "x" } } : new { };

    [Fact]
    public async Task Without_a_token_only_the_open_endpoints_answer()
    {
        var wrong = new List<string>();
        foreach (var rule in Actual().Where(r => !r.Anonymous && r.Method != "HUB"))
            if (await Send(new HttpMethod(rule.Method), Url(rule), null, Nothing(rule)) is { Code: not 401 } answer)
                wrong.Add($"{rule}: {answer.Code}");
        Expect(await Post("/hubs/support/negotiate?negotiateVersion=1"), 401);

        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    [Fact]
    public async Task Another_role_is_refused_before_anything_is_looked_up()
    {
        var (university, domain) = await CreatePartnerUniversity();
        var company = await CreateCompany();
        Session[] all = [await RegisterStudent(university, domain), await AddRepresentative(company), await AddEvaluator(company), await Admin()];
        var wrong = new List<string>();
        foreach (var rule in Actual().Where(r => r.WithToken && r.Method != "HUB"))
            foreach (var caller in all.Where(s => !rule.Roles.Contains(s.Role)))
                if (await Send(new HttpMethod(rule.Method), Url(rule), caller, Nothing(rule)) is { Code: not 403 } answer)
                    wrong.Add($"{rule} as {caller.Role}: {answer.Code}");
        Expect(await Post("/hubs/support/negotiate?negotiateVersion=1", null, all[0]), 403);
        Expect(await Post("/hubs/support/negotiate?negotiateVersion=1", null, all[2]), 403);

        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    // ---------- the right role, but not theirs ----------

    /// <summary>Something that belongs to somebody, the endpoints about it, and people of the right roles who have nothing to do with it.</summary>
    private sealed record Belonging(string Paths, Dictionary<string, string> Values, params Session[] Outsiders);

    /// <summary>These may be used by everybody of the role: the challenge is public, and any student may form a team for it.</summary>
    private static readonly string[] Open = ["GET api/challenges/{id}", "POST api/challenges/{challengeId}/teams"];

    [Fact]
    public async Task The_right_role_from_elsewhere_reaches_nothing_and_changes_nothing()
    {
        // Two universities, the first with two colleges; two companies
        var admin = await Admin();
        var (u1, d1) = await CreatePartnerUniversity();
        var (u2, d2) = await CreatePartnerUniversity();
        var (c1, c2, c3) = (await CreateCollege(u1), await CreateCollege(u1), await CreateCollege(u2));
        var (m1, m2) = (await Major(c1), await Major(c2));
        var (lead, rep1, rep2) = (await AddRepresentative(u1, isLead: true), await AddRepresentative(u1, collegeId: c1), await AddRepresentative(u1, collegeId: c2));
        var (otherLead, otherRep) = (await AddRepresentative(u2, isLead: true), await AddRepresentative(u2, collegeId: c3));
        var (evaluator1, evaluator2, otherEvaluator) = (await AddEvaluator(u1, collegeId: c1), await AddEvaluator(u1, collegeId: c2), await AddEvaluator(u2, collegeId: c3));
        var (a, b) = (await CreateCompany(), await CreateCompany());
        var (repA, repB, evaluatorA, evaluatorB) = (await AddRepresentative(a), await AddRepresentative(b), await AddEvaluator(a), await AddEvaluator(b));
        var (leader, member, invited, classmate, stranger) = (await RegisterStudent(u1, d1, majorId: m1), await RegisterStudent(u1, d1, majorId: m1),
            await RegisterStudent(u1, d1, majorId: m1), await RegisterStudent(u1, d1, majorId: m1), await RegisterStudent(u2, d2));

        // A team that is still forming, with an open invitation and a request to its university
        var running = await CreateOpenChallenge(repA);
        var forming = await CreateTeam(leader, running, member);
        var invitation = (await Done(Post($"/api/teams/{forming}/invitations", new { email = invited.Email }, leader)))["id"].GetInt32();
        await Done(Post($"/api/teams/{forming}/representation", null, leader));
        // The company's request to the first university, which nobody has answered yet
        var asked = (await Done(PostChallenge(repA, ChallengeBody("Asked", "University", u1))))["id"].GetGuid();
        // A finished challenge of the company and one of the first college, each with a solution, a score, a reward
        var ofCompany = await Finished(repA, evaluatorA, leader, member);
        var ofCollege = await Finished(rep1, evaluator1, leader, member);
        var offer = (await Done(Post("/api/job-offers", new { title = "Developer", recipientEmails = new[] { leader.Email }, submissionId = ofCompany["submission"], rewardId = ofCompany["reward"] }, repA)))["id"].GetInt32();
        var transfer = (await Done(Post($"/api/universities/{u1}/major-transfers", new { studentEmail = member.Email, toMajorId = m2 }, rep1)))["id"].GetInt32();
        async Task<int> Thread(Session by) => (await Done(Post("/api/support/threads", new { subject = "Help", body = "Please help." }, by)))["thread"].GetProperty("id").GetInt32();
        var (threadA, thread1) = (await Thread(repA), await Thread(rep1));
        await using var db = Api.CreateDb();
        var note = await db.Notifications.Where(n => n.AccountEmail == leader.Email).Select(n => n.Id).FirstAsync();
        async Task<Dictionary<string, string>> PeopleOf(int organization, Session rep, Session evaluator) => new()
        {
            ["id"] = $"{organization}",
            ["representativeId"] = $"{await db.Representatives.Where(r => r.Email == rep.Email).Select(r => r.Id).SingleAsync()}",
            ["evaluatorId"] = $"{await db.Evaluators.Where(e => e.Email == evaluator.Email).Select(e => e.Id).SingleAsync()}",
        };
        static Dictionary<string, string> Id(object id) => new() { ["id"] = $"{id}" };
        static Dictionary<string, string> Submission(Dictionary<string, string> made) => new() { ["id"] = made["submission"], ["evaluationId"] = made["evaluation"] };

        Belonging[] belongings =
        [
            new("api/organizations/", await PeopleOf(a, repA, evaluatorA), repB, otherLead, lead),
            new("api/organizations/", await PeopleOf(u1, rep1, evaluator1), repB, otherLead, otherRep),
            new("api/universities/", new() { ["universityId"] = $"{u1}", ["collegeId"] = $"{c1}", ["email"] = leader.Email, ["id"] = $"{transfer}" }, repB, otherLead, otherRep),
            new("api/universities/{universityId}/(colleges/|students/)", new() { ["universityId"] = $"{u1}", ["collegeId"] = $"{c1}", ["email"] = leader.Email }, rep2),
            new("api/colleges/", new() { ["collegeId"] = $"{c1}", ["majorId"] = $"{m1}" }, repB, otherLead, otherRep, rep2),
            new("api/challenges/{(id|challengeId)}", new() { ["id"] = $"{running}", ["challengeId"] = $"{running}", ["team"] = $"{forming}" }, repB, otherLead, evaluatorB, otherEvaluator, stranger, classmate),
            new("api/challenges/{(id|challengeId)}", new() { ["id"] = ofCollege["challenge"], ["challengeId"] = ofCollege["challenge"], ["team"] = ofCollege["team"] }, repA, otherLead, rep2, evaluatorA, otherEvaluator, evaluator2, stranger, classmate),
            new("api/challenges/{(id|challengeId)}", new() { ["id"] = $"{asked}", ["challengeId"] = $"{asked}" }, repB, otherLead, otherRep, evaluatorB, otherEvaluator, stranger, classmate),
            new("api/challenges/{id}/(collaboration/|withdraw)", Id(asked), rep1, rep2), // of the university that was asked, but not its lead
            new("api/(submissions|evaluations)/{", Submission(ofCompany), repB, otherLead, lead, evaluatorB, otherEvaluator, stranger, classmate),
            new("api/(submissions|evaluations)/{", Submission(ofCollege), repA, otherLead, rep2, evaluatorA, otherEvaluator, evaluator2, stranger, classmate),
            new("api/job-offers/{", Id(offer), repB, lead, evaluatorB, evaluator1, stranger, classmate, member),
            new("api/support/threads/{", Id(threadA), repB, lead, otherRep),
            new("api/support/threads/{", Id(thread1), repA, otherLead, otherRep, rep2),
            new("api/teams/{", new() { ["id"] = $"{forming}", ["invitationId"] = $"{invitation}", ["email"] = member.Email }, stranger, classmate, repB, otherLead, otherRep, rep2),
            new("api/teams/{id}/(invitations|members|representation$)|^PUT api/teams/{", new() { ["id"] = $"{forming}", ["invitationId"] = $"{invitation}", ["email"] = leader.Email }, member), // in the team, but not its leader
            new("api/invitations/{", Id(invitation), stranger, classmate, leader, member),
            new("api/notifications/{", Id(note), member, repA, evaluatorA),
        ];

        var bodies = await ExampleBodies();
        var before = await Fingerprint(db);
        var (wrong, tried) = (new List<string>(), new HashSet<string>());
        foreach (var rule in Actual().Where(r => r.WithToken && r.Path.Contains('{') && !Open.Contains($"{r}")))
            foreach (var belonging in belongings.Where(x => Regex.IsMatch($"{rule}", x.Paths.StartsWith("api/") ? $"^[A-Z]+ {x.Paths.Replace("{", "\\{")}" : x.Paths.Replace("{", "\\{"))))
                foreach (var caller in belonging.Outsiders.Where(s => rule.Roles.Contains(s.Role)))
                {
                    tried.Add($"{rule}");
                    var body = bodies.TryGetValue($"{rule.Method} /{rule.Path}", out var example) ? Ours(example, belonging.Values, m2, c1, member.Email) : null;
                    if (await Send(new HttpMethod(rule.Method), Url(rule, belonging.Values), caller, body) is { Code: not (403 or 404) } answer)
                        wrong.Add($"{rule} as {caller.Email} ({caller.Role}): {answer}");
                }
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
        Assert.Equal(before, await Fingerprint(db));

        // Every address with an ID was tried, except those only Admins may use, the photos (PictureTests) and the open ones
        var untried = Actual().Where(r => r.WithToken && r.Path.Contains('{') && r.Who != "Admin").Select(r => $"{r}").Except(tried).Except(Open).Where(r => !r.Contains("pictures/")).ToList();
        Assert.True(untried.Count == 0, "Add who owns these: " + string.Join(", ", untried));

        async Task<int> Major(int college) => (await Done(Post($"/api/colleges/{college}/majors", new { name = Unique("Major ") }, admin)))["id"].GetInt32();

        async Task<Dictionary<string, string>> Finished(Session poster, Session evaluator, Session first, Session second)
        {
            var challenge = await CreateOpenChallenge(poster);
            var team = await CreateTeam(first, challenge, second);
            var submission = await Submit(first, challenge, team);
            await EndByDeadline(challenge);
            await Done(Post($"/api/submissions/{submission}/review", null, evaluator));
            var evaluation = (await Done(Post($"/api/submissions/{submission}/evaluations", new { score = 80, whatWorkedWell = "Clear.", whatToImprove = "Tests." }, evaluator)))["id"].GetInt32();
            var won = await Done(Post($"/api/submissions/{submission}/winner", new { rewards = new[] { new { type = "Cash", description = "First prize", amount = 100 } } }, evaluator));
            return new() { ["challenge"] = $"{challenge}", ["team"] = $"{team}", ["submission"] = $"{submission}", ["evaluation"] = $"{evaluation}", ["reward"] = $"{won["winner"].GetProperty("rewards")[0].GetProperty("id").GetInt32()}" };
        }
    }

    private static async Task<Answer> Done(Task<Answer> call)
    {
        var answer = await call;
        Assert.True(answer.Code is >= 200 and < 300, $"{answer}");
        return answer;
    }

    /// <summary>The examples of Swagger, which the API accepts (ApiDocsTests).</summary>
    private async Task<Dictionary<string, JsonObject>> ExampleBodies()
    {
        var document = await Api.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1").GetOpenApiDocumentAsync();
        return (from path in JsonNode.Parse(await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1))!["paths"]!.AsObject()
                from operation in path.Value!.AsObject()
                let example = operation.Value!["requestBody"]?["content"]?["application/json"]?["example"]
                where example is not null
                select (Name: $"{operation.Key.ToUpperInvariant()} {path.Key}", Body: example!.AsObject())).ToDictionary(x => x.Name, x => x.Body);
    }

    /// <summary>The example with things that exist, so that a missing one is not the reason for a refusal.</summary>
    private static JsonObject Ours(JsonObject example, Dictionary<string, string> values, int majorId, int collegeId, string student)
    {
        var body = example.DeepClone().AsObject();
        foreach (var name in body.Select(p => p.Key).ToList())
            body[name] = name switch
            {
                "majorId" or "toMajorId" => majorId,
                "collegeId" when body[name] is not null => collegeId,
                "teamId" => values.GetValueOrDefault("team", Guid.Empty.ToString()),
                "studentEmail" => student,
                "categoryId" => 1,
                _ => body[name]?.DeepClone(),
            };
        return body;
    }

    /// <summary>What is in every table, except the sessions.</summary>
    private static async Task<string> Fingerprint(backend.Data.AppDbContext db)
    {
        var tables = db.Model.GetEntityTypes().Select(t => t.GetTableName()!).Where(t => t != "RefreshTokens").Distinct().Order();
        var sql = string.Join(" UNION ALL ", tables.Select(t => $"SELECT '{t}: ' || count(*) || ' ' || coalesce(md5(string_agg(x::text, '|' ORDER BY x::text)), '') AS \"Value\" FROM \"{t}\" x"));
        // sorted: once deleted rows pile up, PostgreSQL reads the tables in parallel, and the lines come in another order
        return string.Join('\n', (await db.Database.SqlQueryRaw<string>(sql).ToListAsync()).Order());
    }
}
