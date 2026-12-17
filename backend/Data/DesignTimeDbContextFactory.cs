using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace backend.Data;

/// <summary>
/// Used by <c>dotnet ef</c> and the migrations bundle (D76) instead of Program.cs, so they never run
/// the app's startup checks or need ASPNETCORE_ENVIRONMENT=Development. It reads only the connection
/// string: the ConnectionStrings__Default environment variable first, then the backend's user secrets.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public const string EnvironmentVariable = "ConnectionStrings__Default";

    public AppDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<DesignTimeDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"No database connection string. Set the {EnvironmentVariable} environment variable, " +
                "or in development run: dotnet user-secrets set \"ConnectionStrings:Default\" \"<connection string>\" (in backend/).");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new AppDbContext(options);
    }
}
