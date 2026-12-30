using backend.Common;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace backend.Tests;

/// <summary>What every answer of the API tells a browser (D125), errors included.</summary>
public class SecurityHeadersTests(ApiFactory api) : ApiTest(api)
{
    private static string? Of(HttpResponseMessage answer, string header) =>
        answer.Headers.TryGetValues(header, out var values) ? values.Single() : null;

    [Theory]
    [InlineData("/api/universities", 200)]
    [InlineData("/api/categories", 401)]
    [InlineData("/no-such-address", 404)]
    [InlineData("/test/throw", 500)]
    [InlineData("/health", 200)]
    public async Task Every_answer_protects_the_browser_and_is_not_kept(string address, int status)
    {
        await using var failing = Api.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddControllers().AddApplicationPart(typeof(ThrowingTestController).Assembly)));
        using var client = failing.CreateClient();

        using var answer = await client.GetAsync(address);

        Assert.Equal(status, (int)answer.StatusCode);
        Assert.Equal("nosniff", Of(answer, "X-Content-Type-Options"));
        Assert.Equal(SecurityHeaders.ContentPolicy, Of(answer, "Content-Security-Policy"));
        Assert.Contains("no-store", Of(answer, "Cache-Control"));
    }
}
