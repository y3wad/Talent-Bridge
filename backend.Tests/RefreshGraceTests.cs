using backend.Auth;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>
/// The refresh token grace window (D94): a token used again just after its swap gets the same successor, later it ends
/// every session; and changes to one account's sessions run one after another.
/// </summary>
public class RefreshGraceTests(ApiFactory api) : ApiTest(api)
{
    private const string NewPassword = "New-Passw0rd-2026!";

    private async Task<Session> Student()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        return await RegisterStudent(uni, domain);
    }

    private Task<Answer> Refresh(string token) => Post("/api/auth/refresh", new { refreshToken = token });
    private static string Token(Answer answer) => answer["refreshToken"].GetString()!;
    private Task<Answer> Me(Answer pair) => Send(HttpMethod.Get, "/api/auth/me", null, null, pair["accessToken"].GetString());

    private async Task<List<string>> ActiveTokens(string email)
    {
        await using var db = Api.CreateDb();
        return await db.RefreshTokens.Where(t => t.AccountEmail == email && t.RevokedAt == null).Select(t => t.TokenHash).ToListAsync();
    }

    [Fact]
    public async Task A_token_used_again_just_after_its_swap_gets_the_same_successor()
    {
        var first = await Student();
        var other = await Login(first.Email, Password);

        var swapped = await Refresh(first.RefreshToken);
        var again = await Refresh(first.RefreshToken);
        Expect(swapped, 200);
        Expect(again, 200);

        Assert.Equal(Token(swapped), Token(again));
        Assert.Equal(swapped["refreshTokenExpiresAt"].GetDateTime(), again["refreshTokenExpiresAt"].GetDateTime(), TimeSpan.FromMilliseconds(1));
        Assert.NotEqual(swapped["accessToken"].GetString(), again["accessToken"].GetString());
        Expect(await Me(swapped), 200);
        Expect(await Me(again), 200);
        // Nothing ended: one active token for this session, and the account's other session goes on.
        Assert.Equal(2, (await ActiveTokens(first.Email)).Count);
        Expect(await Refresh(other.RefreshToken), 200);
        Expect(await Refresh(Token(again)), 200);
    }

    [Fact]
    public async Task The_window_counts_from_the_swap_and_then_every_session_ends()
    {
        var first = await Student();
        var other = await Login(first.Email, Password);
        var swapped = await Refresh(first.RefreshToken);

        await MoveSwapBack(first.RefreshToken, TimeSpan.FromSeconds(5));
        Expect(await Refresh(first.RefreshToken), 200); // still inside, and this use does not start the window again
        await MoveSwapBack(first.RefreshToken, TimeSpan.FromSeconds(5));
        Expect(await Refresh(first.RefreshToken), 401);

        Assert.Empty(await ActiveTokens(first.Email));
        Expect(await Refresh(Token(swapped)), 401);
        Expect(await Refresh(other.RefreshToken), 401);
    }

    [Theory]
    [InlineData("swapped")]
    [InlineData("signed out")]
    [InlineData("password changed")]
    public async Task Inside_the_window_a_successor_that_is_no_longer_active_counts_as_reuse(string how)
    {
        var first = await Student();
        var successor = await Refresh(first.RefreshToken);
        var (after, code) = how switch
        {
            "swapped" => (await Refresh(Token(successor)), 200),
            "signed out" => (await Post("/api/auth/logout", new { refreshToken = Token(successor) }), 204),
            _ => (await Send(HttpMethod.Post, "/api/auth/password", null, new { currentPassword = Password, newPassword = NewPassword },
                successor["accessToken"].GetString()), 200)
        };
        Expect(after, code);

        Expect(await Refresh(first.RefreshToken), 401);
        Assert.Empty(await ActiveTokens(first.Email));
    }

    [Fact]
    public async Task Two_refreshes_at_once_make_one_successor()
    {
        var session = await Student();
        await using var held = await HeldAccount.TakeAsync(session.Email);
        var tabs = new[] { Refresh(session.RefreshToken), Refresh(session.RefreshToken), Refresh(session.RefreshToken) };
        await HeldAccount.WaitForWaitingAsync(3);
        await held.ReleaseAsync();

        var answers = await Task.WhenAll(tabs);
        Assert.All(answers, a => Expect(a, 200));
        Assert.Single(answers.Select(Token).Distinct());
        Assert.Single(await ActiveTokens(session.Email));
        foreach (var answer in answers)
            Expect(await Me(answer), 200);
    }

    [Fact]
    public async Task A_disabled_account_gets_nothing_inside_the_window()
    {
        var session = await Student();
        Expect(await Refresh(session.RefreshToken), 200);
        // Disabled in the database only, so the successor is still active and the account's own check must refuse.
        await using (var db = Api.CreateDb())
            await db.Accounts.Where(a => a.Email == session.Email).ExecuteUpdateAsync(s => s.SetProperty(a => a.IsActive, false));

        Expect(await Refresh(session.RefreshToken), 403, "disabled");
        Assert.Empty(await ActiveTokens(session.Email));
    }

    [Fact]
    public async Task A_role_that_must_set_up_two_factor_gets_nothing_inside_the_window()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        Expect(await Refresh(rep.RefreshToken), 200);

        await using var required = new TwoFactorTestApi(Api); // the same database, with 2FA required for representatives
        Expect(await required.Call(HttpMethod.Post, "/api/auth/refresh", new { refreshToken = rep.RefreshToken }), 401, "must be set up");
        Assert.Empty(await ActiveTokens(rep.Email));
    }

    [Theory]
    [InlineData("Jwt:RefreshReuseGraceSeconds", "0")] // off: as before D94
    [InlineData("Jwt:SigningKey", "another-signing-key-after-a-change-0123456789")] // the successor can no longer be computed
    public async Task Without_the_window_or_after_a_new_signing_key_a_second_use_ends_every_session(string key, string value)
    {
        var session = await Student();
        using var changed = Api.WithWebHostBuilder(b => b.UseSetting(key, value));
        using var client = changed.CreateClient();
        async Task<Answer> RefreshThere(string token) => await Read(await client.PostAsync("/api/auth/refresh",
            System.Net.Http.Json.JsonContent.Create(new { refreshToken = token })));

        var swapped = key == "Jwt:SigningKey" ? await Refresh(session.RefreshToken) : await RefreshThere(session.RefreshToken);
        Expect(swapped, 200);
        Expect(await RefreshThere(session.RefreshToken), 401);
        Assert.Empty(await ActiveTokens(session.Email));
    }

    [Theory]
    [InlineData("password", true)]
    [InlineData("password", false)]
    [InlineData("disable", true)]
    [InlineData("disable", false)]
    [InlineData("reset 2FA", true)]
    [InlineData("reset 2FA", false)]
    public async Task A_refresh_at_the_same_time_does_not_survive_what_ends_the_sessions(string change, bool refreshFirst)
    {
        var admin = await Admin();
        var session = await Student();
        var email = Uri.EscapeDataString(session.Email);
        Task<Answer> Change() => change switch
        {
            "password" => Post("/api/auth/password", new { currentPassword = Password, newPassword = NewPassword }, session),
            "disable" => Post($"/api/admin/accounts/{email}/disable", null, admin),
            _ => Post($"/api/admin/accounts/{email}/2fa/reset", null, admin)
        };

        await using var held = await HeldAccount.TakeAsync(session.Email);
        var firstTask = refreshFirst ? Refresh(session.RefreshToken) : Change();
        await HeldAccount.WaitForWaitingAsync(1);
        var secondTask = refreshFirst ? Change() : Refresh(session.RefreshToken);
        await HeldAccount.WaitForWaitingAsync(2);
        await held.ReleaseAsync();
        var (refreshed, changed) = refreshFirst ? (await firstTask, await secondTask) : (await secondTask, await firstTask);

        Expect(refreshed, refreshFirst ? 200 : 401);
        Assert.InRange(changed.Code, 200, 204);
        var active = await ActiveTokens(session.Email);
        if (change == "password")
            Assert.Equal(TokenService.HashRefreshToken(Token(changed)), Assert.Single(active)); // only the new session
        else
            Assert.Empty(active);
    }

    [Fact]
    public async Task A_refresh_that_waited_for_a_sign_out_is_refused()
    {
        var session = await Student();
        await using var held = await HeldAccount.TakeAsync(session.Email);
        var logout = Post("/api/auth/logout", new { refreshToken = session.RefreshToken });
        await HeldAccount.WaitForWaitingAsync(1);
        var refresh = Refresh(session.RefreshToken);
        await HeldAccount.WaitForWaitingAsync(2);
        await held.ReleaseAsync();

        Expect(await logout, 204);
        Expect(await refresh, 401);
        Assert.Empty(await ActiveTokens(session.Email));
    }

    [Theory]
    [InlineData(NewPassword, 401)] // changed after it was checked
    [InlineData(Password, 200)] // only hashed again: still the right password
    public async Task A_sign_in_is_refused_when_the_password_changed_since_it_was_checked(string passwordNow, int code)
    {
        var session = await Student();
        await using var held = await HeldAccount.TakeAsync(session.Email);
        var login = LoginRaw(session.Email, Password);
        await HeldAccount.WaitForWaitingAsync(1); // the password was checked, the sign-in waits
        await held.SetAsync("PasswordHash", new PasswordService().Hash(passwordNow));
        await held.ReleaseAsync();

        Expect(await login, code);
        Assert.Equal(code == 200 ? 2 : 1, (await ActiveTokens(session.Email)).Count);
    }

    [Fact]
    public async Task Of_two_password_changes_at_once_the_second_is_refused()
    {
        var session = await Student();
        await using var held = await HeldAccount.TakeAsync(session.Email);
        var changes = new[] { NewPassword, "Other-Passw0rd-2026!" }
            .Select(p => Post("/api/auth/password", new { currentPassword = Password, newPassword = p }, session)).ToArray();
        await HeldAccount.WaitForWaitingAsync(2);
        await held.ReleaseAsync();

        var answers = await Task.WhenAll(changes);
        Expect(answers.Single(a => a.Code != 200), 400, "current password is not correct");
        var kept = answers.Single(a => a.Code == 200);
        Assert.Equal(TokenService.HashRefreshToken(Token(kept)), Assert.Single(await ActiveTokens(session.Email)));
    }
}
