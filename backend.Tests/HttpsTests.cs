using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace backend.Tests;

/// <summary>
/// HSTS outside Development and the host list (D74). HSTS is sent only on HTTPS answers, so behind a proxy it depends
/// on X-Forwarded-Proto being believed, which happens only for a known proxy (D71).
/// </summary>
public class HttpsTests(ApiFactory api) : ApiTest(api)
{
    private const string Proxy = "10.0.0.5";
    private const string PublicHost = "api.talentbridge.test";

    private static async Task<HttpResponseMessage> SendFrom(HttpClient client, string peer, string host, string? forwardedProto = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/categories");
        request.Headers.Host = host;
        request.Headers.Add(TestClientAddress.Header, peer);
        if (forwardedProto is not null)
            request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        return await client.SendAsync(request);
    }

    private static string? Hsts(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Strict-Transport-Security", out var values) ? values.Single() : null;

    [Fact]
    public async Task HTTPS_through_a_known_proxy_gets_HSTS_for_a_year()
    {
        await using var behindProxy = Api.WithWebHostBuilder(b => b.UseSetting("ForwardedHeaders:KnownProxies:0", Proxy));
        using var client = behindProxy.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using (var https = await SendFrom(client, Proxy, PublicHost, "https"))
            Assert.Equal("max-age=31536000", Hsts(https));

        // Plain HTTP, the same claim from a sender that is not a known proxy, and localhost get no HSTS.
        using (var http = await SendFrom(client, Proxy, PublicHost))
            Assert.Null(Hsts(http));
        using (var forged = await SendFrom(client, "198.51.100.7", PublicHost, "https"))
            Assert.Null(Hsts(forged));
        using (var local = await SendFrom(client, Proxy, "localhost", "https"))
            Assert.Null(Hsts(local));
    }

    [Fact]
    public async Task The_max_age_comes_from_the_settings()
    {
        await using var firstDeployment = Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("ForwardedHeaders:KnownProxies:0", Proxy);
            b.UseSetting("Hsts:MaxAgeDays", "7");
        });
        using var client = firstDeployment.CreateClient();
        using var https = await SendFrom(client, Proxy, PublicHost, "https");
        Assert.Equal("max-age=604800", Hsts(https));
    }

    [Theory]
    [InlineData("0", "Hsts:MaxAgeDays must be 1 or more")]
    [InlineData("-7", "Hsts:MaxAgeDays must be 1 or more")]
    [InlineData("a week", "Hsts:MaxAgeDays")]
    public void A_wrong_max_age_stops_the_startup(string value, string message)
    {
        using var wrong = Api.WithWebHostBuilder(b => b.UseSetting("Hsts:MaxAgeDays", value));
        var error = Assert.ThrowsAny<Exception>(() => wrong.CreateClient());
        Assert.Contains(message, error.ToString());
    }

    [Fact]
    public async Task Only_the_listed_hosts_are_served_when_AllowedHosts_is_set()
    {
        await using var listed = Api.WithWebHostBuilder(b => b.UseSetting("AllowedHosts", PublicHost));
        using var client = listed.CreateClient();

        using (var ours = await SendFrom(client, "203.0.113.1", PublicHost))
            Assert.Equal(401, (int)ours.StatusCode); // served: the endpoint asks for sign-in
        using (var other = await SendFrom(client, "203.0.113.1", "evil.example"))
            Assert.Equal(400, (int)other.StatusCode);
    }
}
