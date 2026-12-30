using System.Net;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;

namespace frontend.Tests;

/// <summary>
/// The API client (D88, D90, D91): the user's address and the API's host name on every request, the access token,
/// automatic refresh, sign-out when the refresh token is refused, and errors read from ProblemDetails.
/// </summary>
public class ApiClientTests
{
    private const string MeJson = """{"email":"s@uni.example","role":"Student","name":"Student One","organizationId":1,"profileSetupCompleted":true}""";

    [Fact]
    public async Task Every_request_carries_the_users_address_and_the_public_host_including_sign_in_and_refresh()
    {
        var rig = new ClientRig(userAddress: "203.0.113.7");
        var t = rig.Time.Now.AddMinutes(15);
        rig.Api.On("api/auth/login", _ => FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens("a1", "r1", t)))
               .On("api/auth/refresh", _ => FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens("a2", "r2", rig.Time.Now.AddMinutes(15))))
               .On("api/auth/me", _ => FakeApi.Json(HttpStatusCode.OK, MeJson))
               .On("api/auth/logout", _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await rig.Client.SendRawAsync(HttpMethod.Post, "api/auth/login", new { email = "s@uni.example", password = "x" }, ApiAuth.None);
        await rig.SignInAsync(expiresIn: TimeSpan.FromSeconds(10)); // about to run out: the next call refreshes first
        await rig.Client.GetAsync<MeResponse>("api/auth/me");
        await rig.Client.SignOutAsync();

        Assert.Equal(["api/auth/login", "api/auth/refresh", "api/auth/me", "api/auth/logout"], rig.Api.Seen.Select(s => s.Path));
        Assert.All(rig.Api.Seen, s =>
        {
            Assert.Equal("203.0.113.7", s.ForwardedFor);
            Assert.Equal("api.talentbridge.example", s.Host);
        });
    }

    [Fact]
    public async Task The_address_cannot_change_once_set()
    {
        var rig = new ClientRig(userAddress: "203.0.113.7");
        rig.Address.Set("198.51.100.9"); // a later attempt is ignored
        rig.Api.On("api/universities", _ => FakeApi.Json(HttpStatusCode.OK, "[]"));

        await rig.Client.GetAsync<List<object>>("api/universities", ApiAuth.None);

        Assert.Equal("203.0.113.7", rig.Api.Seen.Single().ForwardedFor);
    }

    [Fact]
    public async Task An_ipv4_address_seen_as_ipv6_is_forwarded_as_ipv4()
    {
        var rig = new ClientRig(userAddress: "::ffff:203.0.113.7");
        rig.Api.On("api/universities", _ => FakeApi.Json(HttpStatusCode.OK, "[]"));

        await rig.Client.GetAsync<List<object>>("api/universities", ApiAuth.None);

        Assert.Equal("203.0.113.7", rig.Api.Seen.Single().ForwardedFor);
    }

    [Fact]
    public async Task Without_a_known_address_no_header_is_invented()
    {
        var rig = new ClientRig(userAddress: null);
        rig.Api.On("api/universities", _ => FakeApi.Json(HttpStatusCode.OK, "[]"));

        await rig.Client.GetAsync<List<object>>("api/universities", ApiAuth.None);

        Assert.Null(rig.Api.Seen.Single().ForwardedFor);
    }

    [Fact]
    public async Task A_fresh_access_token_is_sent_without_refreshing()
    {
        var rig = new ClientRig();
        await rig.SignInAsync(access: "access-1");
        rig.Api.On("api/auth/me", _ => FakeApi.Json(HttpStatusCode.OK, MeJson));

        var me = await rig.Client.GetAsync<MeResponse>("api/auth/me");

        Assert.True(me.Succeeded);
        Assert.Equal("Student One", me.Value!.Name);
        Assert.Equal("access-1", rig.Api.Seen.Single().Bearer);
    }

    [Fact]
    public async Task A_refused_access_token_is_renewed_once_and_the_call_repeated()
    {
        var rig = new ClientRig();
        await rig.SignInAsync(access: "old", refresh: "refresh-1");
        rig.Api.On("api/auth/me", s => s.Bearer == "new"
                    ? FakeApi.Json(HttpStatusCode.OK, MeJson)
                    : new HttpResponseMessage(HttpStatusCode.Unauthorized))
               .On("api/auth/refresh", s => FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens("new", "refresh-2", rig.Time.Now.AddMinutes(15))));

        var me = await rig.Client.GetAsync<MeResponse>("api/auth/me");

        Assert.True(me.Succeeded);
        Assert.Equal(["api/auth/me", "api/auth/refresh", "api/auth/me"], rig.Api.Seen.Select(s => s.Path));
        Assert.Contains("refresh-1", rig.Api.Seen[1].Body);
        Assert.Equal("refresh-2", rig.Store.Stored!.RefreshToken); // the new refresh token is kept in the browser
        Assert.True(rig.Store.Stored.Remember);
    }

    [Fact]
    public async Task A_refused_refresh_token_ends_the_session_and_says_so()
    {
        var rig = new ClientRig();
        await rig.SignInAsync(expiresIn: TimeSpan.FromSeconds(5));
        var expired = false;
        rig.Session.Expired += () => expired = true;
        rig.Api.On("api/auth/refresh", _ => FakeApi.Problem(HttpStatusCode.Unauthorized, "Invalid email or password."));

        var me = await rig.Client.GetAsync<MeResponse>("api/auth/me");

        Assert.False(me.Succeeded);
        Assert.Equal(401, me.Error!.Status);
        Assert.False(rig.Session.IsSignedIn);
        Assert.Null(rig.Store.Stored);
        Assert.True(expired);
        Assert.DoesNotContain(rig.Api.Seen, s => s.Path == "api/auth/me"); // never sent without a valid token
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task A_refresh_that_fails_for_another_reason_keeps_the_session(HttpStatusCode status)
    {
        var rig = new ClientRig();
        await rig.SignInAsync(expiresIn: TimeSpan.FromSeconds(5));
        rig.Api.On("api/auth/refresh", _ => FakeApi.Problem(status, "Not now."))
               .On("api/auth/me", _ => FakeApi.Json(HttpStatusCode.OK, MeJson));

        await rig.Client.GetAsync<MeResponse>("api/auth/me");

        Assert.True(rig.Session.IsSignedIn);
        Assert.Equal("refresh-1", rig.Store.Stored!.RefreshToken);
    }

    [Fact]
    public async Task Calls_made_together_share_one_refresh()
    {
        var rig = new ClientRig();
        await rig.SignInAsync(expiresIn: TimeSpan.FromSeconds(5));
        var refreshes = 0;
        rig.Api.On("api/auth/refresh", _ =>
               {
                   Interlocked.Increment(ref refreshes);
                   Thread.Sleep(50);
                   return FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens("a2", "r2", rig.Time.Now.AddMinutes(15)));
               })
               .On("api/auth/me", _ => FakeApi.Json(HttpStatusCode.OK, MeJson));

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => rig.Client.GetAsync<MeResponse>("api/auth/me")));

        Assert.All(results, r => Assert.True(r.Succeeded));
        Assert.Equal(1, refreshes);
    }

    [Fact]
    public async Task A_token_another_tab_already_renewed_is_used_instead_of_the_old_one()
    {
        var rig = new ClientRig();
        await rig.SignInAsync(refresh: "refresh-1", expiresIn: TimeSpan.FromSeconds(5));
        rig.Store.Stored = rig.Store.Stored! with { RefreshToken = "refresh-from-other-tab" };
        rig.Api.On("api/auth/refresh", _ => FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens("a2", "r3", rig.Time.Now.AddMinutes(15))))
               .On("api/auth/me", _ => FakeApi.Json(HttpStatusCode.OK, MeJson));

        await rig.Client.GetAsync<MeResponse>("api/auth/me");

        // Sending refresh-1, which the other tab swapped already, would count as reuse and end every session.
        Assert.Contains("refresh-from-other-tab", rig.Api.Seen.First(s => s.Path == "api/auth/refresh").Body);
    }

    [Fact]
    public async Task Two_tabs_that_renew_at_once_both_stay_signed_in_with_the_same_refresh_token()
    {
        var tab1 = new ClientRig();
        var tab2 = new ClientRig(store: tab1.Store);
        await tab1.SignInAsync(access: "old-1", refresh: "refresh-1", expiresIn: TimeSpan.FromSeconds(5));
        await tab2.SignInAsync(access: "old-2", refresh: "refresh-1", expiresIn: TimeSpan.FromSeconds(5));

        // The API as it is since D94: the same successor for both, each with its own access token. Neither refresh is
        // answered before both were sent, so both tabs have read refresh-1 from the browser.
        using var bothSent = new Barrier(2);
        var ended = 0;
        foreach (var (tab, access) in new[] { (tab1, "new-1"), (tab2, "new-2") })
        {
            tab.Session.Expired += () => Interlocked.Increment(ref ended);
            tab.Api.On("api/auth/refresh", _ =>
                   {
                       Assert.True(bothSent.SignalAndWait(TimeSpan.FromSeconds(60))); // long, for a busy machine
                       return FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens(access, "refresh-2", tab.Time.Now.AddMinutes(15)));
                   })
                   .On("api/auth/me", _ => FakeApi.Json(HttpStatusCode.OK, MeJson));
        }

        var answers = await Task.WhenAll(new[] { tab1, tab2 }.Select(t => Task.Run(() => t.Client.GetAsync<MeResponse>("api/auth/me"))));

        Assert.All(answers, a => Assert.True(a.Succeeded));
        Assert.Equal(0, ended);
        Assert.Equal("refresh-2", tab1.Store.Stored!.RefreshToken);
        foreach (var (tab, access) in new[] { (tab1, "new-1"), (tab2, "new-2") })
        {
            Assert.True(tab.Session.IsSignedIn);
            Assert.Contains("refresh-1", tab.Api.Seen.Single(s => s.Path == "api/auth/refresh").Body);
            Assert.Equal(access, tab.Api.Seen.Single(s => s.Path == "api/auth/me").Bearer);
            Assert.Equal("refresh-2", await tab.Session.CurrentRefreshTokenAsync()); // both renew with it next time
        }
    }

    [Fact]
    public async Task Problem_details_give_the_title_the_trace_id_the_field_errors_and_the_wait()
    {
        var rig = new ClientRig();
        rig.Api.On("api/auth/register", _ => FakeApi.Json(HttpStatusCode.BadRequest,
                    """{"title":"One or more validation errors occurred.","status":400,"traceId":"00-abc-01","errors":{"Password":["The field Password must be at least 8 characters."]}}"""))
               .On("api/auth/login", _ =>
               {
                   var tooMany = FakeApi.Problem(HttpStatusCode.TooManyRequests, "Too many sign-in attempts. Try again in a minute.", "00-def-01");
                   tooMany.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(42));
                   return tooMany;
               });

        var invalid = await rig.Client.PostAsync<NoContent>("api/auth/register", new { }, ApiAuth.None);
        var limited = await rig.Client.PostAsync<NoContent>("api/auth/login", new { }, ApiAuth.None);

        Assert.Equal(400, invalid.Error!.Status);
        Assert.True(invalid.Error.IsValidation);
        Assert.Equal("00-abc-01", invalid.Error.TraceId);
        Assert.Equal("The field Password must be at least 8 characters.", invalid.Error.Errors["Password"].Single());

        Assert.True(limited.Error!.IsRateLimited);
        Assert.Equal(TimeSpan.FromSeconds(42), limited.Error.RetryAfter);
        Assert.Equal(rig.Time.Now.UtcDateTime.AddSeconds(42), limited.Error.RetryAt);
        Assert.Equal("Too many sign-in attempts. Try again in a minute.", limited.Error.Title);
    }

    [Fact]
    public async Task An_unreachable_api_is_an_error_with_status_zero()
    {
        var rig = new ClientRig();
        rig.Api.Unreachable = true;

        var result = await rig.Client.GetAsync<MeResponse>("api/universities", ApiAuth.None);

        Assert.Equal(ApiError.Unreachable, result.Error!.Status);
        Assert.Contains("تعذّر الاتصال", result.Error.Message(new TalentBridge.Services.LanguageState()));
    }

    /// <summary>The API waits up to 30 seconds for the check of an ID image before it answers (D59, D98).</summary>
    [Fact]
    public async Task A_form_with_a_file_may_take_longer_than_other_calls()
    {
        var rig = new ClientRig();
        await rig.SignInAsync();
        (rig.Settings.TimeoutSeconds, rig.Settings.UploadTimeoutSeconds) = (1, 30);
        var othersGaveUp = new TaskCompletionSource();
        rig.Api.OnAsync("api/verifications", async (_, ct) =>
        {
            await othersGaveUp.Task.WaitAsync(ct);
            return FakeApi.Json(HttpStatusCode.OK, "{}");
        });
        foreach (var path in new[] { "api/universities", "api/verifications/7/proof" })
            rig.Api.OnAsync(path, async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return null!; });

        var upload = rig.Client.PostFormAsync<object>("api/verifications", new MultipartFormDataContent { { new StringContent("x"), "Email" } });
        var list = rig.Client.GetAsync<object>("api/universities", ApiAuth.None);
        var file = rig.Client.GetFileAsync("api/verifications/7/proof");

        Assert.Equal((ApiError.Unreachable, ApiError.Unreachable), ((await list).Error!.Status, (await file).Error!.Status));
        othersGaveUp.SetResult(); // the form still waits
        Assert.True((await upload).Succeeded);
    }

    /// <summary>The API answers after two checks of the text by the AI (D37), on the staging VM up to 30 seconds each (D114).</summary>
    [Fact]
    public async Task A_challenge_may_take_as_long_as_a_file()
    {
        var rig = new ClientRig();
        await rig.SignInAsync(expiresIn: TimeSpan.FromHours(8));
        (rig.Settings.TimeoutSeconds, rig.Settings.UploadTimeoutSeconds) = (1, 30);
        var othersGaveUp = new TaskCompletionSource();
        rig.Api.OnAsync("api/challenges", async (request, ct) =>
        {
            await (request.Method == HttpMethod.Post ? othersGaveUp.Task.WaitAsync(ct) : Task.Delay(Timeout.Infinite, ct));
            return FakeApi.Json(HttpStatusCode.OK, "{}");
        });

        var post = rig.Client.SendCheckedAsync<object>(HttpMethod.Post, "api/challenges", new { title = "x" });
        var list = await rig.Client.GetAsync<object>("api/challenges");

        Assert.Equal(ApiError.Unreachable, list.Error!.Status);
        othersGaveUp.SetResult();
        Assert.True((await post).Succeeded);
    }

    [Fact]
    public void The_upload_limit_is_longer_than_the_apis_wait_for_the_image_check() =>
        Assert.InRange(new ApiOptions().UploadTimeoutSeconds, 60, 120);

    [Fact]
    public async Task Leaving_the_page_is_not_reported_as_an_unreachable_api()
    {
        var rig = new ClientRig();
        rig.Api.OnAsync("api/universities", async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return null!; });
        using var leaving = new CancellationTokenSource();

        var call = rig.Client.GetAsync<object>("api/universities", ApiAuth.None, leaving.Token);
        leaving.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }
}
