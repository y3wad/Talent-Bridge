using System.Diagnostics;
using System.Net;
using System.Text.Json;
using backend.Common;
using backend.Data;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// GET /health (D77): anonymous; the database decides (503 when it cannot be reached); the AI services report
/// Degraded when down, slow or not configured and never fail the check; the answer holds only names and statuses.
/// The shared API configures no AI service.
/// </summary>
public class HealthTests(ApiFactory api) : ApiTest(api)
{
    private const string TextAiUrl = "http://text-ai.test";
    private const string IdAiUrl = "http://id-ai.test";

    [Fact]
    public async Task Without_AI_services_the_app_is_degraded_but_answers_200()
    {
        using var client = Api.CreateClient(); // no token
        using var response = await client.GetAsync(HealthEndpoint.Path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        var (status, checks) = await ReadHealth(response);
        Assert.Equal("Degraded", status);
        Assert.Equal("Healthy", checks[HealthEndpoint.Database]);
        Assert.Equal("Degraded", checks[HealthEndpoint.TextAi]);
        Assert.Equal("Degraded", checks[HealthEndpoint.IdAi]);
    }

    [Fact]
    public async Task With_both_AI_services_up_the_app_is_healthy()
    {
        using var api = WithAi(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"ok\"}") });
        using var response = await api.CreateClient().GetAsync(HealthEndpoint.Path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (status, checks) = await ReadHealth(response);
        Assert.Equal("Healthy", status);
        Assert.All(checks.Values, value => Assert.Equal("Healthy", value));
    }

    [Fact]
    public async Task An_AI_service_that_fails_or_is_unreachable_is_degraded_only()
    {
        using var api = WithAi(request => request.RequestUri!.Host == new Uri(TextAiUrl).Host
            ? new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("Traceback: secret detail") }
            : throw new HttpRequestException("Connection refused (id-ai.test:80)"));
        using var response = await api.CreateClient().GetAsync(HealthEndpoint.Path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var (status, checks) = await ReadHealth(response);
        Assert.Equal("Degraded", status);
        Assert.Equal("Healthy", checks[HealthEndpoint.Database]);
        Assert.Equal("Degraded", checks[HealthEndpoint.TextAi]);
        Assert.Equal("Degraded", checks[HealthEndpoint.IdAi]);
        Assert.DoesNotContain("secret detail", text);
        Assert.DoesNotContain("refused", text);
        Assert.DoesNotContain("ai.test", text);
    }

    [Fact]
    public async Task A_slow_AI_service_is_cut_off_after_its_timeout()
    {
        using var api = WithAi(_ => throw new InvalidOperationException("not used"), slow: true);
        var clock = Stopwatch.StartNew();
        using var response = await api.CreateClient().GetAsync(HealthEndpoint.Path);
        clock.Stop();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (status, checks) = await ReadHealth(response);
        Assert.Equal("Degraded", status);
        Assert.Equal("Degraded", checks[HealthEndpoint.TextAi]);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"took {clock.Elapsed}");
    }

    [Fact]
    public async Task An_unreachable_database_makes_the_app_unhealthy_with_503()
    {
        // The app itself starts against the test database; only the health check's DbContext points at a closed port.
        var unreachable = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=talentbridge_test;Username=nobody;Password=unused;Timeout=2")
            .Options;
        var logs = new CapturedLogs();
        using var api = Api.WithWebHostBuilder(b =>
        {
            b.ConfigureLogging(l => l.AddProvider(logs));
            b.ConfigureTestServices(services => services.Configure<HealthCheckServiceOptions>(options =>
            {
                var database = options.Registrations.Single(r => r.Name == HealthEndpoint.Database);
                options.Registrations.Remove(database);
                options.Registrations.Add(new HealthCheckRegistration(HealthEndpoint.Database,
                    _ => new DatabaseHealthCheck(new AppDbContext(unreachable)), database.FailureStatus, database.Tags, database.Timeout));
            }));
        });
        using var response = await api.CreateClient().GetAsync(HealthEndpoint.Path);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var (status, checks) = await ReadHealth(response);
        Assert.Equal("Unhealthy", status);
        Assert.Equal("Unhealthy", checks[HealthEndpoint.Database]);
        Assert.DoesNotContain("127.0.0.1", text);
        Assert.DoesNotContain("nobody", text);
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Error && e.Category.StartsWith("Microsoft.Extensions.Diagnostics.HealthChecks"));
    }

    [Fact]
    public async Task Degraded_AI_services_do_not_log_a_warning_on_every_call()
    {
        var logs = new CapturedLogs();
        using var api = Api.WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
        using var client = api.CreateClient();
        for (var i = 0; i < 3; i++)
            (await client.GetAsync(HealthEndpoint.Path)).Dispose();

        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.StartsWith("Microsoft.Extensions.Diagnostics.HealthChecks"));
    }

    [Fact]
    public async Task Health_calls_are_limited_per_address_and_the_container_probe_has_its_own_counter()
    {
        using var api = Api.WithWebHostBuilder(b => b.UseSetting("RateLimits:HealthPerIp", "3"));
        using var client = api.CreateClient();
        Task<HttpResponseMessage> Call(string address)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, HealthEndpoint.Path);
            request.Headers.Add(TestClientAddress.Header, address);
            return client.SendAsync(request);
        }

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await Call("203.0.113.9")).StatusCode);

        using var limited = await Call("203.0.113.9");
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.NotNull(limited.Headers.RetryAfter);
        using (var problem = JsonDocument.Parse(await limited.Content.ReadAsStringAsync()))
        {
            Assert.Equal("Too many health checks from this address. Try again in a minute.", problem.RootElement.GetProperty("title").GetString());
            Assert.True(problem.RootElement.TryGetProperty("traceId", out _));
        }

        // Docker's health check runs inside the container against 127.0.0.1: a counter of its own, untouched by outside callers.
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await Call("127.0.0.1")).StatusCode);
    }

    [Fact]
    public void A_health_timeout_below_one_second_stops_the_startup()
    {
        using var api = Api.WithWebHostBuilder(b => b.UseSetting("Health:AiTimeoutSeconds", "0"));
        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient()).ToString();
        Assert.Contains("Health:AiTimeoutSeconds", error);
    }

    /// <summary>An API whose health checks reach both AI services through a stub handler.</summary>
    private WebApplicationFactory<Program> WithAi(Func<HttpRequestMessage, HttpResponseMessage> answer, bool slow = false) =>
        Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Ai:BaseUrl", TextAiUrl);
            b.UseSetting("IdVerificationAi:BaseUrl", IdAiUrl);
            b.UseSetting("Health:AiTimeoutSeconds", "1");
            b.ConfigureTestServices(services => services.AddHttpClient(AiHealthCheck.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(answer, slow)));
        });

    private static async Task<(string Status, Dictionary<string, string> Checks)> ReadHealth(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        // Only the overall status and the checks: no descriptions, exceptions, durations or addresses.
        Assert.Equal(["status", "checks"], root.EnumerateObject().Select(p => p.Name));
        var checks = root.GetProperty("checks").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
        Assert.Equal([HealthEndpoint.Database, HealthEndpoint.IdAi, HealthEndpoint.TextAi], checks.Keys.Order());
        return (root.GetProperty("status").GetString()!, checks);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer, bool slow) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (slow)
                await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
            return answer(request);
        }
    }
}
