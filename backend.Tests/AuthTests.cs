using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>Registration, login, sessions, staff accounts and disabling (flows 1, 2 and 12; D29–D33).</summary>
public class AuthTests(ApiFactory api) : ApiTest(api)
{
    // ---------- registration (flow 1) ----------
    [Fact]
    public async Task Partner_student_registers_with_university_email_and_logs_in()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var email = $"Layla.Haddad@{domain.ToUpperInvariant()}";
        var answer = await Post("/api/auth/register", new { email, emailProof = ProofOf(email), password = Password, fullName = "  Layla   Haddad ", organizationId = uni });
        Expect(answer, 201);
        Assert.Equal(email.ToLowerInvariant(), answer["email"].GetString());

        var session = await Login(email.ToLowerInvariant(), Password);
        Assert.Equal("Student", session.Role);
        var me = await Get("/api/auth/me", session);
        Expect(me, 200);
        Assert.Equal("Layla Haddad", me["name"].GetString());
        Assert.Equal(uni, me["organizationId"].GetInt32());
        Assert.False(me["profileSetupCompleted"].GetBoolean());

        await using var db = Api.CreateDb();
        var verification = await db.StudentVerifications.SingleAsync(v => v.Email == email.ToLowerInvariant());
        Assert.Equal("Verified", verification.Status.ToString());
        Assert.Equal("EmailDomain", verification.Method.ToString());
    }

    [Fact]
    public async Task Registration_refuses_wrong_domain_non_partner_unknown_university_and_taken_email()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var nonPartner = await CreateOrganization("University", isPartner: false);
        var company = await CreateCompany();

        Expect(await Post("/api/auth/register", new { email = "a@elsewhere.test", emailProof = ProofOf("a@elsewhere.test"), password = Password, fullName = "A", organizationId = uni }), 400, "university email");
        Expect(await Post("/api/auth/register", new { email = $"a@{domain}", emailProof = ProofOf($"a@{domain}"), password = Password, fullName = "A", organizationId = nonPartner }), 400, "not a partner");
        Expect(await Post("/api/auth/register", new { email = $"a@{domain}", emailProof = ProofOf($"a@{domain}"), password = Password, fullName = "A", organizationId = company }), 400, "University not found");
        Expect(await Post("/api/auth/register", new { email = $"a@{domain}", emailProof = ProofOf($"a@{domain}"), password = Password, fullName = "A", organizationId = 999999 }), 400, "University not found");
        Expect(await Post("/api/auth/register", new { email = $"a@{domain}", emailProof = ProofOf($"a@{domain}"), password = Password, fullName = "A", organizationId = uni, majorId = 999999 }), 400, "Major not found");

        Expect(await Post("/api/auth/register", new { email = $"a@{domain}", emailProof = ProofOf($"a@{domain}"), password = Password, fullName = "A", organizationId = uni }), 201);
        Expect(await Post("/api/auth/register", new { email = $"A@{domain}", emailProof = ProofOf($"A@{domain}"), password = Password, fullName = "A", organizationId = uni }), 409, "already registered");
    }

    [Fact]
    public async Task Registration_validates_the_body()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        Expect(await Post("/api/auth/register", new { email = "not-an-email", emailProof = ProofOf("not-an-email"), password = Password, fullName = "A", organizationId = uni }), 400);
        Expect(await Post("/api/auth/register", new { email = $"b@{domain}", emailProof = ProofOf($"b@{domain}"), password = "short", fullName = "A", organizationId = uni }), 400);
        Expect(await Post("/api/auth/register", new { email = $"b@{domain}", emailProof = ProofOf($"b@{domain}"), password = Password, fullName = "", organizationId = uni }), 400);
    }

    // ---------- login (flow 2) ----------
    [Fact]
    public async Task Login_refuses_wrong_password_and_unknown_email_the_same_way()
    {
        var wrong = await LoginRaw(ApiFactory.AdminEmail, "Wrong-Passw0rd!");
        var unknown = await LoginRaw("nobody@talentbridge.test", "Wrong-Passw0rd!");
        Expect(wrong, 401, "Invalid email or password");
        Expect(unknown, 401, "Invalid email or password");
        Expect(await LoginRaw("not an email", "x"), 401);
    }

    [Fact]
    public async Task Admin_logs_in_with_case_insensitive_email()
    {
        var session = await Login(ApiFactory.AdminEmail.ToUpperInvariant(), ApiFactory.AdminPassword);
        Assert.Equal("Admin", session.Role);
        var me = await Get("/api/auth/me", session);
        Assert.Equal(ApiFactory.AdminEmail, me["email"].GetString());
    }

    [Fact]
    public async Task Me_needs_a_valid_token()
    {
        Expect(await Get("/api/auth/me"), 401);
        Expect(await Send(HttpMethod.Get, "/api/auth/me", null, null, bearer: "not-a-token"), 401);
    }

    // ---------- sessions (flow 12) ----------
    [Fact]
    public async Task Refresh_rotates_the_token_and_the_old_one_stops_working()
    {
        var session = await Admin();
        var refreshed = await Post("/api/auth/refresh", new { refreshToken = session.RefreshToken });
        Expect(refreshed, 200);
        var newRefresh = refreshed["refreshToken"].GetString()!;
        Assert.NotEqual(session.RefreshToken, newRefresh);
        Expect(await Send(HttpMethod.Get, "/api/auth/me", null, null, bearer: refreshed["accessToken"].GetString()), 200);

        Expect(await Post("/api/auth/refresh", new { refreshToken = "unknown-token" }), 401);
    }

    [Fact]
    public async Task Reusing_a_rotated_refresh_token_revokes_every_session()
    {
        var first = await Admin();
        var second = await Admin();
        var rotated = await Post("/api/auth/refresh", new { refreshToken = first.RefreshToken });
        Expect(rotated, 200);

        // The rotated token is used again after the grace window (D94): it may have been stolen, so every session ends.
        await MoveSwapBack(first.RefreshToken, TimeSpan.FromSeconds(10));
        Expect(await Post("/api/auth/refresh", new { refreshToken = first.RefreshToken }), 401);
        Expect(await Post("/api/auth/refresh", new { refreshToken = rotated["refreshToken"].GetString() }), 401);
        Expect(await Post("/api/auth/refresh", new { refreshToken = second.RefreshToken }), 401);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var session = await Admin();
        var logout = await Post("/api/auth/logout", new { refreshToken = session.RefreshToken });
        Expect(logout, 204);
        Expect(await Post("/api/auth/refresh", new { refreshToken = session.RefreshToken }), 401);
        Expect(await Post("/api/auth/logout", new { refreshToken = session.RefreshToken }), 204);
    }

    // ---------- staff and disabling (D31, D32) ----------
    [Fact]
    public async Task Admin_creates_staff_who_can_log_in_as_Admin()
    {
        var admin = await Admin();
        var created = await Post("/api/admin/staff", new { email = "Support@TalentBridge.test", password = Password, name = "Sara", jobTitle = "Support" }, admin);
        Expect(created, 201);
        Assert.Equal("support@talentbridge.test", created["email"].GetString());
        Expect(await Post("/api/admin/staff", new { email = "support@talentbridge.test", password = Password, name = "Sara", jobTitle = "Support" }, admin), 409);

        var staff = await Login("support@talentbridge.test", Password);
        Assert.Equal("Admin", staff.Role);
        var list = await Get("/api/admin/staff", staff);
        Expect(list, 200);
        Assert.Equal(2, list.Json.GetArrayLength());
    }

    [Fact]
    public async Task An_Admin_changes_the_name_and_job_title_of_any_Admin()
    {
        var admin = await Admin();
        var id = (await Post("/api/admin/staff", new { email = "support@talentbridge.test", password = Password, name = "Sara", jobTitle = "Support" }, admin))["id"].GetInt32();
        var other = await Login("support@talentbridge.test", Password);
        var own = (await Get("/api/admin/staff", admin)).Json.EnumerateArray().Single(a => a.GetProperty("email").GetString() == ApiFactory.AdminEmail).GetProperty("id").GetInt32();

        var changed = await Put($"/api/admin/staff/{id}", new { name = "  Sara   Ahmad ", jobTitle = " Support  lead " }, admin);
        Expect(changed, 200);
        Assert.Equal(("Sara Ahmad", "Support lead", "support@talentbridge.test"), (changed["name"].GetString(), changed["jobTitle"].GetString(), changed["email"].GetString()));
        Assert.Equal("Sara Ahmad", (await Get("/api/auth/me", other))["name"].GetString());
        Expect(await Put($"/api/admin/staff/{own}", new { name = "First Admin", jobTitle = "Owner" }, admin), 200); // the own ones too
        Assert.Equal("First Admin", (await Get("/api/auth/me", admin))["name"].GetString());

        Expect(await Put($"/api/admin/staff/{id}", new { name = "   ", jobTitle = "Support" }, admin), 400);
        Expect(await Put($"/api/admin/staff/{id}", new { name = "Sara" }, admin), 400);
        Expect(await Put($"/api/admin/staff/{id}", new { name = "Sara", jobTitle = new string('x', 101) }, admin), 400);
        Expect(await Put("/api/admin/staff/99999", new { name = "Sara", jobTitle = "Support" }, admin), 404, "Admin not found.");
        var (uni, domain) = await CreatePartnerUniversity();
        Expect(await Put($"/api/admin/staff/{id}", new { name = "Sara", jobTitle = "Support" }, await RegisterStudent(uni, domain)), 403);
        Assert.Equal("Sara Ahmad", (await Get("/api/auth/me", other))["name"].GetString()); // nothing of that was kept
    }

    [Fact]
    public async Task Only_Admins_use_the_admin_tools()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        Expect(await Get("/api/admin/staff"), 401);
        Expect(await Get("/api/admin/staff", student), 403);
        Expect(await Post("/api/admin/staff", new { email = "x@talentbridge.test", password = Password, name = "X", jobTitle = "X" }, student), 403);
    }

    [Fact]
    public async Task Disabling_an_account_blocks_it_at_once_and_enabling_restores_it()
    {
        var admin = await Admin();
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        Expect(await Get("/api/auth/me", student), 200);

        var disabled = await Post($"/api/admin/accounts/{Uri.EscapeDataString(student.Email)}/disable", null, admin);
        Expect(disabled, 200);
        Assert.False(disabled["isActive"].GetBoolean());

        // The still valid access token is refused, refresh fails and login says the account is disabled.
        Expect(await Get("/api/auth/me", student), 401);
        Expect(await Post("/api/auth/refresh", new { refreshToken = student.RefreshToken }), 401);
        Expect(await LoginRaw(student.Email, Password), 403, "disabled");

        Expect(await Post($"/api/admin/accounts/{Uri.EscapeDataString(student.Email)}/enable", null, admin), 200);
        await Login(student.Email, Password);
    }

    [Fact]
    public async Task Admin_cannot_disable_themself_or_an_unknown_account()
    {
        var admin = await Admin();
        Expect(await Post($"/api/admin/accounts/{Uri.EscapeDataString(ApiFactory.AdminEmail)}/disable", null, admin), 400, "your own account");
        Expect(await Post("/api/admin/accounts/nobody%40talentbridge.test/disable", null, admin), 404);
    }
}
