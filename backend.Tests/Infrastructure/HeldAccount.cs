using Npgsql;

namespace backend.Tests.Infrastructure;

/// <summary>
/// Holds an account's row from outside the API, like another request in the middle of its change (D94). Requests that
/// need the row wait until <see cref="ReleaseAsync"/>, in the order they came, so a test decides who goes first.
/// </summary>
public sealed class HeldAccount : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection = new(TestDatabase.ConnectionString);
    private readonly string _email;
    private NpgsqlTransaction? _transaction;

    private HeldAccount(string email) => _email = email;

    public static async Task<HeldAccount> TakeAsync(string email)
    {
        var held = new HeldAccount(email);
        await held._connection.OpenAsync();
        held._transaction = await held._connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand("SELECT 1 FROM \"Accounts\" WHERE \"Email\" = @email FOR UPDATE", held._connection, held._transaction);
        command.Parameters.AddWithValue("email", email);
        Assert.NotNull(await command.ExecuteScalarAsync());
        return held;
    }

    /// <summary>Changes the account; the waiting requests see it after the release.</summary>
    public async Task SetAsync(string column, object? value)
    {
        await using var command = new NpgsqlCommand($"UPDATE \"Accounts\" SET \"{column}\" = @value WHERE \"Email\" = @email", _connection, _transaction);
        command.Parameters.AddWithValue("value", value ?? DBNull.Value);
        command.Parameters.AddWithValue("email", _email);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    /// <summary>Waits until that many requests are stopped at a lock in the database.</summary>
    public static async Task WaitForWaitingAsync(int count)
    {
        await using var connection = new NpgsqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", connection);
        for (var i = 0; i < 400; i++)
        {
            if ((long)(await command.ExecuteScalarAsync())! >= count)
                return;
            await Task.Delay(25);
        }
        Assert.Fail($"Not {count} requests waited for the account's row within 10 seconds.");
    }

    public async Task ReleaseAsync()
    {
        await _transaction!.CommitAsync();
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
            await _transaction.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
