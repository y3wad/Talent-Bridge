using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// Changing the password while signed in (D92): what is refused, that every other session ends, the code with
/// two-factor authentication on, the limits, and the logs.
/// </summary>
public class PasswordChangeTests(ApiFactory api) : ApiTest(api)
{
    private const string Url = "/api/auth/password";
    private const string NewPassword = "New-Passw0rd-2026!";
    private const string Wrong = "Wrong-Passw0rd!";
    private static readonly HttpMethod POST = HttpMethod.Post;

    private async Task<Session> Student()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        return await RegisterStudent(uni, domain);
    }

    private async Task<string> HashOf(string email)
    {
        await using var db = Api.CreateDb();
        return (await db.Accounts.AsNoTracking().SingleAsync(a => a.Email == email)).PasswordHash;
    }

    [Fact]
    public async Task Changing_the_password_ends_every_other_session_and_returns_a_working_pair()
    {
        var phone = await Student();
        var laptop = await Login(phone.Email, Password);

        var changed = await Post(Url, new { currentPassword = Password, newPassword = NewPassword }, laptop);
        Expect(changed, 200);
        Assert.Equal(phone.Email, changed["email"].GetString());

        // The returned pair works; both refresh tokens from before do not, this session's own old one included.
        Expect(await Send(HttpMethod.Get, "/api/auth/me", null, null, changed["accessToken"].GetString()), 200);
        Expect(await Post("/api/auth/refresh", new { refreshToken = phone.RefreshToken }), 401);
        Expect(await Post("/api/auth/refresh", new { refreshToken = laptop.RefreshToken }), 401);
        // An old token that was revoked, not rotated, does not count as reuse: the new session goes on.
        Expect(await Post("/api/auth/refresh", new { refreshToken = changed["refreshToken"].GetString() }), 200);

        Expect(await LoginRaw(phone.Email, Password), 401);
        Expect(await LoginRaw(phone.Email, NewPassword), 200);
    }

    [Fact]
    public async Task A_refused_change_changes_nothing()
    {
        var student = await Student();
        var before = await HashOf(student.Email);

        Expect(await Post(Url, new { currentPassword = Wrong, newPassword = NewPassword }, student), 400, "current password is not correct");
        Expect(await Post(Url, new { currentPassword = Password, newPassword = Password }, student), 400, "must be different");
        var tooShort = await Post(Url, new { currentPassword = Password, newPassword = "Short1!" }, student);
        Expect(tooShort, 400);
        Assert.True(tooShort["errors"].TryGetProperty("NewPassword", out _), tooShort.Text);
        Expect(await Post(Url, new { currentPassword = Password, newPassword = new string('x', 129) }, student), 400);
        Expect(await Post(Url, new { newPassword = NewPassword }, student), 400);
        Expect(await Post(Url, new { currentPassword = Password, newPassword = NewPassword }), 401); // not signed in

        Assert.Equal(before, await HashOf(student.Email));
        Expect(await Post("/api/auth/refresh", new { refreshToken = student.RefreshToken }), 200); // the session goes on
    }

    [Fact]
    public async Task A_disabled_account_cannot_change_its_password()
    {
        var student = await Student();
        Expect(await Post($"/api/admin/accounts/{Uri.EscapeDataString(student.Email)}/disable", null, await Admin()), 200);
        var before = await HashOf(student.Email);
        // Refused with the access token itself, like every other call of a disabled account.
        Expect(await Post(Url, new { currentPassword = Password, newPassword = NewPassword }, student), 401);
        Assert.Equal(before, await HashOf(student.Email));
    }

    [Fact]
    public async Task With_2FA_on_a_code_is_needed_and_the_answer_does_not_say_which_part_was_wrong()
    {
        await using var api = new TwoFactorTestApi(Api);
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        api.NextStep();
        var before = await HashOf(admin.Email);

        Expect(await api.Call(POST, Url, new { currentPassword = admin.Password, newPassword = NewPassword }, admin.AccessToken), 400, "Enter the code");
        var wrongCode = await api.Call(POST, Url, new { currentPassword = admin.Password, newPassword = NewPassword, code = api.WrongCode(admin.Secret) }, admin.AccessToken);
        Expect(wrongCode, 400, "password or the code is not valid");
        var wrongPassword = await api.Call(POST, Url, new { currentPassword = Wrong, newPassword = NewPassword, code = api.Code(admin.Secret) }, admin.AccessToken);
        Expect(wrongPassword, 400);
        Assert.Equal(wrongCode.Title, wrongPassword.Title);
        // The code sent with the wrong password is used up.
        Expect(await api.Call(POST, Url, new { currentPassword = admin.Password, newPassword = NewPassword, code = api.Code(admin.Secret) }, admin.AccessToken), 400);
        Assert.Equal(before, await HashOf(admin.Email));

        // The token of the 2FA step opens nothing here.
        var pending = (await api.Login(admin.Email, admin.Password))["twoFactorToken"].GetString();
        api.NextStep();
        Expect(await api.Call(POST, Url, new { currentPassword = admin.Password, newPassword = NewPassword, code = api.Code(admin.Secret) }, pending), 401);

        var changed = await api.Call(POST, Url, new { currentPassword = admin.Password, newPassword = NewPassword, code = api.Code(admin.Secret) }, admin.AccessToken);
        Expect(changed, 200);
        Expect(await api.Call(POST, "/api/auth/refresh", new { refreshToken = admin.RefreshToken }), 401);
        Expect(await api.Call(POST, "/api/auth/refresh", new { refreshToken = changed["refreshToken"].GetString() }), 200);
        // Two-factor authentication stays on with the new password.
        Expect(await api.Login(admin.Email, admin.Password), 401);
        Assert.Equal("Required", (await api.Login(admin.Email, NewPassword))["twoFactor"].GetString());
    }

    [Fact]
    [Trait("Category", "Limits")]
    public async Task Failures_are_limited_per_account_together_with_the_codes_and_a_success_resets_them()
    {
        var student = await Student();
        var other = await Login(student.Email, Password);
        await using var api = new TwoFactorTestApi(Api, ("RateLimits:TwoFactorFailuresPerAccount", "3"));
        Task<Answer> Change(string current, string next, string token, string address) =>
            api.Call(POST, Url, new { currentPassword = current, newPassword = next }, token, address);

        Expect(await Change(Wrong, NewPassword, student.AccessToken, "192.0.2.90"), 400);
        Expect(await Change(Wrong, NewPassword, student.AccessToken, "192.0.2.90"), 400);
        var changed = await Change(Password, NewPassword, student.AccessToken, "192.0.2.90");
        Expect(changed, 200);
        var token = changed["accessToken"].GetString()!;

        // Counted from zero again; refusals that say nothing about the password are not counted.
        Expect(await Change(NewPassword, NewPassword, token, "192.0.2.90"), 400);
        for (var i = 0; i < 3; i++)
            Expect(await Change(Wrong, Password, token, $"192.0.2.{91 + i}"), 400);
        // The account waits, even with the right password, from another address and with another session's token.
        Expect(await Change(NewPassword, Password, token, "192.0.2.95"), 429, "Too many wrong passwords or codes for this account. Try again in 15 minutes.");
        Expect(await Change(NewPassword, Password, other.AccessToken, "192.0.2.96"), 429);
        // One counter with the two-factor codes, so neither gives extra guesses.
        Expect(await api.Call(POST, "/api/auth/2fa/setup", new { password = NewPassword }, token), 429, "for this account");

        api.Clock.Advance(TimeSpan.FromMinutes(16));
        Expect(await Change(NewPassword, Password, token, "192.0.2.95"), 200);
    }

    [Fact]
    [Trait("Category", "Limits")]
    public async Task Changes_are_limited_per_address()
    {
        var student = await Student();
        await using var api = new TwoFactorTestApi(Api, ("RateLimits:PasswordPerIp", "2"));
        Task<Answer> Change(string address) =>
            api.Call(POST, Url, new { currentPassword = Wrong, newPassword = NewPassword }, student.AccessToken, address);

        Expect(await Change("192.0.2.100"), 400);
        Expect(await Change("192.0.2.100"), 400);
        Expect(await Change("192.0.2.100"), 429, "Too many password changes from this network. Try again in 15 minutes.");
        Expect(await Change("192.0.2.101"), 400);
    }

    [Fact]
    public async Task The_change_is_logged_without_the_passwords_or_the_email()
    {
        var student = await Student();
        await using var api = new TwoFactorTestApi(Api,
            ("Logging:LogLevel:Default", "Trace"),
            ("Logging:LogLevel:Microsoft.AspNetCore", "Trace"));
        Expect(await api.Call(POST, Url, new { currentPassword = Wrong, newPassword = NewPassword }, student.AccessToken), 400);
        var changed = await api.Call(POST, Url, new { currentPassword = Password, newPassword = NewPassword }, student.AccessToken);
        Expect(changed, 200);

        Assert.Single(api.Logs.Entries, e => e.Level == LogLevel.Information && e.Message.StartsWith("Password changed for account"));
        foreach (var secret in new[] { Password, NewPassword, Wrong, student.Email, changed["accessToken"].GetString()!, changed["refreshToken"].GetString()! })
            Assert.DoesNotContain(api.Logs.Entries, e => e.Message.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }
}
