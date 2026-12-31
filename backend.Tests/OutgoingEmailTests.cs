using System.Net.Http.Headers;
using backend.Auth;
using backend.Common;
using backend.Email;
using backend.Models;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.Tests;

/// <summary>The email that says there is a decision on an ID application (D104), and how it stays within the mail service's daily limit.</summary>
public class OutgoingEmailTests(ApiFactory api) : ApiTest(api)
{
    private static string NewEmail() => $"{Guid.NewGuid():N}@applicant.test";

    /// <summary>What the server does once a minute.</summary>
    private static async Task<int> SendWaiting(EmailApi site)
    {
        using var scope = site.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<OutgoingEmailService>().SendWaitingAsync(CancellationToken.None);
    }

    /// <summary>Applies with an ID image and lets the Admin decide.</summary>
    private async Task<int> Decide(string email, bool approve, string? language = null, int? university = null)
    {
        university ??= await CreateOrganization("University");
        var image = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, .. new byte[200]]);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var form = new MultipartFormDataContent
        {
            { new StringContent(email), "email" }, { new StringContent(ProofOf(email)), "emailProof" }, { new StringContent(Password), "password" },
            { new StringContent("Hala Nasser"), "fullName" }, { new StringContent(university.ToString()!), "universityId" }, { image, "proof", "id.jpg" }
        };
        if (language is not null)
            form.Add(new StringContent(language), "language");
        var applied = await Post("/api/verifications", form);
        Expect(applied, 201);
        var id = applied["id"].GetInt32();
        Expect(await Put($"/api/verifications/{id}/review", new { approve, note = approve ? null : "The picture is of a library card." }, await Admin()), 200);
        return id;
    }

    /// <summary>Emails with a decision that already wait.</summary>
    private async Task Waiting(EmailApi site, int count)
    {
        await using var db = Api.CreateDb();
        var now = site.Clock.GetUtcNow().UtcDateTime;
        for (var i = 0; i < count; i++)
            db.OutgoingEmails.Add(new OutgoingEmail { Email = $"waits{i}@applicant.test", Language = "ar", CreatedAt = now, NextTryAt = now });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task An_applicant_gets_an_email_that_there_is_a_decision_in_their_language()
    {
        await using var site = new EmailApi(Api, ("Email:SiteAddress", "https://app.talentbridge.test/"));
        var (hala, omar) = (NewEmail(), NewEmail());
        await Decide(hala, approve: true);
        await Decide(omar, approve: false, "en");
        Assert.Empty(site.Emails.Sent); // it does not hold up the Admin's request
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(2, await SendWaiting(site));
        Assert.Equal(0, await SendWaiting(site));

        var (arabic, english) = (site.Emails.Sent.Single(m => m.To == hala), site.Emails.Sent.Single(m => m.To == omar));
        Assert.Equal(("صدر القرار في طلبك على TalentBridge", "ar"), (arabic.Subject, arabic.Language));
        Assert.Equal(("A decision has been made on your TalentBridge application", "en"), (english.Subject, english.Language));
        Assert.All(new[] { arabic, english }, m =>
        {
            Assert.Contains("\nhttps://app.talentbridge.test/login\n", m.Text);
            Assert.Contains("href=\"https://app.talentbridge.test/login\"", m.Html);
        });
        // Neither the decision nor its reason: those are on the site, behind the password.
        foreach (var word in new[] { "library", "reject", "approve", "accept" })
            Assert.DoesNotContain(word, english.Text + english.Html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_language_the_site_does_not_have_is_refused()
    {
        var email = NewEmail();
        var form = new MultipartFormDataContent { { new StringContent(email), "email" }, { new StringContent("fr"), "language" } };
        var answer = await Post("/api/verifications", form);
        Expect(answer, 400);
        Assert.True(answer["errors"].TryGetProperty("Language", out _));
    }

    [Fact]
    public async Task A_new_decision_takes_the_place_of_an_email_that_still_waits()
    {
        var university = await CreateOrganization("University");
        var email = NewEmail();
        await Decide(email, approve: false, university: university);
        await Decide(email, approve: true, "en", university);
        await using var db = Api.CreateDb();
        Assert.Equal("en", (await db.OutgoingEmails.SingleAsync()).Language);
    }

    [Fact]
    public async Task Decisions_leave_enough_of_the_days_emails_for_codes()
    {
        await using var site = new EmailApi(Api, ("EmailCodes:DailyTotal", "6"), ("EmailCodes:KeptForCodes", "3"));
        Expect(await site.Ask(NewEmail()), 200);
        await Waiting(site, 5);
        Assert.Equal(2, await SendWaiting(site)); // with the code before: 3 of 6
        Assert.Equal(0, await SendWaiting(site));

        // The other three places are for codes only, and all emails count in one total.
        for (var i = 0; i < 3; i++)
            Expect(await site.Ask(NewEmail()), 200);
        Expect(await site.Ask(NewEmail()), 429, "The site has sent all the emails it can send today. Try again in 24 hours.");
        Assert.Equal(6, site.Emails.Sent.Count);

        site.Clock.Advance(TimeSpan.FromHours(24) + TimeSpan.FromSeconds(1));
        Assert.Equal(3, await SendWaiting(site)); // the rest, the next day
        await using var db = Api.CreateDb();
        Assert.Equal(3, await db.OutgoingEmails.CountAsync()); // those of the day before are deleted
    }

    [Fact]
    public async Task What_a_test_site_keeps_in_its_folder_does_not_count()
    {
        await using var site = new EmailApi(Api, ("EmailCodes:DailyTotal", "3"), ("EmailCodes:KeptForCodes", "1"),
            ("Email:TestFolder", Path.Combine(Api.FilesRoot, "emails"))); // nothing is written: the mail server is a stand-in
        static string Real() => $"{Guid.NewGuid():N}@applicant.example";
        for (var i = 0; i < 4; i++)
            Expect(await site.Ask(NewEmail()), 200);
        await Waiting(site, 4);
        Assert.Equal(4, await SendWaiting(site));

        for (var i = 0; i < 3; i++)
            Expect(await site.Ask(Real()), 200); // all three places are still free
        Expect(await site.Ask(Real()), 429, "The site has sent all the emails it can send today.");
        Expect(await site.Ask(NewEmail()), 200); // and an invented address still gets its code
        await Waiting(site, 1);
        Assert.Equal(1, await SendWaiting(site));
        await using (var db = Api.CreateDb())
        {
            var now = site.Clock.GetUtcNow().UtcDateTime;
            db.OutgoingEmails.Add(new OutgoingEmail { Email = Real(), Language = "ar", CreatedAt = now, NextTryAt = now });
            await db.SaveChangesAsync();
        }
        Assert.Equal(0, await SendWaiting(site));
    }

    [Fact]
    public async Task Codes_and_decisions_at_the_same_moment_never_pass_the_total()
    {
        await using var site = new EmailApi(Api, ("EmailCodes:DailyTotal", "6"), ("EmailCodes:KeptForCodes", "2"));
        await Waiting(site, 6);
        var sending = SendWaiting(site);
        await Task.WhenAll([sending, .. Enumerable.Range(0, 8).Select(_ => site.Ask(NewEmail()))]);
        Assert.InRange(await sending, 0, 4);
        Assert.Equal(6, site.Emails.Sent.Count);
    }

    [Fact]
    public async Task What_was_not_sent_is_tried_again_later_and_dropped_after_7_days()
    {
        await using var site = new EmailApi(Api);
        await Waiting(site, 2);
        site.Emails.Failure = new EmailNotSentException("The mail server answered 450: later", maybeSent: false);
        Assert.Equal(0, await SendWaiting(site));
        await using (var db = Api.CreateDb())
        {
            var first = await db.OutgoingEmails.OrderBy(e => e.Id).FirstAsync();
            Assert.Equal((1, (DateTime?)null), (first.Failures, first.SentAt));
        }

        site.Emails.Failure = null;
        Assert.Equal(1, await SendWaiting(site)); // the second one; the first waits 5 minutes
        site.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));
        Assert.Equal(1, await SendWaiting(site));

        // The connection broke on the way: it may have arrived, so it is not sent twice.
        await Waiting(site, 1);
        site.Emails.Failure = new EmailNotSentException("The mail server did not answer", maybeSent: true);
        Assert.Equal(0, await SendWaiting(site));
        site.Emails.Failure = null;
        site.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(0, await SendWaiting(site));

        await Waiting(site, 1);
        site.Emails.SetUp = false; // no mail server
        Assert.Equal(0, await SendWaiting(site));
        site.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1));
        site.Emails.SetUp = true;
        Assert.Equal(0, await SendWaiting(site));
        Assert.Contains(site.Logs.Entries, e => e.Level == LogLevel.Warning && e.Message.StartsWith("1 emails with a decision waited 7 days"));
        await using var empty = Api.CreateDb();
        Assert.False(await empty.OutgoingEmails.AnyAsync());
    }

    [Theory]
    [InlineData(100, 100)]
    [InlineData(50, 100)]
    [InlineData(270, -1)]
    public void Settings_that_would_never_let_a_decision_out_stop_the_startup(int total, int kept) =>
        Assert.Contains("EmailCodes__KeptForCodes", Assert.Throws<InvalidOperationException>(() => StartupChecks.CheckEmail(new EmailOptions(),
            new EmailCodeOptions { DailyTotal = total, KeptForCodes = kept }, development: false, NullLogger.Instance)).Message);
}
