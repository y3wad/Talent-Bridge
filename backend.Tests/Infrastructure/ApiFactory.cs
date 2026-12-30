using backend.Ai;
using backend.Auth;
using backend.Challenges;
using backend.Data;
using backend.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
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
    public const string SigningKey = "talentbridge-tests-signing-key-0123456789-abcdefghij";
    /// <summary>The one browser origin the test API allows (D69).</summary>
    public const string ClientOrigin = "https://app.talentbridge.test";

    public FakeTextAi TextAi { get; } = new();
    public FakeIdAi IdAi { get; } = new();
    public FakeEmailSender Emails { get; } = new();
    public string FilesRoot { get; } = Path.Combine(Path.GetTempPath(), "talentbridge-tests", Guid.NewGuid().ToString("N"));
    /// <summary>The profile pictures (D124).</summary>
    public string PicturesRoot => FilesRoot + "-pictures";
    /// <summary>The Data Protection keys of this test API (D86), next to its files and deleted with them.</summary>
    public string KeysRoot => FilesRoot + "-keys";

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
        foreach (var folder in new[] { FilesRoot, PicturesRoot, KeysRoot })
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", TestDatabase.ConnectionString);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:AdminName", "Test Admin");
        builder.UseSetting("FileStorage:RootPath", FilesRoot);
        builder.UseSetting("Pictures:RootPath", PicturesRoot);
        builder.UseSetting("DataProtection:KeysPath", KeysRoot);
        // The helpers sign Admins and Representatives in many times a second, which replay protection would refuse;
        // the two-factor tests turn the requirement back on in their own API (D86).
        builder.UseSetting("TwoFactor:RequiredRoles", "");
        builder.UseSetting("Verification:ApplyPerIpLimit", ApplyPerIpLimit.ToString());
        builder.UseSetting("Cors:AllowedOrigins:0", ClientOrigin);
        // The helpers sign in many times per test; the limit tests lower these (D70).
        foreach (var limit in new[] { "LoginPerIp", "LoginFailuresPerEmailAndIp", "LoginFailuresPerEmail", "RegisterPerIp", "RegisterPerEmail", "RefreshPerIp",
                     "TwoFactorFailuresPerAccount", "TwoFactorAttemptsPerIp", "PasswordPerIp", "HealthPerIp" })
            builder.UseSetting($"RateLimits:{limit}", "100000");
        builder.UseSetting("Ai:BaseUrl", "");
        builder.UseSetting("Ai:IndexSyncStartupDelay", "1.00:00:00");
        // The jobs of D104 would run in the middle of other tests; their own tests call them.
        builder.UseSetting("Notifications:CheckInterval", "1.00:00:00");
        builder.UseSetting("Email:WaitingInterval", "1.00:00:00");
        builder.UseSetting("IdVerificationAi:BaseUrl", "");
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAiService>();
            services.AddSingleton<IAiService>(TextAi);
            services.RemoveAll<IIdVerificationAi>();
            services.AddSingleton<IIdVerificationAi>(IdAi);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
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
        ForgetKept();
        TextAi.Reset();
        IdAi.Reset();
        Emails.Reset();
        await using (var connection = new NpgsqlConnection(TestDatabase.ConnectionString))
        {
            await connection.OpenAsync();
            try
            {
                // Deleting the few rows a test made takes milliseconds; TRUNCATE of every table took 0.8 s per test (D84).
                await using var delete = new NpgsqlCommand(await EmptyTablesSqlAsync(connection), connection);
                await delete.ExecuteNonQueryAsync();
            }
            catch (PostgresException)
            {
                // A table order the deletes cannot follow (for example a cycle of foreign keys): the slow, sure way.
                await using var list = new NpgsqlCommand(
                    "SELECT string_agg(format('%I', tablename), ', ') FROM pg_tables " +
                    "WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'", connection);
                var tables = (string)(await list.ExecuteScalarAsync())!;
                await using var truncate = new NpgsqlCommand($"TRUNCATE {tables} RESTART IDENTITY CASCADE", connection);
                await truncate.ExecuteNonQueryAsync();
            }
        }
        var config = Services.GetRequiredService<IConfiguration>();
        await AdminSeeder.SeedAsync(Services, config, NullLogger.Instance);
        await CategorySeeder.SeedAsync(Services, NullLogger.Instance);
    }

    /// <summary>Empties the server's memory of answers that it keeps for a while (D105).</summary>
    public void ForgetKept() => ((MemoryCache)Services.GetRequiredService<IMemoryCache>()).Clear();

    private static string? _emptyTablesSql;

    /// <summary>
    /// One batch that deletes every row, children before parents, and restarts every sequence, like
    /// <c>TRUNCATE ... RESTART IDENTITY</c>. The order is read once from the foreign keys of the migrated schema.
    /// </summary>
    private static async Task<string> EmptyTablesSqlAsync(NpgsqlConnection connection)
    {
        if (_emptyTablesSql is not null)
            return _emptyTablesSql;
        const string order = """
            WITH RECURSIVE tables AS (
                SELECT c.oid, c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'public' AND c.relkind = 'r' AND c.relname <> '__EFMigrationsHistory'),
            links AS (
                SELECT DISTINCT conrelid AS child, confrelid AS parent FROM pg_constraint
                WHERE contype = 'f' AND conrelid <> confrelid),
            depth AS (
                SELECT oid, 0 AS level FROM tables
                UNION ALL
                SELECT l.child, d.level + 1 FROM depth d JOIN links l ON l.parent = d.oid WHERE d.level < 50)
            SELECT format('%I', t.relname) FROM tables t JOIN depth d ON d.oid = t.oid
            GROUP BY t.relname ORDER BY max(d.level) DESC, t.relname
            """;
        var tables = new List<string>();
        await using (var query = new NpgsqlCommand(order, connection))
        await using (var reader = await query.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                tables.Add(reader.GetString(0));
        return _emptyTablesSql = string.Concat(tables.Select(t => $"DELETE FROM {t};")) +
            "SELECT setval(s.oid::regclass, 1, false) FROM pg_class s JOIN pg_namespace n ON n.oid = s.relnamespace " +
            "WHERE s.relkind = 'S' AND n.nspname = 'public';";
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
