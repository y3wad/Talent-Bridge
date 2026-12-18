using backend.Ai;
using backend.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace backend.Common;

/// <summary>Timeouts for the checks behind GET /health, from the "Health" section (D77).</summary>
public class HealthOptions
{
    public const string SectionName = "Health";

    /// <summary>How long the database check may take before it counts as failed (Unhealthy).</summary>
    public int DatabaseTimeoutSeconds { get; set; } = 5;

    /// <summary>How long each AI service check may take before it counts as down (Degraded).</summary>
    public int AiTimeoutSeconds { get; set; } = 3;
}

/// <summary>The answer of GET /health: the overall status and one status per check, nothing else (D77).</summary>
public record HealthResponse(string Status, IReadOnlyDictionary<string, string> Checks);

/// <summary>
/// GET /health (D77), anonymous. The database decides: if it cannot be reached the status is Unhealthy and the
/// answer 503. The text AI and the ID AI are optional (D38, D53): down, slow or not configured, they report Degraded
/// and the answer stays 200. The answer holds only names and statuses: no exception messages, addresses or timings.
/// Each call reaches the database and both AI services, so calls are limited per IP address.
/// </summary>
public static class HealthEndpoint
{
    public const string Path = "/health";
    public const string Database = "database";
    public const string TextAi = "textAi";
    public const string IdAi = "idAi";

    /// <summary>Per-IP limit on /health (RateLimits:HealthPerIp per RateLimits:HealthWindowMinutes), with the usual 429 answer.</summary>
    public const string RateLimitPolicy = "health";

    public static IServiceCollection AddTalentBridgeHealth(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(HealthOptions.SectionName).Get<HealthOptions>() ?? new HealthOptions();
        if (options.DatabaseTimeoutSeconds < 1 || options.AiTimeoutSeconds < 1)
            throw new InvalidOperationException("Health:DatabaseTimeoutSeconds and Health:AiTimeoutSeconds must be at least 1.");

        // The registration's timeout limits each check; the client itself waits as long as the check allows.
        services.AddHttpClient(AiHealthCheck.ClientName, client => client.Timeout = Timeout.InfiniteTimeSpan);

        var aiTimeout = TimeSpan.FromSeconds(options.AiTimeoutSeconds);
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>(Database, HealthStatus.Unhealthy, timeout: TimeSpan.FromSeconds(options.DatabaseTimeoutSeconds))
            .Add(new HealthCheckRegistration(TextAi,
                services => new AiHealthCheck(services.GetRequiredService<IHttpClientFactory>(), services.GetRequiredService<IOptions<AiOptions>>().Value.BaseUrl),
                HealthStatus.Degraded, tags: null, timeout: aiTimeout))
            .Add(new HealthCheckRegistration(IdAi,
                services => new AiHealthCheck(services.GetRequiredService<IHttpClientFactory>(), services.GetRequiredService<IOptions<IdVerificationAiOptions>>().Value.BaseUrl),
                HealthStatus.Degraded, tags: null, timeout: aiTimeout));
        return services;
    }

    public static IEndpointConventionBuilder MapTalentBridgeHealth(this IEndpointRouteBuilder app) =>
        app.MapGet(Path, async (HealthCheckService health, HttpContext context, CancellationToken cancellationToken) =>
            {
                var report = await health.CheckHealthAsync(cancellationToken);
                context.Response.Headers.CacheControl = "no-store";
                var checks = report.Entries.ToDictionary(entry => entry.Key, entry => entry.Value.Status.ToString());
                return Results.Json(new HealthResponse(report.Status.ToString(), checks),
                    statusCode: report.Status == HealthStatus.Unhealthy ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status200OK);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicy)
            .ExcludeFromDescription();
}

/// <summary>PostgreSQL reachable through the app's own DbContext and connection string.</summary>
public sealed class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus);
}

/// <summary>An AI service's own GET /health. Not configured counts as down: the registration's failure status (Degraded).</summary>
public sealed class AiHealthCheck(IHttpClientFactory clients, string? baseUrl) : IHealthCheck
{
    public const string ClientName = "health-ai";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return new HealthCheckResult(context.Registration.FailureStatus);

        using var response = await clients.CreateClient(ClientName)
            .GetAsync(new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), "health"), cancellationToken);
        return response.IsSuccessStatusCode
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus);
    }
}
