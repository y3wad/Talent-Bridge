using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace frontend.Tests;

/// <summary>The site as it runs on a server: Production mode, behind a reverse proxy (D71, D74, D90, D99).</summary>
public sealed class StartupTests : IDisposable
{
    private const string Site = "app.talentbridge.example", Proxy = "10.9.8.7";
    private readonly string keys = Path.Combine(Path.GetTempPath(), "tb-frontend-keys-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(keys))
            Directory.Delete(keys, recursive: true);
    }

    private sealed class ServerSite(Dictionary<string, string?> settings) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Production);
            foreach (var (name, value) in settings)
                builder.UseSetting(name, value);
        }
    }

    private ServerSite Start(params (string Name, string? Value)[] changes)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Api:BaseUrl"] = "http://backend:8080",
            ["DataProtection:KeysPath"] = keys,
            ["AllowedHosts"] = Site,
            ["ForwardedHeaders:KnownNetworks:0"] = "10.9.8.0/24",
        };
        foreach (var (name, value) in changes)
            settings[name] = value;
        return new ServerSite(settings);
    }

    /// <summary>A request as it arrives from the reverse proxy.</summary>
    private static Task<HttpContext> GetAsync(ServerSite site, string path, string host = Site, string from = Proxy, string scheme = "https") =>
        site.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(from);
            context.Request.Path = path;
            context.Request.Host = new HostString(host);
            context.Request.Headers["X-Forwarded-Proto"] = scheme;
            context.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
        });

    [Fact]
    public async Task Health_answers_the_sites_own_host_name_only()
    {
        using var site = Start();

        Assert.Equal(200, (await GetAsync(site, "/health")).Response.StatusCode);
        Assert.Equal(400, (await GetAsync(site, "/health", host: "other.example")).Response.StatusCode);
    }

    [Theory]
    [InlineData(null, 365)]
    [InlineData("7", 7)] // the first weeks (D74)
    public async Task Hsts_lasts_as_long_as_the_setting_says(string? days, int expected)
    {
        using var site = Start(("Hsts:MaxAgeDays", days));

        var seconds = TimeSpan.FromDays(expected).TotalSeconds;
        Assert.Equal($"max-age={seconds}", (await GetAsync(site, "/")).Response.Headers.StrictTransportSecurity);
    }

    [Fact]
    public async Task The_scheme_is_believed_only_from_the_proxy()
    {
        using var site = Start();

        Assert.False((await GetAsync(site, "/", from: "198.51.100.9")).Response.Headers.ContainsKey("Strict-Transport-Security"));
        Assert.False((await GetAsync(site, "/", scheme: "http")).Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public async Task The_page_sets_the_browsers_cookie_for_https_only()
    {
        using var site = Start();

        var cookie = Assert.Single((await GetAsync(site, "/")).Response.Headers.SetCookie, c => c!.StartsWith("tb-browser="))!;
        Assert.Contains("; secure", cookie);
        Assert.Contains("; httponly", cookie);
        Assert.Contains("; samesite=lax", cookie);
    }

    [Theory]
    [InlineData("Api:BaseUrl", null, "Api__BaseUrl")]
    [InlineData("Api:BaseUrl", "backend:8080", "Api__BaseUrl")]
    [InlineData("DataProtection:KeysPath", null, "DataProtection__KeysPath")]
    [InlineData("Hsts:MaxAgeDays", "0", "Hsts__MaxAgeDays")]
    [InlineData("Sessions:MaxTabSessions", "0", "Sessions__MaxTabSessions")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.9.8.0", "KnownNetworks")]
    public void A_wrong_setting_stops_the_startup_and_is_named(string name, string? value, string named)
    {
        using var site = Start((name, value));

        var error = Assert.Throws<InvalidOperationException>(() => site.Server);
        Assert.Contains(named, error.Message);
    }
}
