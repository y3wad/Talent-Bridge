using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using static backend.Tests.Infrastructure.ApiTest;

namespace backend.Tests.Infrastructure;

/// <summary>An API with a clock the test moves, captured logs and its own counters, on the shared fake mail server.</summary>
public sealed class EmailApi : IAsyncDisposable
{
    public ManualClock Clock { get; } = new(DateTimeOffset.UtcNow);
    public CapturedLogs Logs { get; } = new();
    public FakeEmailSender Emails { get; }
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public EmailApi(ApiFactory api, params (string Key, string Value)[] settings)
    {
        Emails = api.Emails;
        _factory = api.WithWebHostBuilder(b =>
        {
            foreach (var level in new[] { "Default", "Microsoft.AspNetCore", "Microsoft.Extensions.Diagnostics.HealthChecks" })
                b.UseSetting($"Logging:LogLevel:{level}", "Trace");
            foreach (var (key, value) in settings)
                b.UseSetting(key, value);
            b.ConfigureLogging(l => l.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(Clock);
            });
        });
        _client = _factory.CreateClient();
    }

    public async Task<Answer> Call(string url, object body, string address = "192.0.2.1", string? bearer = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = body as HttpContent ?? JsonContent.Create(body, body.GetType(), options: JsonOptions)
        };
        request.Headers.Add(TestClientAddress.Header, address);
        if (bearer is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using var response = await _client.SendAsync(request);
        var answer = await Read(response);
        if (answer.Code == 429)
            RetryAfter = int.Parse(response.Headers.GetValues("Retry-After").Single());
        return answer;
    }

    /// <summary>The last 429's Retry-After, in seconds.</summary>
    public int RetryAfter { get; private set; }

    public Task<Answer> Ask(string email, int? universityId = null, string language = "en", string address = "192.0.2.1") =>
        Call("/api/auth/email-code", new { email, universityId, language }, address);

    /// <summary>Asks for a code and returns its attempt and the code from the email.</summary>
    public async Task<(Guid Attempt, string Code)> Code(string email, int? universityId = null, string address = "192.0.2.1")
    {
        var answer = await Ask(email, universityId, address: address);
        Expect(answer, 200);
        return (answer["attemptId"].GetGuid(), Emails.CodeFor(email));
    }

    /// <summary>The site's own services, for what no request shows.</summary>
    public IServiceProvider Services => _factory.Services;

    public Task<Answer> Confirm(Guid attemptId, string code) => Call("/api/auth/email-code/confirm", new { attemptId, code });

    public async Task<string> Proof(string email, int? universityId = null)
    {
        var (attempt, code) = await Code(email, universityId);
        var answer = await Confirm(attempt, code);
        Expect(answer, 200);
        return answer["emailProof"].GetString()!;
    }

    public Task<Answer> Register(string email, int universityId, string? emailProof) =>
        Call("/api/auth/register", new { email, password = Password, fullName = "Lina Haddad", organizationId = universityId, emailProof });

    public Task<Answer> Apply(string email, int universityId, string? emailProof, string password = Password)
    {
        var image = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, .. new byte[200]]);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var form = new MultipartFormDataContent
        {
            { new StringContent(email), "email" }, { new StringContent(password), "password" }, { new StringContent("Hala Nasser"), "fullName" },
            { new StringContent(universityId.ToString()), "universityId" }, { image, "proof", "id.jpg" }
        };
        if (emailProof is not null)
            form.Add(new StringContent(emailProof), "emailProof");
        return Call("/api/verifications", form);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
