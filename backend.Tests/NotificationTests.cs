using backend.Notifications;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace backend.Tests;

/// <summary>Notifications on the site (D104): who is told about what, reading them, deadlines, and deleting old ones.</summary>
public class NotificationTests(ApiFactory api) : ApiTest(api)
{
    private record Note(string Kind, string Title, string? Name, string? Target, bool Read, long Id);

    /// <summary>The account's notifications, the oldest first.</summary>
    private async Task<List<Note>> Notes(Session account)
    {
        var answer = await Get("/api/notifications?pageSize=50", account);
        Expect(answer, 200);
        return answer["items"].EnumerateArray().Select(n => new Note(n.GetProperty("kind").GetString()!, n.GetProperty("title").GetString()!,
            n.GetProperty("name").GetString(), n.GetProperty("targetId").GetString(), n.GetProperty("read").GetBoolean(), n.GetProperty("id").GetInt64())).Reverse().ToList();
    }

    private async Task<string[]> Kinds(Session account) => (await Notes(account)).Select(n => n.Kind).ToArray();

    private async Task<int> Unread(Session account)
    {
        var answer = await Get("/api/notifications/unread", account);
        Expect(answer, 200);
        return answer["unread"].GetInt32();
    }

    private async Task<T> InDb<T>(Func<NotificationUpkeep, Task<T>> action)
    {
        using var scope = Api.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<NotificationUpkeep>());
    }

    private Task<int> TellAboutDeadlines() => InDb(u => u.TellAboutDeadlinesAsync(CancellationToken.None));

    // ---------- teams ----------

    [Fact]
    public async Task Students_are_told_about_an_invitation_and_the_leader_about_the_answers()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var (university, domain) = await CreatePartnerUniversity();
        var (lina, omar, rami) = (await RegisterStudent(university, domain, "Lina Haddad"), await RegisterStudent(university, domain, "Omar Saleh"),
            await RegisterStudent(university, domain, "Rami Aziz"));
        var challenge = await CreateOpenChallenge(rep, ChallengeBody("Shorter queues"));
        var team = (await Post($"/api/challenges/{challenge}/teams", new { name = "North" }, lina))["id"].GetGuid();
        async Task<int> Invite(Session student)
        {
            var invitation = await Post($"/api/teams/{team}/invitations", new { email = student.Email }, lina);
            Expect(invitation, 201);
            return invitation["id"].GetInt32();
        }

        var (toOmar, toRami) = (await Invite(omar), await Invite(rami));
        Expect(await Post($"/api/teams/{team}/invitations", new { email = omar.Email }, lina), 409); // refused, so nobody is told again
        var note = Assert.Single(await Notes(omar));
        Assert.Equal(("TeamInvitation", "Shorter queues", "North", challenge.ToString(), false), (note.Kind, note.Title, note.Name, note.Target, note.Read));
        Assert.Empty(await Notes(lina));

        Expect(await Post($"/api/invitations/{toOmar}/accept", null, omar), 200);
        Expect(await Post($"/api/invitations/{toRami}/decline", null, rami), 200);
        Assert.Equal([("InvitationAccepted", "Omar Saleh"), ("InvitationDeclined", "Rami Aziz")], (await Notes(lina)).Select(n => (n.Kind, n.Name!)));
        Assert.All(await Notes(lina), n => Assert.Equal(("Shorter queues", team.ToString()), (n.Title, n.Target)));
        Assert.Empty(await Notes(rep));
    }

    [Fact]
    public async Task A_team_that_wants_to_represent_its_university_tells_those_who_decide_and_they_tell_the_team()
    {
        var (university, domain) = await CreatePartnerUniversity("North University");
        var (engineering, science) = (await CreateCollege(university, "Engineering"), await CreateCollege(university, "Science"));
        var lead = await AddRepresentative(university, isLead: true);
        var (engineer, scientist, gone) = (await AddRepresentative(university, collegeId: engineering), await AddRepresentative(university, collegeId: science),
            await AddRepresentative(university, collegeId: engineering));
        Expect(await Post($"/api/admin/accounts/{gone.Email}/disable", null, await Admin()), 200);
        var major = (await Post($"/api/colleges/{engineering}/majors", new { name = "Software" }, lead))["id"].GetInt32();
        var (lina, omar) = (await RegisterStudent(university, domain, majorId: major), await RegisterStudent(university, domain));
        var challenge = await CreateOpenChallenge(await AddRepresentative(await CreateCompany()), ChallengeBody("Shorter queues"));
        var team = await CreateTeam(lina, challenge, omar);

        Expect(await Post($"/api/teams/{team}/representation", null, lina), 200);
        foreach (var decides in new[] { lead, engineer })
        {
            var note = Assert.Single(await Notes(decides));
            Assert.Equal(("RepresentationRequested", "Shorter queues", team.ToString()), (note.Kind, note.Title, note.Target));
        }
        Assert.Empty(await Notes(scientist));
        await using (var db = Api.CreateDb())
            Assert.False(await db.Notifications.AnyAsync(n => n.AccountEmail == gone.Email));

        Expect(await Post($"/api/teams/{team}/representation/decline", null, engineer), 200);
        Expect(await Post($"/api/teams/{team}/representation", null, lina), 200);
        Expect(await Post($"/api/teams/{team}/representation/approve", null, lead), 200);
        foreach (var member in new[] { lina, omar })
            Assert.Equal([("RepresentationDeclined", "North University"), ("RepresentationApproved", "North University")],
                (await Notes(member)).Where(n => n.Kind.StartsWith("Representation")).Select(n => (n.Kind, n.Name!)));
    }

    // ---------- results and offers ----------

    [Fact]
    public async Task Every_member_is_told_the_result_and_the_evaluators_when_solutions_wait_for_them()
    {
        var company = await CreateCompany("Acme");
        var rep = await AddRepresentative(company);
        var (first, second) = (await AddEvaluator(company, rep), await AddEvaluator(company, rep));
        var challenge = await CreateOpenChallenge(first, ChallengeBody("Shorter queues"));
        var (university, domain) = await CreatePartnerUniversity();
        var students = new List<Session>();
        for (var i = 0; i < 5; i++)
            students.Add(await RegisterStudent(university, domain, $"Student {i}"));
        async Task<(Guid Team, int Submission)> Solve(Session leader, params Session[] members)
        {
            var team = await CreateTeam(leader, challenge, members);
            return (team, await Submit(leader, challenge, team));
        }
        var (winner, other, invalid) = (await Solve(students[0], students[1]), await Solve(students[2], students[3]), await Solve(students[4]));

        Assert.Empty(await Notes(second));
        Expect(await Post($"/api/challenges/{challenge}/close", null, first), 200); // closed before the deadline
        var waiting = Assert.Single(await Notes(second));
        Assert.Equal(("SolutionsToScore", "Shorter queues", challenge.ToString()), (waiting.Kind, waiting.Title, waiting.Target));
        Assert.Empty(await Notes(first)); // the one who closed it knows
        Assert.Empty(await Notes(rep));

        foreach (var submission in new[] { winner.Submission, other.Submission })
        {
            Expect(await Post($"/api/submissions/{submission}/review", null, first), 200);
            Expect(await Post($"/api/submissions/{submission}/evaluations", new { score = 80, whatWorkedWell = "Clear structure.", whatToImprove = "Add tests." }, first), 201);
        }
        Expect(await Post($"/api/submissions/{invalid.Submission}/reject", new { feedback = "The link does not open." }, first), 200);
        Expect(await Post($"/api/submissions/{winner.Submission}/winner", new { rewards = new[] { new { type = "Certificate", description = "Certificate" } } }, first), 200);

        async Task Told(string kind, Guid team, params Session[] members)
        {
            foreach (var member in members)
            {
                var note = Assert.Single(await Notes(member), n => n.Kind.StartsWith("Submission"));
                Assert.Equal((kind, "Shorter queues", team.ToString()), (note.Kind, note.Title, note.Target));
            }
        }
        await Told("SubmissionWon", winner.Team, students[0], students[1]);
        await Told("SubmissionNotSelected", other.Team, students[2], students[3]);
        await Told("SubmissionRejected", invalid.Team, students[4]);

        // An offer: to the students, the answers back to whoever sent it, a withdrawal only to those who have not answered.
        var offer = await Post("/api/job-offers", new { title = "Junior Developer", recipientEmails = new[] { students[0].Email, students[1].Email, students[2].Email } }, second);
        Expect(offer, 201);
        var id = offer["id"].GetInt32();
        Expect(await Put($"/api/job-offers/{id}/response", new { accept = true }, students[0]), 200);
        Expect(await Put($"/api/job-offers/{id}/response", new { accept = false }, students[1]), 200);
        Expect(await Put($"/api/job-offers/{id}/response", new { accept = false }, students[1]), 409);
        Expect(await Post($"/api/job-offers/{id}/withdraw", null, rep), 200);
        Assert.Equal([("JobOfferAccepted", "Junior Developer", "Student 0"), ("JobOfferDeclined", "Junior Developer", "Student 1")],
            (await Notes(second)).Skip(1).Select(n => (n.Kind, n.Title, n.Name!)));
        Assert.Empty(await Notes(rep));
        Assert.DoesNotContain("JobOfferWithdrawn", await Kinds(students[0]));
        Assert.Equal([("JobOffer", "Acme"), ("JobOfferWithdrawn", "Acme")], (await Notes(students[2])).TakeLast(2).Select(n => (n.Kind, n.Name!)));
    }

    // ---------- majors ----------

    [Fact]
    public async Task A_change_of_major_tells_the_receiving_college_and_the_student()
    {
        var (university, domain) = await CreatePartnerUniversity();
        var (engineering, science) = (await CreateCollege(university, "Engineering"), await CreateCollege(university, "Science"));
        var lead = await AddRepresentative(university, isLead: true);
        var (engineer, scientist) = (await AddRepresentative(university, collegeId: engineering), await AddRepresentative(university, collegeId: science));
        async Task<int> Major(int college, string name) => (await Post($"/api/colleges/{college}/majors", new { name }, lead))["id"].GetInt32();
        var (software, civil, chemistry) = (await Major(engineering, "Software"), await Major(engineering, "Civil"), await Major(science, "Chemistry"));
        var lina = await RegisterStudent(university, domain, "Lina Haddad", software);
        var transfers = $"/api/universities/{university}/major-transfers";

        async Task<int> Ask()
        {
            var asked = await Post(transfers, new { studentEmail = lina.Email, toMajorId = chemistry }, engineer);
            Expect(asked, 201);
            return asked["id"].GetInt32();
        }
        Expect(await Put($"{transfers}/{await Ask()}/decline", new { note = "Full" }, scientist), 200);
        Expect(await Put($"{transfers}/{await Ask()}/accept", null, scientist), 200);
        Expect(await Put($"/api/universities/{university}/students/{lina.Email}/major", new { majorId = civil }, lead), 200);

        foreach (var decides in new[] { lead, scientist })
            Assert.All(await Notes(decides), n => Assert.Equal(("MajorChangeRequested", "Chemistry", "Lina Haddad"), (n.Kind, n.Title, n.Name)));
        Assert.Equal((2, 2, 0), ((await Notes(lead)).Count, (await Notes(scientist)).Count, (await Notes(engineer)).Count));
        Assert.Equal([("MajorChangeDeclined", "Chemistry", "Science"), ("MajorChanged", "Chemistry", "Science"), ("MajorChanged", "Civil", "Engineering")],
            (await Notes(lina)).Select(n => (n.Kind, n.Title, n.Name!)));
    }

    // ---------- challenges ----------

    [Fact]
    public async Task Whoever_posted_a_challenge_is_told_when_an_Admin_opens_or_blocks_it()
    {
        var company = await CreateCompany();
        var (rep, colleague) = (await AddRepresentative(company), await AddRepresentative(company));
        var evaluator = await AddEvaluator(company, rep);
        var admin = await Admin();
        Api.TextAi.GoDown(); // so new challenges wait for an Admin
        async Task<Guid> Waiting(Session poster, string title)
        {
            var posted = await PostChallenge(poster, ChallengeBody(title));
            Assert.Equal("PendingReview", posted["status"].GetString());
            return posted["id"].GetGuid();
        }

        var first = await Waiting(rep, "First");
        Assert.Empty(await Notes(rep)); // the page said it when they posted
        Expect(await Put($"/api/challenges/{first}/manual-review", new { approve = false, reasons = "Asks for personal data." }, admin), 200);
        Expect(await Post($"/api/challenges/{first}/unblock", null, admin), 200);
        var second = await Waiting(evaluator, "Second");
        Expect(await Put($"/api/challenges/{second}", ChallengeBody("Second, better"), admin), 200); // an Admin's edit opens it
        Expect(await Put($"/api/challenges/{second}", ChallengeBody("Second, best"), admin), 200); // it was open already

        Assert.Equal([("ChallengeBlocked", "First", first.ToString()), ("ChallengeOpened", "First", first.ToString())],
            (await Notes(rep)).Select(n => (n.Kind, n.Title, n.Target!)));
        Assert.Equal([("ChallengeOpened", "Second, better")], (await Notes(evaluator)).Select(n => (n.Kind, n.Title)));
        Assert.Empty(await Notes(colleague));

        // The poster's account is disabled: the representatives are told instead.
        var third = await Waiting(evaluator, "Third");
        Expect(await Post($"/api/admin/accounts/{evaluator.Email}/disable", null, admin), 200);
        Expect(await Put($"/api/challenges/{third}/manual-review", new { approve = true }, admin), 200);
        Assert.Equal("Third", (await Notes(colleague)).Single().Title);
        Assert.Equal("Third", (await Notes(rep)).Last().Title);
    }

    [Fact]
    public async Task Evaluators_are_told_once_when_a_deadline_has_passed_with_solutions()
    {
        var (university, domain) = await CreatePartnerUniversity();
        var (engineering, science) = (await CreateCollege(university), await CreateCollege(university));
        var lead = await AddRepresentative(university, isLead: true);
        var (engineer, scientist) = (await AddEvaluator(university, collegeId: engineering), await AddEvaluator(university, collegeId: science));
        async Task<Guid> Challenge()
        {
            var posted = await PostChallenge(engineer);
            Expect(posted, 201);
            return posted["id"].GetGuid();
        }
        var (solved, empty) = (await Challenge(), await Challenge());
        var lina = await RegisterStudent(university, domain);
        await Submit(lina, solved, await CreateTeam(lina, solved));

        Assert.Equal(0, await TellAboutDeadlines());
        await EndByDeadline(solved);
        await EndByDeadline(empty);
        Assert.Equal(1, await TellAboutDeadlines());
        Assert.Equal(0, await TellAboutDeadlines());
        Assert.Equal(solved.ToString(), Assert.Single(await Notes(engineer)).Target);
        Assert.Empty(await Notes(scientist));
        Assert.Empty(await Notes(lead));

        // A deadline that is moved and passes again is told again; one that passed long ago is not.
        async Task Deadline(TimeSpan ago)
        {
            await using var db = Api.CreateDb();
            await db.Challenges.Where(c => c.Id == solved).ExecuteUpdateAsync(s => s.SetProperty(c => c.Deadline, DateTime.UtcNow - ago));
        }
        await using (var db = Api.CreateDb())
            await db.Notifications.ExecuteUpdateAsync(s => s.SetProperty(n => n.CreatedAt, DateTime.UtcNow.AddHours(-1)));
        await Deadline(TimeSpan.FromMinutes(5));
        Assert.Equal(1, await TellAboutDeadlines());
        Assert.Equal(2, (await Notes(engineer)).Count);
        await using (var db = Api.CreateDb())
            await db.Notifications.ExecuteDeleteAsync();
        await Deadline(TimeSpan.FromDays(8));
        Assert.Equal(0, await TellAboutDeadlines());
    }

    // ---------- the list ----------

    /// <summary>Notifications straight in the database: Title 1 is the oldest.</summary>
    private async Task Add(Session account, int count, DateTime? createdAt = null)
    {
        await using var db = Api.CreateDb();
        for (var i = 1; i <= count; i++)
            db.Notifications.Add(new() { AccountEmail = account.Email, Kind = Models.NotificationKind.JobOffer, Title = $"Title {i}", CreatedAt = createdAt ?? DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task An_account_reads_only_its_own_notifications_page_by_page()
    {
        var (university, domain) = await CreatePartnerUniversity();
        var (lina, omar) = (await RegisterStudent(university, domain), await RegisterStudent(university, domain));
        await Add(lina, 7);
        await Add(omar, 1);

        var page = await Get("/api/notifications?page=2&pageSize=3", lina);
        Expect(page, 200);
        Assert.Equal((7, 2, 3), (page["total"].GetInt32(), page["page"].GetInt32(), page["pageSize"].GetInt32()));
        Assert.Equal(["Title 4", "Title 3", "Title 2"], page["items"].EnumerateArray().Select(n => n.GetProperty("title").GetString()));
        Assert.Equal(50, (await Get("/api/notifications?page=0&pageSize=1000", lina))["pageSize"].GetInt32());

        var notes = await Notes(lina);
        Assert.Equal(7, await Unread(lina));
        for (var twice = 0; twice < 2; twice++)
            Assert.Equal(6, (await Post($"/api/notifications/{notes[2].Id}/read", null, lina))["unread"].GetInt32());
        Assert.Equal(1, (await Post("/api/notifications/read", new { upToId = notes[5].Id }, lina))["unread"].GetInt32()); // the newest came in meanwhile
        var unread = await Get("/api/notifications?unread=true", lina);
        Assert.Equal((1, "Title 7"), (unread["total"].GetInt32(), Assert.Single(unread["items"].EnumerateArray()).GetProperty("title").GetString()));

        Expect(await Post($"/api/notifications/{notes[6].Id}/read", null, omar), 404, "Notification not found.");
        Expect(await Post("/api/notifications/read", new { upToId = long.MaxValue }, omar), 200);
        Assert.Equal((1, 0), (await Unread(lina), await Unread(omar)));
        Expect(await Post("/api/notifications/read", new { }, lina), 400);
    }

    [Fact]
    public async Task Admins_and_visitors_have_no_notifications()
    {
        Expect(await Get("/api/notifications"), 401);
        var admin = await Admin();
        Expect(await Get("/api/notifications", admin), 403);
        Expect(await Get("/api/notifications/unread", admin), 403);
    }

    [Fact]
    public async Task Notifications_are_deleted_after_90_days()
    {
        var (university, domain) = await CreatePartnerUniversity();
        var lina = await RegisterStudent(university, domain);
        await Add(lina, 2, DateTime.UtcNow.AddDays(-91));
        await Add(lina, 1, DateTime.UtcNow.AddDays(-89));
        Assert.Equal(2, await InDb(u => u.DeleteOldAsync(CancellationToken.None)));
        Assert.Single(await Notes(lina));
    }

    [Fact]
    public async Task Notifications_follow_a_changed_email_and_go_with_their_account()
    {
        var (university, domain) = await CreatePartnerUniversity();
        await Add(await RegisterStudent(university, domain), 1);
        await using var db = Api.CreateDb();
        var definition = await db.Database.SqlQuery<string>(
            $"SELECT pg_get_constraintdef(oid) AS \"Value\" FROM pg_constraint WHERE conname = 'FK_Notifications_Accounts_AccountEmail'").SingleAsync();
        Assert.Contains("ON UPDATE CASCADE ON DELETE CASCADE", definition);
    }
}
