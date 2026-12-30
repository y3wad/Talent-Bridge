using System.Net.Http.Headers;
using System.Text.Json;
using backend.Ai;
using backend.Models;
using backend.Storage;
using backend.Tests.Infrastructure;
using backend.Verification;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace backend.Tests;

/// <summary>
/// Student ID applications for non-partner universities (flow 9, D9, D11, D53, D56, D57, D59): applying with an image,
/// the AI flag, the limits per email and per IP, the Admin review, and deleting images after the retention period.
/// </summary>
public class VerificationTests(ApiFactory api) : ApiTest(api)
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, .. new byte[200]];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[200]];
    private static readonly byte[] WebP = [.. "RIFF"u8.ToArray(), 0, 0, 0, 0, .. "WEBP"u8.ToArray(), .. new byte[200]];

    /// <summary>The per-email limit lives in memory for the whole test run, so every test uses fresh emails.</summary>
    private static string NewEmail() => $"{Guid.NewGuid():N}@applicant.test";

    private static MultipartFormDataContent Form(string email, int? universityId = null, string? newUniversityName = null,
        int? majorId = null, byte[]? image = null, string fullName = "Hala Nasser", string fileName = "id.jpg", bool withImage = true)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(email), "email" },
            { new StringContent(ProofOf(email)), "emailProof" },
            { new StringContent(Password), "password" },
            { new StringContent(fullName), "fullName" }
        };
        if (universityId is not null) form.Add(new StringContent(universityId.ToString()!), "universityId");
        if (newUniversityName is not null) form.Add(new StringContent(newUniversityName), "newUniversityName");
        if (majorId is not null) form.Add(new StringContent(majorId.ToString()!), "majorId");
        if (withImage)
        {
            var file = new ByteArrayContent(image ?? Jpeg);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "proof", fileName);
        }
        return form;
    }

    private Task<Answer> Apply(MultipartFormDataContent form) => Post("/api/verifications", form);

    private async Task<int> ApplyOk(MultipartFormDataContent form)
    {
        var answer = await Apply(form);
        Expect(answer, 201);
        Assert.Equal("Pending", answer["status"].GetString());
        return answer["id"].GetInt32();
    }

    /// <summary>A non-partner university with one college and major.</summary>
    private async Task<(int Id, int MajorId)> NonPartnerUniversity(string? name = null)
    {
        var id = await CreateOrganization("University", false, null, name);
        var college = await CreateCollege(id, "Science");
        var major = await Post($"/api/colleges/{college}/majors", new { name = Unique("Biology "), categoryId = (int?)null }, await Admin());
        Expect(major, 201);
        return (id, major["id"].GetInt32());
    }

    private Task<Answer> Review(int id, object body, Session? as_ = null) => Put($"/api/verifications/{id}/review", body, as_);

    // ---------- applying ----------

    [Fact]
    public async Task An_applicant_sends_an_ID_image_and_waits_for_review()
    {
        var (uniId, majorId) = await NonPartnerUniversity("Valley University");
        var email = NewEmail();
        var id = await ApplyOk(Form(email.ToUpperInvariant(), uniId, majorId: majorId, fullName: "  Hala   Nasser ", fileName: "card.png"));

        // The AI gets the image with the applicant's name (spaces collapsed, D68) and university (D59).
        var call = Assert.Single(Api.IdAi.Calls);
        Assert.Equal("Hala Nasser", call.Applicant.FullName);
        Assert.Equal("Valley University", call.Applicant.UniversityName);
        Assert.Equal("image/jpeg", call.ContentType); // by content, not by the file name

        // Admins see it with the flag and the image.
        var admin = await Admin();
        var pending = await Get("/api/verifications?status=Pending", admin);
        var item = Assert.Single(pending.Json.EnumerateArray());
        Assert.Equal(email, item.GetProperty("email").GetString());
        Assert.Equal("StudentIdProof", item.GetProperty("method").GetString());
        Assert.False(item.GetProperty("aiCheck").GetProperty("suspicious").GetBoolean());
        Assert.Equal(majorId, item.GetProperty("major").GetProperty("id").GetInt32());
        Assert.True(item.GetProperty("proofAvailable").GetBoolean());

        using var client = Api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.AccessToken);
        using var proof = await client.GetAsync($"/api/verifications/{id}/proof");
        Assert.Equal(200, (int)proof.StatusCode);
        Assert.Equal("image/jpeg", proof.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Jpeg, await proof.Content.ReadAsByteArrayAsync());

        // The applicant has no account yet: logging in shows the application status.
        var login = await LoginRaw(email, Password);
        Expect(login, 403);
        Assert.Equal("Pending", login["status"].GetString());
        Expect(await LoginRaw(email, "Wrong-Passw0rd!"), 401);
        Expect(await Apply(Form(email, uniId)), 409, "already waiting for review");

        // Only Admins review.
        var rep = await AddRepresentative(await CreateCompany());
        Expect(await Get("/api/verifications", rep), 403);
        Expect(await Get($"/api/verifications/{id}", rep), 403);
        Expect(await Get("/api/verifications"), 401);
        Expect(await Get("/api/verifications/99999", admin), 404);
    }

    [Fact]
    public async Task Applications_are_refused_with_a_clear_reason()
    {
        var (uniId, majorId) = await NonPartnerUniversity("Hill College");
        var other = await NonPartnerUniversity();
        var (partnerId, partnerDomain) = await CreatePartnerUniversity("Partner University");
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);

        Expect(await Apply(Form($"x{Guid.NewGuid():N}@{partnerDomain}", uniId)), 400, "partner university");
        Expect(await Apply(Form(NewEmail())), 400, "not both");
        Expect(await Apply(Form(NewEmail(), uniId, "Hill College")), 400, "not both");
        Expect(await Apply(Form(NewEmail(), 99999)), 404, "University not found");
        Expect(await Apply(Form(NewEmail(), company)), 404, "University not found");
        Expect(await Apply(Form(NewEmail(), partnerId)), 400, "Register with your university email");
        Expect(await Apply(Form(NewEmail(), newUniversityName: "  partner   UNIVERSITY ")), 400, "Register with your university email");
        Expect(await Apply(Form(NewEmail(), newUniversityName: "Brand New University", majorId: majorId)), 400, "Leave the major empty");
        Expect(await Apply(Form(NewEmail(), uniId, majorId: other.MajorId)), 404, "Major not found at this university");
        Expect(await Apply(Form(rep.Email, uniId)), 409, "already registered");
        Expect(await Apply(Form(NewEmail(), uniId, fullName: " ")), 400);
        Expect(await Apply(Form(NewEmail(), uniId, withImage: false)), 400);
        Expect(await Apply(Form(NewEmail(), uniId, image: [])), 400);
        Expect(await Apply(Form(NewEmail(), uniId, image: "not an image at all"u8.ToArray(), fileName: "id.jpg")), 400, "JPEG, PNG or WebP");
        Expect(await Apply(Form(NewEmail(), uniId, image: [0xFF, 0xD8, 0xFF, .. new byte[6 * 1024 * 1024]])), 400, "at most 5 MB");
        // Under a kilobyte, but it claims 10,000 × 7,001 pixels (D125).
        Expect(await Apply(Form(NewEmail(), uniId, image: PictureTests.PngThatSays(10_000, 7_001))), 400, "too many pixels");
        Assert.Empty(Api.IdAi.Calls);
        await ApplyOk(Form(NewEmail(), uniId, image: PictureTests.PngThatSays(10_000, 7_000)));

        // PNG and WebP are accepted; a typed name of a listed university counts as picking it.
        await ApplyOk(Form(NewEmail(), uniId, image: Png));
        var typed = await ApplyOk(Form(NewEmail(), newUniversityName: " hill   college ", image: WebP));
        var detail = await Get($"/api/verifications/{typed}", await Admin());
        Assert.Equal(uniId, detail["application"].GetProperty("university").GetProperty("id").GetInt32());
        Assert.Equal(JsonValueKind.Null, detail["application"].GetProperty("newUniversityName").ValueKind);
    }

    [Fact]
    public async Task Each_email_has_five_attempts_per_window_refused_ones_included()
    {
        var (uniId, _) = await NonPartnerUniversity();
        var email = NewEmail();
        for (var i = 0; i < 5; i++)
            Expect(await Apply(Form(email)), 400); // no university: refused, but counted
        Expect(await Apply(Form(email, uniId)), 429, "Too many attempts");
        Expect(await Apply(Form(email.ToUpperInvariant(), uniId)), 429);
        await ApplyOk(Form(NewEmail(), uniId)); // other emails are not affected
    }

    [Fact]
    [Trait("Category", "Limits")]
    public async Task One_IP_address_is_limited_too()
    {
        await using var limited = Api.WithWebHostBuilder(b => b.UseSetting("Verification:ApplyPerIpLimit", "3"));
        using var client = limited.CreateClient();
        var codes = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            using var response = await client.PostAsync("/api/verifications", Form(NewEmail()));
            codes.Add((int)response.StatusCode);
        }
        Assert.Equal([400, 400, 400, 429], codes);
    }

    [Fact]
    public async Task The_AI_flag_is_kept_for_Admins_and_its_outage_does_not_stop_applications()
    {
        var (uniId, _) = await NonPartnerUniversity();
        var admin = await Admin();

        Api.IdAi.Check = _ => new IdCheckResult(true, 0.91, ["The face looks AI-generated.", "The name on the card does not match."]);
        var flagged = await ApplyOk(Form(NewEmail(), uniId));
        var check = (await Get($"/api/verifications/{flagged}", admin))["application"].GetProperty("aiCheck");
        Assert.True(check.GetProperty("suspicious").GetBoolean());
        Assert.Equal(0.91, check.GetProperty("score").GetDouble(), 3);
        Assert.Equal(2, check.GetProperty("reasons").GetArrayLength());

        Api.IdAi.Check = _ => null;
        var unchecked_ = await ApplyOk(Form(NewEmail(), uniId));
        Assert.Equal(JsonValueKind.Null, (await Get($"/api/verifications/{unchecked_}", admin))["application"].GetProperty("aiCheck").ValueKind);
    }

    // ---------- review ----------

    [Fact]
    public async Task Rejecting_needs_a_note_and_the_applicant_may_apply_again()
    {
        var (uniId, _) = await NonPartnerUniversity();
        var admin = await Admin();
        var email = NewEmail();
        var id = await ApplyOk(Form(email, uniId));

        Expect(await Review(id, new { approve = false, note = " " }, admin), 400, "needs a note");
        Expect(await Review(id, new { approve = false, note = "Blurry", universityId = uniId }, admin), 400, "Only an approval");
        Expect(await Review(id, new { approve = false, note = "Blurry" }, await AddRepresentative(await CreateCompany())), 403);
        Expect(await Review(99999, new { approve = false, note = "Blurry" }, admin), 404);
        Expect(await Review(id, new { note = "Blurry" }, admin), 400);

        var rejected = await Review(id, new { approve = false, note = "  The photo is blurry. " }, admin);
        Expect(rejected, 200);
        Assert.Equal("Rejected", rejected["application"].GetProperty("status").GetString());
        Assert.Equal("The photo is blurry.", rejected["application"].GetProperty("reviewNote").GetString());
        Assert.Equal("Test Admin", rejected["application"].GetProperty("reviewedBy").GetProperty("name").GetString());
        Expect(await Review(id, new { approve = true }, admin), 409, "already been reviewed");

        var login = await LoginRaw(email, Password);
        Expect(login, 403);
        Assert.Equal("Rejected", login["status"].GetString());
        Assert.Equal("The photo is blurry.", login["reviewNote"].GetString());

        var again = await ApplyOk(Form(email, uniId));
        var detail = await Get($"/api/verifications/{again}", admin);
        Assert.Equal(id, Assert.Single(detail["otherAttempts"].EnumerateArray()).GetProperty("id").GetInt32());
        Assert.Equal(2, (await Get("/api/verifications?method=StudentIdProof", admin)).Json.GetArrayLength());
        Assert.Single((await Get("/api/verifications?status=Rejected", admin)).Json.EnumerateArray());
    }

    [Fact]
    public async Task Approving_creates_the_student_account()
    {
        var (uniId, majorId) = await NonPartnerUniversity();
        var admin = await Admin();
        var email = NewEmail();
        var id = await ApplyOk(Form(email, uniId, majorId: majorId));

        var approved = await Review(id, new { approve = true, note = "Card checked." }, admin);
        Expect(approved, 200);
        Assert.Equal("Verified", approved["application"].GetProperty("status").GetString());

        var student = await Login(email, Password);
        Assert.Equal("Student", student.Role);
        var me = await Get("/api/auth/me", student);
        Assert.Equal(uniId, me["organizationId"].GetInt32());
        Assert.Equal("Hala Nasser", me["name"].GetString());
        Assert.Equal(majorId, me["major"].GetProperty("id").GetInt32());
        Assert.False(me["mayChooseMajor"].GetBoolean());
        await using var db = Api.CreateDb();
        Assert.Equal(majorId, (await db.Students.SingleAsync(s => s.Email == email)).MajorId);
    }

    [Fact]
    public async Task A_typed_university_is_created_on_approval_unless_the_Admin_links_a_listed_one()
    {
        var admin = await Admin();
        var (listedId, listedMajor) = await NonPartnerUniversity("Coastal University");
        var (partnerId, _) = await CreatePartnerUniversity();
        var other = await NonPartnerUniversity();

        // A new name becomes a non-partner university.
        var typedBy = NewEmail();
        var typed = await ApplyOk(Form(typedBy, newUniversityName: "  Desert   Institute "));
        var created = await Review(typed, new { approve = true }, admin);
        Expect(created, 200);
        var university = created["application"].GetProperty("university");
        Assert.Equal("Desert Institute", university.GetProperty("name").GetString());
        Assert.False(university.GetProperty("isPartner").GetBoolean());
        // No major yet, and the student may not choose it: it is checked against the ID (D56).
        var me = await Get("/api/auth/me", await Login(typedBy, Password));
        Assert.Equal((JsonValueKind.Null, false), (me["major"].ValueKind, me["mayChooseMajor"].GetBoolean()));

        // The Admin links a listed university instead (avoiding a duplicate) and sets the major checked on the card.
        var email = NewEmail();
        var duplicate = await ApplyOk(Form(email, newUniversityName: "Coastal Univ."));
        Expect(await Review(duplicate, new { approve = true, universityId = partnerId }, admin), 400, "partner university");
        Expect(await Review(duplicate, new { approve = true, universityId = listedId, majorId = other.MajorId }, admin), 404, "no major named");
        var linked = await Review(duplicate, new { approve = true, universityId = listedId, majorId = listedMajor }, admin);
        Expect(linked, 200);
        Assert.Equal(listedId, linked["application"].GetProperty("university").GetProperty("id").GetInt32());
        Assert.Equal(listedMajor, linked["application"].GetProperty("major").GetProperty("id").GetInt32());

        // Universities: the pick list is public and narrows by name.
        var search = await Get("/api/universities?search=coastal");
        Expect(search, 200);
        Assert.Equal("Coastal University", Assert.Single(search.Json.EnumerateArray()).GetProperty("name").GetString());
        Assert.Contains("Desert Institute", (await Get("/api/universities?limit=50")).Json.EnumerateArray().Select(u => u.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task A_major_is_matched_by_name_when_the_Admin_links_another_university()
    {
        var admin = await Admin();
        async Task<int> Major(int collegeId, string name)
        {
            var answer = await Post($"/api/colleges/{collegeId}/majors", new { name, categoryId = (int?)null }, admin);
            Expect(answer, 201);
            return answer["id"].GetInt32();
        }
        var picked = await CreateOrganization("University", false);
        var pickedBiology = await Major(await CreateCollege(picked), "Biology");
        var pickedLaw = await Major(await CreateCollege(picked, "Law School"), "Law");
        var linked = await CreateOrganization("University", false);
        var linkedScience = await CreateCollege(linked, "Science");
        var linkedBiology = await Major(linkedScience, "biology");
        var linkedChemistry = await Major(await CreateCollege(linked, "Health"), "Chemistry");

        // The applicant's major has a namesake at the linked university: it is used (D67).
        var first = await ApplyOk(Form(NewEmail(), picked, majorId: pickedBiology));
        var approved = await Review(first, new { approve = true, universityId = linked }, admin);
        Expect(approved, 200);
        Assert.Equal(linkedBiology, approved["application"].GetProperty("major").GetProperty("id").GetInt32());

        // The Admin may also give a major of the other university, or one of the linked university; no namesake gets 404.
        var second = await ApplyOk(Form(NewEmail(), picked));
        Expect(await Review(second, new { approve = true, universityId = linked, majorId = pickedLaw }, admin), 404, "no major named \"Law\"");
        var exact = await Review(second, new { approve = true, universityId = linked, majorId = linkedChemistry }, admin);
        Assert.Equal(linkedChemistry, exact["application"].GetProperty("major").GetProperty("id").GetInt32());

        // The applicant's own pick without a namesake is dropped; the student picks a major later.
        var third = await ApplyOk(Form(NewEmail(), picked, majorId: pickedLaw));
        var dropped = await Review(third, new { approve = true, universityId = linked }, admin);
        Expect(dropped, 200);
        Assert.Equal(JsonValueKind.Null, dropped["application"].GetProperty("major").ValueKind);
    }

    [Fact]
    public async Task Approval_refuses_an_email_that_got_an_account_meanwhile()
    {
        var (uniId, _) = await NonPartnerUniversity();
        var email = NewEmail();
        var id = await ApplyOk(Form(email, uniId));
        await AddRepresentative(await CreateCompany(), email);
        Expect(await Review(id, new { approve = true }, await Admin()), 409, "account with this email already exists");
    }

    // ---------- deleting a rejected application (D132) ----------

    private Task<Answer> Delete(int id, Session? as_) => Delete($"/api/verifications/{id}", as_);

    [Fact]
    public async Task Deleting_a_rejected_application_leaves_nothing_and_the_person_may_apply_again()
    {
        var (uniId, majorId) = await NonPartnerUniversity();
        var admin = await Admin();
        var email = NewEmail();
        var id = await ApplyOk(Form(email, uniId, majorId: majorId));
        Expect(await Review(id, new { approve = false, note = "The photo is blurry." }, admin), 200);
        string file;
        await using (var db = Api.CreateDb())
        {
            file = Path.Combine(Api.FilesRoot, (await db.StudentVerifications.SingleAsync(v => v.Id == id)).ProofReference!);
            db.EmailConfirmations.Add(new EmailConfirmation
            {
                Id = Guid.NewGuid(), Email = email, Purpose = EmailCodePurpose.Registration, CodeHash = "used",
                CreatedAt = DateTime.UtcNow.AddHours(-1), ExpiresAt = DateTime.UtcNow.AddMinutes(-45), ConfirmedAt = DateTime.UtcNow.AddMinutes(-59)
            });
            await db.SaveChangesAsync();
            Assert.Equal(1, await db.OutgoingEmails.CountAsync(e => e.Email == email));
        }
        Assert.True(File.Exists(file));

        Expect(await Delete(id, await AddRepresentative(await CreateCompany())), 403);
        Expect(await Delete(id, null), 401);
        Expect(await Delete(id, admin), 204);

        Assert.False(File.Exists(file));
        await using (var db = Api.CreateDb())
        {
            Assert.False(await db.StudentVerifications.AnyAsync(v => v.Email == email));
            Assert.False(await db.OutgoingEmails.AnyAsync(e => e.Email == email)); // the email with the decision had not gone out yet
            Assert.False(await db.EmailConfirmations.AnyAsync(c => c.Email == email));
        }
        Expect(await Get($"/api/verifications/{id}", admin), 404);
        Expect(await Get($"/api/verifications/{id}/proof", admin), 404);
        Expect(await Delete(id, admin), 404);
        Expect(await LoginRaw(email, Password), 401); // no status to read any more

        var again = await ApplyOk(Form(email, uniId, majorId: majorId));
        Assert.Empty((await Get($"/api/verifications/{again}", admin))["otherAttempts"].EnumerateArray());
        Expect(await Review(again, new { approve = true }, admin), 200);
        await Login(email, Password);
    }

    [Fact]
    public async Task Only_a_rejected_application_can_be_deleted()
    {
        var (uniId, _) = await NonPartnerUniversity();
        var admin = await Admin();
        var id = await ApplyOk(Form(NewEmail(), uniId));

        Expect(await Delete(id, admin), 409, "Only a rejected application");
        Expect(await Review(id, new { approve = true }, admin), 200);
        Expect(await Delete(id, admin), 409, "Only a rejected application");

        Expect(await Get($"/api/verifications/{id}/proof", admin), 200);
    }

    [Fact]
    public async Task Deleting_one_application_keeps_the_others_of_the_same_address()
    {
        var (uniId, _) = await NonPartnerUniversity();
        var admin = await Admin();
        var email = NewEmail();
        var first = await ApplyOk(Form(email, uniId));
        Expect(await Review(first, new { approve = false, note = "Blurry." }, admin), 200);
        var second = await ApplyOk(Form(email, uniId));
        Expect(await Review(second, new { approve = false, note = "Not a student ID." }, admin), 200);

        Expect(await Delete(first, admin), 204);

        Expect(await Get($"/api/verifications/{second}/proof", admin), 200);
        Assert.Equal("Not a student ID.", (await LoginRaw(email, Password))["reviewNote"].GetString());
        await using var db = Api.CreateDb();
        Assert.Equal(1, await db.OutgoingEmails.CountAsync(e => e.Email == email)); // about the second one
    }

    [Fact]
    public async Task An_application_whose_picture_is_already_gone_can_be_deleted()
    {
        var (uniId, _) = await NonPartnerUniversity();
        var admin = await Admin();
        var id = await ApplyOk(Form(NewEmail(), uniId));
        Expect(await Review(id, new { approve = false, note = "Blurry." }, admin), 200);
        await using (var scope = Api.Services.CreateAsyncScope())
            Assert.Equal(1, await ProofRetentionService.RunOnceAsync(scope.ServiceProvider.GetRequiredService<backend.Data.AppDbContext>(),
                scope.ServiceProvider.GetRequiredService<IFileStorage>(), 0, CancellationToken.None));

        Expect(await Delete(id, admin), 204);

        Expect(await Get($"/api/verifications/{id}", admin), 404);
    }

    // ---------- retention (D11, D53) ----------

    [Fact]
    public async Task Images_and_rejected_passwords_are_deleted_after_the_retention_period()
    {
        var (uniId, _) = await NonPartnerUniversity();
        var admin = await Admin();
        var rejectedEmail = NewEmail();
        var rejected = await ApplyOk(Form(rejectedEmail, uniId));
        Expect(await Review(rejected, new { approve = false, note = "Not a student ID." }, admin), 200);
        var recent = await ApplyOk(Form(NewEmail(), uniId));
        Expect(await Review(recent, new { approve = true }, admin), 200);
        var pending = await ApplyOk(Form(NewEmail(), uniId));

        await using (var db = Api.CreateDb())
            await db.StudentVerifications.Where(v => v.Id == rejected)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.ReviewedAt, DateTime.UtcNow.AddDays(-31)));
        await using (var scope = Api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<backend.Data.AppDbContext>();
            var files = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            Assert.Equal(1, await ProofRetentionService.RunOnceAsync(db, files, 30, CancellationToken.None));
        }

        var detail = await Get($"/api/verifications/{rejected}", admin);
        Assert.False(detail["application"].GetProperty("proofAvailable").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, detail["application"].GetProperty("proofDeletedAt").ValueKind);
        Expect(await Get($"/api/verifications/{rejected}/proof", admin), 404, "retention period");
        Expect(await LoginRaw(rejectedEmail, Password), 401); // the rejected applicant's password is gone too
        Expect(await Get($"/api/verifications/{recent}/proof", admin), 200);
        Expect(await Get($"/api/verifications/{pending}/proof", admin), 200);
    }
}
