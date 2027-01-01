using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;
using Jint;
using Jint.Native;

namespace frontend.Tests;

/// <summary>
/// The installable app (D138): wwwroot/service-worker.js runs here as in a browser, which gives it only what the test gives. The
/// files as the server sends them are in StartupTests.
/// </summary>
public sealed class InstallableAppTests
{
    private static readonly string Worker = Source("service-worker.js"), App = Source("js/app.js"), Css = Source("css/common.css"), Logo = Source("assets/logo.svg");

    private static string Source(string file) => File.ReadAllText(Path.Combine(RazorText.Frontend, "wwwroot", file)).Replace("\r\n", "\n");

    /// <summary>The browser around the worker. There is no storage of any kind: a use of it would be an error.</summary>
    private const string Browser = """
        var handlers = {}, done = [], asked = [], connected = true, number = 0;
        var self = {
            addEventListener: function (name, handler) { handlers[name] = handler; },
            skipWaiting: function () { done.push("takes over"); return Promise.resolve(); },
            clients: { claim: function () { done.push("open pages too"); return Promise.resolve(); } }
        };
        var crypto = { randomUUID: function () { return "random-" + ++number; } };
        function Response(body, init) { this.body = body; this.status = init.status; this.headers = init.headers; }
        function fetch(request) {
            asked.push(request.url);
            return connected ? Promise.resolve({ status: 401, from: "the server" }) : Promise.reject(new TypeError("Failed to fetch"));
        }
        function ask(mode, method) {
            var answer;
            handlers.fetch({ request: { url: "/student", mode: mode, method: method }, respondWith: function (given) { answer = given; } });
            return answer;
        }
        """;

    private static Engine Start(bool connected = true)
    {
        var engine = new Engine().Execute(Browser).Execute(Worker);
        engine.SetValue("connected", connected);
        return engine;
    }

    private static JsValue OpenPage(Engine engine) => engine.Evaluate("ask('navigate', 'GET')").UnwrapIfPromise();

    private static string Text(JsValue of, string name) => of.AsObject().Get(name).ToString();

    /// <summary>Also an error, or the sign-in page of a proxy in front of the site: the worker has no opinion about it.</summary>
    [Fact]
    public void A_page_comes_from_the_server_whatever_it_answers()
    {
        var engine = Start();

        var answer = OpenPage(engine);

        Assert.Equal(("the server", "401"), (Text(answer, "from"), Text(answer, "status")));
        Assert.Equal("/student", engine.Evaluate("asked.join()").AsString());
    }

    [Fact]
    public void Without_a_connection_a_page_says_so_in_both_languages_and_can_be_tried_again()
    {
        var answer = OpenPage(Start(connected: false));

        Assert.Equal("503", Text(answer, "status"));
        var page = Text(answer, "body");
        foreach (var text in new[] { "أنت غير متصل بالإنترنت", "You are offline", "حاول مرة أخرى", "Try again" })
            Assert.Contains(text, page);
        Assert.Contains("<a href=\"\">", page); // the address that was asked for
        Assert.DoesNotMatch("(?:href|src)=\"[^\"]|url\\(|@import", page); // nothing else could be loaded
    }

    /// <summary>As everywhere on the site (D125), no script runs but our own: here the one that carries this answer's number.</summary>
    [Fact]
    public void The_offline_page_has_rules_of_its_own_and_is_not_stored()
    {
        var engine = Start(connected: false);

        foreach (var number in new[] { "random-1", "random-2" })
        {
            var answer = OpenPage(engine);
            var headers = answer.AsObject().Get("headers");
            Assert.Equal("no-store", Text(headers, "Cache-Control"));
            Assert.Equal("text/html; charset=utf-8", Text(headers, "Content-Type"));
            var policy = Text(headers, "Content-Security-Policy");
            Assert.StartsWith("default-src 'none'; ", policy);
            Assert.Contains($"script-src 'nonce-{number}';", policy);
            Assert.Contains("frame-ancestors 'none'", policy);
            Assert.Contains($"<script nonce=\"{number}\">", Text(answer, "body"));
            Assert.Single(Regex.Matches(Text(answer, "body"), "<script"));
        }
    }

    [Theory]
    [InlineData(null, null, "ar", "rtl", null)]
    [InlineData("ar", "light", "ar", "rtl", null)]
    [InlineData("en", "light", "en", "ltr", null)]
    [InlineData("ar", "dark", "ar", "rtl", "dark")]
    [InlineData("en", "dark", "en", "ltr", "dark")]
    public void The_offline_page_keeps_the_language_and_the_theme(string? language, string? theme, string lang, string dir, string? shown)
    {
        var script = Regex.Match(Text(OpenPage(Start(connected: false)), "body"), "<script[^>]*>(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        var engine = new Engine()
            .SetValue("saved", new Dictionary<string, string?> { ["tb-language"] = language, ["tb-theme"] = theme })
            .Execute("""
                var bar = { content: "light" }, set = {};
                var localStorage = { getItem: function (key) { return saved[key]; } };
                var document = {
                    documentElement: { lang: "ar", dir: "rtl", setAttribute: function (name, value) { set[name] = value; } },
                    querySelector: function (selector) { return selector === "meta[name=theme-color]" ? bar : null; }
                };
                """)
            .Execute(script);

        Assert.Equal((lang, dir), (engine.Evaluate("document.documentElement.lang").AsString(), engine.Evaluate("document.documentElement.dir").AsString()));
        Assert.Equal(shown, engine.Evaluate("set['data-theme'] || null").ToObject());
        Assert.Equal(shown is null ? "light" : "#0b1222", engine.Evaluate("bar.content").AsString());
        foreach (var key in new[] { "tb-language", "tb-theme" })
            Assert.Contains($"localStorage.getItem(\"{key}\")", App);
    }

    /// <summary>Files, the live connection, and what a page sends, such as that it was closed (D109).</summary>
    [Theory]
    [InlineData("no-cors", "GET")]
    [InlineData("cors", "GET")]
    [InlineData("same-origin", "GET")]
    [InlineData("no-cors", "POST")]
    [InlineData("cors", "POST")]
    [InlineData("navigate", "POST")]
    [InlineData("websocket", "GET")]
    public void Everything_but_the_opening_of_a_page_is_left_to_the_browser(string mode, string method)
    {
        foreach (var connected in new[] { true, false })
        {
            var engine = Start(connected);

            Assert.True(engine.Evaluate($"ask('{mode}', '{method}')").IsUndefined());
            Assert.Equal("", engine.Evaluate("asked.join()").AsString());
        }
    }

    /// <summary>The test's browser has no storage, so only the words are left to check: no store, no push messages, no work in the background.</summary>
    [Fact]
    public void The_worker_stores_nothing_and_does_nothing_else()
    {
        var code = Regex.Replace(Worker, "(?m)^\\s*//.*$", "");

        Assert.DoesNotMatch("caches|indexedDB|setItem|sessionStorage|cookie|importScripts|Notification|postMessage|\\bstorage\\.", code);
        Assert.Equal(["install", "activate", "fetch"], Regex.Matches(code, "addEventListener\\(\"([^\"]+)\"").Select(m => m.Groups[1].Value));
    }

    /// <summary>With nothing stored, the newest version of the worker can take over at once: in every open window too.</summary>
    [Theory]
    [InlineData("undefined")] // a browser without this feature
    [InlineData("function (route) { routes.push(route); return Promise.resolve(); }")]
    [InlineData("function (route) { routes.push(route); return Promise.reject(new TypeError('unknown')); }")]
    public void A_new_version_takes_over_at_once_and_stays_out_of_what_a_page_sends(string addRoutes)
    {
        var engine = Start().Execute($$"""
            var routes = [], waits = [];
            handlers.install({ addRoutes: {{addRoutes}}, waitUntil: function (work) { waits.push(work); } });
            handlers.activate({ waitUntil: function (work) { waits.push(work); } });
            """);

        engine.Evaluate("Promise.all(waits)").UnwrapIfPromise(); // an installation that fails would be an error here
        Assert.Equal("takes over,open pages too", engine.Evaluate("done.join()").AsString());
        if (addRoutes != "undefined")
            Assert.Equal("""[{"condition":{"requestMethod":"POST"},"source":"network"}]""", engine.Evaluate("JSON.stringify(routes)").AsString());
    }

    /// <summary>The browser asks the server for the worker itself every time, and a browser without workers loses nothing.</summary>
    [Fact]
    public void The_page_starts_the_worker()
    {
        Assert.Contains("if (navigator.serviceWorker) navigator.serviceWorker.register(\"service-worker.js\", { updateViaCache: \"none\" }).catch(", App);
        Assert.Single(Regex.Matches(App, "serviceWorker\\.register"));
    }

    /// <summary>The offline page can load nothing, so it has copies of the logo and the colours: they stay the site's own.</summary>
    [Fact]
    public void The_logo_and_the_colours_are_the_sites_own()
    {
        foreach (Match shape in Regex.Matches(Logo, "<(?:rect|circle)[^>]*/>"))
            Assert.Contains(shape.Value, Worker);
        Assert.Equal(3, Regex.Matches(Logo, "<(?:rect|circle)").Count);
        foreach (Match colour in Regex.Matches(Worker, "#[0-9a-f]{6}\\b"))
            Assert.Contains(colour.Value, Css);

        // the bar at the top of the screen has the colour of the header, in both themes, and the app starts on our background
        var surfaces = Regex.Matches(Css, "--surface: (#[0-9a-f]{6});").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(2, surfaces.Length);
        Assert.Contains($"bar.content = dark ? \"{surfaces[1]}\" : \"{surfaces[0]}\";", App);
        Assert.Contains($"\"theme_color\": \"{surfaces[0]}\"", Source("manifest.webmanifest"));
        Assert.Contains($"\"background_color\": \"{Regex.Match(Css, "--bg: (#[0-9a-f]{6});").Groups[1].Value}\"", Source("manifest.webmanifest"));
        Assert.Contains($"<meta name=\"theme-color\" content=\"{surfaces[0]}\" />", File.ReadAllText(Path.Combine(RazorText.Frontend, "Components", "App.razor")));
    }
}
