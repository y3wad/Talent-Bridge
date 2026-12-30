using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace backend.Tests;

/// <summary>
/// Startup checks outside Development (D85): the ID image folder and the folder of the profile pictures must be set and writable; AllowedHosts "*" and an
/// empty CORS list are warned about but do not stop the startup. The tests run in the non-Development "Testing" environment.
/// </summary>
public class StartupChecksTests(ApiFactory api) : ApiTest(api)
{
    [Fact]
    public void An_empty_ID_image_folder_stops_the_startup()
    {
        using var empty = Api.WithWebHostBuilder(b => b.UseSetting("FileStorage:RootPath", ""));
        var error = Assert.ThrowsAny<Exception>(() => empty.CreateClient()).ToString();
        Assert.Contains("FileStorage:RootPath is not set", error);
        Assert.Contains("FileStorage__RootPath", error);
    }

    [Fact]
    public void The_profile_pictures_need_a_folder_of_their_own()
    {
        using var empty = Api.WithWebHostBuilder(b => b.UseSetting("Pictures:RootPath", ""));
        var error = Assert.ThrowsAny<Exception>(() => empty.CreateClient()).ToString();
        Assert.Contains("Pictures:RootPath is not set", error);
        Assert.Contains("Pictures__RootPath", error);
        using var same = Api.WithWebHostBuilder(b => b.UseSetting("Pictures:RootPath", Api.FilesRoot));
        error = Assert.ThrowsAny<Exception>(() => same.CreateClient()).ToString();
        Assert.Contains("Pictures:RootPath must not be the folder of the ID images", error);
        Assert.DoesNotContain(Api.FilesRoot, error);
    }

    [Fact]
    public void An_ID_image_folder_the_app_cannot_write_to_stops_the_startup()
    {
        // A "folder" under an existing file can never be created, on Windows and Linux alike.
        var file = Path.Combine(Path.GetTempPath(), $"talentbridge-not-a-folder-{Guid.NewGuid():N}");
        File.WriteAllText(file, "x");
        try
        {
            var path = Path.Combine(file, "private");
            using var blocked = Api.WithWebHostBuilder(b => b.UseSetting("FileStorage:RootPath", path));
            var error = Assert.ThrowsAny<Exception>(() => blocked.CreateClient()).ToString();
            Assert.Contains("is not a folder the app can write to", error);
            Assert.Contains("FileStorage__RootPath", error);
            Assert.DoesNotContain(path, error); // D73: the path itself stays out of the message
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("*", ApiFactory.ClientOrigin, true, false)]
    [InlineData("api.talentbridge.test", "", false, true)]
    [InlineData("api.talentbridge.test", ApiFactory.ClientOrigin, false, false)]
    public void Open_hosts_and_an_empty_CORS_list_are_warned_about_without_stopping_the_startup(
        string allowedHosts, string origin, bool hostsWarning, bool corsWarning)
    {
        var logs = new CapturedLogs();
        using var api = Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("AllowedHosts", allowedHosts);
            b.UseSetting("Cors:AllowedOrigins:0", origin);
            b.ConfigureLogging(l => l.AddProvider(logs));
        });
        using var client = api.CreateClient(); // starts

        var warnings = logs.Entries.Where(e => e.Level == LogLevel.Warning).Select(e => e.Message).ToList();
        Assert.Equal(hostsWarning, warnings.Any(m => m.StartsWith("AllowedHosts is \"*\"")));
        Assert.Equal(corsWarning, warnings.Any(m => m.StartsWith("Cors:AllowedOrigins is empty")));
    }
}
