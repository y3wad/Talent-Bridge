using System.Net;
using frontend.Tests.Infrastructure;
using TalentBridge.Auth;

namespace frontend.Tests;

/// <summary>
/// A closed tab stays signed out when it is opened again (D109). Only without "Remember me": the browser then brings back
/// what the tab had stored, so the server has to end the session.
/// </summary>
public class ClosedTabTests
{
    private const string One = "one@uni.example", Two = "two@uni.example";
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1), Second = TimeSpan.FromSeconds(1);
    private readonly StrictBackend backend = new();
    private readonly Browser browser = new();
    private readonly FrontendServer server;

    public ClosedTabTests() => server = new FrontendServer(backend);

    private int SignOuts => backend.Calls("api/auth/logout");

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the connection ended before the page's message arrived
    public async Task A_minute_after_closing_a_tab_its_sign_in_ends(bool disconnectedFirst)
    {
        var phone = await Tab.SignedInAsync(new FrontendServer(backend), new Browser());
        var tab = await Tab.SignedInAsync(server, browser);
        var token = tab.RefreshToken!;

        tab.Close(disconnectedFirst);
        await server.PassAsync(Minute);

        Assert.Contains(token, backend.Api.Seen.Single(s => s.Path == "api/auth/logout").Body);
        var reopened = await tab.ReopenAsync();
        Assert.False(reopened.Session.IsSignedIn);
        Assert.Null(reopened.Stored);
        Assert.False((await tab.ReopenAsync(new FrontendServer(backend))).Session.IsSignedIn); // also after a restart
        Assert.Equal(One, await phone.WhoAmIAsync()); // the account's other sessions go on
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task Opened_again_within_the_minute_it_goes_on()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        tab.Close();
        await server.PassAsync(Minute - Second);

        var reopened = await tab.ReopenAsync();
        await server.PassAsync(TimeSpan.FromHours(1));

        Assert.Equal(One, await reopened.WhoAmIAsync());
        Assert.Equal(0, SignOuts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the old page's message is slow, and the new page is there already
    public async Task Loading_the_page_again_does_not_sign_out(bool late)
    {
        var tab = await Tab.SignedInAsync(server, browser);
        for (var round = 0; round < 3; round++)
        {
            var old = tab;
            tab = late ? await old.ReopenAsync() : await old.ReloadAsync();
            if (late)
                old.Close();
            await server.PassAsync(Minute * 2);
        }
        Assert.Equal(One, await tab.WhoAmIAsync());
        Assert.Equal(0, SignOuts);
    }

    [Fact]
    public async Task A_copy_of_the_tab_keeps_the_sign_in_until_it_is_closed_too()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();

        tab.Close();
        await server.PassAsync(Minute * 5);
        Assert.Equal(One, await copy.WhoAmIAsync());

        copy.Close();
        await server.PassAsync(Minute);
        Assert.Equal(1, SignOuts);
        Assert.All([await tab.ReopenAsync(), await copy.ReopenAsync()], t => Assert.False(t.Session.IsSignedIn));
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task A_tab_that_sleeps_said_nothing_and_stays_signed_in()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var asleep = (await tab.DuplicateAsync()).Sleep();
        tab.Close();
        await server.PassAsync(TimeSpan.FromHours(7));

        Assert.Equal(One, await (await asleep.ReloadAsync()).WhoAmIAsync());
        Assert.Equal(0, SignOuts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the server was started again in between, so only the browser knows how old the session is
    public async Task Without_a_word_from_the_page_it_ends_after_8_hours(bool restarted)
    {
        var tab = (await Tab.SignedInAsync(server, browser)).Sleep(); // the browser crashed
        var token = tab.Stored!.RefreshToken;
        await server.PassAsync(TimeSpan.FromHours(8) - Second);
        var next = restarted ? new FrontendServer(backend) : server;
        var early = tab.Storage.Copy();
        await next.PassAsync(Second);

        var reopened = await tab.ReopenAsync(next);
        await next.PassAsync(Second);

        Assert.False(reopened.Session.IsSignedIn);
        Assert.Null(reopened.Stored);
        Assert.Contains(token, backend.Api.Seen.Single(s => s.Path == "api/auth/logout").Body);
        Assert.False((await Tab.OpenAsync(new FrontendServer(backend), browser, early)).Session.IsSignedIn);
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task After_a_restart_an_old_copy_does_not_end_the_session_of_a_tab_in_use()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var asleep = (await tab.DuplicateAsync()).Sleep();
        asleep.Storage.Unreachable = true;
        await server.PassAsync(TimeSpan.FromHours(9));
        await tab.WhoAmIAsync(); // renewed: saved just now
        asleep.Storage.Unreachable = false;

        var restarted = new FrontendServer(backend);
        Assert.False((await asleep.ReopenAsync(restarted)).Session.IsSignedIn);
        await restarted.PassAsync(Second);

        Assert.Equal(One, await (await tab.ReloadAsync(restarted)).WhoAmIAsync());
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task An_open_tab_counts_as_used()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        await server.PassAsync(TimeSpan.FromHours(20));
        Assert.Equal(One, await tab.WhoAmIAsync());
        Assert.Equal(0, SignOuts);
    }

    [Fact]
    public async Task With_remember_me_closing_changes_nothing()
    {
        var tab = await Tab.SignedInAsync(server, browser, remember: true);
        tab.Close();
        await server.PassAsync(TimeSpan.FromDays(3));
        Assert.Equal(One, await (await Tab.OpenAsync(server, browser, tab.Storage.NewTab())).WhoAmIAsync());
        Assert.Equal(0, SignOuts);
    }

    [Fact]
    public async Task A_renewal_that_is_on_its_way_is_finished_first_and_its_token_is_revoked()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        backend.Time.Advance(TimeSpan.FromMinutes(15));
        using var sent = new ManualResetEventSlim();
        using var answer = new ManualResetEventSlim();
        backend.DuringRefresh = () => { sent.Set(); Assert.True(answer.Wait(TimeSpan.FromSeconds(10))); };
        var renewal = Task.Run(tab.WhoAmIAsync);
        Assert.True(sent.Wait(TimeSpan.FromSeconds(10)));

        tab.Close();
        await server.PassAsync(Minute);
        Assert.Equal(0, SignOuts);
        answer.Set();
        await renewal;
        await server.PassAsync(TimeSpan.FromSeconds(5));

        Assert.Contains("refresh-token-2", backend.Api.Seen.Single(s => s.Path == "api/auth/logout").Body);
        Assert.Equal(0, backend.Alarms);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(null)] // not reachable
    public async Task While_the_API_cannot_do_it_the_tab_stays_out_and_the_token_is_revoked_later(HttpStatusCode? status)
    {
        var (first, second) = (await Tab.SignedInAsync(server, browser), await Tab.SignedInAsync(server, browser, Two));
        if (status is { } refused)
            backend.Api.On("api/auth/logout", _ => FakeApi.Problem(refused, "Not now."));
        else
            backend.Api.Unreachable = true;
        first.Close();
        second.Close();
        await server.PassAsync(Minute);
        Assert.False((await first.ReopenAsync()).Session.IsSignedIn);

        backend.Api.Unreachable = false;
        var revoked = new List<string>();
        backend.Api.On("api/auth/logout", r => { revoked.Add(r.Body); return new HttpResponseMessage(HttpStatusCode.NoContent); });
        await server.PassAsync(TimeSpan.FromSeconds(5));
        await server.PassAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(2, revoked.Count);
        Assert.Contains(revoked, body => body.Contains("refresh-token-1"));
        Assert.Contains(revoked, body => body.Contains("refresh-token-2"));
    }

    [Fact]
    public async Task Another_browser_or_a_wrong_key_closes_nothing()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        server.Sessions.Close(tab.Session.PageKey, new Browser().Cookie);
        server.Sessions.Close(tab.Session.PageKey, browser: null);
        server.Sessions.Close(BrowserKey.NewKey(), browser.Cookie);
        server.Sessions.Close("", browser.Cookie);
        tab.Sleep();
        await server.PassAsync(Minute * 5);
        Assert.Equal(One, await (await tab.ReopenAsync()).WhoAmIAsync());
    }

    [Fact]
    public async Task Another_sign_in_in_the_only_tab_ends_the_one_before()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        await tab.SignInAsync(Two);
        await server.PassAsync(Minute);
        Assert.Contains("refresh-token-1", backend.Api.Seen.Single(s => s.Path == "api/auth/logout").Body);
        Assert.Equal(Two, await tab.WhoAmIAsync());
    }

    [Fact]
    public async Task After_signing_out_nothing_is_left_to_end()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        await tab.Api.SignOutAsync();
        tab.Close();
        await server.PassAsync(TimeSpan.FromHours(9));
        Assert.Equal(1, SignOuts);
    }

    [Fact]
    public void It_takes_a_minute_after_closing_and_8_hours_without_a_word() =>
        Assert.Equal((Minute, TimeSpan.FromHours(8)), (new TabSessionOptions().EndAfterClosing, new TabSessionOptions().EndWhenUnused));

    [Fact]
    public async Task Neither_the_page_keys_nor_the_tokens_are_logged()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        tab.Close();
        await server.PassAsync(Minute);
        Assert.Contains("ended: their tabs were closed", server.Logs.All);
        Assert.All([tab.Session.PageKey, .. backend.Issued], secret => Assert.DoesNotContain(secret, server.Logs.All));
        Assert.DoesNotContain("No client address", server.Logs.All);
    }
}
