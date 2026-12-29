using System.Text.Json;
using backend.Ai;
using backend.Challenges;
using backend.Models;
using backend.Students;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.Tests;

/// <summary>A student's profile, skills and setup walkthrough, and the shared list of skills (D12, D35, D102).</summary>
public class StudentProfileTests(ApiFactory api) : ApiTest(api)
{
    private const string Profile = "/api/students/me/profile", Mine = "/api/students/me/skills",
        Suggestions = "/api/students/me/skill-suggestions", Finish = "/api/students/me/setup/finish";

    private FakeTextAi Ai => Api.TextAi;

    private Task StartList() => SkillSeeder.SeedAsync(Api.Services, NullLogger.Instance);

    private static string[] Names(JsonElement list) => list.EnumerateArray().Select(x => x.GetProperty("name").GetString()!).ToArray();
    private static string[] Texts(JsonElement list) => list.EnumerateArray().Select(x => x.GetString()!).ToArray();

    private Task<Answer> SetSkills(Session student, params string[] skills) => Put(Mine, new { skills }, student);

    private async Task<Session> Student(string? major = null, string? category = null)
    {
        var (university, domain) = await CreatePartnerUniversity();
        int? majorId = null;
        if (major is not null)
        {
            await using var db = Api.CreateDb();
            var categoryId = category is null ? null : (int?)await db.Categories.Where(c => c.Name == category).Select(c => c.Id).SingleAsync();
            majorId = (await Post($"/api/colleges/{await CreateCollege(university)}/majors", new { name = major, categoryId }, await Admin()))["id"].GetInt32();
        }
        return await RegisterStudent(university, domain, majorId: majorId);
    }

    // ---------- the shared list ----------

    [Fact]
    public async Task The_list_starts_with_skills_of_every_field_and_a_restart_adds_only_what_is_missing()
    {
        Assert.Equal(CategorySeeder.Defaults.Order(), SkillCatalog.ByField.Keys.Order()); // no field without skills
        Assert.All(SkillCatalog.ByField.Values, names => Assert.InRange(names.Length, 8, 20));
        Assert.All(SkillCatalog.All, name => Assert.Equal(SkillText.Clean(name), name));

        // A challenge had one of them already, written another way.
        var rep = await AddRepresentative(await CreateCompany());
        await CreateOpenChallenge(rep, ChallengeBody(skills: ["DATA analysis", "Falconry"]));
        await StartList();
        await using var db = Api.CreateDb();
        Assert.Equal(SkillCatalog.All.Count + 1, await db.Skills.CountAsync());
        Assert.Equal("DATA analysis", (await db.Skills.SingleAsync(s => s.Name.ToLower() == "data analysis")).Name);

        await StartList();
        Assert.Equal(SkillCatalog.All.Count + 1, await db.Skills.CountAsync());
        Assert.Equal(["Econometrics", "Economic analysis"],
            Names((await Get("/api/skills?search=ECONO", rep)).Json));
        Assert.Equal(50, (await Get("/api/skills", rep)).Json.GetArrayLength());
    }

    [Fact]
    public async Task A_student_gets_a_challenges_new_skill_once_the_challenge_has_opened()
    {
        await StartList();
        var student = await Student();
        var rep = await AddRepresentative(await CreateCompany());
        async Task<string[]> Found(Session who) => Names((await Get("/api/skills?search=falconry", who)).Json);

        Ai.GoDown(); // the challenge waits for an Admin
        var id = (await PostChallenge(rep, ChallengeBody(skills: ["Falconry"])))["id"].GetGuid();
        Assert.Equal(["Falconry"], await Found(rep));
        Assert.Empty(await Found(student));
        Expect(await SetSkills(student, "Falconry"), 400, "“Falconry” is not in the list of skills.");

        await using var db = Api.CreateDb();
        await db.Challenges.Where(c => c.Id == id).ExecuteUpdateAsync(c => c.SetProperty(x => x.Status, ChallengeStatus.Open));
        Assert.Equal(["Falconry"], await Found(student));
        Expect(await SetSkills(student, "falconry"), 200);
        await db.Challenges.Where(c => c.Id == id).ExecuteUpdateAsync(c => c.SetProperty(x => x.Status, ChallengeStatus.Closed));
        Assert.Equal(["Falconry"], await Found(student));

        // Blocked afterwards: it leaves the list, but the student who has it keeps it.
        await db.Challenges.Where(c => c.Id == id).ExecuteUpdateAsync(c => c.SetProperty(x => x.Status, ChallengeStatus.Blocked));
        Assert.Empty(await Found(student));
        Assert.Equal(["Falconry", "Python"], Texts((await SetSkills(student, "Falconry", "Python"))["skills"]));
    }

    [Fact]
    public async Task The_filter_offers_only_skills_that_open_challenges_ask_for_which_the_viewer_may_see()
    {
        await StartList();
        var student = await Student();
        var (other, _) = await CreatePartnerUniversity();
        var rep = await AddRepresentative(await CreateCompany());
        await CreateOpenChallenge(rep, ChallengeBody(skills: ["Python", "Falconry"]));
        await CreateOpenChallenge(rep, ChallengeBody(visibility: "University", targetUniversityId: other, skills: ["Pharmacology"]));
        var closed = await CreateOpenChallenge(rep, ChallengeBody(skills: ["Java"]));
        Expect(await Post($"/api/challenges/{closed}/close", null, rep), 200);

        Assert.Equal(["Falconry", "Python"], Names((await Get("/api/skills?inUse=true", student)).Json));
        Assert.Equal(["Python"], Names((await Get("/api/skills?inUse=true&search=pyth", student)).Json));
        Expect(await Get("/api/skills"), 401);
    }

    // ---------- the student's skills ----------

    [Fact]
    public async Task A_student_picks_skills_from_the_list_and_cannot_add_new_ones_to_it()
    {
        await StartList();
        var student = await Student();

        var saved = await SetSkills(student, " python ", "Data  Analysis", "PYTHON", "", "Teamwork");
        Expect(saved, 200);
        Assert.Equal(["Data analysis", "Python", "Teamwork"], Texts(saved["skills"])); // as the list writes them
        Expect(await SetSkills(student, "Python", "Time travel"), 400, "“Time travel” is not in the list of skills.");
        Assert.Equal(["Data analysis", "Python", "Teamwork"], Texts((await Get(Profile, student))["skills"])); // nothing changed

        Assert.Equal(["Java", "Python"], Texts((await SetSkills(student, "Python", "Java"))["skills"]));
        Expect(await SetSkills(student, [.. SkillCatalog.All.Take(20)]), 200);
        Expect(await SetSkills(student, [.. SkillCatalog.All.Take(21)]), 400);
        Expect(await Put(Mine, new { }, student), 400);
        Assert.Empty(Texts((await SetSkills(student))["skills"]));

        await using var db = Api.CreateDb();
        Assert.Equal(SkillCatalog.All.Count, await db.Skills.CountAsync());
        Assert.Equal(0, await db.StudentSkills.CountAsync());
    }

    [Fact]
    public async Task Skills_saved_at_the_same_moment_end_as_one_of_the_lists()
    {
        await StartList();
        var student = await Student();
        string[][] lists = [["Python", "Java"], ["Python", "Teamwork"], ["Git"], ["Java", "Git", "Python"]];

        var answers = await Task.WhenAll(lists.Concat(lists).Select(list => Task.Run(() => SetSkills(student, list))));

        Assert.All(answers, a => Expect(a, 200));
        var now = Texts((await Get(Profile, student))["skills"]);
        Assert.Contains(lists, list => list.Order().SequenceEqual(now));
    }

    [Fact]
    public async Task Nobody_else_sees_the_skills()
    {
        await StartList();
        var (university, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(university, domain);
        var friend = await RegisterStudent(university, domain);
        Expect(await SetSkills(student, "Volunteering"), 200);

        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var evaluator = await AddEvaluator(company, rep);
        var lead = await AddRepresentative(university, isLead: true);
        var challenge = await CreateOpenChallenge(rep);
        var team = await CreateTeam(student, challenge, friend);
        var solution = await Submit(student, challenge, team);
        await EndByDeadline(challenge);

        foreach (var (url, who) in new[]
                 {
                     ($"/api/universities/{university}/students", lead), ($"/api/teams/{team}", friend), ($"/api/challenges/{challenge}/submissions", rep),
                     ($"/api/challenges/{challenge}/submissions", evaluator), ($"/api/submissions/{solution}", evaluator), ("/api/auth/me", student),
                 })
        {
            var answer = await Get(url, who);
            Expect(answer, 200);
            Assert.DoesNotContain("Volunteering", answer.Json.GetRawText());
        }
        foreach (var who in new[] { rep, evaluator, lead, await Admin() })
            Expect(await Get(Profile, who), 403);
        Expect(await SetSkills(rep, "Python"), 403);
        Expect(await Get(Profile), 401);
    }

    // ---------- profile, suggestions, walkthrough ----------

    [Fact]
    public async Task The_walkthrough_from_the_first_sign_in_to_the_end()
    {
        await StartList();
        var (university, domain) = await CreatePartnerUniversity("North University");
        var college = await CreateCollege(university, "Engineering");
        var major = (await Post($"/api/colleges/{college}/majors", new { name = "Networks" }, await Admin()))["id"].GetInt32();
        var email = $"new@{domain}";
        Expect(await Post("/api/auth/register", new { email, password = Password, fullName = "Lina Haddad", organizationId = university, emailProof = ProofOf(email) }), 201);

        var first = await LoginRaw(email, Password);
        Assert.True(first["firstSignIn"].GetBoolean());
        Assert.False((await LoginRaw(email, Password))["firstSignIn"].GetBoolean());
        Assert.False((await Post("/api/auth/refresh", new { refreshToken = first["refreshToken"].GetString() }))["firstSignIn"].GetBoolean());

        var student = await Login(email, Password);
        var profile = await Get(Profile, student);
        Assert.Equal(("Lina Haddad", email, "North University"), (profile["name"].GetString(), profile["email"].GetString(), profile["university"].GetProperty("name").GetString()));
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null, true, false),
            (profile["major"].ValueKind, profile["college"].ValueKind, profile["mayChooseMajor"].GetBoolean(), profile["setupCompleted"].GetBoolean()));

        Expect(await Put("/api/students/me/major", new { majorId = major }, student), 200);
        Expect(await Post(Finish, null, student), 400, "Choose at least one skill first.");
        Expect(await SetSkills(student, "Computer networks"), 200);
        var done = await Post(Finish, null, student);
        Expect(done, 200);
        Assert.True(done["setupCompleted"].GetBoolean());
        Assert.Equal(("Networks", "Engineering", false),
            (done["major"].GetProperty("name").GetString(), done["college"].GetProperty("name").GetString(), done["mayChooseMajor"].GetBoolean()));
        Assert.True((await Get("/api/auth/me", student))["profileSetupCompleted"].GetBoolean());

        // Taking the skills away later does not bring the walkthrough back.
        Expect(await SetSkills(student), 200);
        Assert.True((await Get(Profile, student))["setupCompleted"].GetBoolean());
        Expect(await Post(Finish, null, await AddRepresentative(await CreateCompany())), 403);
    }

    [Fact]
    public async Task Suggestions_start_with_what_open_challenges_of_the_field_ask_for()
    {
        await StartList();
        var student = await Student("Pharmacy", "Pharmacy");
        var rep = await AddRepresentative(await CreateCompany());
        Assert.Equal(SkillCatalog.ByField["Pharmacy"], Texts((await Get(Suggestions, student)).Json)); // no challenge yet

        Ai.Classify = _ => new ClassifyResult([new("Pharmacy", 0.9)], false);
        await CreateOpenChallenge(rep, ChallengeBody(skills: ["Statistics", "Falconry"]));
        await CreateOpenChallenge(rep, ChallengeBody(skills: ["Statistics", "Pharmacology"]));
        Ai.Classify = _ => new ClassifyResult([new("Law", 0.9)], false);
        await CreateOpenChallenge(rep, ChallengeBody(skills: ["Mediation", "Contract drafting"]));

        var suggested = Texts((await Get(Suggestions, student)).Json);
        Assert.Equal(["Statistics", "Falconry", "Pharmacology", "Clinical pharmacy"], suggested[..4]);
        Assert.Equal(11, suggested.Length); // two from challenges, and the nine of the field once each
        Assert.DoesNotContain("Mediation", suggested);

        Expect(await SetSkills(student, "Statistics", "Clinical pharmacy"), 200);
        Assert.Equal(["Falconry", "Pharmacology", "Drug interactions"], Texts((await Get(Suggestions, student)).Json)[..3]);
        Expect(await Get(Suggestions, rep), 403);
    }

    [Fact]
    public async Task Without_a_major_every_open_challenge_counts_and_at_most_twelve_are_suggested()
    {
        await StartList();
        var student = await Student();
        Assert.Equal(SkillCatalog.General[..12], Texts((await Get(Suggestions, student)).Json));

        var rep = await AddRepresentative(await CreateCompany());
        await CreateOpenChallenge(rep, ChallengeBody(skills: [.. SkillCatalog.ByField["Law"], "Zoology", "Wood carving", "Weaving"]));
        var suggested = Texts((await Get(Suggestions, student)).Json);
        Assert.Equal(12, suggested.Length);
        Assert.All(suggested, name => Assert.Contains(name, (string[])[.. SkillCatalog.ByField["Law"], "Zoology", "Wood carving", "Weaving"]));
    }

    [Fact]
    public async Task The_recommendations_send_the_students_skills_to_the_text_ai()
    {
        await StartList();
        var student = await Student("Pharmacy", "Pharmacy");
        await CreateOpenChallenge(await AddRepresentative(await CreateCompany()));
        Expect(await Get("/api/challenges/recommended", student), 200);
        Assert.Empty(Ai.RecommendCalls.Last().Skills);

        Expect(await SetSkills(student, "Pharmacology", "Teamwork"), 200);
        Expect(await Get("/api/challenges/recommended", student), 200);
        Assert.Equal(["Pharmacology", "Teamwork"], Ai.RecommendCalls.Last().Skills.Order());
    }
}
