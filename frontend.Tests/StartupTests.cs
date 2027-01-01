using System.Buffers.Binary;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TalentBridge.Auth;
using TalentBridge.Startup;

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
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, BrokenPage>());
        }
    }

    /// <summary>An address whose answer fails, as a page with a mistake in it does. It comes after everything that Program.cs sets up.</summary>
    private sealed class BrokenPage : IStartupFilter
    {
        public const string Address = "/broken";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Use((context, rest) => context.Request.Path == Address ? throw new InvalidOperationException("A secret detail.") : rest());
        };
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
    private static Task<HttpContext> GetAsync(ServerSite site, string path, string host = Site, string from = Proxy, string scheme = "https", string? accept = null) =>
        site.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(from);
            context.Request.Path = path;
            context.Request.Host = new HostString(host);
            context.Request.Headers["X-Forwarded-Proto"] = scheme;
            context.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
            if (accept is not null)
                context.Request.Headers.Accept = accept;
        });

    /// <summary>What a browser asks for when it opens a page.</summary>
    private const string Page = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";

    private static Task<string> TextAsync(HttpContext context) => new StreamReader(context.Response.Body).ReadToEndAsync();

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

    /// <summary>www (D133): the same page under the site's own name, and nothing for a name that is not ours.</summary>
    [Theory]
    [InlineData("GET", "/login", "?a=b%20c", 301)]
    [InlineData("HEAD", "/", "", 301)]
    [InlineData("POST", "/tab-closed", "", 308)]
    public async Task Www_goes_to_the_sites_own_name(string method, string path, string query, int status)
    {
        using var site = Start(("AllowedHosts", $"{Site};www.{Site}"), ("Site:Host", Site), ("Hsts:MaxAgeDays", "7"));

        var answer = (await site.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(Proxy);
            context.Request.Method = method;
            context.Request.Path = path;
            context.Request.QueryString = new QueryString(query);
            context.Request.Host = new HostString($"www.{Site}");
            context.Request.Headers["X-Forwarded-Proto"] = "https";
        })).Response;

        Assert.Equal((status, $"https://{Site}{path}{query}"), (answer.StatusCode, answer.Headers.Location.ToString()));
        Assert.Equal("max-age=604800", answer.Headers.StrictTransportSecurity);
        Assert.Equal(200, (await GetAsync(site, "/login")).Response.StatusCode);
        Assert.Equal(400, (await GetAsync(site, "/login", host: "other.example")).Response.StatusCode);
    }

    [Fact]
    public async Task Without_the_setting_every_allowed_name_shows_the_site()
    {
        using var site = Start(("AllowedHosts", $"{Site};www.{Site}"));

        Assert.Equal(200, (await GetAsync(site, "/login", host: $"www.{Site}")).Response.StatusCode);
    }

    [Theory]
    [InlineData("https://app.talentbridge.example")]
    [InlineData("app.talentbridge.example:8080")]
    public void A_site_name_with_a_scheme_or_a_port_stops_the_startup(string name)
    {
        using var site = Start(("Site:Host", name));

        Assert.Contains("Site__Host", Assert.Throws<InvalidOperationException>(() => site.Server).Message);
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

    /// <summary>The page's last message, and the worker that ends the sign-in, with everything as Program.cs sets it up (D109).</summary>
    [Fact]
    public async Task A_page_that_closes_can_say_so_and_the_server_then_signs_the_tab_out()
    {
        var time = new ManualTime(new DateTimeOffset(2027, 1, 4, 8, 0, 0, TimeSpan.Zero));
        var api = new FakeApi().On("api/auth/logout", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var started = Start();
        using var site = started.WithWebHostBuilder(builder => builder.ConfigureServices(services => services
            .AddSingleton<TimeProvider>(time)
            .ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => api))));
        var browser = BrowserKey.NewKey();
        var tab = new OpenTab(BrowserKey.NewKey());
        var expires = time.Now.UtcDateTime.AddDays(1);
        site.Services.GetRequiredService<TabSessions>().Start(tab, browser, new TokenPair("access", expires, "the-refresh-token", expires, null));

        var answer = await site.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(Proxy);
            context.Request.Method = "POST";
            context.Request.Path = "/tab-closed";
            context.Request.Host = new HostString(Site);
            context.Request.Headers["X-Forwarded-Proto"] = "https";
            context.Request.Headers.Cookie = $"tb-browser={browser}";
            context.Request.ContentType = "text/plain;charset=UTF-8"; // as navigator.sendBeacon sends it
            context.Request.Body = new MemoryStream(Encoding.ASCII.GetBytes(tab.PageKey));
        });
        Assert.Equal((204, ""), (answer.Response.StatusCode, await TextAsync(answer)));

        time.Advance(TimeSpan.FromSeconds(50));
        await Task.Delay(200);
        Assert.Empty(api.Seen);
        for (var i = 0; i < 100 && api.Seen.Count == 0; i++) // the worker looks every 5 seconds
        {
            time.Advance(TimeSpan.FromSeconds(5));
            await Task.Delay(50);
        }
        Assert.Contains("the-refresh-token", Assert.Single(api.Seen).Body);
    }

    private sealed class OpenTab(string pageKey) : IOpenTab
    {
        public string PageKey => pageKey;
        public void TokensChanged() { }
        public void Ended(TabSession session) { }
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/company/no-such-page")]
    [InlineData("/team/not-a-number")]
    public async Task An_unknown_address_gets_the_sites_own_page_and_the_status_404(string address)
    {
        using var site = Start();

        var answer = await GetAsync(site, address, accept: Page);

        Assert.Equal(404, answer.Response.StatusCode);
        Assert.StartsWith("text/html", answer.Response.ContentType);
        Assert.Contains("_framework/blazor.web", await TextAsync(answer)); // the browser then shows Pages/NotFound.razor (ProfileTests)
    }

    /// <summary>A missing picture or script is not a page, and neither is the answer to something that sends.</summary>
    [Theory]
    [InlineData("/assets/missing.png", "image/avif,image/webp,*/*;q=0.8")]
    [InlineData("/js/missing.js", "*/*")]
    [InlineData("/no-such-page", null)]
    public async Task A_missing_file_gets_no_page(string address, string? accept)
    {
        using var site = Start();

        var answer = await GetAsync(site, address, accept: accept);

        Assert.Equal((404, ""), (answer.Response.StatusCode, await TextAsync(answer)));
    }

    /// <summary>The page for a failure is a document of its own, in both languages, and says nothing about what happened.</summary>
    [Fact]
    public async Task A_failure_shows_the_error_page_in_both_languages()
    {
        using var site = Start();

        var answer = await GetAsync(site, BrokenPage.Address, accept: Page);

        Assert.Equal(500, answer.Response.StatusCode);
        var html = WebUtility.HtmlDecode(await TextAsync(answer));
        Assert.Contains("حدث خطأ غير متوقع", html);
        Assert.Contains("Something went wrong", html);
        Assert.Matches("Reference for support:</span> <code[^>]*>[0-9a-f]{32}</code>", html);
        Assert.DoesNotContain("secret", html);
        Assert.DoesNotContain("InvalidOperationException", html);
        Assert.DoesNotContain("_framework/blazor", html); // its connection may be what has failed
    }

    /// <summary>
    /// What the browser may load, and that no other site may show ours in a frame (D125): on pages, files, answers without a
    /// page and the page for a failure, each header once.
    /// </summary>
    [Theory]
    [InlineData("/", 200)]
    [InlineData("/login", 200)]
    [InlineData("/js/app.js", 200)]
    [InlineData("/service-worker.js", 200)]
    [InlineData("/manifest.webmanifest", 200)]
    [InlineData("/no-such-page", 404)]
    [InlineData("/assets/missing.png", 404)]
    [InlineData(BrokenPage.Address, 500)]
    public async Task Every_answer_protects_the_browser(string address, int status)
    {
        using var site = Start();

        var answer = await GetAsync(site, address, accept: address.Contains('.') ? "*/*" : Page);

        Assert.Equal(status, answer.Response.StatusCode);
        var headers = answer.Response.Headers;
        Assert.Equal(SecurityHeaders.ContentPolicy, Assert.Single(headers.ContentSecurityPolicy));
        Assert.Equal("nosniff", Assert.Single(headers.XContentTypeOptions));
        Assert.Equal("DENY", Assert.Single(headers.XFrameOptions));
        Assert.Equal("same-origin", Assert.Single(headers["Referrer-Policy"]));
        Assert.Contains("camera=()", Assert.Single(headers["Permissions-Policy"]));
    }

    /// <summary>Every visitor's address stays with us: no page, style or font comes from another site (D128).</summary>
    [Fact]
    public async Task The_page_loads_nothing_from_another_site_and_has_no_script_in_it()
    {
        using var site = Start();

        var html = await TextAsync(await GetAsync(site, "/", accept: Page));

        Assert.DoesNotMatch("<(?:link|script|img)[^>]*\\b(?:href|src)=\"(?:https?:)?//", html);
        Assert.DoesNotContain("//", SecurityHeaders.ContentPolicy);
        Assert.DoesNotMatch("<script(?![^>]*\\bsrc=)", html);
        Assert.DoesNotMatch(" on[a-z]+=\"", html);
        Assert.Contains("script-src 'self';", SecurityHeaders.ContentPolicy);
    }

    /// <summary>A missing file would silently show the page in the device's own font.</summary>
    [Fact]
    public async Task Every_font_is_served_with_its_licence()
    {
        using var site = Start();
        Assert.Contains("href=\"css/fonts.css\"", await TextAsync(await GetAsync(site, "/", accept: Page)));

        var css = await TextAsync(await GetAsync(site, "/css/fonts.css", accept: "text/css"));

        var files = Regex.Matches(css, "url\\(\"\\.\\.(/fonts/([A-Za-z]+)-[^\"]+)\"\\)");
        Assert.Equal(10, files.Count);
        foreach (Match file in files)
        {
            Assert.Equal(200, (await GetAsync(site, file.Groups[1].Value, accept: "*/*")).Response.StatusCode);
            Assert.Contains("SIL Open Font License", await TextAsync(await GetAsync(site, $"/fonts/{file.Groups[2].Value}-license.txt", accept: "*/*")), StringComparison.OrdinalIgnoreCase);
        }
        foreach (var family in new[] { "IBM Plex Sans Arabic", "Poppins", "Aref Ruqaa" })
            Assert.Contains($"font-family: \"{family}\"", css);
    }

    /// <summary>What a phone needs to install the site (D138). InstallableAppTests has the worker.</summary>
    [Fact]
    public async Task The_site_can_be_installed()
    {
        using var site = Start();

        var html = await TextAsync(await GetAsync(site, "/", accept: Page));
        // a proxy with a sign-in in front of the site asks for the browser's cookies, and without this the browser sends none
        Assert.Contains("<link rel=\"manifest\" href=\"manifest.webmanifest\" crossorigin=\"use-credentials\"", html);

        var answer = await GetAsync(site, "/manifest.webmanifest", accept: "*/*");
        Assert.Equal((200, "application/manifest+json"), (answer.Response.StatusCode, answer.Response.ContentType));
        using var app = JsonDocument.Parse(await TextAsync(answer));
        string Text(string name) => app.RootElement.GetProperty(name).GetString()!;
        Assert.Equal(("TalentBridge", "TalentBridge"), (Text("name"), Text("short_name")));
        Assert.Equal(("standalone", "/", "/", "/"), (Text("display"), Text("id"), Text("start_url"), Text("scope")));

        var icons = app.RootElement.GetProperty("icons").EnumerateArray()
            .Select(icon => (Address: icon.GetProperty("src").GetString()!, Size: icon.GetProperty("sizes").GetString()!, For: icon.TryGetProperty("purpose", out var purpose) ? purpose.GetString() : null))
            .Append((Address: "/" + Regex.Match(html, "<link rel=\"apple-touch-icon\" href=\"([^\"]+)\"").Groups[1].Value, Size: "180x180", For: "iPhone"))
            .ToList();
        Assert.Equal([("192x192", null), ("512x512", null), ("512x512", "maskable"), ("180x180", "iPhone")], icons.Select(icon => (icon.Size, icon.For)));
        foreach (var (address, size, purpose) in icons)
        {
            var file = await GetAsync(site, address, accept: "image/*");
            Assert.Equal((200, "image/png"), (file.Response.StatusCode, file.Response.ContentType));
            using var bytes = new MemoryStream();
            await file.Response.Body.CopyToAsync(bytes);
            var png = bytes.ToArray();
            Assert.Equal(size, $"{BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16))}x{BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))}");
            // the phone cuts these two into its own shape, and an iPhone would make a clear background black
            Assert.Equal(purpose is null ? 6 : 2, png[25]); // 6: with transparency, 2: without
        }
    }

    /// <summary>After an update no browser and no installed app shows a file of the version before: each is asked for again.</summary>
    [Theory]
    [InlineData("/service-worker.js")]
    [InlineData("/manifest.webmanifest")]
    [InlineData("/js/app.js")]
    [InlineData("/css/common.css")]
    [InlineData("/assets/app/icon-192.png")]
    public async Task A_file_is_never_used_without_asking_the_server(string address)
    {
        using var site = Start();

        Assert.Equal("no-cache", (await GetAsync(site, address, accept: "*/*")).Response.Headers.CacheControl);
    }

    [Theory]
    [InlineData("Api:BaseUrl", null, "Api__BaseUrl")]
    [InlineData("Api:BaseUrl", "backend:8080", "Api__BaseUrl")]
    [InlineData("DataProtection:KeysPath", null, "DataProtection__KeysPath")]
    [InlineData("Hsts:MaxAgeDays", "0", "Hsts__MaxAgeDays")]
    [InlineData("Contact:Email", "nobody at example", "Contact__Email")]
    [InlineData("Sessions:MaxTabSessions", "0", "Sessions__MaxTabSessions")]
    [InlineData("Sessions:EndAfterClosing", "00:00:05", "Sessions__EndAfterClosing")]
    [InlineData("Sessions:EndWhenUnused", "00:00:30", "Sessions__EndWhenUnused")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.9.8.0", "KnownNetworks")]
    public void A_wrong_setting_stops_the_startup_and_is_named(string name, string? value, string named)
    {
        using var site = Start((name, value));

        var error = Assert.Throws<InvalidOperationException>(() => site.Server);
        Assert.Contains(named, error.Message);
    }
}
