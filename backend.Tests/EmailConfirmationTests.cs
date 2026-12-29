using System.Net.Http.Headers;
using System.Net.Http.Json;
using backend.Auth;
using backend.Data;
using backend.Email;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// Confirming the email address before a registration or an ID application (D100): the email and its code, the proof,
/// what is refused, the limits, and what happens when no email can be sent.
/// </summary>
public class EmailConfirmationTests(ApiFactory api) : ApiTest(api)
{
    /// <summary>An API with a clock the test moves, captured logs and its own counters, on the shared fake mail server.</summary>
    private sealed class EmailApi : IAsyncDisposable
    {
        public ManualClock Clock { get; } = new(DateTimeOffset.UtcNow);
        public CapturedLogs Logs { get; } = new();
        public FakeEmailSender Emails { get; }
        private readonly WebApplicationFactory<Program> _factory;
        private readonly HttpClient _client;

        public EmailApi(ApiFactory api, params (string Key, string Value)[] settings)
        {
            Emails = api.Emails;
            _factory = api.WithWebHostBuilder(b =>
            {
                foreach (var level in new[] { "Default", "Microsoft.AspNetCore", "Microsoft.Extensions.Diagnostics.HealthChecks" })
                    b.UseSetting($"Logging:LogLevel:{level}", "Trace");
                foreach (var (key, value) in settings)
                    b.UseSetting(key, value);
                b.ConfigureLogging(l => l.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
                b.ConfigureTestServices(s =>
                {
                    s.RemoveAll<TimeProvider>();
                    s.AddSingleton<TimeProvider>(Clock);
                });
            });
            _client = _factory.CreateClient();
        }

        public async Task<Answer> Call(string url, object body, string address = "192.0.2.1", string? bearer = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = body as HttpContent ?? JsonContent.Create(body, body.GetType(), options: JsonOptions)
            };
            request.Headers.Add(TestClientAddress.Header, address);
            if (bearer is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            using var response = await _client.SendAsync(request);
            var answer = await Read(response);
            if (answer.Code == 429)
                RetryAfter = int.Parse(response.Headers.GetValues("Retry-After").Single());
            return answer;
        }

        /// <summary>The last 429's Retry-After, in seconds.</summary>
        public int RetryAfter { get; private set; }

        public Task<Answer> Ask(string email, int? universityId = null, string language = "en", string address = "192.0.2.1") =>
            Call("/api/auth/email-code", new { email, universityId, language }, address);

        /// <summary>Asks for a code and returns its attempt and the code from the email.</summary>
        public async Task<(Guid Attempt, string Code)> Code(string email, int? universityId = null, string address = "192.0.2.1")
        {
            var answer = await Ask(email, universityId, address: address);
            Expect(answer, 200);
            return (answer["attemptId"].GetGuid(), Emails.CodeFor(email));
        }

        public Task<Answer> Confirm(Guid attemptId, string code) => Call("/api/auth/email-code/confirm", new { attemptId, code });

        public async Task<string> Proof(string email, int? universityId = null)
        {
            var (attempt, code) = await Code(email, universityId);
            var answer = await Confirm(attempt, code);
            Expect(answer, 200);
            return answer["emailProof"].GetString()!;
        }

        public Task<Answer> Register(string email, int universityId, string? emailProof) =>
            Call("/api/auth/register", new { email, password = Password, fullName = "Lina Haddad", organizationId = universityId, emailProof });

        public Task<Answer> Apply(string email, int universityId, string? emailProof)
        {
            var image = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, .. new byte[200]]);
            image.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            var form = new MultipartFormDataContent
            {
                { new StringContent(email), "email" }, { new StringContent(Password), "password" }, { new StringContent("Hala Nasser"), "fullName" },
                { new StringContent(universityId.ToString()), "universityId" }, { image, "proof", "id.jpg" }
            };
            if (emailProof is not null)
                form.Add(new StringContent(emailProof), "emailProof");
            return Call("/api/verifications", form);
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _factory.DisposeAsync();
        }
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@applicant.test";
    private static string Wrong(string code) => code == "000000" ? "111111" : "000000";
    private Task<int> OtherUniversity() => CreateOrganization("University");
    private async Task<int> CountOf<T>(Func<AppDbContext, IQueryable<T>> rows)
    {
        await using var db = Api.CreateDb();
        return await rows(db).CountAsync();
    }

    // ---------- the way through ----------

    [Fact]
    public async Task A_partners_student_confirms_the_address_and_registers()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        await using var site = new EmailApi(Api);
        var asked = await site.Ask($" Lina@{domain.ToUpperInvariant()} ".Trim(), uni);
        Expect(asked, 200);
        var email = $"lina@{domain}";
        Assert.Equal(email, asked["email"].GetString());
        Assert.Equal(15, (asked["expiresAt"].GetDateTime() - site.Clock.GetUtcNow().UtcDateTime).TotalMinutes, 0.1);
        Assert.Equal(60, (asked["resendAt"].GetDateTime() - site.Clock.GetUtcNow().UtcDateTime).TotalSeconds, 1.0);

        var mail = Assert.Single(site.Emails.Sent);
        Assert.Equal(email, mail.To);
        var code = FakeEmailSender.CodeIn(mail);
        Assert.Matches("^[0-9]{6}$", code);

        var confirmed = await site.Confirm(asked["attemptId"].GetGuid(), code);
        Expect(confirmed, 200);
        Assert.Equal(email, confirmed["email"].GetString());
        Assert.Equal(60, (confirmed["expiresAt"].GetDateTime() - site.Clock.GetUtcNow().UtcDateTime).TotalMinutes, 0.1);
        Expect(await site.Register(email, uni, confirmed["emailProof"].GetString()), 201);
        await Login(email, Password);
    }

    [Fact]
    public async Task An_applicant_confirms_the_address_and_applies_and_may_try_again_after_a_rejection()
    {
        var uni = await OtherUniversity();
        await using var site = new EmailApi(Api);
        var email = NewEmail();
        var sent = await site.Apply(email, uni, await site.Proof(email, uni));
        Expect(sent, 201);
        site.Clock.Advance(TimeSpan.FromMinutes(2));
        Expect(await site.Ask(email, uni), 409, "already waiting for review");

        Expect(await Put($"/api/verifications/{sent["id"].GetInt32()}/review", new { approve = false, note = "The card is not readable." }, await Admin()), 200);
        Expect(await site.Apply(email, uni, await site.Proof(email, uni)), 201);
    }

    [Fact]
    public async Task A_student_who_leaves_the_page_for_a_while_can_go_on()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        await using var site = new EmailApi(Api);
        var email = $"sami@{domain}";
        var (attempt, code) = await site.Code(email, uni);
        site.Clock.Advance(TimeSpan.FromMinutes(5));
        var confirmed = await site.Confirm(attempt, code);
        Expect(confirmed, 200);
        site.Clock.Advance(TimeSpan.FromMinutes(59));
        Expect(await site.Register(email, uni, confirmed["emailProof"].GetString()), 201);
    }

    [Theory]
    [InlineData("ar", "رمز تأكيد بريدك في TalentBridge", "15 دقيقة", "تجاهل هذه الرسالة إن لم تطلبها", "rtl")]
    [InlineData("en", "Your TalentBridge confirmation code", "15 minutes", "Ignore this email if you didn't ask for it", "ltr")]
    public async Task The_email_is_in_the_students_language_with_the_code_its_time_and_no_links(string language, string subject, string time, string ignore, string direction)
    {
        await using var site = new EmailApi(Api);
        var email = NewEmail();
        Expect(await site.Ask(email, language: language), 200);
        var mail = Assert.Single(site.Emails.Sent);
        Assert.Equal(subject, mail.Subject);
        var code = FakeEmailSender.CodeIn(mail);
        var html = System.Net.WebUtility.HtmlDecode(mail.Html);
        foreach (var body in new[] { mail.Text, html })
        {
            Assert.Contains(code, body);
            Assert.Contains(time, body);
            Assert.Contains(ignore, body);
            Assert.DoesNotContain("http", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("href", body, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Contains($"dir=\"{direction}\"", mail.Html);
        Assert.DoesNotContain(code, mail.Subject); // subjects show on locked screens
        Assert.DoesNotContain(code, mail.ToString());
    }

    // ---------- no proof, no account ----------

    [Fact]
    public async Task Nobody_registers_or_applies_without_a_proof_for_exactly_that_address()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var other = await OtherUniversity();
        await using var site = new EmailApi(Api);
        string student = $"dana@{domain}", applicant = NewEmail();

        var forStudent = ProofOf(student);
        var forApplicant = ProofOf(applicant);
        var parts = forStudent.Split('.');
        var changed = $"{parts[0]}.{parts[1]}.{(parts[2][0] == 'A' ? 'B' : 'A')}{parts[2][1..]}";
        var unsigned = $"{Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""")}.{parts[1]}.";
        var session = await RegisterStudent(uni, domain);

        Expect(await site.Register(student, uni, null), 400);
        Expect(await site.Apply(applicant, other, null), 400);
        foreach (var bad in new[] { "x", "not.a.proof", forApplicant, changed, unsigned, session.AccessToken })
            Expect(await site.Register(student, uni, bad), 403, "Confirm your email address first.");
        foreach (var bad in new[] { "x", forStudent, session.AccessToken })
            Expect(await site.Apply(applicant, other, bad), 403, "Confirm your email address first.");

        Assert.Equal(0, await CountOf(db => db.Accounts.Where(a => a.Email == student || a.Email == applicant)));
        Assert.Equal(0, await CountOf(db => db.StudentVerifications.Where(v => v.Email == applicant)));

        // Nor does the proof open anything else.
        Expect(await Send(HttpMethod.Get, "/api/auth/me", null, null, bearer: forStudent), 401);
        Expect(await Send(HttpMethod.Post, "/api/auth/2fa/verify", null, new { code = "123456" }, bearer: forStudent), 401);
    }

    [Fact]
    public async Task A_proof_works_for_one_hour()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var other = await OtherUniversity();
        await using var site = new EmailApi(Api);
        string student = $"dana@{domain}", applicant = NewEmail();
        var first = await site.Proof(student, uni);
        var second = await site.Proof(applicant, other);
        site.Clock.Advance(TimeSpan.FromMinutes(60));
        Expect(await site.Register(student, uni, first), 403, "has expired");
        Expect(await site.Apply(applicant, other, second), 403, "has expired");
    }

    [Fact]
    public async Task A_proof_replaces_none_of_the_other_checks()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var other = await OtherUniversity();
        await using var site = new EmailApi(Api);
        var elsewhere = NewEmail();
        Expect(await site.Register(elsewhere, uni, ProofOf(elsewhere)), 400, "university email");
        Expect(await site.Register(elsewhere, other, ProofOf(elsewhere)), 400, "not a partner");
        Expect(await site.Apply($"a@{domain}", other, ProofOf($"a@{domain}")), 400, "partner university");
        var student = await RegisterStudent(uni, domain);
        Expect(await site.Register(student.Email, uni, ProofOf(student.Email)), 409, "already registered");
    }

    // ---------- codes ----------

    [Fact]
    public async Task Five_wrong_tries_end_a_code_and_four_do_not()
    {
        await using var site = new EmailApi(Api);
        var (attempt, code) = await site.Code(NewEmail());
        for (var i = 0; i < 4; i++)
            Expect(await site.Confirm(attempt, Wrong(code)), 400, "The code is not correct.");
        Expect(await site.Confirm(attempt, code), 200);

        (attempt, code) = await site.Code(NewEmail());
        for (var i = 0; i < 4; i++)
            Expect(await site.Confirm(attempt, Wrong(code)), 400, "The code is not correct.");
        Expect(await site.Confirm(attempt, Wrong(code)), 400, "Too many wrong codes.");
        Expect(await site.Confirm(attempt, code), 400, "Too many wrong codes.");
    }

    [Fact]
    public async Task Guesses_at_the_same_moment_get_no_extra_tries()
    {
        await using var site = new EmailApi(Api);
        var email = NewEmail();
        var (attempt, code) = await site.Code(email);
        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => site.Confirm(attempt, Wrong(code))));
        Assert.All(answers, a => Assert.Equal(400, a.Code));
        await using var db = Api.CreateDb();
        Assert.Equal(5, (await db.EmailConfirmations.SingleAsync(c => c.Email == email)).Tries);
        Expect(await site.Confirm(attempt, code), 400, "Too many wrong codes.");
    }

    [Fact]
    public async Task A_code_works_once_also_for_two_requests_at_the_same_moment()
    {
        await using var site = new EmailApi(Api);
        var (attempt, code) = await site.Code(NewEmail());
        var answers = await Task.WhenAll(site.Confirm(attempt, code), site.Confirm(attempt, code));
        Assert.Equal([200, 400], answers.Select(a => a.Code).Order());
        Expect(await site.Confirm(attempt, code), 400, "already used");
    }

    [Fact]
    public async Task A_code_expires_after_15_minutes()
    {
        await using var site = new EmailApi(Api);
        var (early, earlyCode) = await site.Code(NewEmail());
        var (late, lateCode) = await site.Code(NewEmail());
        site.Clock.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));
        Expect(await site.Confirm(early, earlyCode), 200);
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        Expect(await site.Confirm(late, lateCode), 400, "This code has expired.");
    }

    [Fact]
    public async Task A_code_works_only_with_its_own_attempt()
    {
        await using var site = new EmailApi(Api);
        var (mine, myCode) = await site.Code(NewEmail());
        var (other, otherCode) = await site.Code(NewEmail());
        if (myCode != otherCode) // one time in a million they are the same
        {
            Expect(await site.Confirm(mine, otherCode), 400, "The code is not correct.");
            Expect(await site.Confirm(other, myCode), 400, "The code is not correct.");
        }
        Expect(await site.Confirm(Guid.NewGuid(), myCode), 404, "no longer works");
        Expect(await site.Confirm(mine, myCode), 200);

        await using var db = Api.CreateDb(); // the same code is stored as another value for each attempt
        var proofs = new[] { mine, other }.Select(id => db.EmailConfirmations.Single(c => c.Id == id).CodeHash).ToList();
        Assert.Equal(2, proofs.Distinct().Count());
        Assert.All(proofs, hash => Assert.Equal(64, hash.Length));
        Assert.DoesNotContain(myCode, proofs[0]);
    }

    [Fact]
    public async Task A_new_code_cancels_the_old_one()
    {
        await using var site = new EmailApi(Api);
        var email = NewEmail();
        var (old, oldCode) = await site.Code(email);
        site.Clock.Advance(TimeSpan.FromSeconds(61));
        var (newest, newCode) = await site.Code(email);
        Expect(await site.Confirm(old, oldCode), 400, "A newer code was sent.");
        Expect(await site.Confirm(newest, newCode), 200);
    }

    [Fact]
    public async Task Digits_from_an_Arabic_keyboard_and_spaces_are_understood()
    {
        await using var site = new EmailApi(Api);
        var (attempt, code) = await site.Code(NewEmail());
        var typed = string.Concat(code.Select(c => (char)('٠' + (c - '0'))));
        Expect(await site.Confirm(attempt, $" {typed[..3]} {typed[3..]} "), 200);
    }

    // ---------- what is refused before an email goes out ----------

    [Fact]
    public async Task Todays_checks_are_made_before_a_code_is_sent()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var company = await CreateCompany();
        var student = await RegisterStudent(uni, domain);
        await using var site = new EmailApi(Api);

        Expect(await site.Ask(NewEmail(), 999999), 400, "University not found.");
        Expect(await site.Ask(NewEmail(), company), 400, "University not found.");
        Expect(await site.Ask(NewEmail(), uni), 400, "Use your university email address.");
        Expect(await site.Ask($"x@{domain}"), 400, "partner university");
        Expect(await site.Ask($"x@{domain}", await OtherUniversity()), 400, "partner university");
        Expect(await site.Ask(student.Email, uni), 409, "already registered");
        Expect(await site.Ask("not-an-address"), 400);
        Expect(await site.Ask(NewEmail(), language: "fr"), 400);
        Assert.Empty(site.Emails.Sent);
        Assert.Equal(0, await CountOf(db => db.EmailConfirmations));
    }

    // ---------- limits ----------

    [Fact]
    public async Task One_address_gets_a_code_a_minute_five_an_hour_and_ten_a_day()
    {
        await using var site = new EmailApi(Api);
        var email = NewEmail();
        Expect(await site.Ask(email), 200);
        Expect(await site.Ask(email), 429, "A code was just sent to this address. Try again in a minute.");
        Assert.InRange(site.RetryAfter, 59, 60);
        Expect(await site.Ask(NewEmail()), 200); // others are not held up

        for (var i = 0; i < 4; i++)
        {
            site.Clock.Advance(TimeSpan.FromSeconds(site.RetryAfter));
            Expect(await site.Ask(email), 200);
            Expect(await site.Ask(email), 429);
        }
        site.Clock.Advance(TimeSpan.FromSeconds(60));
        Expect(await site.Ask(email), 429, "Too many codes for this email address. Try again in 55 minutes.");

        for (var i = 5; i < 10; i++)
        {
            site.Clock.Advance(TimeSpan.FromHours(1));
            Expect(await site.Ask(email), 200);
        }
        site.Clock.Advance(TimeSpan.FromHours(1));
        Expect(await site.Ask(email), 429, "Too many codes for this email address. Try again in 18 hours.");
        site.Clock.Advance(TimeSpan.FromSeconds(site.RetryAfter));
        Expect(await site.Ask(email), 200);
        Assert.Equal(11, site.Emails.Sent.Count(m => m.To == email));
    }

    [Fact]
    public async Task Two_requests_at_the_same_moment_send_one_email()
    {
        await using var site = new EmailApi(Api);
        var email = NewEmail();
        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => site.Ask(email)));
        Assert.Equal([200, 429, 429, 429, 429, 429], answers.Select(a => a.Code).Order());
        Assert.Single(site.Emails.Sent);
    }

    [Fact]
    public async Task One_network_gets_a_number_of_codes_a_day_and_a_trusted_one_more()
    {
        await using var site = new EmailApi(Api, ("EmailCodes:PerIpPerDay", "2"), ("EmailCodes:PerTrustedIpPerDay", "3"), ("RateLimits:TrustedNetworks:0", "10.20.0.0/16"));
        async Task<int[]> Codes(string address, int count)
        {
            var codes = new List<int>();
            for (var i = 0; i < count; i++)
                codes.Add((await site.Ask(NewEmail(), address: address)).Code);
            return [.. codes];
        }
        Assert.Equal(new[] { 200, 200, 429 }, await Codes("192.0.2.30", 3));
        Expect(await site.Ask(NewEmail(), address: "192.0.2.30"), 429, "Too many codes requested from this network. Try again in 24 hours.");
        Assert.Equal(new[] { 200, 200, 200, 429 }, await Codes("10.20.7.8", 4));
        Assert.Equal(new[] { 200 }, await Codes("192.0.2.31", 1));
        site.Clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(new[] { 200 }, await Codes("192.0.2.30", 1));
    }

    [Fact]
    public async Task Requests_and_codes_sent_in_are_limited_per_address_as_registration_is()
    {
        await using var site = new EmailApi(Api, ("RateLimits:RegisterPerIp", "2"));
        for (var i = 0; i < 2; i++)
        {
            Expect(await site.Ask(NewEmail(), 999999), 400);
            Expect(await site.Confirm(Guid.NewGuid(), "123456"), 404); // a counter of its own
        }
        Expect(await site.Ask(NewEmail()), 429, "Too many registrations from this network. Try again in 15 minutes.");
        Expect(await site.Confirm(Guid.NewGuid(), "123456"), 429, "Too many registrations from this network.");
    }

    [Fact]
    public async Task The_whole_site_sends_a_number_of_emails_in_24_hours_and_warns_at_80_percent()
    {
        await using var site = new EmailApi(Api, ("EmailCodes:DailyTotal", "5"));
        List<string> Warnings() => site.Logs.Entries.Where(e => e.Level == LogLevel.Warning && e.Message.Contains("EmailCodes:DailyTotal")).Select(e => e.Message).ToList();

        for (var i = 0; i < 3; i++)
            Expect(await site.Ask(NewEmail()), 200);
        Assert.Empty(Warnings());
        site.Clock.Advance(TimeSpan.FromHours(2));
        Expect(await site.Ask(NewEmail()), 200);
        Assert.StartsWith("4 of the 5 confirmation emails", Assert.Single(Warnings()));

        // The last place, asked for by many at once.
        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => site.Ask(NewEmail())));
        Assert.Equal(1, answers.Count(a => a.Code == 200));
        Expect(await site.Ask(NewEmail()), 429, "The site has sent all the emails it can send today. Try again in 22 hours.");
        Assert.Equal(5, site.Emails.Sent.Count);
        Assert.Single(Warnings()); // once an hour, not for every request

        site.Clock.Advance(TimeSpan.FromSeconds(site.RetryAfter));
        Expect(await site.Ask(NewEmail()), 200);
    }

    // ---------- no email ----------

    [Fact]
    public async Task When_sending_fails_the_student_is_told_and_can_try_again_at_once()
    {
        await using var site = new EmailApi(Api, ("EmailCodes:PerIpPerDay", "3"));
        var email = NewEmail();
        var (old, oldCode) = await site.Code(email);
        site.Clock.Advance(TimeSpan.FromSeconds(61));

        site.Emails.Failure = new EmailNotSentException("The mail server answered 450: later", maybeSent: false);
        for (var i = 0; i < 4; i++)
            Expect(await site.Ask(email), 503, "We could not send the email. Check the address and try again.");
        Assert.Equal(1, await CountOf(db => db.EmailConfirmations.Where(c => c.Email == email))); // the failed ones do not count
        site.Emails.Failure = null;
        Expect(await site.Confirm(old, oldCode), 200); // and the last code that arrived still works
        Expect(await site.Ask(email), 200);
        Assert.Contains(site.Logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("The mail server answered 450"));
    }

    [Fact]
    public async Task An_email_that_may_have_gone_out_counts()
    {
        await using var site = new EmailApi(Api);
        var email = NewEmail();
        site.Emails.Failure = new EmailNotSentException("The mail server did not answer in time.", maybeSent: true);
        Expect(await site.Ask(email), 503);
        site.Emails.Failure = null;
        Expect(await site.Ask(email), 429, "A code was just sent to this address.");
    }

    [Fact]
    public async Task Without_email_registration_is_refused_and_the_check_is_not_skipped()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        await using var site = new EmailApi(Api);
        site.Emails.SetUp = false;
        Expect(await site.Ask($"a@{domain}", uni), 503, "Registration is not possible yet: this site cannot send emails.");
        Expect(await site.Register($"a@{domain}", uni, "x"), 403, "Confirm your email address first.");
        Assert.Empty(site.Emails.Sent);
        Assert.Equal(0, await CountOf(db => db.EmailConfirmations));
    }

    // ---------- traces ----------

    [Fact]
    public async Task No_code_address_or_proof_is_logged()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        await using var site = new EmailApi(Api);
        var email = $"khaled.{Guid.NewGuid():N}@{domain}";
        var (attempt, code) = await site.Code(email, uni);
        Expect(await site.Confirm(attempt, Wrong(code)), 400);
        var confirmed = await site.Confirm(attempt, code);
        Expect(confirmed, 200);
        var proof = confirmed["emailProof"].GetString()!;
        Expect(await site.Register(email, uni, proof), 201);
        site.Clock.Advance(TimeSpan.FromMinutes(2));
        site.Emails.Failure = new EmailNotSentException($"The mail server answered 550: <{email}> rejected", maybeSent: false);
        Expect(await site.Ask($"other.{email}", uni), 503);

        var log = string.Join('\n', site.Logs.Entries.Select(e => e.Message));
        Assert.True(site.Logs.Entries.Count > 50); // the most detailed level is on
        Assert.DoesNotMatch($@"(?<![0-9a-fA-F.]){code}(?![0-9a-fA-F])", log);
        Assert.DoesNotContain(email, log);
        Assert.DoesNotContain(proof, log);
        Assert.DoesNotContain(proof.Split('.')[2], log);
    }

    [Fact]
    public async Task Attempts_are_deleted_after_24_hours()
    {
        await using var site = new EmailApi(Api);
        Expect(await site.Ask(NewEmail()), 200);
        site.Clock.Advance(TimeSpan.FromHours(23));
        var kept = NewEmail();
        Expect(await site.Ask(kept), 200);
        await using var db = Api.CreateDb();
        Assert.Equal(1, await EmailCodeService.DeleteOldAsync(db, site.Clock.GetUtcNow().UtcDateTime.AddHours(1), default));
        Assert.Equal(kept, (await db.EmailConfirmations.SingleAsync()).Email);
    }
}
