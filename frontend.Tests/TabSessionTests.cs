using System.Net;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TalentBridge.Auth;
using TalentBridge.Startup;

namespace frontend.Tests;

/// <summary>
/// Duplicated tabs without "Remember me" (D97): the copies share one session on the frontend's server, so they never
/// use a refresh token twice. The backend here counts every second use as an alarm that ends the account's sessions.
/// </summary>
public class TabSessionTests
{
    private const string One = "one@uni.example", Two = "two@uni.example";
    private readonly StrictBackend backend = new();
    private readonly Browser browser = new();
    private readonly FrontendServer server;

    public TabSessionTests() => server = new FrontendServer(backend);

    private int Refreshes => backend.Calls("api/auth/refresh");
    private void AccessTokenRunsOut() => backend.Time.Advance(TimeSpan.FromMinutes(15));

    [Fact]
    public async Task Renewing_in_one_tab_updates_the_other()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();

        for (var round = 1; round <= 10; round++)
        {
            AccessTokenRunsOut();
            var (first, second) = round % 2 == 0 ? (tab, copy) : (copy, tab);
            Assert.Equal(One, await first.WhoAmIAsync());
            Assert.Equal(first.RefreshToken, second.RefreshToken);
            Assert.Equal(first.RefreshToken, second.Stored!.RefreshToken); // also in the other tab's own storage
            Assert.Equal(first.RefreshToken, first.Stored!.RefreshToken);
            Assert.Equal(One, await second.WhoAmIAsync());
            Assert.Equal(round, Refreshes);
        }
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task Opening_a_copy_calls_no_refresh_while_the_access_token_is_fresh()
    {
        var tab = await Tab.SignedInAsync(server, browser);

        var copy = await tab.DuplicateAsync();
        var reloaded = await tab.ReloadAsync();

        Assert.All([copy, reloaded], t => Assert.True(t.Session.IsSignedIn));
        Assert.Equal(0, Refreshes);
    }

    [Fact]
    public async Task Two_tabs_at_once_make_one_call()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        AccessTokenRunsOut();
        using var sent = new ManualResetEventSlim();
        using var answer = new ManualResetEventSlim();
        backend.DuringRefresh = () => { sent.Set(); Assert.True(answer.Wait(TimeSpan.FromSeconds(10))); };

        var first = Task.Run(tab.WhoAmIAsync);
        Assert.True(sent.Wait(TimeSpan.FromSeconds(10)));
        var second = Task.Run(copy.WhoAmIAsync); // while the first one's renewal is on the way
        await Task.Delay(100);
        Assert.False(second.IsCompleted);
        answer.Set();

        Assert.All(await Task.WhenAll(first, second), who => Assert.Equal(One, who));
        Assert.Equal(1, Refreshes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // its access token has run out too, so it renews, with the newest token
    public async Task A_tab_that_slept_takes_the_newest_pair(bool alsoRanOut)
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = (await tab.DuplicateAsync()).Sleep();
        var old = copy.Stored!.RefreshToken;
        foreach (var _ in Enumerable.Range(0, 3))
        {
            AccessTokenRunsOut();
            await tab.WhoAmIAsync();
        }
        Assert.Equal(old, copy.Stored!.RefreshToken);
        if (alsoRanOut)
            AccessTokenRunsOut();

        var awake = await copy.ReloadAsync();

        Assert.Equal(One, await awake.WhoAmIAsync());
        Assert.Equal(tab.RefreshToken, awake.RefreshToken);
        Assert.Equal(tab.RefreshToken, awake.Stored!.RefreshToken);
        Assert.Equal(One, await tab.WhoAmIAsync());
        Assert.Equal((alsoRanOut ? 4 : 3, 0), (Refreshes, backend.Alarms));
    }

    [Fact]
    public async Task A_tab_whose_browser_does_not_answer_does_not_hold_up_the_others()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        copy.Storage.Unreachable = true;
        AccessTokenRunsOut();

        Assert.Equal(One, await tab.WhoAmIAsync());
        copy.Storage.Unreachable = false;

        var awake = await copy.ReloadAsync();
        Assert.Equal(tab.RefreshToken, awake.Stored!.RefreshToken);
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task A_tab_closed_during_its_renewal_still_leaves_the_new_pair_to_the_others()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        AccessTokenRunsOut();
        backend.DuringRefresh = () => tab.Sleep();

        await tab.WhoAmIAsync();
        backend.DuringRefresh = () => { };

        Assert.Equal(One, await copy.WhoAmIAsync());
        AccessTokenRunsOut();
        Assert.Equal(One, await copy.WhoAmIAsync());
        Assert.Equal((2, 0), (Refreshes, backend.Alarms));
    }

    [Fact]
    public async Task With_another_cookie_the_newer_token_is_never_handed_out_and_the_alarm_still_works()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var stolen = tab.Storage.Copy();
        var old = tab.RefreshToken!;
        AccessTokenRunsOut();
        await tab.WhoAmIAsync(); // the owner renews: the copy is old now

        var thief = await Tab.OpenAsync(server, new Browser(), stolen);

        Assert.False(thief.Session.IsSignedIn);
        Assert.Contains(old, backend.Api.Seen.Last(s => s.Path == "api/auth/refresh").Body); // it used its own token
        Assert.Equal(1, backend.Alarms);
        AccessTokenRunsOut();
        Assert.Null(await tab.WhoAmIAsync()); // every session of the account ended, as D29 wants
        Assert.True(tab.SentToSignIn);
    }

    [Fact]
    public async Task With_another_cookie_a_copy_that_renews_first_sets_off_the_alarm_when_the_owner_renews()
    {
        var tab = await Tab.SignedInAsync(server, browser);

        var thief = await tab.DuplicateAsync(inBrowser: new Browser());

        Assert.True(thief.Session.IsSignedIn);
        Assert.NotEqual(tab.Stored!.SessionId, thief.Stored!.SessionId); // it goes on alone
        Assert.NotEqual(tab.RefreshToken, thief.RefreshToken);
        AccessTokenRunsOut();
        Assert.Null(await tab.WhoAmIAsync());
        Assert.Equal(1, backend.Alarms);
        Assert.Null(await thief.WhoAmIAsync());
    }

    [Fact]
    public async Task Without_a_cookie_nothing_is_shared()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var session = server.Sessions.Open(new NoTab(), browser: null, tab.Stored!);
        Assert.Null(session.Tokens!.AccessToken);
        Assert.NotEqual(tab.Stored!.SessionId, session.Id);
    }

    [Fact]
    public async Task Signing_out_ends_every_tab_of_the_session_and_revokes_the_newest_token()
    {
        var phone = await Tab.SignedInAsync(new FrontendServer(backend), new Browser());
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        var asleep = (await tab.DuplicateAsync()).Sleep();
        AccessTokenRunsOut();
        await copy.WhoAmIAsync();
        var newest = copy.RefreshToken!;

        await tab.Api.SignOutAsync();

        Assert.Contains(newest, backend.Api.Seen.Last(s => s.Path == "api/auth/logout").Body);
        Assert.All([tab, copy], t => { Assert.False(t.Session.IsSignedIn); Assert.Null(t.Stored); });
        Assert.Equal((false, true), (tab.SentToSignIn, copy.SentToSignIn));
        Assert.Null(await copy.WhoAmIAsync());

        // The one that slept has an older token. It is told, and does not send that token to the API: the alarm would
        // end the phone's session too.
        var calls = Refreshes;
        var awake = await asleep.ReloadAsync();
        Assert.False(awake.Session.IsSignedIn);
        Assert.Null(awake.Stored);
        Assert.Equal((calls, 0), (Refreshes, backend.Alarms));
        Assert.Equal(One, await phone.WhoAmIAsync());
    }

    [Fact]
    public async Task Signing_out_waits_for_a_renewal_in_progress()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        AccessTokenRunsOut();
        using var sent = new ManualResetEventSlim();
        using var answer = new ManualResetEventSlim();
        backend.DuringRefresh = () => { sent.Set(); Assert.True(answer.Wait(TimeSpan.FromSeconds(10))); };
        var renewal = Task.Run(copy.WhoAmIAsync);
        Assert.True(sent.Wait(TimeSpan.FromSeconds(10)));

        var signOut = Task.Run(() => tab.Api.SignOutAsync());
        await Task.Delay(100);
        Assert.Equal(0, backend.Calls("api/auth/logout"));
        answer.Set();
        await Task.WhenAll(renewal, signOut);

        Assert.Contains("refresh-token-2", backend.Api.Seen.Single(s => s.Path == "api/auth/logout").Body);
        Assert.All([tab, copy], t => { Assert.False(t.Session.IsSignedIn); Assert.Null(t.Stored); });
    }

    [Fact]
    public async Task A_refused_token_ends_every_tab_of_the_session()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        AccessTokenRunsOut();
        backend.RefreshFailsWith = HttpStatusCode.Forbidden; // the account was disabled

        Assert.Null(await copy.WhoAmIAsync());

        Assert.All([tab, copy], t => { Assert.True(t.SentToSignIn); Assert.Null(t.Stored); Assert.False(t.Session.IsSignedIn); });
        Assert.Null(await tab.WhoAmIAsync());
        Assert.Equal(1, Refreshes);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task A_refresh_that_fails_for_another_reason_keeps_every_tab(HttpStatusCode status)
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        AccessTokenRunsOut();
        backend.RefreshFailsWith = status;
        await tab.WhoAmIAsync();
        backend.RefreshFailsWith = null;

        Assert.All([tab, copy], t => Assert.True(t.Session.IsSignedIn));
        Assert.Equal(One, await copy.WhoAmIAsync());
    }

    [Fact]
    public async Task Another_account_in_the_copy_gets_its_own_session()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        var before = copy.Stored!.SessionId;

        await copy.SignInAsync(Two);

        Assert.NotEqual(before, copy.Stored!.SessionId);
        Assert.Equal(before, tab.Stored!.SessionId);
        Assert.False(tab.SentToSignIn);
        foreach (var _ in Enumerable.Range(0, 2))
        {
            AccessTokenRunsOut();
            Assert.Equal((One, Two), (await tab.WhoAmIAsync(), await copy.WhoAmIAsync()));
        }
        await copy.Api.SignOutAsync();
        Assert.Equal(One, await tab.WhoAmIAsync());
        Assert.Equal(One, await (await tab.ReloadAsync()).WhoAmIAsync());
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task A_password_change_gives_the_new_pair_to_the_other_tabs()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        AccessTokenRunsOut(); // so the change renews first

        var changed = await tab.Api.ChangePasswordAsync("old password", "new password");

        Assert.True(changed.Succeeded);
        Assert.Equal(tab.RefreshToken, copy.RefreshToken);
        Assert.Equal(tab.RefreshToken, copy.Stored!.RefreshToken);
        AccessTokenRunsOut();
        Assert.Equal((One, One), (await copy.WhoAmIAsync(), await tab.WhoAmIAsync()));
        Assert.Equal((2, 0), (Refreshes, backend.Alarms));
    }

    [Fact]
    public async Task A_refused_password_change_changes_nothing()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var before = tab.RefreshToken;
        backend.Api.On("api/auth/password", _ => FakeApi.Problem(HttpStatusCode.BadRequest, "The current password is wrong."));

        var changed = await tab.Api.ChangePasswordAsync("wrong", "new password");

        Assert.Equal((400, "The current password is wrong."), (changed.Error!.Status, changed.Error.Title));
        Assert.Equal(before, tab.RefreshToken);
        Assert.Equal(One, await tab.WhoAmIAsync());
    }

    [Fact]
    public async Task When_the_list_is_full_the_oldest_session_with_no_open_tab_goes_first()
    {
        var small = new FrontendServer(backend, maxTabSessions: 3);
        var open = await Tab.SignedInAsync(small, browser, "open@uni.example");
        var closedFirst = (await Tab.SignedInAsync(small, browser, "first@uni.example")).Sleep();
        var closedSecond = (await Tab.SignedInAsync(small, browser, "second@uni.example")).Sleep();

        await Tab.SignedInAsync(small, browser, "new@uni.example");

        Assert.Equal(3, small.Sessions.Count);
        var refreshes = Refreshes;
        Assert.True((await closedSecond.ReloadAsync()).Session.IsSignedIn);
        Assert.True((await open.ReloadAsync()).Session.IsSignedIn);
        Assert.Equal(refreshes, Refreshes);     // both were still in the list
        Assert.True((await closedFirst.ReloadAsync()).Session.IsSignedIn);
        Assert.Equal(refreshes + 1, Refreshes); // this one was not: it renewed with its own token
        Assert.Equal((3, 0), (small.Sessions.Count, backend.Alarms));
    }

    [Fact]
    public async Task Open_tabs_pushed_out_of_a_full_list_find_each_other_again()
    {
        var small = new FrontendServer(backend, maxTabSessions: 1);
        var tab = await Tab.SignedInAsync(small, browser);
        var copy = await tab.DuplicateAsync();
        var other = await Tab.SignedInAsync(small, browser, Two); // no closed tab to push out
        Assert.Equal(1, small.Sessions.Count);

        copy = await copy.ReloadAsync(); // starts the session again
        AccessTokenRunsOut();
        foreach (var _ in Enumerable.Range(0, 2))
        {
            Assert.Equal((One, One), (await tab.WhoAmIAsync(), await copy.WhoAmIAsync()));
            Assert.Equal(tab.RefreshToken, copy.RefreshToken);
            Assert.Equal(Two, await other.WhoAmIAsync());
            AccessTokenRunsOut();
        }
        Assert.Equal((1, 0), (small.Sessions.Count, backend.Alarms));
    }

    [Fact]
    public async Task A_session_leaves_the_list_when_its_refresh_token_expires()
    {
        (await Tab.SignedInAsync(server, browser)).Sleep();
        var signedOut = await Tab.SignedInAsync(server, browser);
        await signedOut.Api.SignOutAsync();
        Assert.Equal(2, server.Sessions.Count);

        backend.Time.Advance(TimeSpan.FromDays(15));
        await Tab.SignedInAsync(server, browser, Two);

        Assert.Equal(1, server.Sessions.Count);
    }

    [Fact]
    public async Task Opening_stolen_copies_again_and_again_does_not_fill_the_list()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        backend.RefreshFailsWith = HttpStatusCode.TooManyRequests;
        foreach (var _ in Enumerable.Range(0, 20))
            await tab.DuplicateAsync(inBrowser: new Browser());
        Assert.Equal(1, server.Sessions.Count);
    }

    [Fact]
    public async Task After_a_restart_of_the_frontend_the_tabs_share_one_session_again()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = await tab.DuplicateAsync();
        AccessTokenRunsOut();
        await tab.WhoAmIAsync();

        var restarted = new FrontendServer(backend);
        var (tab2, copy2) = (await tab.ReloadAsync(restarted), await copy.ReloadAsync(restarted));
        AccessTokenRunsOut();

        Assert.Equal((One, One), (await copy2.WhoAmIAsync(), await tab2.WhoAmIAsync()));
        Assert.Equal(tab2.RefreshToken, copy2.RefreshToken);
        Assert.Equal(0, backend.Alarms);
    }

    /// <summary>The known limitation of D97.</summary>
    [Fact]
    public async Task A_tab_that_slept_through_a_renewal_and_then_a_restart_must_sign_in_again()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var copy = (await tab.DuplicateAsync()).Sleep();
        AccessTokenRunsOut();
        await tab.WhoAmIAsync();

        var awake = await copy.ReloadAsync(new FrontendServer(backend));

        Assert.False(awake.Session.IsSignedIn);
        Assert.Equal(1, backend.Alarms);
    }

    [Fact]
    public async Task Remember_me_stays_outside_the_list_and_keeps_only_the_token_and_the_email()
    {
        var tab = await Tab.SignedInAsync(server, browser, remember: true);

        Assert.Equal(new StoredSession(tab.RefreshToken!, Remember: true, Email: One), tab.Stored);
        Assert.Equal(0, server.Sessions.Count);
        Assert.Equal(One, await (await Tab.OpenAsync(server, browser, tab.Storage.NewTab())).WhoAmIAsync());
    }

    [Fact]
    public async Task A_tab_with_its_own_session_leaves_a_remembered_one_alone()
    {
        var own = await Tab.SignedInAsync(server, browser);
        var remembered = await Tab.OpenAsync(server, browser, own.Storage.NewTab());
        await remembered.SignInAsync(Two, remember: true);

        AccessTokenRunsOut();
        Assert.Equal(One, await own.WhoAmIAsync());
        Assert.Equal(One, await (await own.ReloadAsync()).WhoAmIAsync());
        Assert.Equal(Two, await (await remembered.ReloadAsync()).WhoAmIAsync());
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task Closing_the_tab_ends_the_sign_in()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        tab.Sleep();
        Assert.False((await Tab.OpenAsync(server, browser, tab.Storage.NewTab())).Session.IsSignedIn);
    }

    [Fact]
    public async Task Tokens_session_ids_and_the_cookie_are_never_logged()
    {
        var tab = await Tab.SignedInAsync(server, browser);
        var secrets = new List<string> { browser.Cookie, tab.Stored!.SessionId! };
        var copy = await tab.DuplicateAsync();
        copy.Storage.Unreachable = true; // logged: the tab could not be told
        AccessTokenRunsOut();
        await tab.WhoAmIAsync();
        copy.Storage.Unreachable = false;
        await tab.DuplicateAsync(inBrowser: new Browser());
        backend.RefreshFailsWith = HttpStatusCode.Unauthorized; // logged: the refresh token was refused
        AccessTokenRunsOut();
        await tab.WhoAmIAsync();

        secrets.AddRange(backend.Issued);
        Assert.Contains("could not be told", server.Logs.All);
        Assert.Contains("was refused", server.Logs.All);
        Assert.All(secrets, s => Assert.DoesNotContain(s, server.Logs.All));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_browser_gets_a_random_cookie_that_scripts_cannot_read(bool secure)
    {
        var context = new DefaultHttpContext();

        var key = BrowserKey.ReadOrCreate(context, secure);

        var cookie = context.Response.Headers.SetCookie.ToString().ToLowerInvariant();
        Assert.Equal(43, key.Length);
        Assert.StartsWith($"{BrowserKey.CookieName}={key}".ToLowerInvariant(), cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Equal(secure, cookie.Contains("secure"));
        Assert.DoesNotContain("expires", cookie); // it ends with the browser
        Assert.NotEqual(key, BrowserKey.ReadOrCreate(new DefaultHttpContext(), secure));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("chosen-by-hand", false)]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA;", false)]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", true)]
    public void A_valid_cookie_is_kept_and_anything_else_is_replaced(string? sent, bool kept)
    {
        var context = new DefaultHttpContext();
        if (sent is not null)
            context.Request.Headers.Cookie = $"{BrowserKey.CookieName}={sent}";

        var key = BrowserKey.ReadOrCreate(context, secure: true);

        Assert.Equal(kept, key == sent);
        Assert.Equal(kept, context.Response.Headers.SetCookie.Count == 0);
    }

    [Fact]
    public void The_maximum_is_a_setting_and_must_be_positive()
    {
        static IConfiguration With(string? value) => new ConfigurationBuilder()
            .AddInMemoryCollection(value is null ? [] : new Dictionary<string, string?> { ["Sessions:MaxTabSessions"] = value }).Build();

        Assert.Equal(10_000, new TabSessionOptions().MaxTabSessions);
        new ServiceCollection().AddTabSessionsFromConfiguration(With(null)).AddTabSessionsFromConfiguration(With("1"));
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddTabSessionsFromConfiguration(With("0")));
        Assert.Contains("Sessions__MaxTabSessions", error.Message);
    }

    private sealed class NoTab : IOpenTab
    {
        public string PageKey => "none";
        public void TokensChanged() { }
        public void Ended(TabSession session) { }
    }
}
