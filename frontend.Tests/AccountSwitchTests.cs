using System.Net;
using Bunit;
using Bunit.TestDoubles;
using frontend.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>
/// Two accounts with "Remember me" in one browser (D90): the tab of the old account goes over to the new one and says
/// so, and nothing that was started as the old account is sent as the new one.
/// </summary>
public class AccountSwitchTests
{
    private const string One = "one@uni.example", Two = "two@uni.example";
    private readonly StrictBackend backend = new();
    private readonly Browser browser = new();
    private readonly FrontendServer server;

    public AccountSwitchTests() => server = new FrontendServer(backend);

    private int Refreshes => backend.Calls("api/auth/refresh");
    private void AccessTokenRunsOut() => backend.Time.Advance(TimeSpan.FromMinutes(15));

    private Task<Tab> TabOfOneAsync() => Tab.SignedInAsync(server, browser, One, remember: true);

    /// <summary>The second account signs in in another tab. That tab opens as the first one, which signs out there.</summary>
    private async Task<Tab> TwoSignsInAsync(Tab beside, bool signOutFirst = true)
    {
        var tab = await Tab.OpenAsync(server, browser, beside.Storage.NewTab());
        if (signOutFirst)
            await tab.Api.SignOutAsync();
        await tab.SignInAsync(Two, remember: true);
        return tab;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // both tabs were already at the sign-in page
    public async Task What_the_old_account_started_is_cancelled_and_never_sent_as_the_new_one(bool signOutFirst)
    {
        var old = await TabOfOneAsync();
        var other = await TwoSignsInAsync(old, signOutFirst);
        AccessTokenRunsOut();
        var refreshes = Refreshes;

        Assert.Equal(ApiTitles.OtherAccount, await old.ActAsync());
        Assert.Equal(ApiTitles.OtherAccount, await old.ActAsync()); // a page may go on with its next step
        Assert.Null(await old.WhoAmIAsync());

        Assert.Empty(backend.Done);
        Assert.Equal(refreshes, Refreshes); // the new account's token was not used either
        Assert.True(old.Session.IsReplaced);
        Assert.False(old.SentToSignIn);
        Assert.Null(await other.ActAsync());
        Assert.Equal([Two], backend.Done);
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task The_page_opens_again_as_the_new_account_and_knows_that_an_action_was_cancelled()
    {
        var old = await TabOfOneAsync();
        await TwoSignsInAsync(old);
        AccessTokenRunsOut();
        await old.ActAsync();

        var page = await old.ReloadAsync();
        Assert.Equal((Two, true), (page.Session.Account!.Email, page.Switched));
        Assert.Equal(new TabAccount(One, Cancelled: true), page.Session.Before);

        page = await page.ReloadAsync(); // it moves once; the notice stays until the user closes it
        Assert.False(page.Switched);
        Assert.Equal(new TabAccount(One, Cancelled: true), page.Session.Before);

        await page.Session.CloseNoticeAsync();
        Assert.Null(page.Session.Before);
        page = await page.ReloadAsync();
        Assert.Null(page.Session.Before);
        Assert.Equal(Two, await page.WhoAmIAsync());
    }

    [Fact]
    public async Task Reading_something_is_not_a_cancelled_action()
    {
        var old = await TabOfOneAsync();
        await TwoSignsInAsync(old);
        AccessTokenRunsOut();

        Assert.Null(await old.WhoAmIAsync());

        Assert.True(old.Session.IsReplaced);
        Assert.Equal(new TabAccount(One), (await old.ReloadAsync()).Session.Before);
    }

    [Fact]
    public async Task The_browser_tells_the_old_tab_at_once()
    {
        var old = await TabOfOneAsync();
        await TwoSignsInAsync(old); // the old tab's access token still works

        await old.Session.CheckRememberedAsync();

        Assert.True(old.Session.IsReplaced);
        Assert.Equal(ApiTitles.OtherAccount, await old.ActAsync());
        Assert.Empty(backend.Done);
    }

    [Fact]
    public async Task Until_the_old_tab_hears_of_it_its_actions_are_still_its_own_accounts()
    {
        var old = await TabOfOneAsync();
        await TwoSignsInAsync(old);

        Assert.Null(await old.ActAsync());

        Assert.Equal([One], backend.Done);
    }

    [Fact]
    public async Task A_tab_that_was_asleep_says_so_when_it_opens_again()
    {
        var old = (await TabOfOneAsync()).Sleep();
        await TwoSignsInAsync(old);

        var awake = await old.ReloadAsync();

        Assert.True(awake.Switched);
        Assert.Equal((Two, new TabAccount(One)), (awake.Session.Account!.Email, awake.Session.Before));
    }

    [Fact]
    public async Task News_about_the_same_account_changes_nothing()
    {
        var tab = await TabOfOneAsync();
        var other = await Tab.OpenAsync(server, browser, tab.Storage.NewTab()); // renews
        await tab.Session.CheckRememberedAsync();
        await other.SignInAsync(One.ToUpperInvariant(), remember: true);
        await tab.Session.CheckRememberedAsync();
        AccessTokenRunsOut();
        Assert.Null(await tab.ActAsync());

        await other.Api.SignOutAsync(); // nothing is remembered any more
        await tab.Session.CheckRememberedAsync();

        Assert.False(tab.Session.IsReplaced);
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task A_tab_without_remember_me_keeps_its_account()
    {
        var own = await Tab.SignedInAsync(server, browser, One);
        var other = await Tab.OpenAsync(server, browser, own.Storage.NewTab());
        await other.SignInAsync(Two, remember: true);

        await own.Session.CheckRememberedAsync();
        AccessTokenRunsOut();
        Assert.Null(await own.ActAsync());
        var again = await own.ReloadAsync();

        Assert.Equal([One], backend.Done);
        Assert.False(own.Session.IsReplaced || again.Switched);
        Assert.Equal(One, await again.WhoAmIAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Signing_out_in_the_old_tab_leaves_the_new_account_signed_in(bool accessTokenRanOut)
    {
        var old = await TabOfOneAsync();
        var token = old.RefreshToken!;
        var other = await TwoSignsInAsync(old, signOutFirst: false);
        if (accessTokenRanOut)
            AccessTokenRunsOut();

        await old.Api.SignOutAsync();

        Assert.Contains(token, backend.Api.Seen.Single(s => s.Path == "api/auth/logout").Body); // its own token
        Assert.True(old.Session.IsReplaced);
        Assert.Equal(Two, await other.WhoAmIAsync());
        Assert.Equal(Two, await (await other.ReloadAsync()).WhoAmIAsync());
        Assert.Equal(new TabAccount(One), (await old.ReloadAsync()).Session.Before); // nothing was cancelled
    }

    [Fact]
    public async Task A_password_change_in_the_old_tab_is_cancelled_too()
    {
        var old = await TabOfOneAsync();
        await TwoSignsInAsync(old);
        AccessTokenRunsOut();

        var changed = await old.Api.ChangePasswordAsync("old password", "new password");

        Assert.Equal(ApiTitles.OtherAccount, changed.Error!.Title);
        Assert.Equal(0, backend.Calls("api/auth/password"));
        Assert.True((await old.ReloadAsync()).Session.Before!.Cancelled);
    }

    [Fact]
    public async Task A_password_change_that_the_old_account_still_made_leaves_the_new_one_alone()
    {
        var old = await TabOfOneAsync();
        var other = await TwoSignsInAsync(old); // the old tab's access token still works

        Assert.True((await old.Api.ChangePasswordAsync("old password", "new password")).Succeeded);

        Assert.True(old.Session.IsReplaced);
        Assert.Equal((Two, Two), (other.Stored!.Email, await (await other.ReloadAsync()).WhoAmIAsync()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_new_account_signs_in_during_a_renewal_of_the_old_one(bool refused)
    {
        var old = await TabOfOneAsync();
        var other = await Tab.OpenAsync(server, browser, old.Storage.NewTab());
        AccessTokenRunsOut();
        backend.DuringRefresh = () =>
        {
            backend.DuringRefresh = () => { };
            other.SignInAsync(Two, remember: true).GetAwaiter().GetResult();
            backend.RefreshFailsWith = refused ? HttpStatusCode.Forbidden : null;
        };

        Assert.Equal(ApiTitles.OtherAccount, await old.ActAsync());
        backend.RefreshFailsWith = null;

        Assert.Empty(backend.Done);
        Assert.True(old.Session.IsReplaced);
        Assert.Equal(Two, other.Stored!.Email); // neither overwritten nor deleted
        Assert.Equal(Two, await (await other.ReloadAsync()).WhoAmIAsync());
    }

    [Fact]
    public async Task A_session_saved_by_an_older_version_is_never_used_as_the_old_account()
    {
        var old = await TabOfOneAsync();
        var other = await TwoSignsInAsync(old);
        await other.Storage.Store.SaveAsync(other.Stored! with { Email = null });
        AccessTokenRunsOut();

        Assert.Equal(ApiTitles.OtherAccount, await old.ActAsync());

        Assert.Empty(backend.Done);
        Assert.True(old.Session.IsReplaced);
        Assert.Equal(Two, other.Stored!.Email); // renewed for the new account, not lost
        Assert.Equal(Two, await other.WhoAmIAsync());
        Assert.Equal(0, backend.Alarms);
    }

    [Fact]
    public async Task Signing_in_to_another_account_in_the_same_tab_is_no_surprise()
    {
        var tab = await TabOfOneAsync();
        await tab.Api.SignOutAsync();
        await tab.SignInAsync(Two, remember: true);

        var page = await tab.ReloadAsync();

        Assert.False(page.Switched);
        Assert.Null(page.Session.Before);
    }

    [Fact]
    public async Task A_replaced_connection_takes_no_new_sign_in()
    {
        var old = await TabOfOneAsync();
        var other = await TwoSignsInAsync(old);
        await old.Session.CheckRememberedAsync();

        await old.SignIn.SignInAsync(One, "password", remember: true); // a page of the old account went on

        Assert.Null(old.RefreshToken);
        Assert.Equal(Two, other.Stored!.Email);
    }

    // ---------- the page (SessionGate.razor) ----------

    [Fact]
    public async Task The_open_page_disappears_and_the_new_accounts_home_page_opens()
    {
        var old = await TabOfOneAsync();
        using var gate = new Gate(Tab.Loading(server, browser, old.Sleep().Storage), "submit/5");
        Assert.Contains("the page", gate.Page.Markup);
        Assert.Empty(gate.Page.FindAll(".account-notice"));
        gate.JSInterop.VerifyInvoke("tb.watchSession");

        await TwoSignsInAsync(old);
        await gate.Page.InvokeAsync(gate.Page.Instance.OnRememberedChanged); // the browser's storage event

        gate.Page.WaitForAssertion(() => Assert.Equal("login", gate.Opened));
        Assert.DoesNotContain("the page", gate.Page.Markup);
    }

    [Fact]
    public async Task A_page_of_the_old_account_does_not_open_as_the_new_one()
    {
        var old = (await TabOfOneAsync()).Sleep();
        await TwoSignsInAsync(old);

        using var gate = new Gate(Tab.Loading(server, browser, old.Storage), "submit/5");

        gate.Page.WaitForAssertion(() => Assert.Equal("login", gate.Opened));
        Assert.DoesNotContain("the page", gate.Page.Markup);
    }

    [Theory]
    [InlineData(LanguageState.English, true, "This tab now uses the account two@uni.example, because another tab signed in with it. Your last action as one@uni.example was cancelled.")]
    [InlineData(LanguageState.English, false, "This tab now uses the account two@uni.example, because another tab signed in with it. Anything you had not sent yet as one@uni.example was cancelled.")]
    [InlineData(LanguageState.Arabic, true, "يستخدم هذا التبويب الآن الحساب two@uni.example، لأن تبويباً آخر سجّل الدخول به. آخر إجراء لك بالحساب one@uni.example أُلغي.")]
    public async Task The_notice_says_so_until_it_is_closed(string language, bool acted, string text)
    {
        var old = await TabOfOneAsync();
        await TwoSignsInAsync(old);
        AccessTokenRunsOut();
        _ = acted ? await old.ActAsync() : await old.WhoAmIAsync();

        using var gate = new Gate(Tab.Loading(server, browser, old.Storage), "login", language);

        gate.Page.WaitForAssertion(() => Assert.Equal(text, string.Join(' ', gate.Page.Find(".account-notice p").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))));
        Assert.Contains("the page", gate.Page.Markup); // the sign-in page, which goes on to the home page
        Assert.Null(gate.Opened);

        gate.Page.Find(".account-notice button").Click();
        Assert.Empty(gate.Page.FindAll(".account-notice"));
        Assert.Null((await old.ReloadAsync()).Session.Before);
    }

    /// <summary>A page load in the browser: SessionGate around a page.</summary>
    private sealed class Gate : BunitContext
    {
        public IRenderedComponent<SessionGate> Page { get; }

        private readonly BunitNavigationManager nav;

        /// <summary>The page that was loaded anew in place of this one. Null: none.</summary>
        public string? Opened => nav.History.First() is { Options: { ForceLoad: true, ReplaceHistoryEntry: true } } last ? last.Uri : null;

        public Gate(Tab tab, string path, string language = LanguageState.Arabic)
        {
            JSInterop.Mode = JSRuntimeMode.Loose;
            JSInterop.Setup<string?>("tb.load", LanguageState.StorageKey).SetResult(language);
            var l = new LanguageState();
            l.OpenPage(translated: true);
            Services.AddSingleton(l).AddSingleton(tab.Session).AddSingleton(tab.SignIn).AddSingleton(new VisitorClock(TimeProvider.System));
            nav = Services.GetRequiredService<BunitNavigationManager>();
            nav.NavigateTo(path);
            Page = Render<SessionGate>(p => p.AddChildContent("<p>the page</p>"));
        }
    }
}
