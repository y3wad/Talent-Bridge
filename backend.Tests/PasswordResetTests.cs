using System.Diagnostics;
using backend.Auth;
using backend.Data;
using backend.Email;
using backend.Models;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// A forgotten password (D103): the code by email and the new password, that nobody learns here who has an account, that a
/// code is only good for what it was sent for, the limits, and two-factor authentication.
/// </summary>
public class PasswordResetTests(ApiFactory api) : ApiTest(api)
{
    private const string Url = "/api/auth/password-reset";
    private const string NewPassword = "New-Passw0rd-2026!";

    private static string Unknown() => $"{Guid.NewGuid():N}@nobody.test";
    private static string Wrong(string code) => code == "000000" ? "111111" : "000000";

    private static Task<Answer> Ask(EmailApi site, string email, string language = "en", string address = "192.0.2.1") =>
        site.Call(Url, new { email, language }, address);

    private static Task<Answer> Confirm(EmailApi site, Guid attemptId, string code, string newPassword = NewPassword) =>
        site.Call(Url + "/confirm", new { attemptId, code, newPassword });

    private static async Task<(Guid Attempt, string Code)> Code(EmailApi site, string email, int count = 1)
    {
        var answer = await Ask(site, email);
        Expect(answer, 200);
        return (answer["attemptId"].GetGuid(), FakeEmailSender.CodeIn(await site.Emails.WaitFor(email, count)));
    }

    private async Task<Session> Student()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        return await RegisterStudent(uni, domain);
    }

    private async Task Disable(string email) =>
        Expect(await Post($"/api/admin/accounts/{email}/disable", null, await Admin()), 200);

    // ---------- the way through ----------

    [Fact]
    public async Task The_code_from_the_email_sets_a_new_password_and_ends_every_session()
    {
        var phone = await Student();
        var laptop = await Login(phone.Email, Password);
        await using var site = new EmailApi(Api);

        var asked = await Ask(site, phone.Email.ToUpperInvariant());
        Expect(asked, 200);
        Assert.Equal(phone.Email, asked["email"].GetString());
        Assert.Equal(15, (asked["expiresAt"].GetDateTime() - site.Clock.GetUtcNow().UtcDateTime).TotalMinutes, 0.1);
        Assert.Equal(60, (asked["resendAt"].GetDateTime() - site.Clock.GetUtcNow().UtcDateTime).TotalSeconds, 1.0);
        var code = FakeEmailSender.CodeIn(await site.Emails.WaitFor(phone.Email));
        Expect(await LoginRaw(phone.Email, Password), 200); // asking changes nothing

        Expect(await Confirm(site, asked["attemptId"].GetGuid(), code), 204);
        foreach (var session in new[] { phone, laptop })
            Expect(await Post("/api/auth/refresh", new { refreshToken = session.RefreshToken }), 401);
        Expect(await LoginRaw(phone.Email, Password), 401);
        Expect(await LoginRaw(phone.Email, NewPassword), 200);
        Assert.Contains(site.Logs.Entries, e => e.Message.StartsWith("Password reset by email for account ") && !e.Message.Contains(phone.Email));
        Assert.DoesNotContain(site.Logs.Entries, e => e.Message.Contains(code) || e.Message.Contains(NewPassword));
    }

    [Theory]
    [InlineData("ar", "رمز كلمة المرور في TalentBridge", "15 دقيقة", "تبقى كلمة مرورك كما هي", "rtl")]
    [InlineData("en", "Your TalentBridge password code", "15 minutes", "Your password stays as it is", "ltr")]
    public async Task The_email_is_in_the_chosen_language_and_has_no_link(string language, string subject, string time, string ignore, string direction)
    {
        var student = await Student();
        await using var site = new EmailApi(Api);
        Expect(await Ask(site, student.Email, language), 200);
        var mail = await site.Emails.WaitFor(student.Email);
        Assert.Equal(subject, mail.Subject);
        foreach (var body in new[] { mail.Text, System.Net.WebUtility.HtmlDecode(mail.Html) })
        {
            Assert.Contains(FakeEmailSender.CodeIn(mail), body);
            Assert.Contains(time, body);
            Assert.Contains(ignore, body);
            Assert.DoesNotContain("http", body, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Contains($"dir=\"{direction}\"", mail.Html);
    }

    [Fact]
    public async Task Every_role_can_do_it()
    {
        var company = await CreateCompany();
        var people = new[] { ApiFactory.AdminEmail, (await AddRepresentative(company)).Email, (await AddEvaluator(company)).Email, (await Student()).Email };
        await using var site = new EmailApi(Api);
        foreach (var email in people)
        {
            var (attempt, code) = await Code(site, email);
            Expect(await Confirm(site, attempt, code), 204);
            Expect(await LoginRaw(email, NewPassword), 200);
        }
    }

    [Fact]
    public async Task Whoever_used_up_the_wrong_tries_can_sign_in_with_the_new_password_at_once()
    {
        var student = await Student();
        await using var site = new EmailApi(Api, ("RateLimits:LoginFailuresPerEmailAndIp", "2"));
        Task<Answer> SignIn(string password) => site.Call("/api/auth/login", new { email = student.Email, password });
        for (var i = 0; i < 2; i++)
            Expect(await SignIn("Forgotten-1!"), 401);
        Expect(await SignIn(Password), 429);
        var (attempt, code) = await Code(site, student.Email);
        Expect(await Confirm(site, attempt, code), 204);
        Expect(await SignIn(NewPassword), 200);
    }

    // ---------- nobody finds out who has an account ----------

    [Fact]
    public async Task An_address_without_an_active_account_gets_the_same_answers_and_no_email()
    {
        var known = await Student();
        var disabled = await Student();
        await Disable(disabled.Email);
        await using var site = new EmailApi(Api);

        var seen = new List<string[]>();
        foreach (var email in new[] { known.Email, disabled.Email, Unknown() })
        {
            var asked = await Ask(site, email);
            Expect(asked, 200);
            var attempt = asked["attemptId"].GetGuid();
            var answers = new List<string>
            {
                string.Join(',', asked.Json.EnumerateObject().Select(p => p.Name)),
                $"{asked["expiresAt"].GetDateTime() - site.Clock.GetUtcNow().UtcDateTime:hh\\:mm} {asked["resendAt"].GetDateTime() - site.Clock.GetUtcNow().UtcDateTime:mm\\:ss}",
                Shape(await Ask(site, email)), // too soon
            };
            var code = email == known.Email ? FakeEmailSender.CodeIn(await site.Emails.WaitFor(email)) : "123456";
            for (var i = 0; i < 6; i++)
                answers.Add(Shape(await Confirm(site, attempt, Wrong(code))));
            seen.Add([.. answers]);
        }
        Assert.Equal(seen[0], seen[1]);
        Assert.Equal(seen[0], seen[2]);
        Assert.Contains("400 The code is not correct. Check it and try again.", seen[2]);
        Assert.Contains("400 Too many wrong codes. Ask for a new one.", seen[2]);
        Assert.Equal(known.Email, Assert.Single(site.Emails.Sent).To);
        Expect(await LoginRaw(disabled.Email, Password), 403);

        static string Shape(Answer answer) => $"{answer.Code} {answer.Title}";
    }

    [Fact]
    public async Task The_answer_takes_the_same_time_however_slow_the_mail_server_is()
    {
        var known = await Student();
        await using var site = new EmailApi(Api, ("EmailCodes:SecondsBetweenCodes", "0"));
        var mailServer = new TaskCompletionSource();
        site.Emails.Slow = mailServer.Task; // no email goes out before the end of this test
        await Ask(site, Unknown()); // the first request also starts things up

        var times = new Dictionary<string, List<double>> { [known.Email] = [], [Unknown()] = [] };
        for (var i = 0; i < 3; i++)
            foreach (var (email, taken) in times)
            {
                var started = Stopwatch.GetTimestamp();
                Expect(await Ask(site, email), 200);
                taken.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }

        // Half a second is the shortest answer; the work behind it is far below that.
        Assert.All(times.Values.SelectMany(t => t), taken => Assert.InRange(taken, 495, 5000));
        var (first, second) = (times.Values.First().Min(), times.Values.Last().Min());
        Assert.True(Math.Abs(first - second) < 100, $"With an account {first:0} ms, without {second:0} ms.");
        Assert.Empty(site.Emails.Sent);
        mailServer.SetResult();
        await site.Emails.WaitFor(known.Email, 3);
    }

    [Fact]
    public async Task An_unknown_address_does_not_use_up_the_sites_emails_of_the_day()
    {
        var student = await Student();
        await using var site = new EmailApi(Api, ("EmailCodes:DailyTotal", "1"), ("EmailCodes:KeptForCodes", "0"));
        for (var i = 0; i < 3; i++)
            Expect(await Ask(site, Unknown()), 200);
        await Code(site, student.Email);
        Expect(await Ask(site, Unknown()), 429, "The site has sent all the emails it can send today."); // now for everybody
        Expect(await Ask(site, ApiFactory.AdminEmail), 429, "The site has sent all the emails it can send today.");
        Assert.Single(site.Emails.Sent);
    }

    // ---------- the code ----------

    [Fact]
    public async Task A_code_for_one_thing_never_works_for_another()
    {
        var student = await Student();
        await using var site = new EmailApi(Api);
        var (reset, resetCode) = await Code(site, student.Email);
        Expect(await site.Confirm(reset, resetCode), 404, "no longer works"); // as a new address (D100)
        var newcomer = Unknown();
        var (registration, registrationCode) = await site.Code(newcomer);
        Expect(await Confirm(site, registration, registrationCode), 404, "no longer works");

        // Neither was used up by that, and neither cancelled the other.
        Expect(await site.Confirm(registration, registrationCode), 200);
        Expect(await Confirm(site, reset, resetCode), 204);
    }

    [Fact]
    public async Task A_code_works_once_for_15_minutes_and_the_newest_counts()
    {
        var student = await Student();
        await using var site = new EmailApi(Api);
        var (old, oldCode) = await Code(site, student.Email);
        site.Clock.Advance(TimeSpan.FromSeconds(61));
        var (newest, newCode) = await Code(site, student.Email, 2);
        Expect(await Confirm(site, old, oldCode), 400, "A newer code was sent.");
        Expect(await Confirm(site, newest, newCode, "short"), 400); // a password that breaks the rules costs no try
        var both = await Task.WhenAll(Confirm(site, newest, newCode), Confirm(site, newest, newCode, "Other-Passw0rd!"));
        Assert.Equal([204, 400], both.Select(a => a.Code).Order());
        Expect(await LoginRaw(student.Email, both[0].Code == 204 ? NewPassword : "Other-Passw0rd!"), 200);

        site.Clock.Advance(TimeSpan.FromSeconds(61));
        var (late, lateCode) = await Code(site, student.Email, 3);
        site.Clock.Advance(TimeSpan.FromMinutes(15));
        Expect(await Confirm(site, late, lateCode), 400, "This code has expired.");
    }

    [Fact]
    public async Task Five_wrong_tries_end_the_code_and_change_nothing()
    {
        var student = await Student();
        await using var site = new EmailApi(Api);
        var (attempt, code) = await Code(site, student.Email);
        for (var i = 0; i < 5; i++)
            Expect(await Confirm(site, attempt, Wrong(code)), 400);
        Expect(await Confirm(site, attempt, code), 400, "Too many wrong codes.");
        Expect(await LoginRaw(student.Email, Password), 200);
        Expect(await Post("/api/auth/refresh", new { refreshToken = student.RefreshToken }), 200);
    }

    [Fact]
    public async Task An_account_disabled_after_the_email_stays_as_it_is()
    {
        var student = await Student();
        await using var site = new EmailApi(Api);
        var (attempt, code) = await Code(site, student.Email);
        await Disable(student.Email);
        Expect(await Confirm(site, attempt, code), 400, "This code no longer works.");
        Expect(await LoginRaw(student.Email, Password), 403); // the old password is still the right one
    }

    // ---------- two-factor authentication ----------

    [Fact]
    public async Task Two_factor_authentication_stays_on()
    {
        await using var twoFactor = new TwoFactorTestApi(Api);
        var account = await twoFactor.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        await using var site = new EmailApi(Api);
        var (attempt, code) = await Code(site, account.Email);
        Expect(await Confirm(site, attempt, code), 204);

        var signIn = await twoFactor.Login(account.Email, NewPassword);
        Expect(signIn, 200);
        Assert.False(signIn.Json.TryGetProperty("accessToken", out _));
        Assert.Equal("Required", signIn["twoFactor"].GetString());
        twoFactor.NextStep();
        var token = signIn["twoFactorToken"].GetString();
        Expect(await twoFactor.Call(HttpMethod.Post, "/api/auth/2fa/verify", new { code = twoFactor.Code(account.Secret) }, token), 200);
    }

    // ---------- limits, and no email ----------

    [Fact]
    public async Task The_limits_of_registration_hold_here_too()
    {
        var student = await Student();
        await using var site = new EmailApi(Api, ("RateLimits:RegisterPerIp", "7"));
        foreach (var email in new[] { student.Email, Unknown() })
        {
            Expect(await Ask(site, email), 200);
            Expect(await Ask(site, email), 429, "A code was just sent to this address.");
            Assert.InRange(site.RetryAfter, 59, 60);
        }
        for (var i = 0; i < 4; i++)
        {
            site.Clock.Advance(TimeSpan.FromSeconds(60));
            var answer = await Ask(site, student.Email, address: $"192.0.2.{10 + i}");
            Expect(answer, 200);
        }
        site.Clock.Advance(TimeSpan.FromSeconds(60));
        Expect(await Ask(site, student.Email, address: "192.0.2.20"), 429, "Too many codes for this email address.");
        for (var i = 0; i < 3; i++)
            await Ask(site, Unknown());
        Expect(await Ask(site, Unknown()), 429, "Too many password resets from this network. Try again in 15 minutes.");
        for (var i = 0; i < 7; i++)
            Expect(await Confirm(site, Guid.NewGuid(), "123456"), 404); // a counter of its own
        Expect(await Confirm(site, Guid.NewGuid(), "123456"), 429, "Too many password resets from this network.");
    }

    [Fact]
    public async Task Without_email_nobody_gets_a_code_and_nothing_is_kept()
    {
        var student = await Student();
        await using var site = new EmailApi(Api);
        site.Emails.SetUp = false;
        foreach (var email in new[] { student.Email, Unknown() })
            Expect(await Ask(site, email), 503, "A new password cannot be set yet: this site cannot send emails.");
        await using var db = Api.CreateDb();
        Assert.Equal(0, await db.EmailConfirmations.CountAsync());
    }

    [Fact]
    public async Task An_email_that_could_not_be_sent_is_logged_and_the_next_one_goes_out()
    {
        var student = await Student();
        await using var site = new EmailApi(Api);
        site.Emails.Failure = new EmailNotSentException("The mail server answered 450: later", maybeSent: false);
        Expect(await Ask(site, student.Email), 200); // the answer must not say more than for an unknown address
        for (var i = 0; i < 200 && !site.Logs.Entries.Any(e => e.Message.Contains("answered 450")); i++)
            await Task.Delay(25);
        Assert.Contains(site.Logs.Entries, e => e.Level == LogLevel.Warning && e.Message.StartsWith("An email with a password code was not sent."));
        site.Emails.Failure = null;
        site.Clock.Advance(TimeSpan.FromSeconds(60));
        var (attempt, code) = await Code(site, student.Email);
        Expect(await Confirm(site, attempt, code), 204);
    }

    [Fact]
    public async Task What_was_asked_is_kept_with_its_purpose_and_without_the_code()
    {
        var student = await Student();
        var unknown = Unknown();
        await using var site = new EmailApi(Api);
        var (attempt, code) = await Code(site, student.Email);
        Expect(await Ask(site, unknown), 200);
        await using var db = Api.CreateDb();
        var rows = await db.EmailConfirmations.AsNoTracking().ToDictionaryAsync(c => c.Email);
        Assert.All(rows.Values, row => Assert.Equal((EmailCodePurpose.PasswordReset, 64), (row.Purpose, row.CodeHash.Length)));
        Assert.True(rows[student.Email].SendsEmail);
        Assert.False(rows[unknown].SendsEmail);
        Assert.Equal(attempt, rows[student.Email].Id);
        Assert.DoesNotContain(code, rows[student.Email].CodeHash);
        Assert.Equal(2, await EmailCodeService.DeleteOldAsync(db, site.Clock.GetUtcNow().UtcDateTime + EmailCodeService.Keep, default));
    }
}
