using backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace backend.Tests.Infrastructure;

/// <summary>
/// The separate test database (D61). Its connection string is the backend's own one from user secrets with the
/// database name changed to <c>talentbridge_test</c>, or TALENTBRIDGE_TEST_CONNECTION when set. The database is
/// dropped, created and migrated once per test run; the development database is never touched.
/// Parts of the tests can run at the same time when each has a database of its own: TALENTBRIDGE_TEST_PART is added to the name.
/// </summary>
public static class TestDatabase
{
    public static readonly string DatabaseName = NameFor(Environment.GetEnvironmentVariable("TALENTBRIDGE_TEST_PART"));

    public static string NameFor(string? part) =>
        string.IsNullOrWhiteSpace(part) ? "talentbridge_test"
        : part.Length <= 10 && part.All(char.IsAsciiLetterOrDigit) ? "talentbridge_test_" + part.ToLowerInvariant()
        : throw new InvalidOperationException("TALENTBRIDGE_TEST_PART may have at most 10 letters and digits.");
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static string? _connectionString;

    public static string ConnectionString => _connectionString ?? throw new InvalidOperationException("The test database is not ready.");

    public static async Task EnsureCreatedAsync()
    {
        await Gate.WaitAsync();
        try
        {
            if (_connectionString is not null)
                return;

            var builder = new NpgsqlConnectionStringBuilder(ReadBaseConnectionString()) { Database = DatabaseName };
            var connectionString = builder.ConnectionString;
            EnsureTestName(connectionString);

            var admin = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres", Pooling = false };
            await using (var connection = new NpgsqlConnection(admin.ConnectionString))
            {
                await connection.OpenAsync();
                await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{DatabaseName}\" WITH (FORCE)", connection);
                await drop.ExecuteNonQueryAsync();
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{DatabaseName}\"", connection);
                await create.ExecuteNonQueryAsync();
            }

            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            await using (var db = new AppDbContext(options))
                await db.Database.MigrateAsync();

            _connectionString = connectionString;
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>Refuses any connection string whose database is not the test database.</summary>
    public static void EnsureTestName(string connectionString)
    {
        var database = new NpgsqlConnectionStringBuilder(connectionString).Database;
        if (!string.Equals(database, DatabaseName, StringComparison.Ordinal))
            throw new InvalidOperationException($"Tests may only use the database '{DatabaseName}', not '{database}'.");
    }

    private static string ReadBaseConnectionString()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("TALENTBRIDGE_TEST_CONNECTION");
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
            return fromEnvironment;

        var config = new ConfigurationBuilder().AddUserSecrets(typeof(Program).Assembly, optional: true).Build();
        return config.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "No connection string for tests. Set the backend's user secret ConnectionStrings:Default, or TALENTBRIDGE_TEST_CONNECTION.");
    }
}
