using System.Text.Json;
using backend.Common;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// Test only: an endpoint that fails unexpectedly, loaded into one test API with AddApplicationPart. It never exists
/// in the backend.
/// </summary>
[ApiController]
[Route("test/throw")]
public class ThrowingTestController : ControllerBase
{
    // Personal data, a private file path and tokens, as a careless exception message might hold them (D73).
    public const string Email = "hala.nasser@applicant.test";
    public const string FilePath = "C:\\TalentBridge\\private\\0f3c9a7e5b1d4c2a8e6f9b0d1c2e3f4a.jpg";
    public const string Jwt = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiI0MiJ9.c2lnbmF0dXJlLXBhcnQtb2YtdGhlLXRva2Vu";
    public const string RefreshToken = "q8Zr3Kd7WmP2xY9tLb4Nc6Vh1Fg5Js0Ae7Ru3Io8Tp2Yw6Xz";
    public static readonly string[] Secrets = [Email, FilePath, Jwt, RefreshToken, "0f3c9a7e5b1d4c2a8e6f9b0d1c2e3f4a"];

    [HttpGet]
    public IActionResult Throw() => throw new InvalidOperationException(
        $"Could not read {FilePath} for {Email} with Bearer {Jwt}.",
        new IOException($"refresh_token={RefreshToken} was rejected; key {RefreshToken}"));
}

/// <summary>Errors answer ProblemDetails with a trace id and never show exception details (D72).</summary>
public class ErrorHandlingTests(ApiFactory api) : ApiTest(api)
{
    private static string TraceIdOf(Answer answer)
    {
        Assert.Equal(answer.Code, answer["status"].GetInt32());
        var traceId = answer["traceId"].GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));
        return traceId!;
    }

    [Fact]
    public async Task An_unexpected_error_answers_500_without_details_and_is_logged_with_its_trace_id()
    {
        var logs = new CapturedLogs();
        await using var failing = Api.WithWebHostBuilder(b =>
        {
            b.ConfigureTestServices(s => s.AddControllers().AddApplicationPart(typeof(ThrowingTestController).Assembly));
            b.ConfigureLogging(l => l.AddProvider(logs));
        });
        using var client = failing.CreateClient();

        using var response = await client.GetAsync("/test/throw");
        var answer = await Read(response);
        Assert.Equal(500, answer.Code);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(ErrorHandling.ServerErrorTitle, answer.Title);
        var traceId = TraceIdOf(answer);
        foreach (var hidden in ThrowingTestController.Secrets.Concat(["Could not read", "InvalidOperationException", "ThrowingTestController", " at "]))
            Assert.DoesNotContain(hidden, answer.Text);
        Assert.False(answer.Json.TryGetProperty("detail", out var detail) && detail.ValueKind != JsonValueKind.Null);

        // The exception is logged once with the same trace id: its types, its stack frames and its messages with the
        // personal data, paths and tokens redacted (D73). Nothing else in the logs holds them either.
        var logged = Assert.Single(logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains(traceId));
        Assert.Contains("System.InvalidOperationException: Could not read [redacted] for [redacted] with Bearer [redacted].", logged.Message);
        Assert.Contains("System.IO.IOException: refresh_token=[redacted] was rejected; key [redacted]", logged.Message);
        Assert.Contains("ThrowingTestController.Throw()", logged.Message);
        foreach (var secret in ThrowingTestController.Secrets)
            Assert.DoesNotContain(logs.Entries, e => e.Message.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Every_error_answer_is_ProblemDetails_with_a_trace_id()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        var rep = await AddRepresentative(await CreateCompany());

        // Bodiless answers from authentication, authorization and routing.
        Assert.Equal("Unauthorized", (await Get("/api/support/threads")).Title);
        TraceIdOf(await Get("/api/support/threads"));
        TraceIdOf(await Get("/api/support/threads", student));
        Assert.Equal(403, (await Get("/api/support/threads", student)).Code);
        TraceIdOf(await Get("/api/no-such-route", rep));
        Assert.Equal(404, (await Get("/api/no-such-route", rep)).Code);
        TraceIdOf(await Delete("/api/categories", await Admin()));

        // Business errors and validation errors keep their messages and carry the trace id too.
        var missing = await Get("/api/support/threads/99999", rep);
        Expect(missing, 404, "Thread not found.");
        TraceIdOf(missing);
        var invalid = await Post("/api/support/threads", new { subject = "", body = "" }, rep);
        Assert.Equal(400, invalid.Code);
        TraceIdOf(invalid);
        var rejected = await LoginRaw("nobody@company.test", "Wrong-Passw0rd");
        Expect(rejected, 401, "Invalid email or password.");
        TraceIdOf(rejected);
    }
}
