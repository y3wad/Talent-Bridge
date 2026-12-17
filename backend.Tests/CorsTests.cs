using backend.Common;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace backend.Tests;

/// <summary>Cross-origin access (D69): only the configured origins, with credentials, for the API and the hub.</summary>
public class CorsTests(ApiFactory api) : ApiTest(api)
{
    private async Task<HttpResponseMessage> Preflight(string path, string origin, string method = "POST")
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return await Api.CreateClient().SendAsync(request);
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;

    [Fact]
    public async Task The_client_origin_may_call_the_API_and_the_hub_with_credentials()
    {
        foreach (var path in new[] { "/api/auth/login", "/api/support/threads", "/hubs/support/negotiate?negotiateVersion=1" })
        {
            var preflight = await Preflight(path, ApiFactory.ClientOrigin);
            Assert.Equal(204, (int)preflight.StatusCode);
            Assert.Equal(ApiFactory.ClientOrigin, Header(preflight, "Access-Control-Allow-Origin"));
            Assert.Equal("true", Header(preflight, "Access-Control-Allow-Credentials"));
            Assert.Contains("authorization", Header(preflight, "Access-Control-Allow-Headers")!, StringComparison.OrdinalIgnoreCase);
        }

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/universities");
        request.Headers.Add("Origin", ApiFactory.ClientOrigin);
        var answer = await Api.CreateClient().SendAsync(request);
        Assert.Equal(200, (int)answer.StatusCode);
        Assert.Equal(ApiFactory.ClientOrigin, Header(answer, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Other_origins_get_no_CORS_headers()
    {
        foreach (var origin in new[] { "https://evil.example", "http://app.talentbridge.test", "https://app.talentbridge.test:8443" })
        {
            var preflight = await Preflight("/api/auth/login", origin);
            Assert.Null(Header(preflight, "Access-Control-Allow-Origin"));
            Assert.Null(Header(preflight, "Access-Control-Allow-Credentials"));
        }
    }

    [Fact]
    public void Origins_are_checked_and_normalized()
    {
        static IReadOnlyList<string> Read(params string[] origins) => CorsSetup.ReadOrigins(new ConfigurationBuilder()
            .AddInMemoryCollection(origins.Select((o, i) => new KeyValuePair<string, string?>($"Cors:AllowedOrigins:{i}", o)))
            .Build());

        Assert.Equal(["https://app.example", "http://localhost:5049"],
            Read(" https://app.example/ ", "HTTPS://APP.EXAMPLE", "http://localhost:5049", ""));
        Assert.Empty(Read());
        foreach (var wrong in new[] { "*", "https://*.example", "https://app.example/path", "app.example", "ftp://app.example", "https://app.example/?a=1" })
            Assert.Throws<InvalidOperationException>(() => Read(wrong));
    }

    [Fact]
    public void A_wildcard_origin_stops_the_startup()
    {
        using var wildcard = Api.WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", "*"));
        var error = Assert.ThrowsAny<Exception>(() => wildcard.CreateClient());
        Assert.Contains("wildcard", error.ToString());
    }
}
