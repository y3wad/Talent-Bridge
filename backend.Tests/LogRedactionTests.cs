using System.Net.Http.Headers;
using System.Net.Http.Json;
using backend.Common;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// Tokens, ID data and file paths are kept out of the logs (D73): the redaction rules, and a scan of every log entry,
/// at the most detailed level, while an ID application is made and reviewed and the support hub is used.
/// </summary>
public class LogRedactionTests(ApiFactory api) : ApiTest(api)
{
    [Theory]
    [InlineData("GET http://localhost/hubs/support?id=7&access_token=eyJhbGciOi.eyJzdWIi.c2ln", "GET http://localhost/hubs/support?id=7&access_token=[redacted]")]
    [InlineData("""{"email":"x","refreshToken":"abc123=="}""", """{"email":"x","refreshToken":"[redacted]"}""")]
    [InlineData("password=Hunter2! and Password: Hunter2!", "password=[redacted] and Password: [redacted]")]
    [InlineData("Authorization: Bearer abc.def-ghi.", "Authorization: Bearer [redacted].")]
    [InlineData("token eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.sig-nature_1 sent", "token [redacted] sent")]
    [InlineData("Mail Hala.Nasser+id@Uni-Example.edu.jo now", "Mail [redacted] now")]
    [InlineData(@"Could not find file 'C:\TalentBridge\App_Data\private\a.jpg'.", "Could not find file '[redacted]'.")]
    [InlineData(@"share \\files01\ids\a.png failed", "share [redacted] failed")]
    [InlineData("Could not find file '/app/data/private/a.jpg'.", "Could not find file '[redacted]'.")]
    [InlineData("image 0f3c9a7e5b1d4c2a8e6f9b0d1c2e3f4a.webp is missing", "image [redacted] is missing")]
    [InlineData("value q8Zr3Kd7WmP2xY9tLb4Nc6Vh1Fg5Js0Ae7Ru3Io8Tp2Yw6Xz/+== here", "value [redacted] here")]
    [InlineData("uri otpauth://totp/TalentBridge:hala%40uni.test?secret=JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP&issuer=TalentBridge end", "uri [redacted] end")]
    [InlineData("key JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP set", "key [redacted] set")]
    [InlineData("key JBSW Y3DP EHPK 3PXP JBSW Y3DP EHPK 3PXP set", "key [redacted] set")]
    [InlineData("used K7MD-Q2XW-9PZA-H4TN today", "used [redacted] today")]
    [InlineData("used K7MDQ2XW9PZAH4TN today", "used [redacted] today")]
    [InlineData("""{"code":"492039","recoveryCode":"K7MD","twoFactorToken":"abc"}""", """{"code":"[redacted]","recoveryCode":"[redacted]","twoFactorToken":"[redacted]"}""")]
    public void Secrets_emails_and_paths_are_redacted(string text, string expected) =>
        Assert.Equal(expected, LogRedaction.Redact(text));

    [Theory]
    [InlineData("Unhandled error on GET /api/universities/3/colleges/4/evaluators/assignments; trace id 00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01.")]
    [InlineData("Could not send challenge 3f2a9c1e-7b4d-4e8a-9c2f-1a2b3c4d5e6f to the AI service after an Admin edit.")]
    [InlineData("AI service /match answered 503.")]
    [InlineData("Invalid email or password.")]
    [InlineData("Now listening on: http://localhost:5076")]
    public void Ordinary_messages_stay_readable(string text) =>
        Assert.Equal(text, LogRedaction.Redact(text));

    /// <summary>A logger like the app's: the redacting factory over a real one with the given minimum level.</summary>
    private static (ILogger Logger, CapturedLogs Logs, ILoggerFactory Factory) RedactingLogger(LogLevel minimum)
    {
        var logs = new CapturedLogs();
        var factory = new RedactingLoggerFactory(LoggerFactory.Create(b => b.SetMinimumLevel(minimum).AddProvider(logs)));
        return (factory.CreateLogger("Test"), logs, factory);
    }

    [Fact]
    public void A_text_the_patterns_cannot_finish_in_time_is_logged_as_redacted_only()
    {
        // 8 MB that none of the patterns matches, with a secret at the start: each pattern scans it all in one go,
        // which takes longer than its 100 ms timeout even on a fast machine (about 1 MB already does here).
        var crafted = "password=Hunter2! " + string.Concat(Enumerable.Repeat("token ", 8_000_000 / 6));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(LogRedaction.Marker, LogRedaction.Redact(crafted));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"took {watch.Elapsed}");

        // Through a logger: the whole message (and so its value) and the exception message are replaced.
        var (logger, logs, factory) = RedactingLogger(LogLevel.Information);
        using (factory)
        {
            logger.LogWarning(new InvalidOperationException(crafted), "Value {Value}", crafted);
            var entry = Assert.Single(logs.Entries);
            Assert.StartsWith("[redacted] System.InvalidOperationException: [redacted]", entry.Message);
            Assert.DoesNotContain("Hunter2", entry.Message);
            Assert.DoesNotContain("token token", entry.Message);
        }
    }

    [Fact]
    public void Entries_below_the_enabled_level_are_not_formatted_or_redacted()
    {
        var (logger, logs, factory) = RedactingLogger(LogLevel.Warning);
        using (factory)
        {
            var formatted = 0;
            var exception = new CountingException();
            logger.Log(LogLevel.Debug, default, "state", exception, (s, _) => { formatted++; return s; });
            logger.Log(LogLevel.Information, default, "state", exception, (s, _) => { formatted++; return s; });
            Assert.Equal(0, formatted);
            Assert.Equal(0, exception.MessageReads);
            Assert.Empty(logs.Entries);

            logger.Log(LogLevel.Warning, default, "state", exception, (s, _) => { formatted++; return s; });
            Assert.Equal(1, formatted);
            Assert.True(exception.MessageReads > 0);
            Assert.Single(logs.Entries);
        }
    }

    private sealed class CountingException : Exception
    {
        public int MessageReads;
        public override string Message { get { MessageReads++; return "counted"; } }
    }

    [Fact]
    public async Task An_ID_application_its_review_and_a_hub_session_leave_no_secrets_in_the_logs()
    {
        // Set up through the shared API; only the steps below run on the traced one, where everything is logged.
        var university = await CreateOrganization("University", false, null, "Desert Valley University");
        var college = await CreateCollege(university);
        var major = await Post($"/api/colleges/{college}/majors", new { name = "Geology", categoryId = (int?)null }, await Admin());
        Expect(major, 201);

        var logs = new CapturedLogs();
        await using var traced = Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Logging:LogLevel:Default", "Trace");
            b.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Trace");
            b.ConfigureLogging(l => l.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        });
        using var client = traced.CreateClient();

        async Task<Answer> Call(HttpMethod method, string url, object? body = null, string? token = null)
        {
            using var request = new HttpRequestMessage(method, url);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = body switch { null => null, HttpContent content => content, _ => JsonContent.Create(body, options: JsonOptions) };
            using var response = await client.SendAsync(request);
            return await Read(response);
        }

        // The applicant sends a name, an email, a password and an ID image.
        const string fullName = "Rasha Qudah";
        var email = $"rasha.{Guid.NewGuid():N}@desert-valley.test";
        var image = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, .. new byte[200]]);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var applied = await Call(HttpMethod.Post, "/api/verifications", new MultipartFormDataContent
        {
            { new StringContent(email), "email" },
            { new StringContent(ProofOf(email)), "emailProof" },
            { new StringContent(Password), "password" },
            { new StringContent(fullName), "fullName" },
            { new StringContent(university.ToString()), "universityId" },
            { new StringContent(major["id"].GetInt32().ToString()), "majorId" },
            { image, "proof", "rasha-id.jpg" }
        });
        Expect(applied, 201);
        var id = applied["id"].GetInt32();

        // An Admin signs in, opens the application and its image, and approves it; the student signs in and refreshes.
        var admin = await Call(HttpMethod.Post, "/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword });
        Expect(admin, 200);
        var adminToken = admin["accessToken"].GetString()!;
        Expect(await Call(HttpMethod.Get, $"/api/verifications/{id}", token: adminToken), 200);
        Expect(await Call(HttpMethod.Get, $"/api/verifications/{id}/proof", token: adminToken), 200);
        Expect(await Call(HttpMethod.Put, $"/api/verifications/{id}/review", new { approve = true, note = "Card checked." }, adminToken), 200);
        var student = await Call(HttpMethod.Post, "/api/auth/login", new { email, password = Password });
        Expect(student, 200);
        var refreshed = await Call(HttpMethod.Post, "/api/auth/refresh", new { refreshToken = student["refreshToken"].GetString() });
        Expect(refreshed, 200);

        // The Admin uses the support hub as a browser does, with the token in the query string (D54).
        Expect(await Call(HttpMethod.Post, $"/hubs/support/negotiate?negotiateVersion=1&access_token={adminToken}"), 200);
        var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(traced.Server.BaseAddress, "hubs/support"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.WebSocketFactory = async (context, ct) =>
                {
                    var uri = new UriBuilder(context.Uri) { Query = "access_token=" + Uri.EscapeDataString(adminToken) }.Uri;
                    return await traced.Server.CreateWebSocketClient().ConnectAsync(uri, ct);
                };
            })
            .Build();
        await hub.StartAsync();
        Expect(await Call(HttpMethod.Get, "/api/support/threads", token: adminToken), 200);
        await hub.DisposeAsync();

        string proofReference;
        await using (var db = Api.CreateDb())
            proofReference = (await db.StudentVerifications.SingleAsync(v => v.Id == id)).ProofReference!;

        var secrets = new[]
        {
            email, "Rasha", "Qudah", Password, ApiFactory.AdminPassword, adminToken,
            admin["refreshToken"].GetString()!, student["accessToken"].GetString()!, student["refreshToken"].GetString()!,
            refreshed["accessToken"].GetString()!, refreshed["refreshToken"].GetString()!,
            proofReference, Path.GetFileNameWithoutExtension(proofReference), Api.FilesRoot, Path.GetFileName(Api.FilesRoot)
        };
        Assert.NotEmpty(logs.Entries);
        // The scan saw the request URLs that carried the token, and they were redacted.
        Assert.Contains(logs.Entries, e => e.Message.Contains("access_token=[redacted]"));
        foreach (var secret in secrets)
        {
            var leak = logs.Entries.FirstOrDefault(e => e.Message.Contains(secret, StringComparison.OrdinalIgnoreCase));
            Assert.True(leak.Message is null, $"A log entry of {leak.Category} holds a secret: {leak.Message}");
        }
    }
}
