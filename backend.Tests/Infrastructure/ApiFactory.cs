using backend.Ai;
using backend.Auth;
using backend.Challenges;
using backend.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace backend.Tests.Infrastructure;

/// <summary>
/// Runs the real API in memory against the test database (D61). The "Testing" environment keeps the developer's
/// user secrets out, so every setting is given here, and startup refuses any database but the test one.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@talentbridge.test";
    public const string AdminPassword = "Admin-Test-Passw0rd!";
    /// <summary>The one browser origin the test API allows (D69).</summary>
    public const string ClientOrigin = "https://app.talentbridge.test";

    public FakeTextAi TextAi { get; } = new();
    public FakeIdAi IdAi { get; } = new();
    public string FilesRoot { get; } = Path.Combine(Path.GetTempPath(), "talentbridge-tests", Guid.NewGuid().ToString("N"));

    /// <summary>Per-IP application limit; a separate factory lowers it to test the guard.</summary>
    protected virtual int ApplyPerIpLimit => 100_000;

    public async Task InitializeAsync()
    {
        await TestDatabase.EnsureCreatedAsync();
        _ = Services; // start the host now, so the seeders run against the fresh database
        await ResetAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        try { Directory.Delete(FilesRoot, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", TestDatabase.ConnectionString);
        builder.UseSetting("Jwt:SigningKey", "talentbridge-tests-signing-key-0123456789-abcdefghij");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:AdminName", "Test Admin");
        builder.UseSetting("FileStorage:RootPath", FilesRoot);
        builder.UseSetting("Verification:ApplyPerIpLimit", ApplyPerIpLimit.ToString());
        builder.UseSetting("Cors:AllowedOrigins:0", ClientOrigin);
        // The helpers sign in many times per test; the limit tests lower these (D70).
        foreach (var limit in new[] { "LoginPerIp", "LoginFailuresPerEmailAndIp", "LoginFailuresPerEmail", "RegisterPerIp", "RegisterPerEmail", "RefreshPerIp" })
            builder.UseSetting($"RateLimits:{limit}", "100000");
        builder.UseSetting("Ai:BaseUrl", "");
        builder.UseSetting("Ai:IndexSyncStartupDelay", "1.00:00:00");
        builder.UseSetting("IdVerificationAi:BaseUrl", "");
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAiService>();
            services.AddSingleton<IAiService>(TextAi);
            services.RemoveAll<IIdVerificationAi>();
            services.AddSingleton<IIdVerificationAi>(IdAi);
            services.AddTransient<IStartupFilter, TestClientAddress>();
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        TestDatabase.EnsureTestName(connection);
        return host;
    }

    /// <summary>Empties every table, seeds the Admin and the categories again, and resets the AI fakes.</summary>
    public async Task ResetAsync()
    {
        TextAi.Reset();
        IdAi.Reset();
        await using (var connection = new NpgsqlConnection(TestDatabase.ConnectionString))
        {
            await connection.OpenAsync();
            await using var list = new NpgsqlCommand(
                "SELECT string_agg(format('%I', tablename), ', ') FROM pg_tables " +
                "WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'", connection);
            var tables = (string)(await list.ExecuteScalarAsync())!;
            await using var truncate = new NpgsqlCommand($"TRUNCATE {tables} RESTART IDENTITY CASCADE", connection);
            await truncate.ExecuteNonQueryAsync();
        }
        var config = Services.GetRequiredService<IConfiguration>();
        await AdminSeeder.SeedAsync(Services, config, NullLogger.Instance);
        await CategorySeeder.SeedAsync(Services, NullLogger.Instance);
    }

    /// <summary>A database context on the test database, for direct checks and setup.</summary>
    public AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(TestDatabase.ConnectionString).Options);
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
