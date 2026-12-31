using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;

namespace frontend.Tests;

/// <summary>
/// Nothing the backend can do is forgotten on the site (D121): every endpoint and every method of the support hub is called from a page,
/// or stands on a short list with the reason. And the site calls nothing that the backend does not have.
/// </summary>
public partial class EndpointCoverageTests
{
    /// <summary>What no page calls, and why. A line that is no longer needed fails too.</summary>
    private static readonly Dictionary<string, string> WithoutPage = new()
    {
        ["GET health"] = "for the monitoring of the server and the container's own check, not for people (D33, D77)",
        ["hub SendMessage"] = "the site sends messages through POST api/support/threads/{id}/messages, which also answers what went wrong (D90, D120)",
        ["GET api/collaborations"] = "its page comes in the next steps of D135",
        ["GET api/challenges/{}/collaboration"] = "its page comes in the next steps of D135",
        ["POST api/challenges/{}/collaboration/accept"] = "its page comes in the next steps of D135",
        ["POST api/challenges/{}/collaboration/decline"] = "its page comes in the next steps of D135",
        ["POST api/challenges/{}/withdraw"] = "its page comes in the next steps of D135",
    };

    private static readonly SiteCalls Site = new(Sources("4. frontend", "*.cs").Concat(Sources("4. frontend", "*.razor")).ToDictionary());

    private static IEnumerable<KeyValuePair<string, string>> Sources(string folder, string pattern)
    {
        var root = Path.Combine(RazorText.Repository, folder);
        return Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(file => !file.StartsWith("bin/") && !file.StartsWith("obj/"))
            .Select(file => KeyValuePair.Create(file, File.ReadAllText(Path.Combine(root, file))));
    }

    /// <summary>The backend's endpoints from its source, such as PUT api/teams/{}, and the methods of its hub.</summary>
    private static HashSet<string> Backend()
    {
        var found = new HashSet<string>();
        foreach (var (file, text) in Sources("backend", "*.cs"))
        {
            string next = "", route = "";
            foreach (Match part in ControllerPart().Matches(text))
            {
                if (part.Groups["route"].Success)
                    next = part.Groups["route"].Value;
                else if (part.Groups["class"].Success)
                    (route, next) = (next, "");
                else
                {
                    var own = part.Groups["path"].Value;
                    found.Add($"{part.Groups["verb"].Value.ToUpperInvariant()} {Normal(own.StartsWith('/') || route == "" ? own : $"{route}/{own}")}");
                }
            }
            if (text.Contains(".MapGet(Path,"))
                found.Add($"GET {Normal(PathOf().Match(text).Groups[1].Value)}");
            if (HubClass().Match(text) is { Success: true } hub)
                found.UnionWith(HubMethod().Matches(text, hub.Index).Select(m => $"hub {m.Groups[1].Value}"));
        }
        return found;
    }

    private static string Normal(string path) => Hole().Replace(path, SiteCalls.Value).Trim('/');

    private static IEnumerable<string> Called => Site.Calls.Select(c => $"{c.Method} {c.Path}").Concat(Site.HubMethods.Select(m => $"hub {m}")).Distinct();

    [Fact]
    public void Every_endpoint_and_hub_method_has_a_page_or_a_reason()
    {
        var missing = Backend().Except(Called).Except(WithoutPage.Keys).Order().ToList();

        Assert.True(missing.Count == 0, "No page of the site calls these. Build the page, or write down the reason in WithoutPage:\n" + string.Join('\n', missing));
    }

    [Fact]
    public void The_site_calls_only_what_the_backend_has()
    {
        var backend = Backend();
        var unknown = Site.Calls.Where(c => !backend.Contains($"{c.Method} {c.Path}")).Select(c => $"{c.Method} {c.Path} in {c.Where}")
            .Concat(Site.HubMethods.Where(m => !backend.Contains($"hub {m}")).Select(m => $"hub {m}")).Distinct().ToList();

        Assert.True(unknown.Count == 0, "Not in the backend:\n" + string.Join('\n', unknown));
        Assert.True(Site.Unreadable.Count == 0, "SiteCalls does not understand the address of these calls:\n" + string.Join('\n', Site.Unreadable));
    }

    [Fact]
    public void Every_reason_on_the_list_is_still_needed()
    {
        var backend = Backend();

        Assert.All(WithoutPage.Keys, name =>
        {
            Assert.True(backend.Contains(name), $"{name} is no longer in the backend.");
            Assert.False(Called.Contains(name), $"{name} has a page now.");
        });
    }

    /// <summary>An endpoint outside the controllers would not be seen by these tests.</summary>
    [Fact]
    public void Endpoints_are_in_controllers_and_the_hub_only()
    {
        var sources = Sources("backend", "*.cs").ToList();
        var mapped = sources.SelectMany(s => Mapped().Matches(s.Value).Select(m => $"{s.Key}: {m.Value}"));

        Assert.Equal(["Common/HealthEndpoint.cs: MapGet(Path", "Program.cs: MapHub<SupportHub>(SupportHub.Path"], mapped.Order());
        Assert.Equal(sources.Sum(s => HttpAttribute().Count(s.Value)) + 1, Backend().Count(e => !e.StartsWith("hub "))); // and /health
    }

    // ---------- the reader itself ----------

    private const string Client = "class Client { public Task ChangeAsync() => SendRawAsync(HttpMethod.Post, \"api/password\", null); private void Never() => SendRawAsync(HttpMethod.Post, \"api/never\", null); }";
    private const string Dto = "public sealed record Thing(int Id) { public const string List = \"api/things\"; public static string ListOf(int? of) => Query.Of(\"api/things/some\", new() { [\"of\"] = of }); }";

    [Theory]
    [InlineData("""@code { void A() => Api.GetAsync<List<Thing>>($"api/teams/{Id}/members?all={all}", ct: Leaving); }""", "GET api/teams/{}/members")]
    [InlineData("""@code { void A() => Api.PostAsync<Thing>($"api/accounts/{Uri.EscapeDataString(email)}/{(on ? "enable" : "disable")}"); }""", "POST api/accounts/{}/enable", "POST api/accounts/{}/disable")]
    [InlineData("""<button @onclick='() => AnswerAsync<Thing>("accept", 1)' /> @code { void B() => AnswerAsync<Thing>("decline", 2); void AnswerAsync<T>(string answer, int n) => Api.PutAsync<T>($"{Thing.List}/{n}/{answer}"); }""", "PUT api/things/{}/accept", "PUT api/things/{}/decline")]
    [InlineData("""@code { private string Path => $"api/a/{Id}/b"; void A() => Api.DeleteAsync<Thing>(Query.Of(Path, new() { ["x"] = "y" })); }""", "DELETE api/a/{}/b")]
    [InlineData("""@code { void A() => Api.GetAsync<Thing>(Thing.ListOf(tab switch { 1 => 2, _ => null })); }""", "GET api/things/some")]
    [InlineData("""@code { void A() => Api.SendCheckedAsync<Thing>(HttpMethod.Put, "api/checked", new { }); }""", "PUT api/checked")]
    [InlineData("""<Part Id="1" Path="@($"api/part/{Id}")" /><Part Path="api/other" />""", "POST api/part/{}/new", "POST api/other/new")]
    [InlineData("""@code { void A() => Client.ChangeAsync(); }""", "POST api/password")]
    [InlineData("""@* Api.GetAsync<Thing>("api/old") *@ @code { // Api.GetAsync<Thing>("api/older") """)]
    public void The_calls_of_a_page_are_read(string page, params string[] expected) =>
        Assert.Equal(expected.Order(), Read(page).Calls.Select(c => $"{c.Method} {c.Path}").Distinct().Order());

    [Fact]
    public void An_address_that_cannot_be_read_is_reported() =>
        Assert.Single(Read("""@code { void A(string where) => Api.GetAsync<Thing>(where); }""").Unreadable);

    [Fact]
    public void A_component_that_no_page_shows_does_not_count() => Assert.DoesNotContain(Read("<p>Nothing</p>").Calls, c => c.Path.EndsWith("/new"));

    private static SiteCalls Read(string page) => new(new Dictionary<string, string>
    {
        ["Page.razor"] = "@page \"/\"\n" + page,
        ["Part.razor"] = """@code { [Parameter, EditorRequired] public string Path { get; set; } = ""; void A() => Api.PostAsync<Thing>($"{Path}/new"); }""",
        ["Thing.cs"] = Dto,
        ["Client.cs"] = Client,
    });

    [GeneratedRegex("""\[Route\("(?<route>[^"]+)"\)\]|\bclass\s+(?<class>\w+)|\[Http(?<verb>[A-Z][a-z]+)(?:\("(?<path>[^"]*)"[^\]]*\))?\]""")]
    private static partial Regex ControllerPart();

    [GeneratedRegex("""const string Path = "([^"]+)""")]
    private static partial Regex PathOf();

    [GeneratedRegex(@"\[Http[A-Z]")]
    private static partial Regex HttpAttribute();

    [GeneratedRegex(@"\bclass \w+Hub\b")]
    private static partial Regex HubClass();

    [GeneratedRegex(@"public async Task(?:<\w+>)? (?!On)(\w+)\(")]
    private static partial Regex HubMethod();

    [GeneratedRegex(@"\bMap(?:Get|Post|Put|Delete|Patch|Methods|Group|Hub<\w+>)\([\w.]+")]
    private static partial Regex Mapped();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex Hole();
}
