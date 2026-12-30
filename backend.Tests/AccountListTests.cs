using backend.Auth;
using backend.Models;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>The Admin's list of all accounts, when somebody last signed in, and the cleanup of old refresh tokens (D106).</summary>
public class AccountListTests(ApiFactory api) : ApiTest(api)
{
    private const string Url = "/api/admin/accounts";

    /// <summary>The addresses in the answer, in its order.</summary>
    private async Task<string[]> Found(string filters, Session admin)
    {
        var answer = await Get(Url + "?" + filters, admin);
        Expect(answer, 200);
        var emails = answer["items"].EnumerateArray().Select(i => i.GetProperty("email").GetString()!).ToArray();
        Assert.Equal(emails.Length, answer["total"].GetInt32()); // everything fits on one page here
        return emails;
    }

    private async Task<DateTime?> LastSignIn(string email)
    {
        await using var db = Api.CreateDb();
        return (await db.Accounts.AsNoTracking().SingleAsync(a => a.Email == email)).LastSignInAt;
    }

    [Fact]
    public async Task Only_Admins_see_the_list()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var evaluator = await AddEvaluator(company, rep);
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);

        Expect(await Get(Url), 401);
        foreach (var other in new[] { rep, evaluator, student })
            Expect(await Get(Url, other), 403);
        Expect(await Get(Url, await Admin()), 200);
    }

    [Fact]
    public async Task Every_role_is_listed_with_its_name_and_organization_the_newest_first()
    {
        var company = await CreateCompany("Bright Water");
        var rep = await AddRepresentative(company);
        var (uni, domain) = await CreatePartnerUniversity("Trial University");
        var evaluator = await AddEvaluator(uni, collegeId: await CreateCollege(uni));
        var student = await RegisterStudent(uni, domain, "سارة أحمد");
        await using (var db = Api.CreateDb())
            await db.Accounts.Where(a => a.Email == rep.Email).ExecuteUpdateAsync(s => s
                .SetProperty(a => a.TwoFactorEnabledAt, DateTime.UtcNow).SetProperty(a => a.LastSignInAt, (DateTime?)null));

        var answer = await Get(Url, await Admin());
        Expect(answer, 200);
        Assert.Equal((4, 1, 50), (answer["total"].GetInt32(), answer["page"].GetInt32(), answer["pageSize"].GetInt32()));
        var rows = answer["items"].EnumerateArray().ToArray();
        Assert.Equal([student.Email, evaluator.Email, rep.Email, ApiFactory.AdminEmail], rows.Select(r => r.GetProperty("email").GetString()));
        Assert.Equal(["Student", "Evaluator", "Representative", "Admin"], rows.Select(r => r.GetProperty("role").GetString()));
        Assert.Equal("سارة أحمد", rows[0].GetProperty("name").GetString());
        Assert.Equal("Evaluator " + evaluator.Email, rows[1].GetProperty("name").GetString());
        Assert.False(string.IsNullOrEmpty(rows[3].GetProperty("name").GetString()));

        foreach (var (row, id, name, type) in new[] { (0, uni, "Trial University", "University"), (1, uni, "Trial University", "University"), (2, company, "Bright Water", "Company") })
        {
            var organization = rows[row].GetProperty("organization");
            Assert.Equal((id, name, type), (organization.GetProperty("id").GetInt32(), organization.GetProperty("name").GetString(), organization.GetProperty("type").GetString()));
        }
        Assert.Equal(System.Text.Json.JsonValueKind.Null, rows[3].GetProperty("organization").ValueKind);

        Assert.All(rows, r => Assert.True(r.GetProperty("isActive").GetBoolean()));
        Assert.Equal([false, false, true, false], rows.Select(r => r.GetProperty("twoFactorEnabled").GetBoolean()));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, rows[2].GetProperty("lastSignInAt").ValueKind);
        Assert.InRange(rows[0].GetProperty("lastSignInAt").GetDateTime(), rows[0].GetProperty("createdAt").GetDateTime(), DateTime.UtcNow);
        // Nothing secret comes along.
        Assert.DoesNotContain("password", answer.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", answer.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_filters_narrow_the_list_alone_and_together()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var evaluator = await AddEvaluator(company);
        var (uni, domain) = await CreatePartnerUniversity();
        var lead = await AddRepresentative(uni, isLead: true);
        var active = await RegisterStudent(uni, domain);
        var disabled = await RegisterStudent(uni, domain);
        var admin = await Admin();
        Expect(await Post($"{Url}/{disabled.Email}/disable", null, admin), 200);

        Assert.Equal([lead.Email, rep.Email], await Found("role=Representative", admin));
        Assert.Equal([ApiFactory.AdminEmail], await Found("role=Admin", admin));
        Assert.Equal([evaluator.Email, rep.Email], await Found($"organizationId={company}", admin));
        Assert.Equal([disabled.Email, active.Email, lead.Email], await Found($"organizationId={uni}", admin));
        Assert.Equal([disabled.Email], await Found("active=false", admin));
        Assert.Equal(5, (await Found("active=true", admin)).Length);
        Assert.Equal([active.Email], await Found($"organizationId={uni}&role=Student&active=true", admin));
        Assert.Empty(await Found($"organizationId={company}&role=Student", admin));
        Assert.Empty(await Found("organizationId=999999", admin));
        Expect(await Get(Url + "?role=Boss", admin), 400);
    }

    [Fact]
    public async Task The_search_looks_in_names_and_addresses_and_takes_every_sign_literally()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var sara = await RegisterStudent(uni, domain, "Sara Ahmad");
        var arabic = await RegisterStudent(uni, domain, "ليث التميمي");
        var odd = await RegisterStudent(uni, domain, @"A_100% \ B");
        var rep = await AddRepresentative(await CreateCompany(), "sara.rep@bright.test");
        var evaluator = await AddEvaluator(await CreateCompany(), email: "judge@water.test");
        var admin = await Admin();

        Assert.Equal([rep.Email, sara.Email], await Found("search=SARA", admin)); // an address and a name
        Assert.Equal([arabic.Email], await Found("search=" + Uri.EscapeDataString("  التميمي "), admin));
        Assert.Equal([evaluator.Email], await Found("search=water.test", admin));
        Assert.Equal([ApiFactory.AdminEmail], await Found("search=" + Uri.EscapeDataString(ApiFactory.AdminEmail), admin));
        Assert.Equal([odd.Email], await Found("search=" + Uri.EscapeDataString("_100%"), admin));
        Assert.Equal([odd.Email], await Found("search=" + Uri.EscapeDataString(@"\ B"), admin));
        Assert.Empty(await Found("search=" + Uri.EscapeDataString("a%d"), admin));
        Assert.Equal(6, (await Found("search=%20", admin)).Length); // blank: no search
        Expect(await Get(Url + "?search=" + new string('a', 257), admin), 400);
    }

    [Fact]
    public async Task The_list_comes_in_pages_of_at_most_50()
    {
        var made = DateTime.UtcNow.AddDays(-1);
        var company = await CreateCompany();
        await using (var db = Api.CreateDb())
        {
            for (var i = 0; i < 60; i++) // all of the same moment: the address decides the order
            {
                var email = $"many{i:00}@company.test";
                db.Accounts.Add(new Account { Email = email, PasswordHash = "x", Role = AccountRole.Evaluator, CreatedAt = made });
                db.Evaluators.Add(new Evaluator { Email = email, Name = "Many " + i, OrganizationId = company });
            }
            await db.SaveChangesAsync();
        }
        var admin = await Admin();
        var filter = $"{Url}?organizationId={company}";

        var first = await Get(filter + "&pageSize=500", admin);
        Assert.Equal((60, 50, 50), (first["total"].GetInt32(), first["pageSize"].GetInt32(), first["items"].GetArrayLength()));
        var second = await Get(filter + "&page=2", admin);
        Assert.Equal((60, 2, 10), (second["total"].GetInt32(), second["page"].GetInt32(), second["items"].GetArrayLength()));
        var emails = first["items"].EnumerateArray().Concat(second["items"].EnumerateArray()).Select(i => i.GetProperty("email").GetString()!).ToArray();
        Assert.Equal(Enumerable.Range(0, 60).Select(i => $"many{i:00}@company.test"), emails);

        Assert.Equal(0, (await Get(filter + "&page=9", admin))["items"].GetArrayLength());
        Assert.Equal(1, (await Get(filter + "&page=-3&pageSize=0", admin))["items"].GetArrayLength());
    }

    [Fact]
    public async Task Only_a_sign_in_sets_the_time_of_the_last_one()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        var first = await LastSignIn(student.Email);
        Assert.NotNull(first);

        // Neither a wrong password, a refresh nor a new password is a sign-in.
        Expect(await LoginRaw(student.Email, "Wrong-Passw0rd!"), 401);
        var refreshed = await Post("/api/auth/refresh", new { refreshToken = student.RefreshToken });
        Expect(refreshed, 200);
        Expect(await Send(HttpMethod.Post, "/api/auth/password", null, new { currentPassword = Password, newPassword = "New-Passw0rd-2026!" },
            refreshed["accessToken"].GetString()), 200);
        Assert.Equal(first, await LastSignIn(student.Email));

        Expect(await LoginRaw(student.Email, "New-Passw0rd-2026!"), 200);
        Assert.True(await LastSignIn(student.Email) > first);
    }

    [Fact]
    public async Task An_account_older_than_the_column_is_not_taken_for_a_new_one()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        await using (var db = Api.CreateDb())
            await db.Accounts.Where(a => a.Email == student.Email).ExecuteUpdateAsync(s => s.SetProperty(a => a.LastSignInAt, (DateTime?)null));
        Assert.False((await LoginRaw(student.Email, Password))["firstSignIn"].GetBoolean()); // its tokens show that it was here

        // And once the time is known, the tokens may go.
        await using (var db = Api.CreateDb())
            await db.RefreshTokens.Where(t => t.AccountEmail == student.Email).ExecuteDeleteAsync();
        Assert.False((await LoginRaw(student.Email, Password))["firstSignIn"].GetBoolean());
    }

    [Fact]
    public async Task Refresh_tokens_are_deleted_30_days_after_they_expired()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        var swapped = await Post("/api/auth/refresh", new { refreshToken = student.RefreshToken }); // two tokens, the first names the second
        Expect(swapped, 200);
        await using var db = Api.CreateDb();
        var mine = db.RefreshTokens.Where(t => t.AccountEmail == student.Email);
        var expires = await mine.MaxAsync(t => t.ExpiresAt);

        await RefreshTokenCleanup.DeleteOldAsync(db, expires.AddDays(29), default);
        Assert.Equal(2, await mine.CountAsync());
        Expect(await Post("/api/auth/refresh", new { refreshToken = swapped["refreshToken"].GetString() }), 200); // the session goes on

        await RefreshTokenCleanup.DeleteOldAsync(db, expires.AddDays(30).AddMicroseconds(1), default);
        Assert.Equal(1, await mine.CountAsync()); // only the one of the refresh above, which expires a moment later
        Assert.True(await db.Accounts.AnyAsync(a => a.Email == student.Email));
    }
}
