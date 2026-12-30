using System.Diagnostics;
using System.Net.Http.Json;
using backend.Auth;
using backend.Common;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// Rate limits on login, refresh and registration (D70, D82): failed logins per email and address with a reset on
/// success, a slowdown per email across addresses, registration per address with trusted networks, refresh per
/// address, and bounded counters.
/// </summary>
[Trait("Category", "Limits")] // the slow set, left out of the fast local run (D83)
public class AuthRateLimitTests(ApiFactory api) : ApiTest(api)
{
    /// <summary>A separate API with some limits changed; the others stay high.</summary>
    private WebApplicationFactory<Program> With(params (string Key, string Value)[] settings) =>
        Api.WithWebHostBuilder(b =>
        {
            foreach (var (key, value) in settings)
                b.UseSetting(key, value);
        });

    private static async Task<Answer> PostFrom(HttpClient client, string address, string url, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add(TestClientAddress.Header, address);
        using var response = await client.SendAsync(request);
        var answer = await Read(response);
        if (answer.Code == 429)
        {
            Assert.True(int.Parse(response.Headers.GetValues("Retry-After").Single()) > 0);
            Assert.False(string.IsNullOrEmpty(answer["traceId"].GetString())); // D72
        }
        return answer;
    }

    private static Task<Answer> Login(HttpClient client, string address, string email, string password) =>
        PostFrom(client, address, "/api/auth/login", new { email, password });

    // ---------- login ----------

    [Fact]
    public async Task Failed_logins_are_limited_per_email_and_address_and_a_success_resets_them()
    {
        var rep = await AddRepresentative(await CreateCompany());
        await using var limited = With(("RateLimits:LoginFailuresPerEmailAndIp", "3"));
        using var client = limited.CreateClient();
        const string a = "203.0.113.10", b = "203.0.113.20", c = "203.0.113.30";

        for (var i = 0; i < 3; i++)
            Expect(await Login(client, a, rep.Email, "Wrong-Passw0rd"), 401);
        // That pair waits, even with the right password or another spelling of the email.
        Expect(await Login(client, a, rep.Email, Password), 429, "Too many sign-in attempts for this account. Try again in 15 minutes.");
        Expect(await Login(client, a, " " + rep.Email.ToUpperInvariant(), Password), 429);
        // The owner signs in from another address; other accounts from the same address are not affected.
        Expect(await Login(client, b, rep.Email, Password), 200);
        Expect(await Login(client, a, ApiFactory.AdminEmail, ApiFactory.AdminPassword), 200);

        // A success clears the pair: two failures, a success, then three more failures before the limit.
        Expect(await Login(client, c, rep.Email, "Wrong-Passw0rd"), 401);
        Expect(await Login(client, c, rep.Email, "Wrong-Passw0rd"), 401);
        Expect(await Login(client, c, rep.Email, Password), 200);
        for (var i = 0; i < 3; i++)
            Expect(await Login(client, c, rep.Email, "Wrong-Passw0rd"), 401);
        Expect(await Login(client, c, rep.Email, "Wrong-Passw0rd"), 429);
    }

    [Fact]
    public async Task Successful_and_disabled_logins_do_not_count_as_failures()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var disabled = await AddRepresentative(company);
        Expect(await Post($"/api/admin/accounts/{Uri.EscapeDataString(disabled.Email)}/disable", null, await Admin()), 200);
        await using var limited = With(("RateLimits:LoginFailuresPerEmailAndIp", "2"));
        using var client = limited.CreateClient();

        for (var i = 0; i < 4; i++)
        {
            Expect(await Login(client, "203.0.113.40", rep.Email, Password), 200);
            Expect(await Login(client, "203.0.113.40", disabled.Email, Password), 403, "disabled");
        }
    }

    [Fact]
    public async Task Many_failures_across_addresses_slow_the_account_down_without_blocking_it()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var logs = new CapturedLogs();
        await using var limited = Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimits:LoginFailuresPerEmail", "4");
            b.UseSetting("RateLimits:LoginSlowdownMinMilliseconds", "400");
            b.UseSetting("RateLimits:LoginSlowdownStepMilliseconds", "200");
            b.UseSetting("RateLimits:LoginSlowdownMaxMilliseconds", "700");
            b.ConfigureLogging(l => l.AddProvider(logs));
        });
        using var client = limited.CreateClient();

        async Task<(int Code, long Ms)> Timed(string address, string password)
        {
            var watch = Stopwatch.StartNew();
            var answer = await Login(client, address, rep.Email, password);
            return (answer.Code, watch.ElapsedMilliseconds);
        }

        for (var i = 1; i <= 4; i++)
            Assert.Equal(401, (await Timed($"198.51.100.{i}", "Wrong-Passw0rd")).Code);
        Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("slowed down"));
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains(rep.Email, StringComparison.OrdinalIgnoreCase));

        // Past the cap every attempt waits (400 ms, then +200 ms per further failure, at most 700 ms), but none is refused.
        var wrong = await Timed("198.51.100.5", "Wrong-Passw0rd");
        Assert.Equal(401, wrong.Code);
        Assert.True(wrong.Ms >= 400, $"waited {wrong.Ms} ms");
        var right = await Timed("198.51.100.6", Password);
        Assert.Equal(200, right.Code);
        Assert.True(right.Ms >= 600, $"waited {right.Ms} ms");
        for (var i = 0; i < 3; i++)
            await Timed("198.51.100.7", "Wrong-Passw0rd");
        var capped = await Timed("198.51.100.8", Password);
        Assert.Equal(200, capped.Code);
        Assert.InRange(capped.Ms, 700, 3000);
        Assert.Single(logs.Entries, e => e.Message.Contains("slowed down"));
    }

    [Fact]
    public async Task Login_is_limited_per_address()
    {
        await using var limited = With(("RateLimits:LoginPerIp", "3"));
        using var client = limited.CreateClient();
        var codes = new List<int>();
        for (var i = 0; i < 4; i++)
            codes.Add((await Login(client, "192.0.2.1", $"user{i}@company.test", Password)).Code);
        Assert.Equal([401, 401, 401, 429], codes);
        Expect(await Login(client, "192.0.2.1", ApiFactory.AdminEmail, ApiFactory.AdminPassword),
            429, "Too many sign-in attempts from this network. Try again in a minute.");
        Expect(await Login(client, "192.0.2.2", ApiFactory.AdminEmail, ApiFactory.AdminPassword), 200);
    }

    // ---------- registration and refresh ----------

    [Fact]
    public async Task Registration_is_limited_per_email()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        object Body(string email) => new { email, password = Password, fullName = "Lina Haddad", organizationId = uni, emailProof = ProofOf(email) };
        await using var limited = With(("RateLimits:RegisterPerEmail", "2"));
        using var client = limited.CreateClient();

        var email = $"lina@{domain}";
        Expect(await PostFrom(client, "192.0.2.10", "/api/auth/register", Body(email)), 201);
        Expect(await PostFrom(client, "192.0.2.10", "/api/auth/register", Body(email)), 409);
        Expect(await PostFrom(client, "192.0.2.11", "/api/auth/register", Body(email)), 429,
            "Too many registration attempts for this email. Try again in 15 minutes.");
        Expect(await PostFrom(client, "192.0.2.10", "/api/auth/register", Body($"omar@{domain}")), 201);
    }

    [Fact]
    public async Task Registration_is_limited_per_address_with_a_higher_limit_for_trusted_networks()
    {
        object Body(int i) => new { email = $"student{i}@nowhere.test", password = Password, fullName = "Student", organizationId = 99999, emailProof = ProofOf($"student{i}@nowhere.test") };
        await using var limited = With(
            ("RateLimits:RegisterPerIp", "2"),
            ("RateLimits:TrustedNetworks:0", "10.20.0.0/16"),
            ("RateLimits:TrustedNetworks:1", "2001:db8:5::/48"),
            ("RateLimits:RegisterPerTrustedIp", "4"));
        using var client = limited.CreateClient();

        async Task<int[]> Codes(string address, int count, int offset)
        {
            var codes = new List<int>();
            for (var i = 0; i < count; i++)
                codes.Add((await PostFrom(client, address, "/api/auth/register", Body(offset + i))).Code);
            return [.. codes];
        }

        Assert.Equal(new[] { 400, 400, 429 }, await Codes("192.0.2.30", 3, 0));
        Assert.Equal(new[] { 400, 400, 400, 400, 429 }, await Codes("10.20.7.8", 5, 10));
        Assert.Equal(new[] { 400, 400, 400, 400, 429 }, await Codes("2001:db8:5::12", 5, 20));
        Assert.Equal(new[] { 400, 400, 429 }, await Codes("10.21.0.1", 3, 30));
        Expect(await PostFrom(client, "192.0.2.30", "/api/auth/register", Body(40)), 429, "Too many registrations from this network. Try again in 15 minutes.");
    }

    /// <summary>One connection has 2^64 IPv6 addresses: a new one for every try must not start a new count (D125).</summary>
    [Fact]
    public async Task IPv6_addresses_of_one_network_are_counted_together()
    {
        await using var limited = With(("RateLimits:RegisterPerIp", "2"), ("RateLimits:RegisterPerTrustedIp", "4"),
            ("RateLimits:TrustedNetworks:0", "2001:db8:8::25/128"));
        using var client = limited.CreateClient();
        var number = 0;
        async Task<int> From(string address)
        {
            var email = $"v6-{number++}@nowhere.test";
            return (await PostFrom(client, address, "/api/auth/register",
                new { email, password = Password, fullName = "Student", organizationId = 99999, emailProof = ProofOf(email) })).Code;
        }

        Assert.Equal(400, await From("2001:db8:7::1"));
        Assert.Equal(400, await From("2001:db8:7::ffff:1"));
        Assert.Equal(429, await From("2001:db8:7:0:1234:5678:9abc:def0"));
        Assert.Equal(400, await From("2001:db8:7:1::1")); // another network
        // A trusted network may be a single address.
        for (var i = 0; i < 3; i++)
            Assert.Equal(400, await From("2001:db8:8::25"));
        // IPv4 written as IPv6 stays one address.
        Assert.Equal(400, await From("::ffff:192.0.2.77"));
        Assert.Equal(400, await From("192.0.2.77"));
        Assert.Equal(429, await From("192.0.2.77"));
        Assert.Equal(400, await From("192.0.2.78"));
    }

    [Fact]
    public void A_wrong_trusted_network_stops_the_startup()
    {
        using var wrong = With(("RateLimits:TrustedNetworks:0", "campus-network"));
        var error = Assert.ThrowsAny<Exception>(() => wrong.CreateClient());
        Assert.Contains("is not an IP range", error.ToString());
    }

    [Fact]
    public async Task Refresh_is_limited_per_address()
    {
        await using var limited = With(("RateLimits:RefreshPerIp", "2"));
        using var client = limited.CreateClient();
        for (var i = 0; i < 2; i++)
            Expect(await PostFrom(client, "192.0.2.50", "/api/auth/refresh", new { refreshToken = "not-a-token" }), 401);
        Expect(await PostFrom(client, "192.0.2.50", "/api/auth/refresh", new { refreshToken = "not-a-token" }), 429,
            "Too many session refreshes from this network.");
    }

    // ---------- bounded counters ----------

    [Fact]
    public async Task Many_unique_emails_do_not_grow_the_counters_without_bound()
    {
        // Eight times the bound is enough to show it holds; every login checks a password hash, so more only adds time.
        await using var limited = With(("RateLimits:MaxTrackedKeys", "5"));
        using var client = limited.CreateClient();
        for (var i = 0; i < 40; i++)
            Expect(await Login(client, $"192.0.2.{i % 20 + 1}", $"nobody{i}@company.test", "Wrong-Passw0rd"), 401);
        for (var i = 0; i < 40; i++)
            await PostFrom(client, "192.0.2.99", "/api/auth/register", new { email = $"new{i}@nowhere.test", password = Password, fullName = "N", organizationId = 99999, emailProof = "not-a-proof" });

        // Three stores (per pair, per email, registrations), each at most 5 keys.
        Assert.InRange(limited.Services.GetRequiredService<AuthAttemptLimiter>().TrackedKeys, 1, 15);
    }

    [Fact]
    public void The_counter_store_expires_entries_and_evicts_the_oldest_when_full()
    {
        var clock = new ManualClock();
        var store = new RateLimitCounterStore(TimeSpan.FromMinutes(15), maxEntries: 3, clock);

        Assert.Equal(1, store.Increment("a"));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(2, store.Increment("a"));
        store.Increment("b");
        clock.Advance(TimeSpan.FromMinutes(1));
        store.Increment("c");
        Assert.Equal((2, TimeSpan.FromMinutes(13)), store.Peek("a"));

        // Full: a new key pushes out the oldest ("a").
        store.Increment("d");
        Assert.Equal(3, store.Count);
        Assert.Equal(0, store.Peek("a").Count);
        Assert.Equal(1, store.Peek("d").Count);

        // Windows end: counts restart and expired entries are cleaned up before evicting live ones.
        clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Equal(0, store.Peek("b").Count);
        Assert.Equal(1, store.Increment("b"));
        store.Increment("e");
        Assert.Equal(1, store.Peek("d").Count);
        Assert.True(store.Count <= 3);

        store.Reset("d");
        Assert.Equal(0, store.Peek("d").Count);

        for (var i = 0; i < 10_000; i++)
            store.Increment("key" + i);
        Assert.Equal(3, store.Count);
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }
}
