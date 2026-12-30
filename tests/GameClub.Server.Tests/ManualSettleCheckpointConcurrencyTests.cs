using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GameClub.Server.Tests;

public sealed class ManualSettleLockOptionsTests
{
    [Fact]
    public void default_lock_wait_timeout_is_2000ms_and_non_positive_values_normalize()
    {
        var options = new ManualSettleLockOptions();
        Assert.Equal(2000, options.LockWaitTimeoutMs);

        options.LockWaitTimeoutMs = 0;
        Assert.Equal(2000, options.LockWaitTimeoutMs);

        options.LockWaitTimeoutMs = -100;
        Assert.Equal(2000, options.LockWaitTimeoutMs);
    }
}

[Collection("server")]
public sealed class ManualSettleCheckpointConcurrencyTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    [Fact]
    public async Task machine_manual_settle_waits_for_brief_row_lock_then_creates_one_pending_bill()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedManualSettleAsync("PC-MS-C1M");
        var settle = await RunSettleWhileLockReleasedAsync(
            sessionId,
            () => _api.PostAsJsonAsync($"/api/sessions/{sessionId}/manual-settle", new { }));

        Assert.Equal(HttpStatusCode.OK, settle.StatusCode);
        var body = await settle.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(80_000, body.GetProperty("collectibleToman").GetInt64());
        await AssertResolvedOnceAsync(sessionId);
    }

    [Fact]
    public async Task operator_manual_settle_waits_for_brief_row_lock_then_creates_one_pending_bill()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedManualSettleAsync("PC-MS-C1O");
        var op = await factory.CreateOperatorClientAsync();
        var settle = await RunSettleWhileLockReleasedAsync(
            sessionId,
            () => op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/manual-settle", new { }));

        Assert.Equal(HttpStatusCode.OK, settle.StatusCode);
        var body = await settle.Content.ReadFromJsonAsync<JsonElement>();
        S3TestHelpers.AssertMoney(body, 80_000, 80_000);
        await AssertResolvedOnceAsync(sessionId);
    }

    [Fact]
    public async Task genuine_lock_contention_returns_409_session_busy_within_short_timeout()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedManualSettleAsync("PC-MS-C2");
        using var shortHost = CreateShortTimeoutHost();
        var client = shortHost.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "dev-key");

        await using var locker = await HoldSessionRowAsync(sessionId);
        var sw = Stopwatch.StartNew();
        var settleTask = client.PostAsJsonAsync($"/api/sessions/{sessionId}/manual-settle", new { });
        await WaitUntilLockWaiterAsync();
        var finished = await Task.WhenAny(settleTask, Task.Delay(1500));
        Assert.Same(settleTask, finished);
        var settle = await settleTask;
        sw.Stop();

        Assert.Equal(HttpStatusCode.Conflict, settle.StatusCode);
        var body = await settle.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("session_busy", body.GetProperty("code").GetString());
        Assert.True(sw.ElapsedMilliseconds < 1500, $"timeout path took {sw.ElapsedMilliseconds}ms");
        await AssertStillManualSettleWithoutBillAsync(sessionId);
        await locker.CommitAsync();
    }

    [Fact]
    public async Task operator_genuine_lock_contention_returns_409_session_busy()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedManualSettleAsync("PC-MS-C2O");
        using var shortHost = CreateShortTimeoutHost();
        var login = shortHost.CreateClient();
        var loginResponse = await login.PostAsJsonAsync("/api/operator/auth/login", new { username = "operator", pin = "1111" });
        loginResponse.EnsureSuccessStatusCode();

        await using var locker = await HoldSessionRowAsync(sessionId);
        var settleTask = login.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/manual-settle", new { });
        await WaitUntilLockWaiterAsync();
        var finished = await Task.WhenAny(settleTask, Task.Delay(1500));
        Assert.Same(settleTask, finished);
        var settle = await settleTask;

        Assert.Equal(HttpStatusCode.Conflict, settle.StatusCode);
        var body = await settle.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("session_busy", body.GetProperty("code").GetString());
        await AssertStillManualSettleWithoutBillAsync(sessionId);
        await locker.CommitAsync();
    }

    [Fact]
    public async Task same_connection_lock_timeout_resets_after_commit_and_after_timeout_rollback()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedManualSettleAsync("PC-MS-M5");
        using var shortHost = CreateShortTimeoutHost();

        using (var scope = shortHost.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sessions = scope.ServiceProvider.GetRequiredService<SessionService>();
            await db.Database.OpenConnectionAsync();

            await using var locker = await HoldSessionRowAsync(sessionId);
            var settleTask = sessions.ResolveManualSettleAsync(sessionId, null, default);
            await WaitUntilLockWaiterAsync();
            await locker.CommitAsync();
            var pending = await settleTask;
            Assert.NotNull(pending);
            Assert.Equal("0", await ShowLockTimeoutAsync(db));
        }

        await S3TestHelpers.ResetAsync(factory);
        sessionId = await SeedManualSettleAsync("PC-MS-M5B");
        using (var scope = shortHost.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sessions = scope.ServiceProvider.GetRequiredService<SessionService>();
            await db.Database.OpenConnectionAsync();

            await using var locker = await HoldSessionRowAsync(sessionId);
            var settleTask = sessions.ResolveManualSettleAsync(sessionId, null, default);
            await WaitUntilLockWaiterAsync();
            var ex = await Assert.ThrowsAsync<ApiException>(() => settleTask);
            Assert.Equal(409, ex.Status);
            Assert.Equal("session_busy", ex.Code);
            Assert.Equal("0", await ShowLockTimeoutAsync(db));
            await locker.CommitAsync();
        }
    }

    [Fact]
    public async Task concurrent_checkpoint_and_manual_settle_never_leave_manual_settle_or_duplicate_bills()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedManualSettleAsync("PC-MS-C3A");
        var lastCheckpoint = await ReadLastCheckpointAsync(sessionId);

        await using (var locker = await HoldSessionRowAsync(sessionId))
        {
            var settleTask = _api.PostAsJsonAsync($"/api/sessions/{sessionId}/manual-settle", new { });
            await WaitUntilLockWaiterAsync();
            var checkpointTask = factory.CreateClientWithKey()
                .PostAsJsonAsync($"/api/sessions/{sessionId}/checkpoints", new { });
            var checkpoint = await checkpointTask;
            Assert.Equal(HttpStatusCode.Conflict, checkpoint.StatusCode);
            await locker.CommitAsync();
            var settle = await settleTask;
            Assert.Equal(HttpStatusCode.OK, settle.StatusCode);
        }

        await AssertResolvedOnceAsync(sessionId);
        Assert.Equal(lastCheckpoint, await ReadLastCheckpointAsync(sessionId));

        await S3TestHelpers.ResetAsync(factory);
        sessionId = await SeedManualSettleAsync("PC-MS-C3B");
        lastCheckpoint = await ReadLastCheckpointAsync(sessionId);
        var settleFirst = _api.PostAsJsonAsync($"/api/sessions/{sessionId}/manual-settle", new { });
        var checkpointLate = factory.CreateClientWithKey()
            .PostAsJsonAsync($"/api/sessions/{sessionId}/checkpoints", new { });
        await Task.WhenAll(settleFirst, checkpointLate);
        var settleResponse = await settleFirst;
        var checkpointResponse = await checkpointLate;
        Assert.Equal(HttpStatusCode.OK, settleResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, checkpointResponse.StatusCode);
        var checkpointBody = await checkpointResponse.Content.ReadFromJsonAsync<JsonElement>();
        var checkpointCode = checkpointBody.GetProperty("code").GetString();
        Assert.True(checkpointCode is "closed" or "session_busy" or "manual_settle", checkpointCode);
        await AssertResolvedOnceAsync(sessionId);
        Assert.Equal(lastCheckpoint, await ReadLastCheckpointAsync(sessionId));
    }

    [Fact]
    public async Task concurrent_manual_settle_only_one_succeeds_then_confirm_creates_one_invoice()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedManualSettleAsync("PC-MS-H7");
        var first = factory.CreateClientWithKey().PostAsJsonAsync($"/api/sessions/{sessionId}/manual-settle", new { });
        var second = factory.CreateClientWithKey().PostAsJsonAsync($"/api/sessions/{sessionId}/manual-settle", new { });
        await Task.WhenAll(first, second);
        var responses = new[] { await first, await second };
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var loserBody = await loser.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("not_manual_settle", loserBody.GetProperty("code").GetString());
        await AssertResolvedOnceAsync(sessionId);

        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.ConfirmCashAsync(op, sessionId, 80_000);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Invoices.CountAsync(i => i.SessionId == sessionId));
        Assert.Equal(SessionStatus.Closed, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
    }

    [Fact]
    public async Task settle_reads_manual_settle_committed_while_waiting_on_row_lock()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedOpenPcSessionAsync("PC-MS-M8");

        await using var conn = new NpgsqlConnection(factory.ConnectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();
        await using (var update = new NpgsqlCommand(
            """UPDATE sessions SET "Status" = 'ManualSettle', "ManualSettleReason" = 'rejected_checkpoint' WHERE "Id" = @id""",
            conn,
            tx))
        {
            update.Parameters.AddWithValue("id", sessionId);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
        }

        var settleTask = _api.PostAsJsonAsync($"/api/sessions/{sessionId}/manual-settle", new { });
        await WaitUntilLockWaiterOrCompletedAsync(settleTask);
        await tx.CommitAsync();
        var settle = await settleTask;

        Assert.Equal(HttpStatusCode.OK, settle.StatusCode);
        await AssertResolvedOnceAsync(sessionId);
    }

    [Fact]
    public async Task checkpoint_still_fails_nowait_immediately_when_row_is_locked()
    {
        await S3TestHelpers.ResetAsync(factory);
        var sessionId = await SeedOpenPcSessionAsync("PC-MS-C4");
        await using var locker = await HoldSessionRowAsync(sessionId);
        var sw = Stopwatch.StartNew();
        var checkpoint = await _api.PostAsJsonAsync($"/api/sessions/{sessionId}/checkpoints", new { });
        sw.Stop();

        Assert.Equal(HttpStatusCode.Conflict, checkpoint.StatusCode);
        var body = await checkpoint.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("session_busy", body.GetProperty("code").GetString());
        Assert.True(sw.ElapsedMilliseconds < 1000, $"checkpoint waited {sw.ElapsedMilliseconds}ms");
        await locker.CommitAsync();
    }

    private ShortTimeoutFactory CreateShortTimeoutHost()
        => new(factory.ConnectionString);

    private sealed class ShortTimeoutFactory : GameClubWebApplicationFactory
    {
        public ShortTimeoutFactory(string connectionString)
        {
            ConnectionStringOverride = connectionString;
            PreserveDatabaseOnBootstrap = true;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<ManualSettleLockOptions>(o => o.LockWaitTimeoutMs = 250);
            });
        }
    }

    private async Task<HttpResponseMessage> RunSettleWhileLockReleasedAsync(
        Guid sessionId,
        Func<Task<HttpResponseMessage>> startSettle)
    {
        await using var locker = await HoldSessionRowAsync(sessionId);
        var settleTask = startSettle();
        await WaitUntilLockWaiterOrCompletedAsync(settleTask);
        await locker.CommitAsync();
        return await settleTask;
    }

    private async Task<LockedSession> HoldSessionRowAsync(Guid sessionId)
    {
        var conn = new NpgsqlConnection(factory.ConnectionString);
        await conn.OpenAsync();
        var tx = await conn.BeginTransactionAsync();
        await using var cmd = new NpgsqlCommand(
            """SELECT "Id" FROM sessions WHERE "Id" = @id FOR UPDATE""",
            conn,
            tx);
        cmd.Parameters.AddWithValue("id", sessionId);
        _ = await cmd.ExecuteScalarAsync();
        return new LockedSession(conn, tx);
    }

    private async Task WaitUntilLockWaiterOrCompletedAsync(Task settleTask)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (settleTask.IsCompleted)
            {
                return;
            }

            if (await HasLockWaiterAsync())
            {
                return;
            }

            await Task.Delay(15);
        }

        throw new TimeoutException("Timed out waiting for a PostgreSQL lock waiter.");
    }

    private async Task WaitUntilLockWaiterAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (await HasLockWaiterAsync())
            {
                return;
            }

            await Task.Delay(15);
        }

        throw new TimeoutException("Timed out waiting for a PostgreSQL lock waiter.");
    }

    private async Task<bool> HasLockWaiterAsync()
    {
        await using var conn = new NpgsqlConnection(factory.ConnectionString);
        await conn.OpenAsync();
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
        return await cmd.ExecuteScalarAsync() is true;
    }

    private static async Task<string> ShowLockTimeoutAsync(AppDbContext db)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SHOW lock_timeout";
        return (string)(await cmd.ExecuteScalarAsync() ?? "");
    }

    private async Task<Guid> SeedManualSettleAsync(string stationId)
    {
        var sessionId = await SeedOpenPcSessionAsync(stationId);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        (await _api.PostAsJsonAsync($"/api/sessions/{sessionId}/checkpoints", new { at = S3TestHelpers.T(2026, 6, 3, 15, 0) }))
            .EnsureSuccessStatusCode();
        (await _api.PostAsJsonAsync($"/api/sessions/{sessionId}/checkpoints", new { at = S3TestHelpers.T(2026, 6, 3, 14, 30) }))
            .EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(SessionStatus.ManualSettle, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
        return sessionId;
    }

    private async Task<Guid> SeedOpenPcSessionAsync(string stationId)
    {
        (await _api.PostAsJsonAsync("/api/stations", new { id = stationId, name = stationId, groupId = PilotSeed.PcNormalGroupId }))
            .EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var start = await _api.PostAsJsonAsync("/api/sessions", new { stationId, playerCount = 1 });
        start.EnsureSuccessStatusCode();
        return (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task AssertResolvedOnceAsync(Guid sessionId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.Sessions.AsNoTracking().SingleAsync(s => s.Id == sessionId);
        Assert.Equal(SessionStatus.AwaitingPayment, session.Status);
        Assert.Null(session.ManualSettleReason);
        Assert.Equal(1, await db.PendingBills.CountAsync(b => b.SessionId == sessionId));
        Assert.Equal(1, await db.AuditLog.CountAsync(a => a.Action == "session.manual_settle_resolve"));
    }

    private async Task AssertStillManualSettleWithoutBillAsync(Guid sessionId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.Sessions.AsNoTracking().SingleAsync(s => s.Id == sessionId);
        Assert.Equal(SessionStatus.ManualSettle, session.Status);
        Assert.Equal(0, await db.PendingBills.CountAsync(b => b.SessionId == sessionId));
    }

    private async Task<DateTime?> ReadLastCheckpointAsync(Guid sessionId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Sessions.AsNoTracking().Where(s => s.Id == sessionId).Select(s => s.LastCheckpointUtc).SingleAsync();
    }

    private sealed class LockedSession(NpgsqlConnection connection, NpgsqlTransaction transaction) : IAsyncDisposable
    {
        public async Task CommitAsync()
        {
            await transaction.CommitAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
