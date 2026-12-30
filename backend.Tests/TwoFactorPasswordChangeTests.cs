using backend.Auth;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>
/// Two-factor sign-in when the password changes between its steps (D94): the tokens of the first step stop working,
/// and a sign-in refused at the last moment does not make its code or recovery code usable again.
/// </summary>
public class TwoFactorPasswordChangeTests(ApiFactory api) : ApiTest(api)
{
    private const string NewPassword = "New-Passw0rd-2026!";
    private const string Changed = "password was changed";
    private static readonly HttpMethod POST = HttpMethod.Post;

    private async Task<string> Representative()
    {
        var email = Unique("rep") + "@company.test";
        var company = await CreateCompany();
        var answer = await Post($"/api/organizations/{company}/representatives", new { email, password = Password, name = "Rep", isLead = false }, await Admin());
        Expect(answer, 201);
        return email;
    }

    private static async Task<string> FirstStep(TwoFactorTestApi api, string email, string password, string expected)
    {
        var login = await api.Login(email, password);
        Expect(login, 200);
        Assert.Equal(expected, login["twoFactor"].GetString());
        return login["twoFactorToken"].GetString()!;
    }

    private async Task<int> ActiveTokens(string email)
    {
        await using var db = Api.CreateDb();
        return await db.RefreshTokens.CountAsync(t => t.AccountEmail == email && t.RevokedAt == null);
    }

    [Fact]
    public async Task The_tokens_of_the_first_step_stop_working_when_the_password_changes()
    {
        await using var api = new TwoFactorTestApi(Api);
        var email = await Representative();
        var unusedSetup = await FirstStep(api, email, Password, "SetupRequired");
        var account = await api.SetUpRequired(email, Password);
        var pending = await FirstStep(api, email, Password, "Required");

        api.NextStep();
        Expect(await api.Call(POST, "/api/auth/password",
            new { currentPassword = Password, newPassword = NewPassword, code = api.Code(account.Secret) }, account.AccessToken), 200);

        api.NextStep();
        var code = api.Code(account.Secret);
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code }, pending), 401);
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { recoveryCode = account.RecoveryCodes[0] }, pending), 401);
        Expect(await api.Call(POST, "/api/auth/2fa/setup", null, unusedSetup), 401);
        Expect(await api.Call(POST, "/api/auth/2fa/confirm", new { code }, unusedSetup), 401);

        // Refused before the code was looked at: it still signs in after the new password.
        var fresh = await FirstStep(api, email, NewPassword, "Required");
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code }, fresh), 200);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_sign_in_refused_at_the_last_moment_keeps_its_code_used(bool recovery)
    {
        await using var api = new TwoFactorTestApi(Api);
        var email = await Representative();
        var account = await api.SetUpRequired(email, Password);
        api.NextStep();
        var pending = await FirstStep(api, email, Password, "Required");
        object body = recovery ? new { recoveryCode = account.RecoveryCodes[0] } : new { code = api.Code(account.Secret) };

        await using var held = await HeldAccount.TakeAsync(email);
        var verify = api.Call(POST, "/api/auth/2fa/verify", body, pending);
        await HeldAccount.WaitForWaitingAsync(1); // the pending token was accepted; the password changes now
        await held.SetAsync("PasswordHash", new PasswordService().Hash(NewPassword));
        await held.ReleaseAsync();
        Expect(await verify, 401, Changed);
        Assert.Equal(1, await ActiveTokens(email)); // only the session from the setup

        var again = await FirstStep(api, email, NewPassword, "Required");
        Expect(await api.Call(POST, "/api/auth/2fa/verify", body, again), 401, "already used");
        await using (var db = Api.CreateDb())
            Assert.Equal(recovery ? 1 : 0, await db.TwoFactorRecoveryCodes.CountAsync(c => c.AccountEmail == email && c.UsedAt != null));
        api.NextStep();
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code = api.Code(account.Secret) }, again), 200);
    }

    [Fact]
    public async Task A_setup_refused_at_the_last_moment_turns_nothing_on_and_keeps_its_code_used()
    {
        await using var api = new TwoFactorTestApi(Api);
        var email = await Representative();
        var setupToken = await FirstStep(api, email, Password, "SetupRequired");
        var setup = await api.Call(POST, "/api/auth/2fa/setup", null, setupToken);
        Expect(setup, 200);
        var secret = setup["manualKey"].GetString()!.Replace(" ", "");
        var code = api.Code(secret);

        await using var held = await HeldAccount.TakeAsync(email);
        var confirm = api.Call(POST, "/api/auth/2fa/confirm", new { code }, setupToken);
        await HeldAccount.WaitForWaitingAsync(1);
        await held.SetAsync("PasswordHash", new PasswordService().Hash(NewPassword));
        await held.ReleaseAsync();
        Expect(await confirm, 401, Changed);

        await using (var db = Api.CreateDb())
        {
            Assert.Null((await db.Accounts.AsNoTracking().SingleAsync(a => a.Email == email)).TwoFactorEnabledAt);
            Assert.False(await db.TwoFactorRecoveryCodes.AnyAsync(c => c.AccountEmail == email));
        }
        Assert.Equal(0, await ActiveTokens(email));

        var again = await FirstStep(api, email, NewPassword, "SetupRequired");
        Expect(await api.Call(POST, "/api/auth/2fa/confirm", new { code }, again), 400, "already used");
        api.NextStep();
        var confirmed = await api.Call(POST, "/api/auth/2fa/confirm", new { code = api.Code(secret) }, again);
        Expect(confirmed, 200);
        Expect(await api.Call(HttpMethod.Get, "/api/auth/me", null, confirmed["tokens"].GetProperty("accessToken").GetString()), 200);
    }

    [Fact]
    public async Task A_sign_in_that_waited_for_a_two_factor_reset_is_refused()
    {
        await using var api = new TwoFactorTestApi(Api);
        var email = await Representative();
        var account = await api.SetUpRequired(email, Password);
        api.NextStep();
        var pending = await FirstStep(api, email, Password, "Required");

        await using var held = await HeldAccount.TakeAsync(email);
        var verify = api.Call(POST, "/api/auth/2fa/verify", new { code = api.Code(account.Secret) }, pending);
        await HeldAccount.WaitForWaitingAsync(1);
        await held.SetAsync("TwoFactorSecret", null);
        await held.SetAsync("TwoFactorEnabledAt", null);
        await held.ReleaseAsync();

        Expect(await verify, 409, "not on for this account");
        Assert.Equal(1, await ActiveTokens(email));
    }
}
