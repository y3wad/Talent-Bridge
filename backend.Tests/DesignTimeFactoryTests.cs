using backend.Data;
using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>
/// The design-time factory used by dotnet ef and the migrations bundle (D76): it reads the connection string from
/// ConnectionStrings__Default, ahead of the user secrets, and needs nothing else from the app's startup.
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
            await using var db = new DesignTimeDbContextFactory().CreateDbContext([]);

            // Guard first: a factory that fell back to the user secrets would point at the development database.
            TestDatabase.EnsureTestName(db.Database.GetConnectionString()!);
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        }
        finally
        {
            Environment.SetEnvironmentVariable(DesignTimeDbContextFactory.EnvironmentVariable, previous);
        }
    }
}
