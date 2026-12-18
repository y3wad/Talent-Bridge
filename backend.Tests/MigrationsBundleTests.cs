using System.Diagnostics;
using backend.Data;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>
/// Runs a real migrations bundle (D76), not only the factory behind it: with no ConnectionStrings__Default and no user
/// secrets it must stop with the factory's message, exit non-zero and apply nothing. Building the bundle takes about a
/// minute, so the test is in the slow set, left out of the fast local run; CI runs it.
/// </summary>
[Trait("Category", "Slow")]
public class MigrationsBundleTests(ApiFactory api) : ApiTest(api)
{
    [Fact]
    public async Task Running_the_bundle_without_a_connection_string_stops_and_applies_nothing()
    {
        var repository = RepositoryRoot();
        var work = Directory.CreateTempSubdirectory("talentbridge-bundle-");
        try
        {
            var bundle = Path.Combine(work.FullName, OperatingSystem.IsWindows() ? "efbundle.exe" : "efbundle");

            // dotnet-ef comes from the repository's tool manifest (dotnet-tools.json), pinned to the EF Core version.
            var (restoreExit, restoreOutput) = await Run(Dotnet(), repository, TimeSpan.FromMinutes(3), null, "tool", "restore");
            Assert.True(restoreExit == 0, restoreOutput);
            var (buildExit, buildOutput) = await Run(Dotnet(), repository, TimeSpan.FromMinutes(6), null,
                "tool", "run", "dotnet-ef", "--", "migrations", "bundle", "--project", Path.Combine("backend", "backend.csproj"),
                "--configuration", "Release", "-o", bundle, "--force");
            Assert.True(buildExit == 0 && File.Exists(bundle), buildOutput);

            int appliedBefore;
            await using (var db = TestDb())
                appliedBefore = (await db.Database.GetAppliedMigrationsAsync()).Count();

            // No connection string, and no user secrets either: on a developer machine they would name the dev database.
            var noSecrets = work.CreateSubdirectory("empty-profile").FullName;
            var (exit, output) = await Run(bundle, work.FullName, TimeSpan.FromMinutes(2), environment =>
            {
                environment.Remove(DesignTimeDbContextFactory.EnvironmentVariable);
                environment["APPDATA"] = noSecrets; // user secrets on Windows
                environment["HOME"] = noSecrets;    // user secrets elsewhere
                environment["DOTNET_ROOT"] = Path.GetDirectoryName(Dotnet()) is { Length: > 0 } root ? root : null;
            });

            Assert.NotEqual(0, exit);
            Assert.Contains(DesignTimeDbContextFactory.MissingMessage, output);
            Assert.DoesNotContain("Target database:", output);
            Assert.DoesNotContain("Applying migration", output);
            await using (var db = TestDb())
                Assert.Equal(appliedBefore, (await db.Database.GetAppliedMigrationsAsync()).Count());
        }
        finally
        {
            try { work.Delete(recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static AppDbContext TestDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(TestDatabase.ConnectionString).Options);

    /// <summary>The SDK names its own dotnet in DOTNET_HOST_PATH; on a machine with dotnet on the PATH either works.</summary>
    private static string Dotnet() =>
        Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet";

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "TalentBridge.slnx")))
            folder = folder.Parent;
        Assert.NotNull(folder);
        return folder.FullName;
    }

    private static async Task<(int Exit, string Output)> Run(string file, string folder, TimeSpan limit,
        Action<IDictionary<string, string?>>? environment, params string[] args)
    {
        var start = new ProcessStartInfo(file)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        environment?.Invoke(start.Environment);

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(limit);
        await process.WaitForExitAsync(timeout.Token);
        return (process.ExitCode, await output + await error);
    }
}
