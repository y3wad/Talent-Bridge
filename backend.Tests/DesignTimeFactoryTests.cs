using backend.Data;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace backend.Tests;

/// <summary>
/// The design-time factory used by dotnet ef and the migrations bundle (D76): it reads the connection string from
/// ConnectionStrings__Default, ahead of the user secrets, needs nothing else from the app's startup, and prints the
/// target host and database (never the password) before anything runs.
/// </summary>
public class DesignTimeFactoryTests(ApiFactory api) : ApiTest(api)
{
    [Fact]
    public async Task The_connection_string_comes_from_the_environment_variable()
    {
        // The same value the shared API already uses, so another test reading the variable meanwhile sees nothing new.
        var previous = Environment.GetEnvironmentVariable(DesignTimeDbContextFactory.EnvironmentVariable);
        Environment.SetEnvironmentVariable(DesignTimeDbContextFactory.EnvironmentVariable, TestDatabase.ConnectionString);
        try
        {
            var output = new StringWriter();
            await using var db = new DesignTimeDbContextFactory(output).CreateDbContext([]);

            // Guard first: a factory that fell back to the user secrets would point at the development database.
            TestDatabase.EnsureTestName(db.Database.GetConnectionString()!);
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());

            var expected = new NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString);
            Assert.Equal($"Target database: '{TestDatabase.DatabaseName}' on host '{expected.Host}:{expected.Port}'.", output.ToString().Trim());
        }
        finally
        {
            Environment.SetEnvironmentVariable(DesignTimeDbContextFactory.EnvironmentVariable, previous);
        }
    }

    [Fact]
    public async Task Without_a_connection_string_it_says_what_to_set_and_never_connects()
    {
        // Building a bundle (in Docker or CI, where no user secrets exist) creates the context without a connection string.
        var output = new StringWriter();
        var empty = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        await using var db = new DesignTimeDbContextFactory(output).Create(empty);

        Assert.Equal(DesignTimeDbContextFactory.MissingMessage, output.ToString().Trim());
        Assert.Contains("ConnectionStrings__Default", output.ToString());
        Assert.True(string.IsNullOrEmpty(db.Database.GetConnectionString()));
        Assert.NotEmpty(db.Database.GetMigrations()); // the model and migrations are still there for the bundle
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public void The_target_line_shows_only_the_host_and_the_database()
    {
        var line = DesignTimeDbContextFactory.DescribeTarget(
            "Host=db.internal;Port=5433;Database=talentbridge;Username=tb_migrate;Password=not-to-be-printed-7Qx");

        Assert.Equal("Target database: 'talentbridge' on host 'db.internal:5433'.", line);
        Assert.DoesNotContain("not-to-be-printed-7Qx", line);
        Assert.DoesNotContain("tb_migrate", line);
    }
}
