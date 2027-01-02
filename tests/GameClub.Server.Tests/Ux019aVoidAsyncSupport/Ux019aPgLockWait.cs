using Npgsql;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

internal static class Ux019aPgLockWait
{
    public static async Task WaitUntilLockWaiterAsync(string connectionString, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            if (await HasLockWaiterAsync(connectionString, ct))
            {
                return;
            }

            await Task.Delay(15, ct);
        }

        throw new TimeoutException("Timed out waiting for a PostgreSQL lock waiter.");
    }

    public static async Task WaitUntilUngrantedPeerLockWhileWorkPendingAsync(Task work, string connectionString, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            if (work.IsCompleted)
            {
                throw new InvalidOperationException("Work completed while peer lock wait was expected in pg_locks.");
            }

            if (await HasUngrantedPeerLockAsync(connectionString, ct))
            {
                return;
            }

            await Task.Delay(15, ct);
        }

        throw new TimeoutException("Timed out waiting for an ungranted pg_locks row while work stayed pending.");
    }

    public static async Task<bool> HasUngrantedPeerLockAsync(string connectionString, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT EXISTS (
              SELECT 1
              FROM pg_locks
              WHERE NOT granted
                AND pid <> pg_backend_pid()
            )
            """,
            conn);
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    public static async Task WaitUntilLockWaiterOrCompletedAsync(Task work, string connectionString, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            if (work.IsCompleted)
            {
                return;
            }

            if (await HasLockWaiterAsync(connectionString, ct))
            {
                return;
            }

            await Task.Delay(15, ct);
        }

        throw new TimeoutException("Timed out waiting for a PostgreSQL lock waiter or work completion.");
    }

    public static async Task WaitUntilUngrantedAdvisoryWaiterAsync(string connectionString, int key, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            var waiters = await GetUngrantedAdvisoryWaiterPidsAsync(connectionString, key, ct);
            if (waiters.Count > 0)
            {
                return;
            }

            await Task.Delay(15, ct);
        }

        throw new TimeoutException("Timed out waiting for an ungranted advisory lock waiter.");
    }

    public static async Task WaitUntilInvoiceForUpdateWaiterAsync(string connectionString, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            if (await HasInvoiceRelationLockWaiterAsync(connectionString, ct))
            {
                return;
            }

            await Task.Delay(15, ct);
        }

        throw new TimeoutException("Timed out waiting for an invoices relation lock waiter.");
    }

    public static async Task<bool> HasLockWaiterAsync(string connectionString, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT EXISTS (
              SELECT 1
              FROM pg_stat_activity
              WHERE datname = current_database()
                AND pid <> pg_backend_pid()
                AND wait_event_type = 'Lock'
            )
            """,
            conn);
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    public static async Task<bool> HasAdvisoryXactLockAsync(string connectionString, int key, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT EXISTS (
              SELECT 1
              FROM pg_locks
              WHERE locktype = 'advisory'
                AND classid = 0
                AND objid = @key
                AND granted = true
            )
            """,
            conn);
        cmd.Parameters.AddWithValue("key", key);
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    public static async Task<bool> HasCatalogItemRelationLockWaiterAsync(string connectionString, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT EXISTS (
              SELECT 1
              FROM pg_locks l
              WHERE NOT l.granted
                AND l.pid <> pg_backend_pid()
                AND (
                  l.locktype = 'tuple'
                  OR (
                    l.locktype = 'relation'
                    AND l.relation = to_regclass('public.catalog_items')
                  )
                )
            )
            """,
            conn);
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    public static async Task<bool> HasInvoiceRelationLockWaiterAsync(string connectionString, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT EXISTS (
              SELECT 1
              FROM pg_locks l
              JOIN pg_class c ON c.oid = l.relation
              WHERE l.locktype = 'relation'
                AND c.relname = 'invoices'
                AND l.granted = false
            )
            """,
            conn);
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    public static async Task<IReadOnlyList<int>> GetUngrantedAdvisoryWaiterPidsAsync(string connectionString, int key, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT l.pid
            FROM pg_locks l
            WHERE l.locktype = 'advisory'
              AND l.classid = 0
              AND l.objid = @key
              AND l.granted = false
            """,
            conn);
        cmd.Parameters.AddWithValue("key", key);
        var pids = new List<int>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            pids.Add(reader.GetInt32(0));
        }

        return pids;
    }

    public static async Task<bool> PidHoldsGrantedRelationLockAsync(
        string connectionString,
        int pid,
        string relationName,
        CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT EXISTS (
              SELECT 1
              FROM pg_locks l
              JOIN pg_class c ON c.oid = l.relation
              WHERE l.pid = @pid
                AND l.locktype = 'relation'
                AND c.relname = @rel
                AND l.granted = true
            )
            """,
            conn);
        cmd.Parameters.AddWithValue("pid", pid);
        cmd.Parameters.AddWithValue("rel", relationName);
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    public static async Task<bool> HasDeadlockErrorAsync(string connectionString, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT EXISTS (
              SELECT 1
              FROM pg_stat_activity
              WHERE datname = current_database()
                AND state = 'idle in transaction (aborted)'
            )
            """,
            conn);
        return await cmd.ExecuteScalarAsync(ct) is true;
    }
}
