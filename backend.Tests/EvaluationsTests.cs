using System.Text.Json;
using backend.Tests.Infrastructure;

namespace backend.Tests;

/// <summary>
/// Evaluators (D63), reviewing and scoring (D48), rejecting and selecting the winner (D19, D20, D49), rewards and
/// Admin reward changes (D50, D52), and job offers (D21, D51).
/// </summary>
public class EvaluationsTests(ApiFactory api) : ApiTest(api)
{
    /// <summary>A company challenge with two submitted teams: A (two members) and B (one member).</summary>
    private record Contest(int CompanyId, Session Rep, Session Evaluator, Guid ChallengeId,
        Session LeaderA, Session MemberA, Session LeaderB, int SubmissionA, int SubmissionB);

    private async Task<Contest> SetUp(bool ended = true)
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var evaluator = await AddEvaluator(company, rep);
        var challengeId = await CreateOpenChallenge(evaluator); // evaluators post too
        var (uniId, domain) = await CreatePartnerUniversity();
        var leaderA = await RegisterStudent(uniId, domain, "Lina Haddad");
        var memberA = await RegisterStudent(uniId, domain, "Omar Saleh");
        var leaderB = await RegisterStudent(uniId, domain, "Sara Khalil");
        var submissionA = await Submit(leaderA, challengeId, await CreateTeam(leaderA, challengeId, memberA));
        var submissionB = await Submit(leaderB, challengeId, await CreateTeam(leaderB, challengeId));
        if (ended)
            await EndByDeadline(challengeId);
        return new Contest(company, rep, evaluator, challengeId, leaderA, memberA, leaderB, submissionA, submissionB);
    }

    private static object Score(int score, string worked = "Clear structure and working demo.", string improve = "Add tests and error handling.") =>
        new { score, whatWorkedWell = worked, whatToImprove = improve };

    private async Task<int> Evaluate(Session evaluator, int submissionId, int score = 80)
    {
        Expect(await Post($"/api/submissions/{submissionId}/review", null, evaluator), 200);
        var answer = await Post($"/api/submissions/{submissionId}/evaluations", Score(score), evaluator);
        Expect(answer, 201);
        return answer["id"].GetInt32();
    }

    private static object Rewards(params object[] rewards) => new { rewards };
    private static object Cash(decimal amount, string description = "Cash prize") => new { type = "Cash", description, amount };
    private static object Certificate(string description = "Certificate of achievement") => new { type = "Certificate", description, amount = (decimal?)null };

    // ---------- evaluator accounts (D63) ----------

    [Fact]
    public async Task Admins_company_representatives_and_a_universitys_lead_manage_evaluators()
    {
        var admin = await Admin();
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);

        var added = await Post($"/api/organizations/{company}/evaluators",
            new { email = "  Eval.One@Company.test ", password = Password, name = "  Eval   One " }, rep);
        Expect(added, 201);
        Assert.Equal("eval.one@company.test", added["email"].GetString());
        Assert.Equal("Eval One", added["name"].GetString());
        Assert.True(added["isActive"].GetBoolean());
        var evaluatorId = added["id"].GetInt32();
        var evaluator = await Login("eval.one@company.test", Password);
        Assert.Equal("Evaluator", evaluator.Role);

        await AddEvaluator(company, admin, "eval.two@company.test");
        Expect(await Post($"/api/organizations/{company}/evaluators", new { email = "eval.two@company.test", password = Password, name = "Again" }, rep), 409, "already registered");
        Expect(await Post($"/api/organizations/{company}/evaluators", new { email = "x@company.test", password = Password, name = " " }, rep), 400);
        Expect(await Post($"/api/organizations/{company}/evaluators", new { email = "y@company.test", password = "short", name = "Short" }, rep), 400);
        Expect(await Post("/api/organizations/99999/evaluators", new { email = "z@company.test", password = Password, name = "Nobody" }, admin), 404);

        // The organization detail lists them.
        var detail = await Get($"/api/organizations/{company}", rep);
        Expect(detail, 200);
        Assert.Equal(["Eval One", "Evaluator eval.two@company.test"],
            detail["evaluators"].EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToArray());

        // Other organizations' representatives and evaluators themselves cannot.
        var outsider = await AddRepresentative(await CreateCompany());
        Expect(await Post($"/api/organizations/{company}/evaluators", new { email = "o@company.test", password = Password, name = "O" }, outsider), 404);
        Expect(await Put($"/api/organizations/{company}/evaluators/{evaluatorId}/active", new { isActive = false }, outsider), 404);
        Expect(await Post($"/api/organizations/{company}/evaluators", new { email = "e@company.test", password = Password, name = "E" }, evaluator), 403);
        Expect(await Post($"/api/organizations/{company}/evaluators", new { email = "f@company.test", password = Password, name = "F", collegeId = 1 }, rep), 400, "company's evaluators have no college");

        // Renaming (D64).
        var renamed = await Put($"/api/organizations/{company}/evaluators/{evaluatorId}", new { name = " Eval  Prime " }, rep);
        Expect(renamed, 200);
        Assert.Equal("Eval Prime", renamed["name"].GetString());
        Expect(await Put($"/api/organizations/{company}/evaluators/{evaluatorId}", new { name = " " }, rep), 400);
        Expect(await Put($"/api/organizations/{company}/evaluators/{evaluatorId}", new { name = "X" }, outsider), 404);
        Expect(await Put($"/api/organizations/{company}/evaluators/99999", new { name = "X" }, admin), 404);
        Expect(await Put($"/api/organizations/{company}/evaluators/{evaluatorId}", new { name = "By Admin" }, admin), 200);
    }

    [Fact]
    public async Task Disabling_an_evaluator_takes_effect_at_once()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var evaluator = await AddEvaluator(company, rep);
        var id = (await Get($"/api/organizations/{company}", rep))["evaluators"][0].GetProperty("id").GetInt32();

        var disabled = await Put($"/api/organizations/{company}/evaluators/{id}/active", new { isActive = false }, rep);
        Expect(disabled, 200);
        Assert.False(disabled["isActive"].GetBoolean());
        Expect(await Get("/api/auth/me", evaluator), 401);
        Expect(await LoginRaw(evaluator.Email, Password), 403, "disabled");

        Expect(await Put($"/api/organizations/{company}/evaluators/{id}/active", new { isActive = true }, await Admin()), 200);
        await Login(evaluator.Email, Password);

        var otherCompany = await CreateCompany();
        Expect(await Put($"/api/organizations/{otherCompany}/evaluators/{id}/active", new { isActive = false }, await Admin()), 404, "Evaluator not found");
    }

    // ---------- review and evaluations (D48) ----------

    [Fact]
    public async Task Review_starts_after_the_deadline_or_once_the_challenge_is_closed()
    {
        var c = await SetUp(ended: false);
        Expect(await Post($"/api/submissions/{c.SubmissionA}/review", null, c.Evaluator), 409, "after the deadline");

        // Only evaluators of the posting organization review.
        var otherEvaluator = await AddEvaluator(await CreateCompany());
        Expect(await Post($"/api/submissions/{c.SubmissionA}/review", null, otherEvaluator), 403, "evaluators of the posting organization");
        Expect(await Post($"/api/submissions/{c.SubmissionA}/review", null, c.Rep), 403);
        Expect(await Post("/api/submissions/99999/review", null, c.Evaluator), 404);

        Expect(await Post($"/api/challenges/{c.ChallengeId}/close", null, c.Rep), 200);
        Expect(await Post($"/api/submissions/{c.SubmissionA}/evaluations", Score(70), c.Evaluator), 409, "Start the review");
        var started = await Post($"/api/submissions/{c.SubmissionA}/review", null, c.Evaluator);
        Expect(started, 200);
        Assert.Equal("UnderReview", started["status"].GetString());
        Expect(await Post($"/api/submissions/{c.SubmissionA}/review", null, c.Evaluator), 409, "Only a submitted submission");

        // The team can no longer change its link once the review started.
        Expect(await Put($"/api/submissions/{c.SubmissionA}", new { solutionUrl = "https://example.com/v2" }, c.LeaderA), 409);
    }

    [Fact]
    public async Task Evaluators_score_once_each_and_only_the_organization_sees_scores()
    {
        var c = await SetUp();
        var second = await AddEvaluator(c.CompanyId);
        Expect(await Post($"/api/submissions/{c.SubmissionA}/review", null, c.Evaluator), 200);

        Expect(await Post($"/api/submissions/{c.SubmissionA}/evaluations", Score(101), c.Evaluator), 400);
        Expect(await Post($"/api/submissions/{c.SubmissionA}/evaluations", Score(-1), c.Evaluator), 400);
        Expect(await Post($"/api/submissions/{c.SubmissionA}/evaluations", new { score = 50, whatWorkedWell = "Good." }, c.Evaluator), 400);

        var first = await Post($"/api/submissions/{c.SubmissionA}/evaluations", Score(80), c.Evaluator);
        Expect(first, 201);
        Assert.Equal(80, first["score"].GetInt32());
        Expect(await Post($"/api/submissions/{c.SubmissionA}/evaluations", Score(90), c.Evaluator), 409, "already evaluated");
        Expect(await Post($"/api/submissions/{c.SubmissionA}/evaluations", Score(60), second), 201);

        // The author changes their own evaluation; others cannot.
        var evaluationId = first["id"].GetInt32();
        var changed = await Put($"/api/evaluations/{evaluationId}", Score(85, improve: "Add input validation."), c.Evaluator);
        Expect(changed, 200);
        Assert.Equal(85, changed["score"].GetInt32());
        Assert.NotEqual(JsonValueKind.Null, changed["updatedAt"].ValueKind);
        Expect(await Put($"/api/evaluations/{evaluationId}", Score(10), second), 403, "who wrote it");
        Expect(await Put("/api/evaluations/99999", Score(10), c.Evaluator), 404);

        // Scores: the organization and Admins.
        var list = await Get($"/api/submissions/{c.SubmissionA}/evaluations", c.Rep);
        Expect(list, 200);
        Assert.Equal([85, 60], list.Json.EnumerateArray().Select(e => e.GetProperty("score").GetInt32()).ToArray());
        Expect(await Get($"/api/submissions/{c.SubmissionA}/evaluations", await Admin()), 200);
        Expect(await Get($"/api/submissions/{c.SubmissionA}/evaluations", await AddRepresentative(await CreateCompany())), 404);
        Expect(await Get($"/api/submissions/{c.SubmissionA}/evaluations", c.LeaderA), 403);

        var asOrganization = await Get($"/api/submissions/{c.SubmissionA}", c.Rep);
        Assert.Equal("Evaluated", asOrganization["status"].GetString());
        Assert.Equal(2, asOrganization["review"].GetProperty("evaluationCount").GetInt32());
        Assert.Equal(72.5, asOrganization["review"].GetProperty("averageScore").GetDouble(), 3);
        var asStudent = await Get($"/api/submissions/{c.SubmissionA}", c.MemberA);
        Expect(asStudent, 200);
        Assert.Equal(JsonValueKind.Null, asStudent["review"].ValueKind);
        Expect(await Get($"/api/submissions/{c.SubmissionA}", c.LeaderB), 404);

        // The team sees no feedback before the result.
        var feedback = await Get($"/api/submissions/{c.SubmissionA}/feedback", c.MemberA);
        Expect(feedback, 200);
        Assert.False(feedback["available"].GetBoolean());
        Assert.Empty(feedback["feedback"].EnumerateArray());
        Expect(await Get($"/api/submissions/{c.SubmissionA}/feedback", c.LeaderB), 404);
    }

    // ---------- rejecting and the winner (D19, D20, D49) ----------

    [Fact]
    public async Task Rejecting_an_invalid_submission()
    {
        var c = await SetUp();
        var rejected = await Post($"/api/submissions/{c.SubmissionB}/reject", new { feedback = "The link is empty." }, c.Evaluator);
        Expect(rejected, 200);
        Assert.Equal("Rejected", rejected["status"].GetString());
        Assert.False(rejected["countsAsParticipation"].GetBoolean());
        Expect(await Post($"/api/submissions/{c.SubmissionB}/reject", new { feedback = "Again" }, c.Evaluator), 409, "already has its result");
        Expect(await Post($"/api/submissions/{c.SubmissionB}/review", null, c.Evaluator), 409);

        var updated = await Put($"/api/submissions/{c.SubmissionB}/rejection-feedback", new { feedback = "The repository is private." }, c.Evaluator);
        Expect(updated, 200);
        Assert.Equal("The repository is private.", updated["rejectionFeedback"].GetString());
        Expect(await Put($"/api/submissions/{c.SubmissionA}/rejection-feedback", new { feedback = "x" }, c.Evaluator), 409, "Only a rejected submission");

        var feedback = await Get($"/api/submissions/{c.SubmissionB}/feedback", c.LeaderB);
        Assert.True(feedback["available"].GetBoolean());
        Assert.Equal("The repository is private.", feedback["rejectionFeedback"].GetString());
    }

    [Fact]
    public async Task Selecting_the_winner_needs_rewards_and_every_other_submission_decided()
    {
        var c = await SetUp();
        await Evaluate(c.Evaluator, c.SubmissionA, 90);

        Expect(await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(), c.Evaluator), 400);
        Expect(await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(new { type = "Cash", description = "Money", amount = (decimal?)null }), c.Evaluator), 400, "Reward 1: A cash reward needs an amount above zero");
        Expect(await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(Cash(100), new { type = "Certificate", description = "Paper", amount = 5m }), c.Evaluator), 400, "Reward 2: A Certificate reward has no amount");
        Expect(await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(new { type = "Prize", description = " ", amount = (decimal?)null }), c.Evaluator), 400);
        Expect(await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(Cash(100)), c.Evaluator), 409, $"Still waiting: {c.SubmissionB}");
        Expect(await Post($"/api/submissions/{c.SubmissionB}/winner", Rewards(Cash(100)), c.Evaluator), 409, "Only an evaluated submission");
        Expect(await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(Cash(100)), await AddEvaluator(await CreateCompany())), 403);
        Expect(await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(Cash(100)), c.Rep), 403);
    }

    [Fact]
    public async Task The_winner_gets_rewards_the_others_are_not_selected_and_the_challenge_closes()
    {
        var c = await SetUp();
        var (uniId, domain) = await CreatePartnerUniversity();
        var late = await RegisterStudent(uniId, domain);
        var evaluationA = await Evaluate(c.Evaluator, c.SubmissionA, 90);
        await Evaluate(c.Evaluator, c.SubmissionB, 70);

        var won = await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(Cash(500.5m), Certificate()), c.Evaluator);
        Expect(won, 200);
        Assert.Equal("Winner", won["winner"].GetProperty("status").GetString());
        Assert.Equal(1, won["notSelectedCount"].GetInt32());
        Assert.Equal("Closed", won["challengeStatus"].GetString()); // ended by its deadline, now closed
        var rewards = won["winner"].GetProperty("rewards");
        Assert.Equal(["Cash", "Certificate"], rewards.EnumerateArray().Select(r => r.GetProperty("type").GetString()!).ToArray());
        Assert.Equal(500.5m, rewards[0].GetProperty("amount").GetDecimal());

        Expect(await Post($"/api/submissions/{c.SubmissionB}/winner", Rewards(Cash(1)), c.Evaluator), 409, "already has a winner");
        Expect(await Put($"/api/evaluations/{evaluationA}", Score(10), c.Evaluator), 409, "already has its result");

        // Both teams' results count as participation on their profiles (D49).
        var mine = await Get("/api/submissions/mine", c.LeaderB);
        Expect(mine, 200);
        var b = Assert.Single(mine.Json.EnumerateArray());
        Assert.Equal("NotSelected", b.GetProperty("status").GetString());
        Assert.True(b.GetProperty("countsAsParticipation").GetBoolean());
        Assert.Equal(JsonValueKind.Null, b.GetProperty("review").ValueKind);

        // Feedback texts only, no scores.
        var feedback = await Get($"/api/submissions/{c.SubmissionA}/feedback", c.MemberA);
        Assert.True(feedback["available"].GetBoolean());
        var item = Assert.Single(feedback["feedback"].EnumerateArray());
        Assert.Equal("Clear structure and working demo.", item.GetProperty("whatWorkedWell").GetString());
        Assert.False(item.TryGetProperty("score", out _));

        // The ended challenge stays reachable for the teams that submitted, not for other students (D40).
        Expect(await Get($"/api/challenges/{c.ChallengeId}", c.MemberA), 200);
        Expect(await Get($"/api/challenges/{c.ChallengeId}", late), 404);
        Assert.Empty((await Get("/api/challenges", c.MemberA))["items"].EnumerateArray());
    }

    [Fact]
    public async Task A_closed_challenge_gets_its_winner_and_rejected_ones_stay_rejected()
    {
        var c = await SetUp(ended: false);
        Expect(await Post($"/api/challenges/{c.ChallengeId}/close", null, c.Rep), 200);
        await Evaluate(c.Evaluator, c.SubmissionA);
        Expect(await Post($"/api/submissions/{c.SubmissionB}/reject", new { feedback = (string?)null }, c.Evaluator), 200);

        var won = await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(Certificate()), c.Evaluator);
        Expect(won, 200);
        Assert.Equal(0, won["notSelectedCount"].GetInt32());
        Assert.Equal("Closed", won["challengeStatus"].GetString());
        var b = await Get($"/api/submissions/{c.SubmissionB}", c.Rep);
        Assert.Equal("Rejected", b["status"].GetString());

        var all = await Get($"/api/challenges/{c.ChallengeId}/submissions?status=Winner", c.Rep);
        Expect(all, 200);
        Assert.Equal(c.SubmissionA, Assert.Single(all.Json.EnumerateArray()).GetProperty("id").GetInt32());
        var completed = await Get($"/api/challenges/{c.ChallengeId}", c.Rep);
        Assert.NotEqual(JsonValueKind.Null, completed["completedByTeamId"].ValueKind);
    }

    // ---------- rewards (D52) ----------

    [Fact]
    public async Task Admins_change_and_delete_rewards()
    {
        var c = await SetUp();
        await Evaluate(c.Evaluator, c.SubmissionA);
        await Evaluate(c.Evaluator, c.SubmissionB);
        var won = await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(Cash(100), Certificate()), c.Evaluator);
        var rewardId = won["winner"].GetProperty("rewards")[0].GetProperty("id").GetInt32();
        var admin = await Admin();

        Expect(await Put($"/api/rewards/{rewardId}", Cash(250, "Corrected amount"), c.Rep), 403);
        Expect(await Put($"/api/rewards/{rewardId}", new { type = "Cash", description = "No amount", amount = (decimal?)null }, admin), 400, "needs an amount");
        Expect(await Put($"/api/rewards/{rewardId}", new { type = "Internship", description = " ", amount = (decimal?)null }, admin), 400);
        Expect(await Put("/api/rewards/99999", Cash(1), admin), 404);

        var changed = await Put($"/api/rewards/{rewardId}", Cash(250, "Corrected amount"), admin);
        Expect(changed, 200);
        Assert.Equal(250m, changed["amount"].GetDecimal());
        Assert.NotEqual(JsonValueKind.Null, changed["updatedAt"].ValueKind);

        // An attached offer stays with its recipients when its reward is deleted.
        var offer = await Post("/api/job-offers", new { title = "Junior developer", recipientEmails = new[] { c.LeaderA.Email }, submissionId = c.SubmissionA, rewardId }, c.Rep);
        Expect(offer, 201);
        Expect(await Delete($"/api/rewards/{rewardId}", c.Rep), 403);
        Expect(await Delete($"/api/rewards/{rewardId}", admin), 204);
        Expect(await Delete($"/api/rewards/{rewardId}", admin), 404);
        var kept = await Get($"/api/job-offers/{offer["id"].GetInt32()}", c.Rep);
        Expect(kept, 200);
        Assert.Equal(JsonValueKind.Null, kept["win"].ValueKind);
        var remaining = await Get($"/api/submissions/{c.SubmissionA}", c.MemberA);
        Assert.Equal("Certificate", Assert.Single(remaining["rewards"].EnumerateArray()).GetProperty("type").GetString());
    }

    // ---------- job offers (D21, D51) ----------

    [Fact]
    public async Task Companies_send_offers_attached_to_a_win_or_on_their_own()
    {
        var c = await SetUp();
        await Evaluate(c.Evaluator, c.SubmissionA);
        await Evaluate(c.Evaluator, c.SubmissionB);
        var won = await Post($"/api/submissions/{c.SubmissionA}/winner", Rewards(Internship()), c.Evaluator);
        var rewardId = won["winner"].GetProperty("rewards")[0].GetProperty("id").GetInt32();

        Expect(await Post("/api/job-offers", new { title = "Dev", recipientEmails = new[] { c.LeaderA.Email }, submissionId = c.SubmissionA, rewardId = (int?)null }, c.Rep), 400, "give both");
        Expect(await Post("/api/job-offers", new { title = "Dev", recipientEmails = new[] { c.LeaderA.Email }, submissionId = c.SubmissionB, rewardId }, c.Rep), 400, "does not belong");
        Expect(await Post("/api/job-offers", new { title = "Dev", recipientEmails = new[] { c.LeaderB.Email }, submissionId = c.SubmissionA, rewardId }, c.Rep), 400, "Not in the team");
        Expect(await Post("/api/job-offers", new { title = "Dev", recipientEmails = new[] { "ghost@nowhere.test" } }, c.Rep), 404, "ghost@nowhere.test");
        Expect(await Post("/api/job-offers", new { title = " ", recipientEmails = new[] { c.LeaderA.Email } }, c.Rep), 400);
        Expect(await Post("/api/job-offers", new { title = "Dev", recipientEmails = Array.Empty<string>() }, c.Rep), 400);

        // Another company cannot attach an offer to this win; universities do not send offers.
        var otherRep = await AddRepresentative(await CreateCompany());
        Expect(await Post("/api/job-offers", new { title = "Dev", recipientEmails = new[] { c.LeaderA.Email }, submissionId = c.SubmissionA, rewardId }, otherRep), 400, "your company's challenges");
        var (uniId, _) = await CreatePartnerUniversity();
        Expect(await Post("/api/job-offers", new { title = "TA", recipientEmails = new[] { c.LeaderA.Email } }, await AddEvaluator(uniId, collegeId: await CreateCollege(uniId))), 403);
        Expect(await Post("/api/job-offers", new { title = "Dev", recipientEmails = new[] { c.LeaderA.Email } }, c.LeaderA), 403);

        // Attached to the win, to the whole team (an evaluator may send); on its own, to anyone.
        var attached = await Post("/api/job-offers", new
        {
            title = "Junior developer",
            recipientEmails = new[] { c.LeaderA.Email, c.MemberA.Email.ToUpperInvariant(), c.LeaderA.Email },
            submissionId = c.SubmissionA,
            rewardId
        }, c.Evaluator);
        Expect(attached, 201);
        Assert.Equal(2, attached["recipients"].GetArrayLength());
        Assert.Equal(c.ChallengeId, attached["win"].GetProperty("challengeId").GetGuid());
        Assert.Equal(c.Evaluator.Email, attached["sentByEmail"].GetString());
        var standalone = await Post("/api/job-offers", new { title = "Intern", recipientEmails = new[] { c.LeaderB.Email } }, c.Rep);
        Expect(standalone, 201);
        Assert.Equal(JsonValueKind.Null, standalone["win"].ValueKind);

        Assert.Equal(2, (await Get("/api/job-offers", c.Rep)).Json.GetArrayLength());
        Assert.Empty((await Get("/api/job-offers", otherRep)).Json.EnumerateArray());
        Assert.Equal(2, (await Get("/api/job-offers", await Admin())).Json.GetArrayLength());
        Expect(await Get($"/api/job-offers/{attached["id"].GetInt32()}", otherRep), 404);
    }

    [Fact]
    public async Task Students_answer_offers_once_and_representatives_withdraw_the_rest()
    {
        var c = await SetUp();
        var offer = await Post("/api/job-offers", new { title = "Junior developer", recipientEmails = new[] { c.LeaderA.Email, c.MemberA.Email, c.LeaderB.Email } }, c.Evaluator);
        Expect(offer, 201);
        var id = offer["id"].GetInt32();

        var received = await Get("/api/job-offers/received", c.LeaderA);
        Expect(received, 200);
        var mine = Assert.Single(received.Json.EnumerateArray());
        Assert.Equal("Pending", mine.GetProperty("status").GetString());
        Assert.False(mine.TryGetProperty("recipients", out _)); // not the other recipients

        var accepted = await Put($"/api/job-offers/{id}/response", new { accept = true }, c.LeaderA);
        Expect(accepted, 200);
        Assert.Equal("Accepted", accepted["status"].GetString());
        Expect(await Put($"/api/job-offers/{id}/response", new { accept = false }, c.LeaderA), 409);
        Expect(await Put($"/api/job-offers/{id}/response", new { accept = false }, c.MemberA), 200);
        var (uniId, domain) = await CreatePartnerUniversity();
        Expect(await Put($"/api/job-offers/{id}/response", new { accept = true }, await RegisterStudent(uniId, domain)), 404);
        Expect(await Put($"/api/job-offers/{id}/response", new { }, c.LeaderB), 400);

        // Evaluators cannot withdraw, even their own offer; representatives and Admins can.
        Expect(await Post($"/api/job-offers/{id}/withdraw", null, c.Evaluator), 403, "representatives and Admins");
        Expect(await Post($"/api/job-offers/{id}/withdraw", null, await AddRepresentative(await CreateCompany())), 404);
        var withdrawn = await Post($"/api/job-offers/{id}/withdraw", null, c.Rep);
        Expect(withdrawn, 200);
        var statuses = withdrawn["recipients"].EnumerateArray()
            .ToDictionary(r => r.GetProperty("email").GetString()!, r => r.GetProperty("status").GetString());
        Assert.Equal("Accepted", statuses[c.LeaderA.Email]);
        Assert.Equal("Declined", statuses[c.MemberA.Email]);
        Assert.Equal("Withdrawn", statuses[c.LeaderB.Email]);
        Expect(await Put($"/api/job-offers/{id}/response", new { accept = true }, c.LeaderB), 409);
        Expect(await Post($"/api/job-offers/{id}/withdraw", null, await Admin()), 409, "nothing to withdraw");
    }

    private static object Internship(string description = "Three-month internship") => new { type = "Internship", description, amount = (decimal?)null };
}
