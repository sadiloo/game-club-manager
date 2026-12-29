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
