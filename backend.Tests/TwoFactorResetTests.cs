using System.Text.RegularExpressions;
using backend.Auth;
using backend.Data;
using backend.Email;
using backend.Models;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// Two-factor authentication for somebody who lost the phone and the recovery codes (D108): who may ask, the code, the
/// second email, the 48 hours, everything that cancels it, and the 7 days after a password reset by email.
/// </summary>
public class TwoFactorResetTests(ApiFactory api) : ApiTest(api)
{
    private const string Url = "/api/auth/2fa/reset";
    private static readonly TimeSpan Wait = TimeSpan.FromHours(48);

    private async Task<TwoFactorAccount> Protect(TwoFactorTestApi site, Session session) => await site.SetUp(session.Email, session.Password, session.AccessToken);

    private async Task<TwoFactorAccount> Student(TwoFactorTestApi site)
    {
        var (uni, domain) = await CreatePartnerUniversity();
        return await Protect(site, await RegisterStudent(uni, domain));
    }

    /// <summary>The right password: the answer that asks for the code.</summary>
    private static async Task<Answer> FirstStep(TwoFactorTestApi site, TwoFactorAccount account)
    {
        var login = await site.Login(account.Email, account.Password);
        Expect(login, 200);
        Assert.Equal("Required", login["twoFactor"].GetString());
        return login;
    }

    private static async Task<Answer> Ask(TwoFactorTestApi site, TwoFactorAccount account, string language = "en") =>
        await site.Call(HttpMethod.Post, Url, new { language }, (await FirstStep(site, account))["twoFactorToken"].GetString());

    private static Task<Answer> Confirm(TwoFactorTestApi site, Guid attemptId, string code, string language = "en") =>
        site.Call(HttpMethod.Post, Url + "/confirm", new { attemptId, code, language });

    private static Task<Answer> Cancel(TwoFactorTestApi site, string token) => site.Call(HttpMethod.Post, Url + "/cancel", new { token });

    private async Task<(Guid Attempt, string Code)> Code(TwoFactorTestApi site, TwoFactorAccount account)
    {
        var answer = await Ask(site, account);
        Expect(answer, 200);
        return (answer["attemptId"].GetGuid(), Api.Emails.CodeFor(account.Email));
    }

    /// <summary>Asks and confirms. Returns the secret of the link in the second email.</summary>
    private async Task<string> AskAndConfirm(TwoFactorTestApi site, TwoFactorAccount account)
    {
        var (attempt, code) = await Code(site, account);
        Expect(await Confirm(site, attempt, code), 200);
        return Secret(Api.Emails.Sent.Last(m => m.To == account.Email));
    }

    private static string Secret(EmailMessage mail) => Uri.UnescapeDataString(Regex.Match(mail.Text, @"/keep-two-step\?token=(\S+)").Groups[1].Value);

    private static async Task Finish(TwoFactorTestApi site)
    {
        using var scope = site.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TwoFactorResetService>().FinishDueAsync(CancellationToken.None);
    }

    private async Task<T> FromDb<T>(Func<AppDbContext, Task<T>> read)
    {
        await using var db = Api.CreateDb();
        return await read(db);
    }

    private Task<List<TwoFactorEventKind>> Events(string email) => FromDb(db =>
        db.TwoFactorEvents.Where(e => e.AccountEmail == email).OrderBy(e => e.Id).Select(e => e.Kind).ToListAsync());

    private async Task ExpectStillOn(TwoFactorTestApi site, TwoFactorAccount account)
    {
        site.Clock.Advance(Wait + TimeSpan.FromMinutes(1));
        await Finish(site);
        await FirstStep(site, account);
    }

    // ---------- the way through ----------

    [Fact]
    public async Task It_is_turned_off_48_hours_after_the_code_and_not_before()
    {
        await using var site = new TwoFactorTestApi(Api);
        var student = await Student(site);
        var before = (await FirstStep(site, student))["selfReset"];
        Assert.Equal((2880, "Null", "Null"), (before.GetProperty("waitMinutes").GetInt32(), before.GetProperty("takesEffectAt").ValueKind.ToString(), before.GetProperty("possibleFrom").ValueKind.ToString()));

        var (attempt, code) = await Code(site, student);
        var started = site.Clock.GetUtcNow().UtcDateTime;
        var confirmed = await Confirm(site, attempt, code);
        Expect(confirmed, 200);
        Assert.Equal(started + Wait, confirmed["takesEffectAt"].GetDateTime(), TimeSpan.FromSeconds(1));
        Assert.Equal(confirmed["takesEffectAt"].GetDateTime(), (await FirstStep(site, student))["selfReset"].GetProperty("takesEffectAt").GetDateTime(), TimeSpan.FromSeconds(1));

        site.Clock.Advance(Wait - TimeSpan.FromMinutes(1));
        await Finish(site);
        await FirstStep(site, student); // a code is still asked for
        Assert.NotEqual(0, await Sessions());
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        await Finish(site);
        Assert.Equal(0, await Sessions());
        Assert.Equal(0, await FromDb(db => db.TwoFactorRecoveryCodes.CountAsync(c => c.AccountEmail == student.Email)));
        var signedIn = await site.Login(student.Email, student.Password);
        Expect(signedIn, 200);
        Assert.False(string.IsNullOrEmpty(signedIn["accessToken"].GetString()));
        Assert.Equal([TwoFactorEventKind.Enabled, TwoFactorEventKind.ResetRequested, TwoFactorEventKind.ResetByOwner], await Events(student.Email));

        // Turning it on again starts from nothing: the finished request does not come back.
        var again = await site.SetUp(student.Email, student.Password, signedIn["accessToken"].GetString()!);
        await ExpectStillOn(site, again);
        Assert.DoesNotContain(site.Logs.Entries, e => e.Message.Contains(student.Email) || e.Message.Contains(code));

        Task<int> Sessions() => FromDb(db => db.RefreshTokens.CountAsync(t => t.AccountEmail == student.Email && t.RevokedAt == null));
    }

    [Theory]
    [InlineData("ar", "رمز TalentBridge لمن فقد هاتفه", "هناك من يعرف كلمة مرورك", "سيتوقف التحقق بخطوتين في حسابك على TalentBridge", "إبقاء التحقق بخطوتين", "rtl")]
    [InlineData("en", "Your TalentBridge code for a lost phone", "somebody knows your password", "Two-step verification will be turned off for your TalentBridge account", "Keep two-step verification on", "ltr")]
    public async Task The_first_email_has_the_code_and_the_second_one_the_time_and_the_link(string language, string first, string warning, string second, string button, string direction)
    {
        await using var site = new TwoFactorTestApi(Api, ("Email:SiteAddress", "https://app.example.com/"));
        var student = await Student(site);
        var asked = await Ask(site, student, language);
        Expect(asked, 200);
        var mail = Api.Emails.Sent.Last(m => m.To == student.Email);
        Assert.Equal(first, mail.Subject);
        Assert.Contains(warning, mail.Text);
        Assert.DoesNotContain("http", mail.Text);

        var confirmed = await Confirm(site, asked["attemptId"].GetGuid(), FakeEmailSender.CodeIn(mail), language);
        Expect(confirmed, 200);
        var notice = Api.Emails.Sent.Last(m => m.To == student.Email);
        Assert.Equal(second, notice.Subject);
        foreach (var body in new[] { notice.Text, System.Net.WebUtility.HtmlDecode(notice.Html) })
        {
            Assert.Contains(confirmed["takesEffectAt"].GetDateTime().ToString("yyyy-MM-dd HH:mm") + " UTC", body);
            Assert.Contains("https://app.example.com/keep-two-step?token=", body);
        }
        Assert.Contains(button, System.Net.WebUtility.HtmlDecode(notice.Html));
        Assert.Contains($"dir=\"{direction}\"", notice.Html);
        // Only a hash of the link's secret is kept, and the email counts in the day's total.
        Assert.Equal(64, await FromDb(db => db.TwoFactorResets.Where(r => r.AccountEmail == student.Email).Select(r => r.CancelTokenHash.Length).SingleAsync()));
        var counted = await FromDb(db => db.OutgoingEmails.SingleAsync(e => e.Email == student.Email));
        Assert.Equal((OutgoingEmailKind.TwoFactorReset, true), (counted.Kind, counted.SentAt is not null));
    }

    // ---------- who may ----------

    [Fact]
    public async Task Evaluators_can_ask_too_but_Admins_and_Representatives_go_to_an_Admin()
    {
        await using var site = new TwoFactorTestApi(Api);
        var company = await CreateCompany();
        var evaluator = await Protect(site, await AddEvaluator(company));
        await AskAndConfirm(site, evaluator);

        var representative = await AddRepresentative(company);
        var required = await site.SetUpRequired(representative.Email, representative.Password);
        Assert.Equal("Null", (await FirstStep(site, required))["selfReset"].ValueKind.ToString());
        Expect(await Ask(site, required), 409, "Only an Admin can reset two-factor authentication for your role.");
        Assert.DoesNotContain(Api.Emails.Sent, m => m.To == required.Email);
    }

    [Fact]
    public async Task The_code_is_sent_only_to_somebody_who_has_just_given_the_password()
    {
        await using var site = new TwoFactorTestApi(Api);
        var student = await Student(site);
        Expect(await site.Call(HttpMethod.Post, Url, new { language = "en" }), 401);
        Expect(await site.Call(HttpMethod.Post, Url, new { language = "en" }, student.AccessToken), 401); // a session is not enough
        var representative = await AddRepresentative(await CreateCompany());
        var setup = (await site.Login(representative.Email, representative.Password))["twoFactorToken"].GetString();
        Expect(await site.Call(HttpMethod.Post, Url, new { language = "en" }, setup), 403);
        Expect(await site.Call(HttpMethod.Post, Url, new { language = "fr" }, (await FirstStep(site, student))["twoFactorToken"].GetString()), 400);
        Assert.DoesNotContain(Api.Emails.Sent, m => m.To == student.Email || m.To == representative.Email);
    }

    [Fact]
    public async Task Only_its_own_code_works_and_only_once()
    {
        await using var site = new TwoFactorTestApi(Api, ("EmailCodes:SecondsBetweenCodes", "0"));
        var student = await Student(site);
        var (attempt, code) = await Code(site, student);
        Expect(await Confirm(site, attempt, code == "000000" ? "111111" : "000000"), 400, "The code is not correct.");
        Expect(await site.Call(HttpMethod.Post, "/api/auth/password-reset/confirm", new { attemptId = attempt, code, newPassword = "Other-Passw0rd-1!" }), 404);
        var password = await site.Call(HttpMethod.Post, "/api/auth/password-reset", new { email = student.Email, language = "en" });
        Expect(password, 200);
        Expect(await Confirm(site, password["attemptId"].GetGuid(), FakeEmailSender.CodeIn(await Api.Emails.WaitFor(student.Email, 2))), 404);

        var both = await Task.WhenAll(Confirm(site, attempt, code), Confirm(site, attempt, code));
        Assert.Contains(200, both.Select(a => a.Code));
        Assert.Contains(both, a => a.Code is 400 or 409);
        Assert.Equal(1, await FromDb(db => db.TwoFactorResets.CountAsync(r => r.AccountEmail == student.Email)));
        Expect(await Ask(site, student), 409, "A reset of two-factor authentication was already asked for.");
    }

    // ---------- the second email ----------

    [Fact]
    public async Task Without_the_second_email_nothing_is_accepted_and_the_code_still_works()
    {
        await using var site = new TwoFactorTestApi(Api);
        var student = await Student(site);
        var (attempt, code) = await Code(site, student);
        foreach (var maybeSent in new[] { false, true })
        {
            Api.Emails.Failure = new EmailNotSentException("The mail server did not answer.", maybeSent);
            Expect(await Confirm(site, attempt, code), 503, "We could not send the email that confirms this, so nothing was changed.");
        }
        Api.Emails.Failure = null;
        Assert.Equal(0, await FromDb(db => db.TwoFactorResets.CountAsync(r => r.AccountEmail == student.Email)));
        Assert.Equal([TwoFactorEventKind.Enabled], await Events(student.Email));
        Assert.Equal("Null", (await FirstStep(site, student))["selfReset"].GetProperty("takesEffectAt").ValueKind.ToString());

        Expect(await Confirm(site, attempt, code), 200);
    }

    [Fact]
    public async Task Without_a_mail_server_it_is_refused_and_says_so()
    {
        await using var site = new TwoFactorTestApi(Api);
        var student = await Student(site);
        Api.Emails.SetUp = false;
        Expect(await Ask(site, student), 503, "This is not possible yet: this site cannot send emails.");
    }

    // ---------- cancelling ----------

    [Fact]
    public async Task The_secret_from_the_link_cancels_it_and_can_be_used_again_without_harm()
    {
        await using var site = new TwoFactorTestApi(Api, ("EmailCodes:SecondsBetweenCodes", "0"));
        var student = await Student(site);
        var secret = await AskAndConfirm(site, student);
        Expect(await Cancel(site, secret[..^1] + (secret[^1] == 'A' ? 'B' : 'A') + "x"), 404, "This link no longer works.");
        Expect(await Cancel(site, secret), 204);
        Expect(await Cancel(site, secret), 204);
        Assert.Equal([TwoFactorEventKind.Enabled, TwoFactorEventKind.ResetRequested, TwoFactorEventKind.ResetCancelled], await Events(student.Email));
        await ExpectStillOn(site, student);

        // The old link has nothing to do with a new request, and is too late once that one is done.
        var second = await AskAndConfirm(site, student);
        Expect(await Cancel(site, secret), 204);
        site.Clock.Advance(Wait);
        await Finish(site);
        Expect(await site.Login(student.Email, student.Password), 200);
        Expect(await Cancel(site, second), 409, "Two-factor authentication is already turned off.");
        Assert.DoesNotContain(site.Logs.Entries, e => e.Message.Contains(secret) || e.Message.Contains(second));
    }

    [Fact]
    public async Task A_valid_code_or_recovery_code_cancels_it_and_a_wrong_one_does_not()
    {
        await using var site = new TwoFactorTestApi(Api, ("EmailCodes:SecondsBetweenCodes", "0"));
        var student = await Student(site);
        Task<bool> Waiting() => FromDb(db => db.TwoFactorResets.AnyAsync(r => r.AccountEmail == student.Email && r.CancelledAt == null && r.DoneAt == null));
        async Task<Answer> Verify(object body) =>
            await site.Call(HttpMethod.Post, "/api/auth/2fa/verify", body, (await FirstStep(site, student))["twoFactorToken"].GetString());

        await AskAndConfirm(site, student);
        Expect(await Verify(new { code = site.WrongCode(student.Secret) }), 401);
        Assert.True(await Waiting());
        site.NextStep();
        Expect(await Verify(new { code = site.Code(student.Secret) }), 200);
        Assert.False(await Waiting());

        await AskAndConfirm(site, student);
        Expect(await Verify(new { recoveryCode = student.RecoveryCodes[0] }), 200);
        Assert.False(await Waiting());

        // A code by email that was not used yet is worth nothing any more either.
        var (attempt, code) = await Code(site, student);
        Expect(await Verify(new { recoveryCode = student.RecoveryCodes[1] }), 200);
        Expect(await Confirm(site, attempt, code), 400);
        await ExpectStillOn(site, student);
        Assert.Equal(2, (await Events(student.Email)).Count(kind => kind == TwoFactorEventKind.ResetCancelled));
    }

    [Fact]
    public async Task A_reset_by_an_Admin_ends_it_so_it_never_turns_off_what_is_set_up_afterwards()
    {
        await using var site = new TwoFactorTestApi(Api);
        var student = await Student(site);
        await AskAndConfirm(site, student);
        Expect(await Post($"/api/admin/accounts/{student.Email}/2fa/reset", null, await Admin()), 204);
        var login = await site.Login(student.Email, student.Password);
        await ExpectStillOn(site, await site.SetUp(student.Email, student.Password, login["accessToken"].GetString()!));
        Assert.Contains(TwoFactorEventKind.ResetCancelled, await Events(student.Email));
    }

    [Fact]
    public async Task For_a_disabled_account_it_ends_without_turning_anything_off()
    {
        await using var site = new TwoFactorTestApi(Api);
        var student = await Student(site);
        await AskAndConfirm(site, student);
        Expect(await Post($"/api/admin/accounts/{student.Email}/disable", null, await Admin()), 200);
        site.Clock.Advance(Wait);
        await Finish(site);
        Expect(await Post($"/api/admin/accounts/{student.Email}/enable", null, await Admin()), 200);
        await ExpectStillOn(site, student);
        Assert.DoesNotContain(TwoFactorEventKind.ResetByOwner, await Events(student.Email));
    }

    // ---------- after a password reset by email ----------

    [Fact]
    public async Task After_a_password_reset_by_email_it_cannot_be_asked_for_during_7_days()
    {
        await using var site = new TwoFactorTestApi(Api, ("EmailCodes:SecondsBetweenCodes", "0"));
        var student = await Student(site);
        await AskAndConfirm(site, student);
        const string chosen = "New-Passw0rd-2026!";
        var asked = await site.Call(HttpMethod.Post, "/api/auth/password-reset", new { email = student.Email, language = "en" });
        Expect(asked, 200);
        var code = FakeEmailSender.CodeIn(await Api.Emails.WaitFor(student.Email, 3));
        Expect(await site.Call(HttpMethod.Post, "/api/auth/password-reset/confirm", new { attemptId = asked["attemptId"].GetGuid(), code, newPassword = chosen }), 204);
        var reset = site.Clock.GetUtcNow().UtcDateTime;
        student = student with { Password = chosen };

        // The one that waited has ended, and nobody who only reads the mailbox can start another.
        Assert.Contains(TwoFactorEventKind.ResetCancelled, await Events(student.Email));
        var state = (await FirstStep(site, student))["selfReset"];
        Assert.Equal(reset + TimeSpan.FromDays(7), state.GetProperty("possibleFrom").GetDateTime(), TimeSpan.FromSeconds(1));
        Expect(await Ask(site, student), 409, "You chose a new password by email a short time ago");

        site.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1));
        Assert.Equal("Null", (await FirstStep(site, student))["selfReset"].GetProperty("possibleFrom").ValueKind.ToString());
        await AskAndConfirm(site, student);
    }

    // ---------- settings and upkeep ----------

    [Fact]
    public async Task The_wait_is_a_setting_that_must_not_be_nothing()
    {
        await using (var site = new TwoFactorTestApi(Api, ("TwoFactor:ResetWait", "00:15:00")))
        {
            var student = await Student(site);
            Assert.Equal(15, (await FirstStep(site, student))["selfReset"].GetProperty("waitMinutes").GetInt32());
            await AskAndConfirm(site, student);
            site.Clock.Advance(TimeSpan.FromMinutes(15));
            await Finish(site);
            Assert.False(string.IsNullOrEmpty((await site.Login(student.Email, student.Password))["accessToken"].GetString()));
        }
        var refused = Assert.ThrowsAny<Exception>(() => new TwoFactorTestApi(Api, ("TwoFactor:ResetWait", "00:00:00")));
        Assert.Contains("TwoFactor:ResetWait must be longer than zero", refused.ToString());
    }

    [Fact]
    public async Task An_ended_request_is_deleted_after_30_days()
    {
        await using var site = new TwoFactorTestApi(Api);
        var student = await Student(site);
        var secret = await AskAndConfirm(site, student);
        Expect(await Cancel(site, secret), 204);
        site.Clock.Advance(TimeSpan.FromDays(29));
        await Finish(site);
        Expect(await Cancel(site, secret), 204);
        site.Clock.Advance(TimeSpan.FromDays(2));
        await Finish(site);
        Expect(await Cancel(site, secret), 404, "This link no longer works.");
        Assert.Contains(TwoFactorEventKind.ResetCancelled, await Events(student.Email)); // the record stays
    }
}
