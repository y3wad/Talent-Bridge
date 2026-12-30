using System.Net.Http.Headers;
using System.Text.Json;
using backend.Data;
using backend.Models;
using backend.Storage;
using backend.Tests.Infrastructure;
using backend.Verification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace backend.Tests;

/// <summary>
/// Closing an account (D130): archiving hides it and keeps everything, deleting removes what is about the person and leaves
/// shared work with the name. Neither for the own account, the last Admin or a university's lead.
/// </summary>
public class ClosedAccountTests(ApiFactory api) : ApiTest(api)
{
    private const string Accounts = "/api/admin/accounts";

    private static string Of(string email, string? action = null) => $"{Accounts}/{Uri.EscapeDataString(email)}{(action is null ? "" : "/" + action)}";

    private async Task<Answer> Archive(string email) => await Post(Of(email, "archive"), null, await Admin());
    private async Task<Answer> Restore(string email) => await Post(Of(email, "restore"), null, await Admin());
    private async Task<Answer> DeleteAccount(string email) => await Delete(Of(email), await Admin());

    private async Task<List<string>> Listed(string filter = "") =>
        [.. (await Get($"{Accounts}?{filter}", await Admin()))["items"].EnumerateArray().Select(a => a.GetProperty("email").GetString()!)];

    /// <summary>Every text in the whole database in which this appears, as table and column. So a table that is added later is checked too.</summary>
    private async Task<List<string>> PlacesWith(string text)
    {
        await using var db = Api.CreateDb();
        var columns = await db.Database.SqlQuery<string>($"""
            SELECT quote_ident(c.table_name) || '.' || quote_ident(c.column_name) AS "Value" FROM information_schema.columns c
            JOIN information_schema.tables t ON t.table_name = c.table_name AND t.table_schema = c.table_schema AND t.table_type = 'BASE TABLE'
            WHERE c.table_schema = 'public' AND (c.data_type IN ('text', 'character varying', 'jsonb') OR c.data_type = 'ARRAY') ORDER BY 1
            """).ToListAsync();
        Assert.True(columns.Count > 60, $"Only {columns.Count} text columns were found.");
        var found = new List<string>();
        foreach (var column in columns)
        {
            var parts = column.Split('.');
            var sql = $"SELECT count(*)::int AS \"Value\" FROM {parts[0]} WHERE strpos(lower({parts[1]}::text), {{0}}) > 0";
            if (await db.Database.SqlQueryRaw<int>(sql, text.ToLowerInvariant()).SingleAsync() > 0)
                found.Add(column.Replace("\"", ""));
        }
        return found;
    }

    private static byte[] Image()
    {
        using var surface = SKSurface.Create(new SKImageInfo(300, 300));
        surface.Canvas.Clear(SKColors.Teal);
        using var image = surface.Snapshot();
        return image.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    private async Task UploadPicture(Session who, string kind)
    {
        var file = new ByteArrayContent(Image());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        Expect(await Put($"/api/account/pictures/{kind}", new MultipartFormDataContent { { file, "Picture", "me.jpg" } }, who), 200);
    }

    /// <summary>A student of a non-partner university whose application with an ID picture was approved.</summary>
    private async Task<(Session Student, int Application, int University)> StudentWithIdPicture()
    {
        var university = await CreateOrganization("University");
        var major = await Post($"/api/colleges/{await CreateCollege(university)}/majors", new { name = "Biology", categoryId = (int?)null }, await Admin());
        Expect(major, 201);
        var email = $"{Guid.NewGuid():N}@applicant.test"; // the limit per address lives as long as the test run
        var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, .. new byte[200]]);
        var application = await Post("/api/verifications", new MultipartFormDataContent
        {
            { new StringContent(email), "email" }, { new StringContent(ProofOf(email)), "emailProof" }, { new StringContent(Password), "password" },
            { new StringContent("Hala Nasser"), "fullName" }, { new StringContent($"{university}"), "universityId" },
            { new StringContent($"{major["id"].GetInt32()}"), "majorId" }, { file, "proof", "id.jpg" }
        });
        Expect(application, 201);
        var id = application["id"].GetInt32();
        Expect(await Put($"/api/verifications/{id}/review", new { approve = true }, await Admin()), 200);
        return (await Login(email, Password), id, university);
    }

    // ---------- archive ----------

    [Fact]
    public async Task An_archived_student_cannot_sign_in_and_is_in_no_list_until_an_Admin_restores_them()
    {
        var admin = await Admin();
        var (university, domain) = await CreatePartnerUniversity();
        var college = await CreateCollege(university);
        var major = (await Post($"/api/colleges/{college}/majors", new { name = "Mathematics", categoryId = (int?)null }, admin))["id"].GetInt32();
        var lead = await AddRepresentative(university, isLead: true);
        var gone = await RegisterStudent(university, domain, "Gone Student", major);
        var mate = await RegisterStudent(university, domain, "Team Mate", major);
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var challenge = await CreateOpenChallenge(rep);
        var team = await CreateTeam(gone, challenge, mate);
        await Submit(gone, challenge, team);
        async Task<int> Total()
        {
            Api.ForgetKept(); // the numbers are kept for a while
            return (await Get("/api/statistics", admin))["admin"].GetProperty("totals").GetProperty("students").GetInt32();
        }
        var before = await Total();

        var archived = await Archive(gone.Email);
        Expect(archived, 200);
        Assert.Equal((false, true), (archived["isActive"].GetBoolean(), archived["isArchived"].GetBoolean()));
        Expect(await Archive(gone.Email), 200); // twice changes nothing

        // Signed out everywhere at once, and no way back in.
        Expect(await Get("/api/auth/me", gone), 401);
        Expect(await Post("/api/auth/refresh", new { refreshToken = gone.RefreshToken }), 401);
        Expect(await LoginRaw(gone.Email, Password), 403, "disabled");

        // No list has them.
        Assert.DoesNotContain(gone.Email, await Listed());
        Assert.DoesNotContain(gone.Email, await Listed("active=false"));
        Assert.Equal([gone.Email], await Listed("archived=true"));
        var students = $"/api/universities/{university}/students";
        Assert.Equal([mate.Email], (await Get(students, lead)).Json.EnumerateArray().Select(s => s.GetProperty("email").GetString()));
        Assert.Equal(1, (await Get($"/api/organizations/{university}", admin))["colleges"][0].GetProperty("studentCount").GetInt32());
        Assert.Equal(before - 1, await Total());
        var other = await CreateOpenChallenge(rep);
        var otherTeam = await CreateTeam(mate, other);
        Expect(await Post($"/api/teams/{otherTeam}/invitations", new { email = gone.Email }, mate), 404, "No student with that email");
        Expect(await Post("/api/job-offers", new { title = "Developer", recipientEmails = new[] { gone.Email } }, rep), 404, "No student with these emails");
        Expect(await Post("/api/support/threads", new { subject = "About a student", body = "Hello", reportedStudentEmail = gone.Email }, lead), 404);
        Expect(await Put($"{students}/{Uri.EscapeDataString(gone.Email)}/major", new { majorId = major }, lead), 404);

        // Shared work still shows the name.
        Assert.Contains("Gone Student", (await Get($"/api/teams/{team}", mate)).Text);

        // Enabling is not the way back, restoring is; everything is there again.
        Expect(await Post(Of(gone.Email, "enable"), null, admin), 409, "archived. Restore it first");
        var restored = await Restore(gone.Email);
        Expect(restored, 200);
        Assert.Equal((true, false), (restored["isActive"].GetBoolean(), restored["isArchived"].GetBoolean()));
        var back = await Login(gone.Email, Password);
        Assert.Equal("Mathematics", (await Get("/api/auth/me", back))["major"].GetProperty("name").GetString());
        Assert.Contains(gone.Email, await Listed());
        Assert.Equal(before, await Total());
        Expect(await Restore("nobody@talentbridge.test"), 404);
    }

    [Fact]
    public async Task Archived_people_of_an_organization_and_Admins_are_in_no_list_and_cannot_be_changed()
    {
        var admin = await Admin();
        var university = await CreateOrganization("University");
        var college = await CreateCollege(university);
        await AddRepresentative(university, isLead: true);
        var rep = await AddRepresentative(university, collegeId: college);
        var evaluator = await AddEvaluator(university, collegeId: college);
        var staff = await Post("/api/admin/staff", new { email = "second@talentbridge.test", password = Password, name = "Second Person", jobTitle = "Support" }, admin);
        Expect(staff, 201);
        Task<Answer> Details() => Get($"/api/organizations/{university}", admin);
        var repId = (await Details())["representatives"].EnumerateArray().Single(r => r.GetProperty("email").GetString() == rep.Email).GetProperty("id").GetInt32();
        var evaluatorId = (await Details())["evaluators"][0].GetProperty("id").GetInt32();

        foreach (var email in new[] { rep.Email, evaluator.Email, "second@talentbridge.test" })
            Expect(await Archive(email), 200);

        var details = await Details();
        Assert.Single(details["representatives"].EnumerateArray()); // the lead
        Assert.Equal(0, details["evaluators"].GetArrayLength());
        Assert.Equal((0, 1), (details["colleges"][0].GetProperty("representativeCount").GetInt32(), details["organization"].GetProperty("representativeCount").GetInt32()));
        Assert.DoesNotContain("second@", (await Get("/api/admin/staff", admin)).Text);
        Expect(await Put($"/api/admin/staff/{staff["id"].GetInt32()}", new { name = "X", jobTitle = "Y" }, admin), 404);
        var people = $"/api/organizations/{university}";
        Expect(await Put($"{people}/representatives/{repId}/active", new { isActive = true }, admin), 404);
        Expect(await Put($"{people}/representatives/{repId}", new { name = "X" }, admin), 404);
        Expect(await Put($"{people}/lead", new { representativeId = repId, removeFormerLead = true }, admin), 404);
        Expect(await Put($"{people}/evaluators/{evaluatorId}/active", new { isActive = true }, admin), 404);
        Expect(await Post("/api/support/threads", new { subject = "Hello", body = "Hello", representativeId = repId }, admin), 404);
        Assert.Equal(3, (await Listed("archived=true")).Count);
    }

    [Fact]
    public async Task The_ID_picture_of_an_archived_account_is_deleted_after_the_same_time()
    {
        var (student, application, _) = await StudentWithIdPicture();
        Expect(await Archive(student.Email), 200);
        var admin = await Admin();
        Assert.DoesNotContain(student.Email, (await Get("/api/verifications", admin)).Text); // the application is in no list either
        Expect(await Get($"/api/verifications/{application}/proof", admin), 200);

        await using var scope = Api.Services.CreateAsyncScope();
        var (db, files) = (scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<IFileStorage>());
        Assert.Equal(0, await ProofRetentionService.RunOnceAsync(db, files, 30, CancellationToken.None));
        await db.StudentVerifications.Where(v => v.Id == application).ExecuteUpdateAsync(s => s.SetProperty(v => v.ReviewedAt, DateTime.UtcNow.AddDays(-31)));
        Assert.Equal(1, await ProofRetentionService.RunOnceAsync(db, files, 30, CancellationToken.None));
        Expect(await Get($"/api/verifications/{application}/proof", admin), 404, "retention period");
    }

    // ---------- who stays ----------

    [Fact]
    public async Task The_own_account_the_last_Admin_and_a_lead_cannot_be_closed()
    {
        var admin = await Admin();
        var university = await CreateOrganization("University");
        var college = await CreateCollege(university);
        var lead = await AddRepresentative(university, isLead: true);
        var next = await AddRepresentative(university, collegeId: college);

        Expect(await Archive(ApiFactory.AdminEmail), 400, "your own account");
        Expect(await DeleteAccount(ApiFactory.AdminEmail), 400, "your own account");
        Expect(await Archive(lead.Email), 409, "only lead of a university");
        Expect(await DeleteAccount(lead.Email), 409, "only lead of a university");
        Expect(await DeleteAccount("nobody@talentbridge.test"), 404);

        // Once another lead is there, the former one can go.
        var id = (await Get($"/api/organizations/{university}", admin))["representatives"].EnumerateArray()
            .Single(r => r.GetProperty("email").GetString() == next.Email).GetProperty("id").GetInt32();
        Expect(await Put($"/api/organizations/{university}/lead", new { representativeId = id, removeFormerLead = true }, admin), 200);
        Expect(await Archive(lead.Email), 200);
        Expect(await Archive(next.Email), 409, "only lead of a university");
    }

    [Theory]
    [InlineData("archive")]
    [InlineData("disable")]
    [InlineData("delete")]
    public async Task Two_Admins_who_close_each_other_leave_one(string action)
    {
        var first = await Admin();
        Expect(await Post("/api/admin/staff", new { email = "second@talentbridge.test", password = Password, name = "Second Person", jobTitle = "Support" }, first), 201);
        var second = await Login("second@talentbridge.test", Password);
        Task<Answer> Close(string email, Session by) => action == "delete" ? Delete(Of(email), by) : Post(Of(email, action), null, by);

        var answers = await Task.WhenAll(Close(second.Email, first), Close(first.Email, second));

        // One of the two came first. The other is refused: by then the account that asked is closed, or it is the last one.
        Assert.Single(answers, a => a.Code is 200 or 204);
        Assert.Contains(answers.Single(a => a.Code is not (200 or 204)).Code, new[] { 401, 409 });
        await using var db = Api.CreateDb();
        Assert.Equal(1, await db.Accounts.CountAsync(a => a.Role == AccountRole.Admin && a.IsActive));
    }

    // ---------- delete ----------

    [Fact]
    public async Task Deleting_a_student_leaves_only_the_name_on_shared_work()
    {
        var admin = await Admin();
        var (gone, application, university) = await StudentWithIdPicture();
        var (partner, domain) = await CreatePartnerUniversity();
        var mate = await RegisterStudent(partner, domain, "Team Mate");
        var third = await RegisterStudent(partner, domain, "Third Person");
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);

        // Shared: a solution. Not shared: a team that is still forming (they lead it), one of their own, an invitation.
        var solved = await CreateOpenChallenge(rep);
        var solvedTeam = await CreateTeam(gone, solved, mate);
        await Submit(gone, solved, solvedTeam);
        var forming = await CreateTeam(gone, await CreateOpenChallenge(rep), mate, third);
        var alone = await CreateTeam(gone, await CreateOpenChallenge(rep));
        var invites = await CreateTeam(third, await CreateOpenChallenge(rep));
        Expect(await Post($"/api/teams/{invites}/invitations", new { email = gone.Email }, third), 201);
        var offer = await Post("/api/job-offers", new { title = "Developer", recipientEmails = new[] { gone.Email, mate.Email } }, rep);
        Expect(offer, 201);

        // Their own things.
        var otherFiles = Directory.GetFiles(Api.PicturesRoot).Order().ToArray(); // other tests leave some in the folder
        await UploadPicture(gone, "Photo");
        await UploadPicture(gone, "Background");
        await using (var db = Api.CreateDb())
        {
            var now = DateTime.UtcNow;
            db.StudentSkills.Add(new StudentSkill { StudentEmail = gone.Email, SkillId = (await db.Skills.FirstAsync()).Id });
            db.EmailConfirmations.Add(new EmailConfirmation { Id = Guid.NewGuid(), Purpose = EmailCodePurpose.PasswordReset, Email = gone.Email, CodeHash = "x", CreatedAt = now, ExpiresAt = now });
            db.OutgoingEmails.Add(new OutgoingEmail { Email = gone.Email, CreatedAt = now, NextTryAt = now.AddDays(1) });
            db.TwoFactorEvents.Add(new TwoFactorEvent { AccountEmail = gone.Email, ByAdminEmail = ApiFactory.AdminEmail });
            db.TwoFactorResets.Add(new TwoFactorReset { AccountEmail = gone.Email, RequestedAt = now, TakesEffectAt = now.AddDays(2), CancelTokenHash = "x" });
            db.TwoFactorRecoveryCodes.Add(new TwoFactorRecoveryCode { AccountEmail = gone.Email, CodeHash = "x" });
            await db.Students.Where(s => s.Email == gone.Email).ExecuteUpdateAsync(s => s.SetProperty(x => x.PhoneNumber, "0790000000"));
            await db.SaveChangesAsync();
        }
        Assert.True((await PlacesWith(gone.Email)).Count >= 14, string.Join(", ", await PlacesWith(gone.Email)));
        Assert.Equal(otherFiles.Length + 4, Directory.GetFiles(Api.PicturesRoot).Length); // two sizes of each

        Expect(await DeleteAccount(gone.Email), 204);

        // The address is nowhere any more, and the name only where the shared work gets it from.
        Assert.Empty(await PlacesWith(gone.Email));
        Assert.Empty(await PlacesWith("0790000000"));
        Assert.Equal(["Students.FullName"], (await PlacesWith("Hala Nasser")).Except(["Notifications.Name"])); // what others were told
        Assert.Equal(otherFiles, Directory.GetFiles(Api.PicturesRoot).Order());
        Expect(await Get($"/api/verifications/{application}/proof", admin), 404);
        await using (var db = Api.CreateDb())
        {
            var left = await db.Accounts.Include(a => a.Student).SingleAsync(a => a.DeletedAt != null);
            Assert.EndsWith(Account.DeletedDomain, left.Email);
            Assert.Equal((false, "", null, null, false), (left.IsActive, left.PasswordHash, left.Student!.PhoneNumber, left.Student.MajorId, left.Student.ProfileSetupCompleted));
            foreach (var table in new[] { db.StudentSkills.Count(), db.RefreshTokens.Count(t => t.AccountEmail == left.Email), db.Notifications.Count(n => n.AccountEmail == left.Email), db.StudentVerifications.Count(v => v.FullName == "Hala Nasser") })
                Assert.Equal(0, table);
        }

        // The solution keeps the name; a teammate leads now. The team that was forming goes on without them.
        var team = await Get($"/api/teams/{solvedTeam}", mate);
        Assert.Contains("Hala Nasser", team.Text);
        Assert.Equal(mate.Email, team["leaderEmail"].GetString());
        var rest = await Get($"/api/teams/{forming}", mate);
        Assert.Equal((mate.Email, 2), (rest["leaderEmail"].GetString(), rest["members"].GetArrayLength()));
        Expect(await Put($"/api/teams/{forming}", new { name = "New name" }, mate), 200);
        Expect(await Get($"/api/teams/{alone}", admin), 404);
        Assert.Equal(0, (await Get($"/api/teams/{invites}", third))["pendingInvitations"].GetArrayLength());

        // The company sees that this offer ended, and the other one goes on.
        var recipients = (await Get($"/api/job-offers/{offer["id"].GetInt32()}", rep))["recipients"].EnumerateArray().ToDictionary(r => r.GetProperty("fullName").GetString()!, r => r.GetProperty("status").GetString());
        Assert.Equal(("Withdrawn", "Pending"), (recipients["Hala Nasser"], recipients["Team Mate"]));

        // In no list, not to restore, and nobody signs in with it.
        Assert.DoesNotContain("Hala Nasser", (await Get(Accounts, admin)).Text);
        Assert.DoesNotContain("Hala Nasser", (await Get($"{Accounts}?archived=true", admin)).Text);
        Assert.Equal(0, (await Get($"/api/universities/{university}/students", admin)).Json.GetArrayLength());
        await using (var db = Api.CreateDb())
        {
            var address = (await db.Accounts.SingleAsync(a => a.DeletedAt != null)).Email;
            foreach (var action in new[] { "restore", "enable", "disable", "archive", "2fa/reset" })
                Expect(await Post(Of(address, action), null, admin), 404);
            Expect(await DeleteAccount(address), 404);
            Expect(await LoginRaw(address, Password), 401);
        }
        Expect(await LoginRaw(gone.Email, Password), 401);
        Expect(await Get("/api/auth/me", gone), 401);
    }

    [Fact]
    public async Task Without_shared_work_nothing_is_left_and_the_address_can_register_again()
    {
        var (university, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(university, domain, "Nothing Shared");
        Expect(await Archive(student.Email), 200); // an archived account can be deleted too

        Expect(await DeleteAccount(student.Email), 204);

        Assert.Empty(await PlacesWith(student.Email));
        Assert.Empty(await PlacesWith("Nothing Shared"));
        await using (var db = Api.CreateDb())
            Assert.Equal(1, await db.Accounts.CountAsync()); // the Admin
        Expect(await Post("/api/auth/register", new { email = student.Email, password = Password, fullName = "New Person", organizationId = university, emailProof = ProofOf(student.Email) }), 201);
        Assert.Contains("New Person", (await Get("/api/auth/me", await Login(student.Email, Password))).Text);
    }

    [Fact]
    public async Task Deleting_somebody_of_an_organization_or_an_Admin_keeps_their_work_with_the_name()
    {
        var admin = await Admin();
        Expect(await Post("/api/admin/staff", new { email = "second@talentbridge.test", password = Password, name = "Second Person", jobTitle = "Support" }, admin), 201);
        var second = await Login("second@talentbridge.test", Password);
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var evaluator = await AddEvaluator(company);
        var challenge = await CreateOpenChallenge(evaluator);
        var thread = await Post("/api/support/threads", new { subject = "A question", body = "Hello there" }, rep);
        Expect(thread, 201);
        var threadUrl = $"/api/support/threads/{thread["thread"].GetProperty("id").GetInt32()}";
        Expect(await Put($"{threadUrl}/assign", new { adminId = (int?)null }, second), 200);
        await using (var db = Api.CreateDb())
        {
            db.TwoFactorEvents.Add(new TwoFactorEvent { AccountEmail = rep.Email, ByAdminEmail = second.Email });
            await db.SaveChangesAsync();
        }

        foreach (var who in new[] { second, evaluator })
            Expect(await DeleteAccount(who.Email), 204);
        Assert.Empty(await PlacesWith(second.Email));
        Assert.Empty(await PlacesWith("Second Person")); // nothing shared: the row is gone
        Assert.Equal(["Evaluators.Name"], await PlacesWith("Evaluator " + evaluator.Email)); // the challenge needs it
        Expect(await Get($"/api/challenges/{challenge}", rep), 200);
        Assert.Equal(JsonValueKind.Null, (await Get(threadUrl, admin))["thread"].GetProperty("assignedAdmin").ValueKind); // waits for another Admin

        Expect(await DeleteAccount(rep.Email), 204);
        var left = await Get(threadUrl, admin);
        Assert.Contains("Hello there", left.Text);
        Assert.Contains("Rep " + rep.Email, left.Text); // in these tests the name has the address in it
    }

    [Fact]
    public async Task A_deletion_that_fails_changes_nothing()
    {
        var (student, application, _) = await StudentWithIdPicture();
        string proof;
        await using (var db = Api.CreateDb())
            proof = Path.Combine(Api.FilesRoot, (await db.StudentVerifications.SingleAsync(v => v.Id == application)).ProofReference!);
        File.Delete(proof);
        Directory.CreateDirectory(proof); // a folder in its place cannot be deleted like a file

        Assert.Equal(500, (await DeleteAccount(student.Email)).Code);
        Directory.Delete(proof);

        await using (var db = Api.CreateDb())
        {
            var account = await db.Accounts.SingleAsync(a => a.Email == student.Email);
            Assert.Equal((true, null, null), (account.IsActive, account.ArchivedAt, account.DeletedAt));
        }
        Expect(await Get("/api/auth/me", student), 200);
    }
}
