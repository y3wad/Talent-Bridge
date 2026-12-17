using System.Net.Http.Json;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace backend.Tests;

/// <summary>
/// Forwarded headers (D71): the per-IP rate limits count the forwarded client address only when the request comes
/// straight from a configured proxy; from anyone else, and from loopback by default, the headers are ignored.
/// </summary>
[Trait("Category", "Limits")] // the slow set, left out of the fast local run (D83)
public class ForwardedHeadersTests(ApiFactory api) : ApiTest(api)
{
    private const string Proxy = "10.0.0.5";

    /// <summary>An API with login limited to 2 per address, and the given forwarded-headers settings.</summary>
    private WebApplicationFactory<Program> With(params (string Key, string Value)[] settings) =>
        Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimits:LoginPerIp", "2");
            foreach (var (key, value) in settings)
                b.UseSetting(key, value);
        });

    /// <summary>A failed login sent by <paramref name="peer"/> (the direct connection), optionally with X-Forwarded-For.</summary>
    private static async Task<int> Login(HttpClient client, string peer, string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = $"{Guid.NewGuid():N}@company.test", password = "Wrong-Passw0rd" })
        };
        request.Headers.Add(TestClientAddress.Header, peer);
        if (forwardedFor is not null)
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        using var response = await client.SendAsync(request);
        return (int)response.StatusCode;
    }

    [Fact]
    public async Task Behind_a_known_proxy_each_client_is_counted_on_its_own()
    {
        await using var api = With(("ForwardedHeaders:KnownProxies:0", Proxy));
        using var client = api.CreateClient();

        Assert.Equal(401, await Login(client, Proxy, "203.0.113.1"));
        Assert.Equal(401, await Login(client, Proxy, "203.0.113.1"));
        Assert.Equal(429, await Login(client, Proxy, "203.0.113.1"));
        // Another client behind the same proxy has its own limit; the proxy itself is not limited as one client.
        Assert.Equal(401, await Login(client, Proxy, "203.0.113.2"));
        Assert.Equal(401, await Login(client, Proxy, "203.0.113.3"));
    }

    [Fact]
    public async Task A_known_network_is_trusted_like_a_known_proxy()
    {
        await using var api = With(("ForwardedHeaders:KnownNetworks:0", "10.1.0.0/16"));
        using var client = api.CreateClient();

        Assert.Equal(401, await Login(client, "10.1.2.3", "203.0.113.4"));
        Assert.Equal(401, await Login(client, "10.1.9.9", "203.0.113.4"));
        Assert.Equal(429, await Login(client, "10.1.2.3", "203.0.113.4"));
        Assert.Equal(401, await Login(client, "10.1.2.3", "203.0.113.5"));
    }

    [Fact]
    public async Task Other_senders_cannot_choose_their_address()
    {
        await using var api = With(("ForwardedHeaders:KnownProxies:0", Proxy));
        using var client = api.CreateClient();

        // An unknown sender rotating X-Forwarded-For is still counted under its own address.
        Assert.Equal(401, await Login(client, "198.51.100.9", "203.0.113.10"));
        Assert.Equal(401, await Login(client, "198.51.100.9", "203.0.113.11"));
        Assert.Equal(429, await Login(client, "198.51.100.9", "203.0.113.12"));
    }

    [Fact]
    public async Task Loopback_and_everyone_are_untrusted_when_no_proxy_is_configured()
    {
        await using var api = With();
        using var client = api.CreateClient();

        Assert.Equal(401, await Login(client, "127.0.0.1", "203.0.113.20"));
        Assert.Equal(401, await Login(client, "127.0.0.1", "203.0.113.21"));
        Assert.Equal(429, await Login(client, "127.0.0.1", "203.0.113.22"));
        Assert.Equal(401, await Login(client, "::1", "203.0.113.20"));
        Assert.Equal(401, await Login(client, "::1", "203.0.113.20"));
        Assert.Equal(429, await Login(client, "::1", "203.0.113.23"));
    }

    [Fact]
    public async Task Addresses_a_client_adds_to_the_header_are_not_believed()
    {
        await using var api = With(("ForwardedHeaders:KnownProxies:0", Proxy));
        using var client = api.CreateClient();

        // The proxy appends the real client (203.0.113.30); whatever the client wrote before it is ignored.
        Assert.Equal(401, await Login(client, Proxy, "1.1.1.1, 203.0.113.30"));
        Assert.Equal(401, await Login(client, Proxy, "2.2.2.2, 203.0.113.30"));
        Assert.Equal(429, await Login(client, Proxy, "3.3.3.3, 203.0.113.30"));
    }

    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "proxy.internal", "is not an IP address")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.0.0.0/33", "is not an IP range")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.0.0.1", "is not an IP range")]
    [InlineData("ForwardedHeaders:ForwardLimit", "0", "ForwardLimit must be 1 or more")]
    public void Wrong_proxy_settings_stop_the_startup(string key, string value, string message)
    {
        using var wrong = Api.WithWebHostBuilder(b => b.UseSetting(key, value));
        var error = Assert.ThrowsAny<Exception>(() => wrong.CreateClient());
        Assert.Contains(message, error.ToString());
    }
}
