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
    public const string Secret = "Secret detail at C:\\private\\ids\\4f2a.jpg";

    [HttpGet]
    public IActionResult Throw() => throw new InvalidOperationException(Secret);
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
        foreach (var hidden in new[] { "Secret detail", "InvalidOperationException", "ThrowingTestController", "private", " at " })
            Assert.DoesNotContain(hidden, answer.Text);
        Assert.False(answer.Json.TryGetProperty("detail", out var detail) && detail.ValueKind != JsonValueKind.Null);

        // The full exception is in the logs, with the same trace id.
        var logged = Assert.Single(logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains(traceId));
        Assert.Contains(ThrowingTestController.Secret, logged.Message);
        Assert.Contains("InvalidOperationException", logged.Message);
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
