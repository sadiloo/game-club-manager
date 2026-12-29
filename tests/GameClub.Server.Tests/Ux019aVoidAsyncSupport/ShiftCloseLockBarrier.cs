using GameClub.Server.Operator;
using Npgsql;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

/// <summary>
/// Blocks shift close on the open shift row or a working-day advisory lock (M-V02).
/// </summary>
public sealed class ShiftCloseLockBarrier : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection;
    private readonly NpgsqlTransaction _transaction;
    private bool _released;

    private ShiftCloseLockBarrier(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        _connection = connection;
        _transaction = transaction;
    }

    public static async Task<ShiftCloseLockBarrier> HoldOpenShiftRowAsync(string connectionString, CancellationToken ct = default)
    {
        var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        var tx = await conn.BeginTransactionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """SELECT "Id" FROM shifts WHERE "Status" = 'Open' ORDER BY "OpenedAtUtc" DESC LIMIT 1 FOR UPDATE""",
            conn,
            tx);
        _ = await cmd.ExecuteScalarAsync(ct);
        return new ShiftCloseLockBarrier(conn, tx);
    }

    public static async Task<ShiftCloseLockBarrier> HoldWorkingDayAdvisoryAsync(string connectionString, CancellationToken ct = default)
    {
        var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        var tx = await conn.BeginTransactionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "SELECT pg_advisory_xact_lock(@key)",
            conn,
            tx);
        cmd.Parameters.AddWithValue("key", WorkingDayAdvisoryLocks.CloseKey);
        _ = await cmd.ExecuteScalarAsync(ct);
        return new ShiftCloseLockBarrier(conn, tx);
    }

    public static async Task<ShiftCloseLockBarrier> HoldCustomerMemberAsync(string connectionString, Guid customerId, CancellationToken ct = default)
    {
        var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        var tx = await conn.BeginTransactionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """SELECT "CustomerId" FROM customer_members WHERE "CustomerId" = @id FOR UPDATE""",
            conn,
            tx);
        cmd.Parameters.AddWithValue("id", customerId);
        _ = await cmd.ExecuteScalarAsync(ct);
        return new ShiftCloseLockBarrier(conn, tx);
    }

    public async Task ReleaseAsync(CancellationToken ct = default)
    {
        if (_released)
        {
            return;
        }

        _released = true;
        await _transaction.CommitAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (!_released)
        {
            await _transaction.RollbackAsync();
        }

        await _transaction.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
