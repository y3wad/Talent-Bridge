using System.Diagnostics;
using System.Text.Json;
using backend.Auth;
using backend.Models;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// Two-factor authentication with TOTP (D86): setup, sign-in with a code, replay protection, recovery codes, the
/// required roles, turning it off, Admin resets, the limits, the startup settings and the break-glass command.
/// </summary>
public class TwoFactorTests(ApiFactory api) : ApiTest(api)
{
    private static readonly HttpMethod POST = HttpMethod.Post;
    private static readonly HttpMethod GET = HttpMethod.Get;

    // ---------- setup ----------

    [Fact]
    public async Task The_first_Admin_is_sent_to_setup_and_confirming_it_finishes_the_sign_in()
    {
        await using var api = new TwoFactorTestApi(Api);

        var login = await api.Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        Expect(login, 200);
        Assert.Equal("SetupRequired", login["twoFactor"].GetString());
        Assert.False(login.Json.TryGetProperty("accessToken", out _));
        Assert.False(login.Json.TryGetProperty("refreshToken", out _));
        Assert.InRange(login["expiresAt"].GetDateTime(), DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));
        var setupToken = login["twoFactorToken"].GetString()!;

        // The setup token opens nothing but setup.
        Expect(await api.Call(GET, "/api/auth/me", token: setupToken), 401);
        Expect(await api.Call(GET, "/api/categories", token: setupToken), 401);
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code = "123456" }, setupToken), 403);
        Expect(await api.Call(POST, "/api/auth/2fa/confirm", new { code = "123456" }, setupToken), 409, "Start the setup first");

        var setup = await api.Call(POST, "/api/auth/2fa/setup", token: setupToken);
        Expect(setup, 200);
        var secret = setup["manualKey"].GetString()!.Replace(" ", "");
        Assert.Equal(32, secret.Length);
        var uri = setup["otpAuthUri"].GetString()!;
        Assert.StartsWith("otpauth://totp/TalentBridge:admin%40talentbridge.test?", uri);
        Assert.Contains($"secret={secret}", uri);
        Assert.Contains("issuer=TalentBridge", uri);
        Assert.Contains("digits=6", uri);
        Assert.Contains("period=30", uri);
        Assert.Equal(ApiFactory.AdminEmail, setup["account"].GetString());
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], setup["qrCodePng"].GetBytesFromBase64()[..4]); // a PNG

        // Not on until the first valid code.
        Expect(await api.Call(POST, "/api/auth/2fa/confirm", new { code = api.WrongCode(secret) }, setupToken), 400, "not valid");
        var confirm = await api.Call(POST, "/api/auth/2fa/confirm", new { code = api.Code(secret) }, setupToken);
        Expect(confirm, 200);
        var codes = confirm["recoveryCodes"].EnumerateArray().Select(c => c.GetString()!).ToList();
        Assert.Equal(10, codes.Distinct().Count());
        Assert.All(codes, c => Assert.Matches("^[A-HJ-NP-Z2-9]{4}(-[A-HJ-NP-Z2-9]{4}){3}$", c));
        var access = confirm["tokens"].GetProperty("accessToken").GetString()!;
        Expect(await api.Call(GET, "/api/auth/me", token: access), 200);
        var status = await api.Call(GET, "/api/auth/2fa", token: access);
        Assert.True(status["enabled"].GetBoolean());
        Assert.True(status["required"].GetBoolean());
        Assert.Equal(10, status["recoveryCodesLeft"].GetInt32());
        Expect(await api.Call(POST, "/api/auth/2fa/setup", token: access), 409, "already on");

        // Stored encrypted and hashed only; the setup is recorded.
        await using var db = Api.CreateDb();
        var account = await db.Accounts.SingleAsync(a => a.Email == ApiFactory.AdminEmail);
        Assert.NotNull(account.TwoFactorSecret);
        Assert.DoesNotContain(secret, account.TwoFactorSecret);
        var hashes = await db.TwoFactorRecoveryCodes.Where(c => c.AccountEmail == ApiFactory.AdminEmail).Select(c => c.CodeHash).ToListAsync();
        Assert.Equal(10, hashes.Count);
        Assert.DoesNotContain(hashes, h => codes.Any(c => h.Contains(c.Replace("-", ""))));
        Assert.Equal(TwoFactorEventKind.Enabled, (await db.TwoFactorEvents.SingleAsync(e => e.AccountEmail == ApiFactory.AdminEmail)).Kind);
    }

    [Fact]
    public async Task Starting_setup_with_a_normal_access_token_needs_the_password()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        await using var api = new TwoFactorTestApi(Api, ("RateLimits:TwoFactorFailuresPerAccount", "3"));

        // Without the password, or with a wrong one, a stolen access token cannot start setup (D87).
        Expect(await api.Call(POST, "/api/auth/2fa/setup", token: student.AccessToken), 400, "Enter your password");
        Expect(await api.Call(POST, "/api/auth/2fa/setup", new { password = "Wrong-Passw0rd!" }, student.AccessToken), 400, "Enter your password");
        await using (var db = Api.CreateDb())
            Assert.Null((await db.Accounts.SingleAsync(a => a.Email == student.Email)).TwoFactorSecret);

        // Wrong passwords count against the account's code limit.
        Expect(await api.Call(POST, "/api/auth/2fa/setup", new { password = "Wrong-Passw0rd!" }, student.AccessToken), 400);
        Expect(await api.Call(POST, "/api/auth/2fa/setup", new { password = Password }, student.AccessToken), 429, "Too many two-factor attempts for this account");

        // With the password it works (another student, so the limit above does not apply).
        var other = await RegisterStudent(uni, domain);
        var setup = await api.Call(POST, "/api/auth/2fa/setup", new { password = Password }, other.AccessToken);
        Expect(setup, 200);
        Assert.StartsWith("otpauth://totp/", setup["otpAuthUri"].GetString());
    }

    // ---------- signing in ----------

    [Fact]
    public async Task With_2FA_on_the_password_gives_only_a_short_token_and_a_code_works_once()
    {
        await using var api = new TwoFactorTestApi(Api);
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        api.NextStep();
        async Task<DateTime?> LastSignIn()
        {
            await using var db = Api.CreateDb();
            return (await db.Accounts.AsNoTracking().SingleAsync(a => a.Email == admin.Email)).LastSignInAt;
        }
        var before = await LastSignIn();
        Assert.NotNull(before); // confirming the setup signed the Admin in

        var login = await api.Login(admin.Email, admin.Password);
        Expect(login, 200);
        Assert.Equal("Required", login["twoFactor"].GetString());
        Assert.Equal(before, await LastSignIn()); // the password alone is no sign-in (D106)
        Assert.False(login.Json.TryGetProperty("accessToken", out _));
        Assert.InRange(login["expiresAt"].GetDateTime(), DateTime.UtcNow.AddMinutes(4), DateTime.UtcNow.AddMinutes(6));
        var pending = login["twoFactorToken"].GetString()!;
        Expect(await api.Call(GET, "/api/auth/me", token: pending), 401);
        Expect(await api.Call(POST, "/api/auth/2fa/setup", token: pending), 403);
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code = "123456", recoveryCode = "AAAA-BBBB-CCCC-DDDD" }, pending), 400);

        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code = api.WrongCode(admin.Secret) }, pending), 401, "not valid");
        var code = api.Code(admin.Secret);
        var verified = await api.Call(POST, "/api/auth/2fa/verify", new { code }, pending);
        Expect(verified, 200);
        Assert.True(await LastSignIn() > before);
        Expect(await api.Call(GET, "/api/auth/me", token: verified["accessToken"].GetString()), 200);

        // Replay: the same code, and a code of the step before, are refused; the next step's code works.
        var again = (await api.Login(admin.Email, admin.Password))["twoFactorToken"].GetString();
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code }, again), 401);
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code = api.Code(admin.Secret, -1) }, again), 401);
        api.NextStep();
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { code = api.Code(admin.Secret) }, again), 200);
    }

    [Fact]
    public async Task Two_requests_with_the_same_code_cannot_both_pass()
    {
        await using var api = new TwoFactorTestApi(Api);
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        api.NextStep();
        var tokens = new List<string>();
        for (var i = 0; i < 6; i++)
            tokens.Add((await api.Login(admin.Email, admin.Password))["twoFactorToken"].GetString()!);

        var code = api.Code(admin.Secret);
        var answers = await Task.WhenAll(tokens.Select(t => api.Call(POST, "/api/auth/2fa/verify", new { code }, t)));
        Assert.Equal(1, answers.Count(a => a.Code == 200));
        Assert.Equal(5, answers.Count(a => a.Code == 401));
    }

    // ---------- recovery codes ----------

    [Fact]
    public async Task A_recovery_code_works_once_is_recorded_and_new_codes_need_a_current_code()
    {
        await using var api = new TwoFactorTestApi(Api);
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var pending = (await api.Login(admin.Email, admin.Password))["twoFactorToken"].GetString();
        var recovery = admin.RecoveryCodes[3];
        var signedIn = await api.Call(POST, "/api/auth/2fa/verify", new { recoveryCode = " " + recovery.ToLowerInvariant().Replace("-", " ") + " " }, pending);
        Expect(signedIn, 200);
        var access = signedIn["accessToken"].GetString()!;
        pending = (await api.Login(admin.Email, admin.Password))["twoFactorToken"].GetString();
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { recoveryCode = recovery }, pending), 401);
        Assert.Equal(9, (await api.Call(GET, "/api/auth/2fa", token: access))["recoveryCodesLeft"].GetInt32());
        Assert.Contains(api.Logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("A recovery code was used") && e.Message.Contains("9 left"));

        // A new set needs a current code and replaces the old set.
        Expect(await api.Call(POST, "/api/auth/2fa/recovery-codes", new { code = api.WrongCode(admin.Secret) }, access), 400);
        api.NextStep();
        var renewed = await api.Call(POST, "/api/auth/2fa/recovery-codes", new { code = api.Code(admin.Secret) }, access);
        Expect(renewed, 200);
        Assert.Equal(10, renewed["recoveryCodes"].GetArrayLength());
        pending = (await api.Login(admin.Email, admin.Password))["twoFactorToken"].GetString();
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { recoveryCode = admin.RecoveryCodes[0] }, pending), 401);
        Expect(await api.Call(POST, "/api/auth/2fa/verify", new { recoveryCode = renewed["recoveryCodes"][0].GetString() }, pending), 200);

        await using var db = Api.CreateDb();
        var kinds = await db.TwoFactorEvents.Where(e => e.AccountEmail == admin.Email).OrderBy(e => e.Id).Select(e => e.Kind).ToListAsync();
        Assert.Equal([TwoFactorEventKind.Enabled, TwoFactorEventKind.RecoveryCodeUsed, TwoFactorEventKind.RecoveryCodesReplaced, TwoFactorEventKind.RecoveryCodeUsed], kinds);
    }

    // ---------- who must use it ----------

    [Fact]
    public async Task A_required_role_without_2FA_can_use_nothing_else_and_its_old_sessions_end()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company); // signed in on the test API, where 2FA is not required
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);

        await using var api = new TwoFactorTestApi(Api);
        Expect(await api.Call(GET, "/api/auth/me", token: rep.AccessToken), 401);
        Expect(await api.Call(POST, "/api/auth/refresh", new { refreshToken = rep.RefreshToken }), 401, "must be set up");
        var login = await api.Login(rep.Email, Password);
        Assert.Equal("SetupRequired", login["twoFactor"].GetString());

        // Students may use it but need not: their password gives tokens, and old sessions keep working.
        Expect(await api.Call(GET, "/api/auth/me", token: student.AccessToken), 200);
        var studentLogin = await api.Login(student.Email, Password);
        Expect(studentLogin, 200);
        Assert.False(string.IsNullOrEmpty(studentLogin["accessToken"].GetString()));
        Assert.False((await api.Call(GET, "/api/auth/2fa", token: studentLogin["accessToken"].GetString()))["required"].GetBoolean());

        // Once set up, the Representative works normally.
        var withTwoFactor = await api.SetUp(rep.Email, Password, login["twoFactorToken"].GetString()!);
        Expect(await api.Call(GET, "/api/auth/me", token: withTwoFactor.AccessToken), 200);
    }

    [Fact]
    public async Task An_optional_role_turns_2FA_on_and_off_with_its_password_and_a_code()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        await using var api = new TwoFactorTestApi(Api);

        var account = await api.SetUp(student.Email, Password, student.AccessToken);
        api.NextStep();
        Assert.Equal("Required", (await api.Login(student.Email, Password))["twoFactor"].GetString());

        Expect(await api.Call(POST, "/api/auth/2fa/disable", new { password = "Wrong-Passw0rd!", code = api.Code(account.Secret) }, student.AccessToken), 400, "password or the code");
        api.NextStep();
        Expect(await api.Call(POST, "/api/auth/2fa/disable", new { password = Password, code = api.WrongCode(account.Secret) }, student.AccessToken), 400);
        Expect(await api.Call(POST, "/api/auth/2fa/disable", new { password = Password, code = api.Code(account.Secret) }, student.AccessToken), 204);
        Assert.False(string.IsNullOrEmpty((await api.Login(student.Email, Password))["accessToken"].GetString()));

        // A role that requires it cannot turn it off.
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        api.NextStep();
        Expect(await api.Call(POST, "/api/auth/2fa/disable", new { password = ApiFactory.AdminPassword, code = api.Code(admin.Secret) }, admin.AccessToken),
            409, "required for your role");
    }

    // ---------- only Admins must, and the suggestion for Representatives (D123) ----------

    [Fact]
    public async Task By_default_only_Admins_must_use_it_and_Representatives_turn_it_on_and_off()
    {
        Assert.Equal("Admin", new TwoFactorOptions().RequiredRoles);
        var rep = await AddRepresentative(await CreateCompany());
        await using var api = new TwoFactorTestApi(Api, ("TwoFactor:RequiredRoles", new TwoFactorOptions().RequiredRoles));
        Assert.Equal("SetupRequired", (await api.Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword))["twoFactor"].GetString());

        Expect(await api.Call(GET, "/api/auth/me", token: rep.AccessToken), 200);
        Assert.False(string.IsNullOrEmpty((await api.Login(rep.Email, Password))["accessToken"].GetString()));
        var account = await api.SetUp(rep.Email, Password, rep.AccessToken);
        api.NextStep();
        Assert.Equal("Required", (await api.Login(rep.Email, Password))["twoFactor"].GetString());
        Expect(await api.Call(POST, "/api/auth/2fa/disable", new { password = Password, code = api.Code(account.Secret) }, rep.AccessToken), 204);
        Assert.False(string.IsNullOrEmpty((await api.Login(rep.Email, Password))["accessToken"].GetString()));
    }

    [Fact]
    public async Task A_representative_gets_the_suggestion_until_it_is_on_or_dismissed()
    {
        var (company, setsUp, dismisses) = (await CreateCompany(), default(Session)!, default(Session)!);
        (setsUp, dismisses) = (await AddRepresentative(company), await AddRepresentative(company));
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        await using var api = new TwoFactorTestApi(Api, ("TwoFactor:RequiredRoles", "Admin"));
        async Task<bool> Suggested(string token) => (await api.Call(GET, "/api/auth/2fa", token: token))["suggested"].GetBoolean();

        Assert.True(await Suggested(setsUp.AccessToken));
        var account = await api.SetUp(setsUp.Email, Password, setsUp.AccessToken);
        Assert.False(await Suggested(setsUp.AccessToken));
        api.NextStep();
        Expect(await api.Call(POST, "/api/auth/2fa/disable", new { password = Password, code = api.Code(account.Secret) }, setsUp.AccessToken), 204);
        Assert.True(await Suggested(setsUp.AccessToken)); // off again, and never dismissed

        Expect(await api.Call(POST, "/api/auth/2fa/suggestion/dismiss", token: dismisses.AccessToken), 204);
        Expect(await api.Call(POST, "/api/auth/2fa/suggestion/dismiss", token: dismisses.AccessToken), 204);
        Assert.False(await Suggested(dismisses.AccessToken));
        Assert.True(await Suggested(setsUp.AccessToken)); // only for this account
        await api.SetUp(dismisses.Email, Password, dismisses.AccessToken); // still possible

        Assert.False(await Suggested(student.AccessToken));
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        Assert.False(await Suggested(admin.AccessToken));
        Expect(await api.Call(POST, "/api/auth/2fa/suggestion/dismiss"), 401);
    }

    // ---------- resets ----------

    [Fact]
    public async Task An_Admin_resets_another_accounts_2FA_which_ends_its_sessions_and_is_recorded()
    {
        var rep = await AddRepresentative(await CreateCompany());
        await using var api = new TwoFactorTestApi(Api);
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var repTwoFactor = await api.SetUpRequired(rep.Email, Password);
        Expect(await api.Call(GET, "/api/auth/me", token: repTwoFactor.AccessToken), 200);

        Expect(await api.Call(POST, $"/api/admin/accounts/{Uri.EscapeDataString(rep.Email)}/2fa/reset", token: repTwoFactor.AccessToken), 403);
        Expect(await api.Call(POST, $"/api/admin/accounts/{Uri.EscapeDataString(admin.Email)}/2fa/reset", token: admin.AccessToken), 400, "your own");
        Expect(await api.Call(POST, "/api/admin/accounts/nobody%40company.test/2fa/reset", token: admin.AccessToken), 404);
        var before = DateTime.UtcNow;
        Expect(await api.Call(POST, $"/api/admin/accounts/{Uri.EscapeDataString(rep.Email)}/2fa/reset", token: admin.AccessToken), 204);

        Expect(await api.Call(POST, "/api/auth/refresh", new { refreshToken = repTwoFactor.RefreshToken }), 401);
        Expect(await api.Call(GET, "/api/auth/me", token: repTwoFactor.AccessToken), 401); // required role without 2FA again
        Assert.Equal("SetupRequired", (await api.Login(rep.Email, Password))["twoFactor"].GetString());

        await using var db = Api.CreateDb();
        var reset = await db.TwoFactorEvents.SingleAsync(e => e.AccountEmail == rep.Email && e.Kind == TwoFactorEventKind.ResetByAdmin);
        Assert.Equal(admin.Email, reset.ByAdminEmail);
        Assert.InRange(reset.At, before.AddSeconds(-5), DateTime.UtcNow.AddMinutes(5)); // the API's clock may be a few steps ahead
        Assert.Empty(await db.TwoFactorRecoveryCodes.Where(c => c.AccountEmail == rep.Email).ToListAsync());
        Assert.Null((await db.Accounts.SingleAsync(a => a.Email == rep.Email)).TwoFactorSecret);
    }

    [Fact]
    public async Task The_break_glass_command_resets_an_account_from_a_shell_on_the_server()
    {
        await using var api = new TwoFactorTestApi(Api);
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var (code, output) = await RunBackend("reset-2fa", ApiFactory.AdminEmail.ToUpperInvariant());
        Assert.True(code == 0, output);
        Assert.Contains("was reset for that account", output);
        Assert.DoesNotContain("Now listening", output); // no web server was started

        Expect(await api.Call(POST, "/api/auth/refresh", new { refreshToken = admin.RefreshToken }), 401);
        Assert.Equal("SetupRequired", (await api.Login(admin.Email, admin.Password))["twoFactor"].GetString());
        await using (var db = Api.CreateDb())
        {
            var reset = await db.TwoFactorEvents.SingleAsync(e => e.AccountEmail == admin.Email && e.Kind == TwoFactorEventKind.ResetByServerCommand);
            Assert.Null(reset.ByAdminEmail);
        }

        var (missing, missingOutput) = await RunBackend("reset-2fa", "nobody@company.test");
        Assert.Equal(1, missing);
        Assert.Contains("No account has that email", missingOutput);
        Assert.Equal(2, (await RunBackend("reset-2fa")).Code);
    }

    /// <summary>Runs the built backend as the server would, with the test database and settings in its environment.</summary>
    private async Task<(int Code, string Output)> RunBackend(params string[] args)
    {
        var contentRoot = new DirectoryInfo(AppContext.BaseDirectory);
        while (contentRoot is not null && !File.Exists(Path.Combine(contentRoot.FullName, "backend", "backend.csproj")))
            contentRoot = contentRoot.Parent;
        Assert.NotNull(contentRoot);

        // The SDK names its own dotnet in DOTNET_HOST_PATH; on a machine with dotnet on the PATH either works.
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet")
        {
            WorkingDirectory = Path.Combine(contentRoot.FullName, "backend"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "backend.dll"));
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        start.Environment["ConnectionStrings__Default"] = TestDatabase.ConnectionString;
        start.Environment["Jwt__SigningKey"] = "talentbridge-tests-signing-key-0123456789-abcdefghij";
        start.Environment["FileStorage__RootPath"] = Api.FilesRoot;
        start.Environment["Pictures__RootPath"] = Api.PicturesRoot;
        start.Environment["DataProtection__KeysPath"] = Api.KeysRoot;
        start.Environment["Logging__LogLevel__Default"] = "Warning";

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await process.WaitForExitAsync(timeout.Token);
        return (process.ExitCode, await output + await error);
    }

    // ---------- limits ----------

    [Fact]
    [Trait("Category", "Limits")]
    public async Task Code_attempts_are_limited_per_account_and_per_address()
    {
        var rep = await AddRepresentative(await CreateCompany());
        await using var api = new TwoFactorTestApi(Api,
            ("RateLimits:TwoFactorFailuresPerAccount", "3"),
            ("RateLimits:TwoFactorAttemptsPerIp", "5"));
        var admin = await api.SetUpRequired(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        api.NextStep();

        var pending = (await api.Login(admin.Email, admin.Password, "192.0.2.80"))["twoFactorToken"].GetString();
        async Task<Answer> Verify(string code, string address, string? token = null)
        {
            using var request = new HttpRequestMessage(POST, "/api/auth/2fa/verify") { Content = System.Net.Http.Json.JsonContent.Create(new { code }) };
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token ?? pending);
            request.Headers.Add(TestClientAddress.Header, address);
            using var response = await api.Client.SendAsync(request);
            var answer = await Read(response);
            if (answer.Code == 429)
                Assert.True(int.Parse(response.Headers.GetValues("Retry-After").Single()) > 0);
            return answer;
        }

        for (var i = 0; i < 3; i++)
            Expect(await Verify(api.WrongCode(admin.Secret), "192.0.2.80"), 401);
        // The account waits, even with the right code and from another address.
        Expect(await Verify(api.Code(admin.Secret), "192.0.2.81"), 429, "Too many two-factor attempts for this account. Try again in 15 minutes.");

        // Per address: the address has used 3 of its 5 attempts (a refused attempt is not counted). Another account
        // gets the other 2 there, then even its right code waits; from another address it goes through.
        var repAccount = await api.SetUpRequired(rep.Email, Password);
        api.NextStep();
        var repPending = (await api.Login(rep.Email, Password))["twoFactorToken"].GetString();
        for (var i = 0; i < 2; i++)
            Expect(await Verify(api.WrongCode(repAccount.Secret), "192.0.2.80", repPending), 401);
        Expect(await Verify(api.Code(repAccount.Secret), "192.0.2.80", repPending), 429, "Too many two-factor attempts from this network.");
        Expect(await Verify(api.Code(repAccount.Secret), "192.0.2.82", repPending), 200);
    }

    // ---------- settings ----------

    [Theory]
    [InlineData("TwoFactor:RequiredRoles", "Admin,Owner", "\"Owner\" is not a role")]
    [InlineData("TwoFactor:RequiredRoles", "admin", "\"admin\" is not a role")]
    [InlineData("DataProtection:KeysPath", "", "DataProtection__KeysPath")]
    public void Wrong_two_factor_settings_stop_the_startup(string key, string value, string message)
    {
        using var wrong = Api.WithWebHostBuilder(b => b.UseSetting(key, value));
        var error = Assert.ThrowsAny<Exception>(() => wrong.CreateClient());
        Assert.Contains(message, error.ToString());
    }

    [Fact]
    public void Leaving_Admin_out_of_the_required_roles_is_warned_about()
    {
        var logs = new CapturedLogs();
        using var api = Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("TwoFactor:RequiredRoles", "Representative");
            b.ConfigureLogging(l => l.AddProvider(logs));
        });
        using var client = api.CreateClient();
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.StartsWith("TwoFactor:RequiredRoles does not include Admin"));
    }

    // ---------- logs ----------

    [Fact]
    public async Task Secrets_codes_recovery_codes_and_2FA_tokens_never_reach_the_logs()
    {
        await using var api = new TwoFactorTestApi(Api,
            ("Logging:LogLevel:Default", "Trace"),
            ("Logging:LogLevel:Microsoft.AspNetCore", "Trace"));
        var login = await api.Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var setupToken = login["twoFactorToken"].GetString()!;
        var setup = await api.Call(POST, "/api/auth/2fa/setup", token: setupToken);
        var secret = setup["manualKey"].GetString()!.Replace(" ", "");
        var firstCode = api.Code(secret);
        var confirm = await api.Call(POST, "/api/auth/2fa/confirm", new { code = firstCode }, setupToken);
        var codes = confirm["recoveryCodes"].EnumerateArray().Select(c => c.GetString()!).ToList();
        var admin = new TwoFactorAccount(ApiFactory.AdminEmail, ApiFactory.AdminPassword, secret, codes, "", "");

        var signedIn = await api.SignIn(admin);
        var secondCode = api.Code(secret);
        var pending = (await api.Login(admin.Email, admin.Password))["twoFactorToken"].GetString()!;
        await api.Call(POST, "/api/auth/2fa/verify", new { recoveryCode = codes[0] }, pending);
        await api.Call(POST, "/api/auth/2fa/verify", new { code = api.WrongCode(secret) }, pending);

        var secrets = new List<string>
        {
            secret, setup["manualKey"].GetString()!, setup["otpAuthUri"].GetString()!, Uri.EscapeDataString(setup["otpAuthUri"].GetString()!),
            setupToken, pending, signedIn["accessToken"].GetString()!, signedIn["refreshToken"].GetString()!,
            firstCode, secondCode, ApiFactory.AdminPassword
        };
        secrets.AddRange(codes);
        secrets.AddRange(codes.Select(c => c.Replace("-", "")));

        Assert.Contains(api.Logs.Entries, e => e.Message.Contains("/api/auth/2fa/verify")); // the scan saw the requests
        foreach (var value in secrets)
        {
            // A six-digit code is looked for as a whole number, not inside a trace id or another number.
            var pattern = new System.Text.RegularExpressions.Regex(
                "(?<![0-9A-Za-z])" + System.Text.RegularExpressions.Regex.Escape(value) + "(?![0-9A-Za-z])",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var leak = api.Logs.Entries.FirstOrDefault(e => pattern.IsMatch(e.Message));
            Assert.True(leak.Message is null, $"A log entry of {leak.Category} holds a secret: {leak.Message}");
        }
    }
}
