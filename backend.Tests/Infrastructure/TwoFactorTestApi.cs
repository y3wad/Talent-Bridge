using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using OtpNet;

namespace backend.Tests.Infrastructure;

/// <summary>A clock the test moves by hand; the API's TOTP checks and limits read it (D86).</summary>
public sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>What an account got from setting up 2FA: its secret, its recovery codes and its tokens.</summary>
public record TwoFactorAccount(string Email, string Password, string Secret, IReadOnlyList<string> RecoveryCodes, string AccessToken, string RefreshToken);

/// <summary>
/// An API with two-factor authentication required for Admins and, unless a test sets the default (D123), for
/// Representatives, on the test database, with a manual clock, optional extra settings and captured logs.
/// </summary>
public sealed class TwoFactorTestApi : IAsyncDisposable
{
    public const string RequiredRoles = "Admin,Representative";

    public ManualClock Clock { get; } = new(DateTimeOffset.UtcNow);
    public CapturedLogs Logs { get; } = new();
    public WebApplicationFactory<Program> Factory { get; }
    public HttpClient Client { get; }

    public TwoFactorTestApi(ApiFactory api, params (string Key, string Value)[] settings)
    {
        Factory = api.WithWebHostBuilder(b =>
        {
            b.UseSetting("TwoFactor:RequiredRoles", RequiredRoles);
            foreach (var (key, value) in settings)
                b.UseSetting(key, value);
            b.ConfigureLogging(l => l.AddProvider(Logs));
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(Clock);
            });
        });
        Client = Factory.CreateClient();
    }

    /// <summary>The current code for a secret, at the API's clock (or a step before or after).</summary>
    public string Code(string secret, int stepOffset = 0) =>
        new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp(Clock.GetUtcNow().UtcDateTime.AddSeconds(30 * stepOffset));

    /// <summary>A six-digit code that is certainly not valid now (none of the three accepted steps).</summary>
    public string WrongCode(string secret)
    {
        var valid = new[] { Code(secret, -1), Code(secret), Code(secret, 1) };
        return Enumerable.Range(0, 1_000_000).Select(i => i.ToString("D6")).First(c => !valid.Contains(c));
    }

    /// <summary>Moves to the next 30-second step, so a new code is accepted.</summary>
    public void NextStep() => Clock.Advance(TimeSpan.FromSeconds(30));

    public async Task<Answer> Call(HttpMethod method, string url, object? body = null, string? token = null, string? address = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (address is not null)
            request.Headers.Add(TestClientAddress.Header, address);
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: ApiTest.JsonOptions);
        using var response = await Client.SendAsync(request);
        var answer = await ApiTestReader.Read(response);
        if (answer.Code == 429)
        {
            Assert.True(int.Parse(response.Headers.GetValues("Retry-After").Single()) > 0);
            Assert.False(string.IsNullOrEmpty(answer["traceId"].GetString()));
        }
        return answer;
    }

    public Task<Answer> Login(string email, string password, string? address = null) =>
        Call(HttpMethod.Post, "/api/auth/login", new { email, password }, address: address);

    /// <summary>Signs in a role that must use 2FA and has none yet, and sets it up: setup, then the first code.</summary>
    public async Task<TwoFactorAccount> SetUpRequired(string email, string password)
    {
        var login = await Login(email, password);
        Assert.Equal(200, login.Code);
        Assert.Equal("SetupRequired", login["twoFactor"].GetString());
        return await SetUp(email, password, login["twoFactorToken"].GetString()!);
    }

    /// <summary>
    /// Sets 2FA up with a setup token or a normal access token (sending the password, which a normal token needs,
    /// D87), and returns what the account got.
    /// </summary>
    public async Task<TwoFactorAccount> SetUp(string email, string password, string token)
    {
        var setup = await Call(HttpMethod.Post, "/api/auth/2fa/setup", new { password }, token);
        Assert.Equal(200, setup.Code);
        var secret = setup["manualKey"].GetString()!.Replace(" ", "");
        var confirm = await Call(HttpMethod.Post, "/api/auth/2fa/confirm", new { code = Code(secret) }, token);
        Assert.Equal(200, confirm.Code);
        var codes = confirm["recoveryCodes"].EnumerateArray().Select(c => c.GetString()!).ToList();
        var tokens = confirm["tokens"];
        return tokens.ValueKind == JsonValueKind.Object
            ? new TwoFactorAccount(email, password, secret, codes, tokens.GetProperty("accessToken").GetString()!, tokens.GetProperty("refreshToken").GetString()!)
            : new TwoFactorAccount(email, password, secret, codes, token, "");
    }

    /// <summary>A full sign-in with 2FA on: password, then a code of the next time step.</summary>
    public async Task<Answer> SignIn(TwoFactorAccount account)
    {
        NextStep();
        var login = await Login(account.Email, account.Password);
        Assert.Equal("Required", login["twoFactor"].GetString());
        return await Call(HttpMethod.Post, "/api/auth/2fa/verify", new { code = Code(account.Secret) }, login["twoFactorToken"].GetString());
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }
}

/// <summary>Reads an answer like <see cref="ApiTest"/> does, for helpers outside a test class.</summary>
public static class ApiTestReader
{
    public static async Task<Answer> Read(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        var json = default(JsonElement);
        if (!string.IsNullOrWhiteSpace(text))
        {
            try { json = JsonDocument.Parse(text).RootElement.Clone(); }
            catch (JsonException) { }
        }
        return new Answer(response.StatusCode, json, text);
    }
}
