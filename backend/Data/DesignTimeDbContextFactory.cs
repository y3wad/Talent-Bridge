using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace backend.Data;

/// <summary>
/// Used by <c>dotnet ef</c> and the migrations bundle (D76) instead of Program.cs, so they never run
/// the app's startup checks or need ASPNETCORE_ENVIRONMENT=Development. It reads only the connection
/// string: the ConnectionStrings__Default environment variable first, then the backend's user secrets.
/// Before anything runs it prints the target host and database (never the password or the whole connection
/// string), so a run against the wrong database is visible.
/// Building a bundle also creates the context but never connects, so a missing connection string is not an error
/// here: the factory prints which variable to set, and a command that needs the database then fails.
/// </summary>
public sealed class DesignTimeDbContextFactory(TextWriter output) : IDesignTimeDbContextFactory<AppDbContext>
{
    public const string EnvironmentVariable = "ConnectionStrings__Default";

    /// <summary>The constructor dotnet ef and the bundle use: the target line goes to the console.</summary>
    public DesignTimeDbContextFactory() : this(Console.Out) { }

    public const string MissingMessage =
        "No database connection string. Set the " + EnvironmentVariable + " environment variable, " +
        "or in development run: dotnet user-secrets set \"ConnectionStrings:Default\" \"<connection string>\" (in backend/). " +
        "Building a bundle needs none; applying or listing migrations does.";

    public AppDbContext CreateDbContext(string[] args) =>
        Create(new ConfigurationBuilder()
            .AddUserSecrets<DesignTimeDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build());

    /// <summary>The context for the given configuration; only its ConnectionStrings:Default is read.</summary>
    public AppDbContext Create(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        var options = new DbContextOptionsBuilder<AppDbContext>();
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            output.WriteLine(MissingMessage);
            options.UseNpgsql(); // no connection: enough to build a bundle; anything that connects fails
        }
        else
        {
            output.WriteLine(DescribeTarget(connectionString));
            options.UseNpgsql(connectionString);
        }
        return new AppDbContext(options.Options);
    }

    /// <summary>"Target database: 'name' on host 'host:port'." Only the host, port and database name are read.</summary>
    public static string DescribeTarget(string connectionString)
    {
        var parts = new NpgsqlConnectionStringBuilder(connectionString);
        var host = string.IsNullOrWhiteSpace(parts.Host) ? "(default)" : parts.Host;
        var database = string.IsNullOrWhiteSpace(parts.Database) ? "(default)" : parts.Database;
        return $"Target database: '{database}' on host '{host}:{parts.Port}'.";
    }
}
