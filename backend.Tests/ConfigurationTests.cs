using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace backend.Tests;

/// <summary>
/// Production configuration (D75): a missing or empty secret stops the startup with a message that names both the
/// development source (user secrets) and the production one (the environment variable).
/// </summary>
public class ConfigurationTests(ApiFactory api) : ApiTest(api)
{
    [Theory]
    [InlineData("ConnectionStrings:Default", "", "ConnectionStrings__Default")]
    [InlineData("ConnectionStrings:Default", "   ", "ConnectionStrings__Default")]
    [InlineData("Jwt:SigningKey", "", "Jwt__SigningKey")]
    [InlineData("Jwt:SigningKey", "too-short-for-hmac", "Jwt__SigningKey")]
    public void A_missing_secret_stops_the_startup_and_names_its_variable(string key, string value, string variable)
    {
        using var missing = Api.WithWebHostBuilder(b => b.UseSetting(key, value));
        var error = Assert.ThrowsAny<Exception>(() => missing.CreateClient());
        Assert.Contains(variable, error.ToString());
        Assert.Contains("dotnet user-secrets", error.ToString());
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("61")]
    public void A_grace_window_outside_0_to_60_seconds_stops_the_startup(string seconds)
    {
        using var wrong = Api.WithWebHostBuilder(b => b.UseSetting("Jwt:RefreshReuseGraceSeconds", seconds));
        var error = Assert.ThrowsAny<Exception>(() => wrong.CreateClient());
        Assert.Contains("Jwt:RefreshReuseGraceSeconds must be from 0 (off) to 60", error.ToString());
    }
}
