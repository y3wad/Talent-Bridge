using System.Text.Json;
using backend.Models;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>The numbers of the home pages (D105): each role its own, and only what it may see.</summary>
public class StatisticsTests(ApiFactory api) : ApiTest(api)
{
    private const string Url = "/api/statistics";

    /// <summary>Counted now, not the answer kept from up to a minute ago. The part of the own role.</summary>
    private async Task<JsonElement> Numbers(Session who)
    {
        Api.ForgetKept();
        var answer = await Get(Url, who);
        Expect(answer, 200);
        var parts = answer.Json.EnumerateObject().Where(p => p.Name != "countedAt" && p.Value.ValueKind != JsonValueKind.Null).ToList();
        return Assert.Single(parts, p => p.Name == who.Role.ToLowerInvariant()).Value; // nothing of another role
    }

    /// <summary>Compares the numbers by name: "openChallenges 1, teams 0".</summary>
    private static void Same(string expected, JsonElement numbers) =>
        Assert.Equal(expected, string.Join(", ", numbers.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Number).Select(p => $"{p.Name} {p.Value}")));

    [Fact]
    public async Task Only_a_signed_in_account_gets_numbers() => Expect(await Get(Url), 401);

    [Fact]
    public async Task A_companys_work_from_the_open_challenge_to_the_accepted_offer()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var evaluator = await AddEvaluator(company, rep);
        var (uni, domain) = await CreatePartnerUniversity();
        var lina = await RegisterStudent(uni, domain);
        var omar = await RegisterStudent(uni, domain);

        Same("openChallenges 0, teams 0, waitingSubmissions 0, wins 0, invitations 0, jobOffers 0", await Numbers(lina));
        Same("openChallenges 0, decidedChallenges 0, submissions 0, toEvaluate 0", await Numbers(rep));

        // Another company's challenge counts for students, never for this company.
        await CreateOpenChallenge(await AddRepresentative(await CreateCompany()));
        var challenge = await CreateOpenChallenge(rep);
        var teamA = await CreateTeam(lina, challenge);
        Expect(await Post($"/api/teams/{teamA}/invitations", new { email = omar.Email }, lina), 201);
        Same("openChallenges 2, teams 1, waitingSubmissions 0, wins 0, invitations 0, jobOffers 0", await Numbers(lina));
        Same("openChallenges 2, teams 0, waitingSubmissions 0, wins 0, invitations 1, jobOffers 0", await Numbers(omar));

        // Before the deadline nothing can be scored.
        var first = await Submit(lina, challenge, teamA);
        var second = await Submit(omar, challenge, await CreateTeam(omar, challenge));
        Same("openChallenges 2, teams 1, waitingSubmissions 1, wins 0, invitations 0, jobOffers 0", await Numbers(lina));
        Same("openChallenges 1, decidedChallenges 0, submissions 2, toEvaluate 0", await Numbers(rep));
        Same("toEvaluate 0, evaluated 0, withoutResult 0", await Numbers(evaluator));

        await EndByDeadline(challenge);
        Same("openChallenges 0, decidedChallenges 0, submissions 2, toEvaluate 2", await Numbers(rep));
        Same("toEvaluate 2, evaluated 0, withoutResult 1", await Numbers(evaluator));

        foreach (var id in new[] { first, second })
        {
            Expect(await Post($"/api/submissions/{id}/review", null, evaluator), 200);
            Expect(await Post($"/api/submissions/{id}/evaluations", new { score = 80, whatWorkedWell = "Works", whatToImprove = "Tests" }, evaluator), 201);
        }
        Same("toEvaluate 0, evaluated 2, withoutResult 1", await Numbers(evaluator));
        Expect(await Post($"/api/submissions/{first}/winner", new { rewards = new[] { new { type = "Certificate", description = "Certificate", amount = (decimal?)null } } }, evaluator), 200);
        Same("toEvaluate 0, evaluated 2, withoutResult 0", await Numbers(evaluator));
        Same("openChallenges 0, decidedChallenges 1, submissions 2, toEvaluate 0", await Numbers(rep));
        Same("openChallenges 1, teams 1, waitingSubmissions 0, wins 1, invitations 0, jobOffers 0", await Numbers(lina));
        Same("openChallenges 1, teams 1, waitingSubmissions 0, wins 0, invitations 0, jobOffers 0", await Numbers(omar));

        // One offer to two students, and one that is taken back.
        var offer = (await Post("/api/job-offers", new { title = "Engineer", recipientEmails = new[] { lina.Email, omar.Email } }, rep))["id"].GetInt32();
        var other = (await Post("/api/job-offers", new { title = "Analyst", recipientEmails = new[] { omar.Email } }, evaluator))["id"].GetInt32();
        Expect(await Post($"/api/job-offers/{other}/withdraw", null, rep), 200);
        Assert.Equal(1, (await Numbers(lina)).GetProperty("jobOffers").GetInt32());
        Expect(await Put($"/api/job-offers/{offer}/response", new { accept = true }, lina), 200);
        Assert.Equal(0, (await Numbers(lina)).GetProperty("jobOffers").GetInt32());
        var numbers = await Numbers(rep);
        Same("sent 2, accepted 1", numbers.GetProperty("jobOffers"));
        Assert.Equal(JsonValueKind.Null, numbers.GetProperty("university").ValueKind);
    }

    [Fact]
    public async Task A_college_counts_only_what_is_its_own_and_the_lead_everything()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var lead = await AddRepresentative(uni, isLead: true);
        var a = await CreateCollege(uni, "Engineering");
        var b = await CreateCollege(uni, "Business");
        var (repA, repB) = (await AddRepresentative(uni, collegeId: a), await AddRepresentative(uni, collegeId: b));
        var evaluatorA = await AddEvaluator(uni, repA);
        async Task<int> Major(int college, string name) => (await Post($"/api/colleges/{college}/majors", new { name }, lead))["id"].GetInt32();
        var (software, finance) = (await Major(a, "Software"), await Major(b, "Finance"));
        var lina = await RegisterStudent(uni, domain, majorId: software);
        await RegisterStudent(uni, domain, majorId: finance);
        await RegisterStudent(uni, domain); // no major yet: only the lead counts this student

        var ofA = await CreateOpenChallenge(repA);
        await CreateOpenChallenge(repB);
        var team = await CreateTeam(lina, ofA);
        Expect(await Post($"/api/teams/{team}/representation", null, lina), 200);
        Expect(await Post($"/api/universities/{uni}/major-transfers", new { studentEmail = lina.Email, toMajorId = finance }, repA), 201);

        foreach (var (who, open, people) in new[]
        {
            (lead, 2, "students 3, teamRequests 1, majorTransfers 1, collaborations 0"),
            (repA, 1, "students 1, teamRequests 1, majorTransfers 0, collaborations 0"), // it asked for the transfer, the other college decides
            (repB, 1, "students 1, teamRequests 0, majorTransfers 1, collaborations 0"),
        })
        {
            var numbers = await Numbers(who);
            Assert.Equal(open, numbers.GetProperty("openChallenges").GetInt32());
            Same(people, numbers.GetProperty("university"));
            Assert.Equal(JsonValueKind.Null, numbers.GetProperty("jobOffers").ValueKind);
        }

        await Submit(lina, ofA, team);
        await EndByDeadline(ofA);
        Same("students 3, teamRequests 0, majorTransfers 1, collaborations 0", (await Numbers(lead)).GetProperty("university")); // too late for an answer
        Same("toEvaluate 1, evaluated 0, withoutResult 1", await Numbers(evaluatorA));
        Same("toEvaluate 0, evaluated 0, withoutResult 0", await Numbers(await AddEvaluator(uni, repB)));
        Assert.Equal(1, (await Numbers(lead)).GetProperty("toEvaluate").GetInt32());
        Assert.Equal(0, (await Numbers(repB)).GetProperty("submissions").GetInt32());
    }

    [Fact]
    public async Task An_admin_sees_what_waits_the_totals_and_twelve_weeks()
    {
        var admin = await Admin();
        var rep = await AddRepresentative(await CreateCompany());
        var (uni, domain) = await CreatePartnerUniversity();
        var students = new[] { await RegisterStudent(uni, domain), await RegisterStudent(uni, domain), await RegisterStudent(uni, domain), await RegisterStudent(uni, domain) };
        var challenge = await CreateOpenChallenge(rep);
        await Submit(students[0], challenge, await CreateTeam(students[0], challenge));
        Api.TextAi.GoDown();
        Expect(await PostChallenge(rep), 201); // waits for a review
        Expect(await Post("/api/support/threads", new { subject = "Help", body = "Please" }, rep), 201);
        var taken = (await Post("/api/support/threads", new { subject = "More", body = "Please" }, rep))["thread"].GetProperty("id").GetInt32();
        Expect(await Put($"/api/support/threads/{taken}/assign", new { adminId = (await Get("/api/admin/staff", admin)).Json[0].GetProperty("id").GetInt32() }, admin), 200);

        // The week starts on Sunday, and the first of the twelve is 77 days before the current one.
        var today = DateTime.UtcNow.Date;
        var sunday = today.AddDays(-(int)today.DayOfWeek);
        await using (var db = Api.CreateDb())
        {
            async Task Registered(Session student, DateTime at) =>
                Assert.Equal(1, await db.Accounts.Where(x => x.Email == student.Email).ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedAt, at)));
            await Registered(students[1], sunday.AddSeconds(-1));   // the last moment of last week
            await Registered(students[2], sunday.AddDays(-77));     // the first moment of the first week
            await Registered(students[3], sunday.AddDays(-77).AddSeconds(-1)); // too long ago
            await db.StudentVerifications.AddAsync(StudentVerification.ApplyWithProof("card@other.test", "Card Holder", uni, null, "hash", "proof.jpg"));
            await db.SaveChangesAsync();
        }

        var numbers = await Numbers(admin);
        Same("idApplications 1, challenges 1, supportThreads 1, collaborations 0", numbers.GetProperty("waiting"));
        Same("students 4, universities 1, companies 1, challenges 2, submissions 1", numbers.GetProperty("totals"));
        var weeks = numbers.GetProperty("weeks").EnumerateArray().ToList();
        Assert.Equal(Enumerable.Range(0, 12).Select(w => sunday.AddDays(-77 + 7 * w).ToString("yyyy-MM-dd")), weeks.Select(w => w.GetProperty("start").GetString()));
        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1], weeks.Select(w => w.GetProperty("registrations").GetInt32()));
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], weeks.Select(w => w.GetProperty("submissions").GetInt32()));
    }

    [Fact]
    public async Task The_same_answer_is_kept_for_the_account_and_not_for_another()
    {
        var company = await CreateCompany();
        var (rep, other) = (await AddRepresentative(company), await AddRepresentative(await CreateCompany()));
        Api.ForgetKept();
        var first = await Get(Url, rep);
        await CreateOpenChallenge(rep);

        Assert.Equal(first.Text, (await Get(Url, rep)).Text);
        Assert.Equal(0, (await Get(Url, other))["representative"].GetProperty("openChallenges").GetInt32());
        Assert.Equal(1, (await Numbers(rep)).GetProperty("openChallenges").GetInt32());
    }
}
