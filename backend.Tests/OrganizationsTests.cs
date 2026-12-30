using System.Text.Json;
using backend.Tests.Infrastructure;

namespace backend.Tests;

/// <summary>
/// Organizations and universities (UC33–UC39, D22, D55, D56): organizations, representatives and the lead, colleges
/// and majors, the read-only student list, a student's first major pick, and later major changes and transfers.
/// </summary>
public class OrganizationsTests(ApiFactory api) : ApiTest(api)
{
    private record University(int Id, string Domain, int C1, int C2, Session Lead, Session Rep1, Session Rep2);

    private async Task<University> SetUpUniversity()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var c1 = await CreateCollege(uni, "Engineering");
        var c2 = await CreateCollege(uni, "Business");
        return new University(uni, domain, c1, c2,
            await AddRepresentative(uni, isLead: true),
            await AddRepresentative(uni, collegeId: c1),
            await AddRepresentative(uni, collegeId: c2));
    }

    private async Task<JsonElement> RepresentativeOf(int organizationId, Session rep)
    {
        var detail = await Get($"/api/organizations/{organizationId}", await Admin());
        Expect(detail, 200);
        return detail["representatives"].EnumerateArray().Single(r => r.GetProperty("email").GetString() == rep.Email).Clone();
    }

    private async Task<int> RepresentativeId(int organizationId, Session rep) =>
        (await RepresentativeOf(organizationId, rep)).GetProperty("id").GetInt32();

    private async Task<int> AddMajor(int collegeId, string name, Session? by = null)
    {
        var answer = await Post($"/api/colleges/{collegeId}/majors", new { name }, by ?? await Admin());
        Expect(answer, 201);
        return answer["id"].GetInt32();
    }

    private static string StudentUrl(University u, Session student) =>
        $"/api/universities/{u.Id}/students/{Uri.EscapeDataString(student.Email)}/major";

    private async Task<int?> MajorOf(University u, Session student)
    {
        var list = await Get($"/api/universities/{u.Id}/students?search={Uri.EscapeDataString(student.Email)}", u.Lead);
        Expect(list, 200);
        var major = Assert.Single(list.Json.EnumerateArray()).GetProperty("major");
        return major.ValueKind == JsonValueKind.Null ? null : major.GetProperty("id").GetInt32();
    }

    // ---------- organizations ----------

    [Fact]
    public async Task Admins_add_and_change_organizations()
    {
        var admin = await Admin();

        var company = await Post("/api/organizations", new { name = "  Acme  ", type = "Company", city = "Amman", isPartner = false }, admin);
        Expect(company, 201);
        Assert.Equal("Acme", company["name"].GetString());
        Assert.Equal("Company", company["type"].GetString());
        var companyId = company["id"].GetInt32();

        Expect(await Post("/api/organizations", new { name = "acme", type = "Company", isPartner = false }, admin), 409, "already exists");
        Expect(await Post("/api/organizations", new { name = "Acme", type = "University", isPartner = false }, admin), 201);
        Expect(await Post("/api/organizations", new { name = "Partner Co", type = "Company", isPartner = true, emailDomain = "co.test" }, admin), 400, "Only a university");
        Expect(await Post("/api/organizations", new { name = "No Domain U", type = "University", isPartner = true }, admin), 400, "email domain");
        Expect(await Post("/api/organizations", new { name = "Bad Domain U", type = "University", isPartner = true, emailDomain = "not a domain" }, admin), 400);
        Expect(await Post("/api/organizations", new { name = "  ", type = "Company", isPartner = false }, admin), 400);

        var uni = await Post("/api/organizations", new { name = "North University", type = "University", isPartner = true, emailDomain = "North.EDU.test" }, admin);
        Expect(uni, 201);
        Assert.Equal("north.edu.test", uni["emailDomain"].GetString());
        Expect(await Post("/api/organizations", new { name = "South University", type = "University", isPartner = true, emailDomain = "north.edu.test" }, admin), 409, "email domain");

        var changed = await Put($"/api/organizations/{companyId}", new { name = "Acme Labs", city = "Irbid", isPartner = false }, admin);
        Expect(changed, 200);
        Assert.Equal("Acme Labs", changed["name"].GetString());
        Assert.Equal("Irbid", changed["city"].GetString());
        Expect(await Put("/api/organizations/99999", new { name = "X", isPartner = false }, admin), 404);

        var universities = await Get("/api/organizations?type=University", admin);
        Expect(universities, 200);
        Assert.All(universities.Json.EnumerateArray(), o => Assert.Equal("University", o.GetProperty("type").GetString()));
        var found = await Get("/api/organizations?search=labs", admin);
        Assert.Equal(companyId, Assert.Single(found.Json.EnumerateArray()).GetProperty("id").GetInt32());

        // Representatives see their own organization only, and change nothing.
        var rep = await AddRepresentative(companyId);
        Expect(await Get($"/api/organizations/{companyId}", rep), 200);
        Expect(await Get($"/api/organizations/{uni["id"].GetInt32()}", rep), 404);
        Expect(await Get("/api/organizations", rep), 403);
        Expect(await Post("/api/organizations", new { name = "Mine", type = "Company", isPartner = false }, rep), 403);
        Expect(await Put($"/api/organizations/{companyId}", new { name = "Mine", isPartner = false }, rep), 403);
    }

    // ---------- representatives and the lead ----------

    [Fact]
    public async Task A_university_has_one_lead_who_manages_its_college_representatives()
    {
        var u = await SetUpUniversity();
        var admin = await Admin();
        var company = await CreateCompany();
        object Rep(string email, bool isLead = false, int? collegeId = null) => new { email, password = Password, name = "Rep", isLead, collegeId };

        Expect(await Post($"/api/organizations/{company}/representatives", Rep("a@co.test", isLead: true), admin), 400, "no lead or college");
        Expect(await Post($"/api/organizations/{u.Id}/representatives", Rep("b@uni.test"), admin), 400, "lead or in one of its colleges");
        Expect(await Post($"/api/organizations/{u.Id}/representatives", Rep("c@uni.test", isLead: true), admin), 409);
        Expect(await Post($"/api/organizations/{u.Id}/representatives", Rep("d@uni.test", collegeId: 99999), admin), 404);
        Expect(await Post($"/api/organizations/{u.Id}/representatives", Rep(u.Rep1.Email, collegeId: u.C1), admin), 409, "already registered");

        // The lead adds college representatives, never another lead; college representatives add no one.
        var added = await Post($"/api/organizations/{u.Id}/representatives", Rep("e@uni.test", collegeId: u.C2), u.Lead);
        Expect(added, 201);
        Assert.Equal(u.C2, added["college"].GetProperty("id").GetInt32());
        Expect(await Post($"/api/organizations/{u.Id}/representatives", Rep("f@uni.test", isLead: true), u.Lead), 403, "appoint");
        Expect(await Post($"/api/organizations/{u.Id}/representatives", Rep("g@uni.test", collegeId: u.C1), u.Rep1), 403);
        var (otherUni, _) = await CreatePartnerUniversity();
        Expect(await Post($"/api/organizations/{otherUni}/representatives", Rep("h@uni.test", collegeId: u.C1), u.Lead), 404);

        // The lead moves college representatives between colleges.
        var rep1 = await RepresentativeId(u.Id, u.Rep1);
        var moved = await Put($"/api/organizations/{u.Id}/representatives/{rep1}/college", new { collegeId = u.C2 }, u.Lead);
        Expect(moved, 200);
        Assert.Equal(u.C2, moved["college"].GetProperty("id").GetInt32());
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{rep1}/college", new { collegeId = u.C2 }, u.Lead), 409, "already in that college");
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{rep1}/college", new { collegeId = u.C1 }, u.Rep2), 403);
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{await RepresentativeId(u.Id, u.Lead)}/college", new { collegeId = u.C1 }, admin), 400);
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{rep1}/college", new { collegeId = 99999 }, admin), 404);

        // The lead disables and enables them; a disabled representative cannot sign in.
        var disabled = await Put($"/api/organizations/{u.Id}/representatives/{rep1}/active", new { isActive = false }, u.Lead);
        Expect(disabled, 200);
        Assert.False(disabled["isActive"].GetBoolean());
        Expect(await LoginRaw(u.Rep1.Email, Password), 403, "disabled");
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{rep1}/active", new { isActive = true }, u.Lead), 200);
        Expect(await LoginRaw(u.Rep1.Email, Password), 200);
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{await RepresentativeId(u.Id, u.Lead)}/active", new { isActive = false }, u.Lead), 400, "own account");
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{await RepresentativeId(u.Id, u.Rep2)}/active", new { isActive = false }, u.Rep1), 403);
    }

    [Fact]
    public async Task Representatives_are_renamed_by_those_who_may_add_them()
    {
        var u = await SetUpUniversity();
        var admin = await Admin();
        var (rep1, lead) = (await RepresentativeId(u.Id, u.Rep1), await RepresentativeId(u.Id, u.Lead));
        string Url(int id) => $"/api/organizations/{u.Id}/representatives/{id}";

        var renamed = await Put(Url(rep1), new { name = "  Nour   Hasan " }, u.Lead);
        Expect(renamed, 200);
        Assert.Equal(("Nour Hasan", u.Rep1.Email, u.C1), (renamed["name"].GetString(), renamed["email"].GetString(), renamed["college"].GetProperty("id").GetInt32()));
        Assert.Equal("Nour Hasan", (await Get("/api/auth/me", u.Rep1))["name"].GetString());
        Expect(await Put(Url(lead), new { name = "The Lead" }, admin), 200);

        // Not the lead's own name, not by another college's representative, and nobody of another organization.
        Expect(await Put(Url(lead), new { name = "Me" }, u.Lead), 403, "Only an Admin renames the lead");
        Expect(await Put(Url(rep1), new { name = "Me" }, u.Rep1), 403, "rename representatives");
        var company = await CreateCompany();
        var colleague = await AddRepresentative(company);
        var second = await AddRepresentative(company);
        Expect(await Put($"/api/organizations/{company}/representatives/{await RepresentativeId(company, second)}", new { name = "X" }, colleague), 403);
        Expect(await Put(Url(rep1), new { name = "X" }, colleague), 404);
        Expect(await Put($"/api/organizations/{company}/representatives/{rep1}", new { name = "X" }, admin), 404); // not of this one
        Expect(await Put(Url(rep1), new { name = "X" }, await AddEvaluator(company)), 403);
        Expect(await Put(Url(rep1), new { name = " " }, admin), 400);
        Expect(await Put(Url(rep1), new { name = new string('x', 201) }, admin), 400);
        Assert.Equal("Nour Hasan", (await Get("/api/auth/me", u.Rep1))["name"].GetString());
    }

    [Fact]
    public async Task Admins_appoint_a_new_lead_and_the_old_one_moves_or_leaves()
    {
        var u = await SetUpUniversity();
        var admin = await Admin();
        var rep1 = await RepresentativeId(u.Id, u.Rep1);
        var rep2 = await RepresentativeId(u.Id, u.Rep2);
        var lead = await RepresentativeId(u.Id, u.Lead);

        Expect(await Put($"/api/organizations/{u.Id}/lead", new { representativeId = rep1 }, admin), 400, "Choose the college");
        Expect(await Put($"/api/organizations/{u.Id}/lead", new { representativeId = rep1, formerLeadCollegeId = u.C2, removeFormerLead = true }, admin), 400, "not both");
        Expect(await Put($"/api/organizations/{u.Id}/lead", new { representativeId = lead, formerLeadCollegeId = u.C2 }, admin), 409, "already the lead");
        Expect(await Put($"/api/organizations/{u.Id}/lead", new { representativeId = 99999, formerLeadCollegeId = u.C2 }, admin), 404);
        Expect(await Put($"/api/organizations/{await CreateCompany()}/lead", new { representativeId = rep1 }, admin), 400, "Only a university");
        Expect(await Put($"/api/organizations/{u.Id}/lead", new { representativeId = rep1, formerLeadCollegeId = u.C2 }, u.Lead), 403);

        // The old lead becomes a representative of the chosen college.
        var appointed = await Put($"/api/organizations/{u.Id}/lead", new { representativeId = rep1, formerLeadCollegeId = u.C2 }, admin);
        Expect(appointed, 200);
        Assert.True(appointed["isLead"].GetBoolean());
        Assert.Equal(JsonValueKind.Null, appointed["college"].ValueKind);
        var former = await RepresentativeOf(u.Id, u.Lead);
        Assert.False(former.GetProperty("isLead").GetBoolean());
        Assert.Equal(u.C2, former.GetProperty("college").GetProperty("id").GetInt32());
        Expect(await Post($"/api/organizations/{u.Id}/representatives", new { email = "new@uni.test", password = Password, name = "New", collegeId = u.C1 }, u.Lead), 403);

        // Or the old lead leaves: their account is disabled, their history kept.
        Expect(await Put($"/api/organizations/{u.Id}/lead", new { representativeId = rep2, removeFormerLead = true }, admin), 200);
        var gone = await RepresentativeOf(u.Id, u.Rep1);
        Assert.False(gone.GetProperty("isLead").GetBoolean());
        Assert.False(gone.GetProperty("isActive").GetBoolean());
        Expect(await LoginRaw(u.Rep1.Email, Password), 403, "disabled");
        Assert.True((await RepresentativeOf(u.Id, u.Rep2)).GetProperty("isLead").GetBoolean());
    }

    // ---------- colleges and majors ----------

    [Fact]
    public async Task The_lead_runs_colleges_and_each_college_runs_its_majors()
    {
        var u = await SetUpUniversity();
        var admin = await Admin();

        var college = await Post($"/api/universities/{u.Id}/colleges", new { name = "  Medicine " }, u.Lead);
        Expect(college, 201);
        Assert.Equal("Medicine", college["name"].GetString());
        var medicine = college["id"].GetInt32();
        Expect(await Post($"/api/universities/{u.Id}/colleges", new { name = "medicine" }, u.Lead), 409, "already has a college");
        Expect(await Post($"/api/universities/{u.Id}/colleges", new { name = "Law" }, u.Rep1), 403);
        var (otherUni, _) = await CreatePartnerUniversity();
        Expect(await Post($"/api/universities/{otherUni}/colleges", new { name = "Law" }, u.Lead), 403);
        Expect(await Post($"/api/universities/{u.Id}/colleges", new { name = " " }, u.Lead), 400);

        Expect(await Put($"/api/universities/{u.Id}/colleges/{medicine}", new { name = "Medicine and Health" }, u.Lead), 200);
        Expect(await Put($"/api/universities/{u.Id}/colleges/{medicine}", new { name = "Engineering" }, admin), 409);
        Expect(await Put($"/api/universities/{u.Id}/colleges/99999", new { name = "Nowhere" }, admin), 404);

        // A college's representatives, the lead and Admins manage its majors; names are unique in the university.
        var software = await AddMajor(u.C1, "Software Engineering", u.Rep1);
        Expect(await Post($"/api/colleges/{u.C2}/majors", new { name = "Marketing" }, u.Rep1), 403, "college's representatives");
        Expect(await Post($"/api/colleges/{u.C2}/majors", new { name = "software engineering" }, u.Rep2), 409, "major with this name");
        Expect(await Post($"/api/colleges/{u.C1}/majors", new { name = "Robotics", categoryId = 99999 }, u.Rep1), 404, "Category");
        var category = (await Get("/api/categories", admin)).Json.EnumerateArray().First();
        var robotics = await Post($"/api/colleges/{u.C1}/majors", new { name = "Robotics", categoryId = category.GetProperty("id").GetInt32() }, u.Lead);
        Expect(robotics, 201);
        Assert.Equal(category.GetProperty("id").GetInt32(), robotics["category"].GetProperty("id").GetInt32());
        var marketing = await AddMajor(u.C2, "Marketing", admin);

        var renamed = await Put($"/api/colleges/{u.C1}/majors/{software}", new { name = "Software Eng." }, u.Rep1);
        Expect(renamed, 200);
        Assert.Equal("Software Eng.", renamed["name"].GetString());
        Expect(await Put($"/api/colleges/{u.C1}/majors/{marketing}", new { name = "X" }, u.Rep1), 404, "not found in this college");
        Expect(await Put($"/api/colleges/{u.C1}/majors/{software}", new { name = "Marketing" }, u.Rep1), 409);

        // Anyone can list the colleges with their majors (the registration form).
        var listed = await Get($"/api/universities/{u.Id}/colleges");
        Expect(listed, 200);
        var engineering = listed.Json.EnumerateArray().Single(c => c.GetProperty("id").GetInt32() == u.C1);
        Assert.Equal(["Robotics", "Software Eng."], engineering.GetProperty("majors").EnumerateArray().Select(m => m.GetProperty("name").GetString()!).Order().ToArray());
        Expect(await Get("/api/universities/99999/colleges"), 404);

        // A major in use cannot be removed; an unused one can.
        await RegisterStudent(u.Id, u.Domain, majorId: software);
        Expect(await Delete($"/api/colleges/{u.C1}/majors/{software}", u.Rep1), 409, "Rename it instead");
        Expect(await Delete($"/api/colleges/{u.C1}/majors/{robotics["id"].GetInt32()}", u.Rep2), 403);
        Expect(await Delete($"/api/colleges/{u.C1}/majors/{robotics["id"].GetInt32()}", u.Rep1), 204);
    }

    // ---------- students ----------

    [Fact]
    public async Task Representatives_see_their_students_and_a_student_picks_a_major_once()
    {
        var u = await SetUpUniversity();
        var software = await AddMajor(u.C1, "Software Engineering");
        var marketing = await AddMajor(u.C2, "Marketing");
        var (otherUni, otherDomain) = await CreatePartnerUniversity();
        var foreign = await AddMajor(await CreateCollege(otherUni), "Physics");

        var lina = await RegisterStudent(u.Id, u.Domain, "Lina Haddad", software);
        var omar = await RegisterStudent(u.Id, u.Domain, "Omar Saleh");
        await RegisterStudent(otherUni, otherDomain, "Sara Khalil");

        // The first pick is the student's own; it places them in the major's college. The account says so (D101).
        var before = await Get("/api/auth/me", omar);
        Assert.True(before["mayChooseMajor"].GetBoolean());
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null), (before["major"].ValueKind, before["college"].ValueKind));
        Expect(await Put("/api/students/me/major", new { majorId = foreign }, omar), 404, "at your university");
        var picked = await Put("/api/students/me/major", new { majorId = marketing }, omar);
        var after = await Get("/api/auth/me", omar);
        Assert.False(after["mayChooseMajor"].GetBoolean());
        Assert.Equal((marketing, "Marketing", u.C2), (after["major"].GetProperty("id").GetInt32(), after["major"].GetProperty("name").GetString(), after["college"].GetProperty("id").GetInt32()));
        Assert.Equal(JsonValueKind.Null, (await Get("/api/auth/me", u.Rep1))["mayChooseMajor"].ValueKind); // students only
        Expect(picked, 200);
        Assert.Equal(u.C2, picked["college"].GetProperty("id").GetInt32());
        Expect(await Put("/api/students/me/major", new { majorId = software }, omar), 409, "already set");
        Expect(await Put("/api/students/me/major", new { majorId = software }, u.Rep1), 403);

        static string[] Names(Answer list) => list.Json.EnumerateArray().Select(s => s.GetProperty("fullName").GetString()!).ToArray();
        var url = $"/api/universities/{u.Id}/students";
        Assert.Equal(["Lina Haddad", "Omar Saleh"], Names(await Get(url, u.Lead)));
        Assert.Equal(["Lina Haddad", "Omar Saleh"], Names(await Get(url, await Admin())));
        Assert.Equal(["Omar Saleh"], Names(await Get($"{url}?collegeId={u.C2}", u.Lead)));
        Assert.Equal(["Lina Haddad"], Names(await Get($"{url}?search=hadd", u.Lead)));
        Assert.Equal(["Lina Haddad"], Names(await Get(url, u.Rep1)));
        Assert.Equal(["Omar Saleh"], Names(await Get(url, u.Rep2)));
        Expect(await Get($"{url}?collegeId={u.C2}", u.Rep1), 403, "own college");
        Expect(await Get($"/api/universities/{otherUni}/students", u.Lead), 404);
        Expect(await Get(url, lina), 403);

        var row = (await Get($"{url}?search=lina", u.Lead)).Json.EnumerateArray().Single();
        Assert.Equal("Software Engineering", row.GetProperty("major").GetProperty("name").GetString());
        Assert.Equal(0, row.GetProperty("teamCount").GetInt32());
        Assert.True(row.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Major_changes_inside_a_college_are_direct_and_across_colleges_go_through_a_transfer()
    {
        var u = await SetUpUniversity();
        var software = await AddMajor(u.C1, "Software Engineering");
        var computing = await AddMajor(u.C1, "Computer Science");
        var marketing = await AddMajor(u.C2, "Marketing");
        var finance = await AddMajor(u.C2, "Finance");
        var lina = await RegisterStudent(u.Id, u.Domain, "Lina Haddad", software);

        // Inside the college: direct. Across colleges: a college representative must ask.
        var changed = await Put(StudentUrl(u, lina), new { majorId = computing }, u.Rep1);
        Expect(changed, 200);
        Assert.Equal("Computer Science", changed["major"].GetProperty("name").GetString());
        Expect(await Put(StudentUrl(u, lina), new { majorId = computing }, u.Rep1), 409, "already has this major");
        Expect(await Put(StudentUrl(u, lina), new { majorId = marketing }, u.Rep1), 409, "Request a transfer");
        Expect(await Put(StudentUrl(u, lina), new { majorId = marketing }, u.Rep2), 404, "No student of this college");

        var transfers = $"/api/universities/{u.Id}/major-transfers";
        Expect(await Post(transfers, new { studentEmail = lina.Email, toMajorId = software }, u.Rep1), 400, "Change it directly");
        Expect(await Post(transfers, new { studentEmail = lina.Email, toMajorId = marketing }, u.Lead), 400, "directly");
        Expect(await Post(transfers, new { studentEmail = lina.Email, toMajorId = marketing }, u.Rep2), 404);
        var asked = await Post(transfers, new { studentEmail = lina.Email, toMajorId = marketing, note = "Wants business" }, u.Rep1);
        Expect(asked, 201);
        Assert.Equal("Pending", asked["status"].GetString());
        Assert.Equal(u.C1, asked["from"].GetProperty("college").GetProperty("id").GetInt32());
        Assert.Equal(u.C2, asked["to"].GetProperty("college").GetProperty("id").GetInt32());
        var first = asked["id"].GetInt32();
        Expect(await Post(transfers, new { studentEmail = lina.Email, toMajorId = finance }, u.Rep1), 409, "pending transfer");

        // Both colleges list it; only the receiving one decides, only the requesting one cancels.
        Assert.Equal(first, Assert.Single((await Get(transfers, u.Rep2)).Json.EnumerateArray()).GetProperty("id").GetInt32());
        Assert.Single((await Get($"{transfers}?status=Pending", u.Rep1)).Json.EnumerateArray());
        Expect(await Put($"{transfers}/{first}/accept", null, u.Rep1), 403, "receiving college");
        Expect(await Put($"{transfers}/{first}/cancel", new { }, u.Rep2), 403, "requesting college");
        var accepted = await Put($"{transfers}/{first}/accept", null, u.Rep2);
        Expect(accepted, 200);
        Assert.Equal("Accepted", accepted["status"].GetString());
        Assert.Equal(u.Rep2.Email, accepted["decidedByEmail"].GetString());
        Assert.Equal(marketing, await MajorOf(u, lina));
        Expect(await Put($"{transfers}/{first}/decline", new { }, u.Rep2), 409, "already been decided");

        // Declined with a note; cancelled by the requester.
        var back = await Post(transfers, new { studentEmail = lina.Email, toMajorId = software }, u.Rep2);
        Expect(back, 201);
        var declined = await Put($"{transfers}/{back["id"].GetInt32()}/decline", new { note = "No seats" }, u.Rep1);
        Expect(declined, 200);
        Assert.Equal("Declined", declined["status"].GetString());
        Assert.Equal("No seats", declined["decisionNote"].GetString());
        var again = await Post(transfers, new { studentEmail = lina.Email, toMajorId = software }, u.Rep2);
        Expect(again, 201);
        Expect(await Put($"{transfers}/{again["id"].GetInt32()}/cancel", new { note = "Changed mind" }, u.Rep2), 200);
        Assert.Equal(marketing, await MajorOf(u, lina));

        // A direct change by the lead cancels the pending transfer; it can no longer be accepted.
        var pending = await Post(transfers, new { studentEmail = lina.Email, toMajorId = computing }, u.Rep2);
        Expect(pending, 201);
        Expect(await Put(StudentUrl(u, lina), new { majorId = software }, u.Lead), 200);
        var list = await Get(transfers, u.Lead);
        var cancelled = list.Json.EnumerateArray().Single(t => t.GetProperty("id").GetInt32() == pending["id"].GetInt32());
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        Expect(await Put($"{transfers}/{pending["id"].GetInt32()}/accept", null, u.Rep1), 409);
        Assert.Equal(software, await MajorOf(u, lina));
    }
}
