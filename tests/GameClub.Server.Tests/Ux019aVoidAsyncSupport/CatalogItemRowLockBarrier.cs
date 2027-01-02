using Npgsql;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

/// <summary>Holds <c>FOR UPDATE</c> on a catalog item row from an external connection until released.</summary>
public sealed class CatalogItemRowLockBarrier : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection;
    private readonly NpgsqlTransaction _transaction;
    private bool _released;

    private CatalogItemRowLockBarrier(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        _connection = connection;
        _transaction = transaction;
    }

    public static async Task<CatalogItemRowLockBarrier> HoldAsync(string connectionString, string catalogItemId, CancellationToken ct = default)
    {
        var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        var tx = await conn.BeginTransactionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """SELECT "Id" FROM catalog_items WHERE "Id" = @id FOR UPDATE""",
            conn,
            tx);
        cmd.Parameters.AddWithValue("id", catalogItemId);
        _ = await cmd.ExecuteScalarAsync(ct);
        return new CatalogItemRowLockBarrier(conn, tx);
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
