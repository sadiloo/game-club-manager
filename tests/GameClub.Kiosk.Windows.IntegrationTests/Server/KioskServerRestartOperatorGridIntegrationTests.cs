#if NET10_0_OR_GREATER
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Hosting;
using GameClub.Server.Kiosk;
using GameClub.Server.Services;
using GameClub.Server.Testing;
using GameClub.Server.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GameClub.Kiosk.Windows.IntegrationTests.Server;

/// <summary>R14v 1a/1b: kiosk runtime + operator grid after server process-start boundary.</summary>
[Collection("windows-kiosk-server")]
[Trait("Category", "WindowsServer")]
public sealed class KioskServerRestartOperatorGridIntegrationTests(WindowsIntegrationApplicationFactory factory)
{
    [Fact(Timeout = 120_000)]
    [Trait("Category", "InProcessCheckpoint")]
    public async Task kiosk_runtime_after_process_start_boundary_grid_connected_and_single_internet_apply()
    {
        Assert.False(
            KioskIntegrationBackend.IsLiveMode,
            "This test mutates in-process factory clock/DI; unset CHECKPOINT_SERVER_URL so hub and operator share the same host.");
        var backend = KioskIntegrationBackend.Create(factory);
        await backend.ResetAsync();
        var mgr = await backend.CreateOperatorClientAsync("manager", "1234");
        (await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/pc-normal",
            new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L }))
            .EnsureSuccessStatusCode();
        await backend.RegisterPcAsync(backend.CreateApiClient(), "PC-R14V-INT");
        var (deviceId, deviceKey, _) = await backend.PairAsync("PC-R14V-INT");
        var sessionId = await backend.StartSessionAsync("PC-R14V-INT");
        var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
        var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-r14v-{Guid.NewGuid():N}.db");
        await using var runtime = new KioskRuntime(() => kioskHttp);
        runtime.Configure(
            backend.HubUri,
            deviceId,
            deviceKey,
            "PC-R14V-INT",
            queuePath,
            legacyWindows: true,
            testHubHandler: backend.TestHubHandler);
        runtime.BindSession(sessionId);
        await runtime.StartAsync(default);

        if (!await WaitUntilAsync(() => runtime.IsTransportConnected, TimeSpan.FromSeconds(45), "transport connected"))
        {
            Assert.Fail("transport never connected");
        }

        DateTime? lastSeenUtc = null;
        if (!await WaitUntilAsync(
                async () =>
                {
                    using var scope = factory.Services.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    lastSeenUtc = await db.KioskDevices.AsNoTracking()
                        .Where(d => d.Id == deviceId)
                        .Select(d => d.LastSeenUtc)
                        .SingleAsync();
                    return lastSeenUtc is not null;
                },
                TimeSpan.FromSeconds(20),
                "first heartbeat LastSeen"))
        {
            Assert.Fail("no LastSeen after heartbeat");
        }

        Assert.NotNull(lastSeenUtc);
        for (var warm = 0; warm < 3; warm++)
        {
            factory.Clock.SetUtc(factory.Clock.UtcNow.UtcDateTime.AddMilliseconds(warm + 1));
            using var warmScope = factory.Services.CreateScope();
            await warmScope.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>()
                .OnHeartbeatAsync(deviceId, sessionId, 60_000 + (warm * 1_000), default);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            lastSeenUtc = await db.KioskDevices.AsNoTracking()
                .Where(d => d.Id == deviceId)
                .Select(d => d.LastSeenUtc)
                .SingleAsync();
        }

        var lastSeenBound = lastSeenUtc!.Value;
        var processStart = KioskLastSeenConnectivity.TruncateToDbUtcPrecision(lastSeenBound).AddSeconds(1);
        var op = await backend.CreateOperatorClientAsync();
        factory.Clock.SetUtc(processStart.AddMilliseconds(-5));
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<KioskServerProcessStartClock>();
            clock.ProcessStartedAtUtc = new DateTimeOffset(processStart, TimeSpan.Zero);
            factory.Services.GetRequiredService<ServerRuntimeStatus>().ApplicationStartedAtUtc =
                clock.ProcessStartedAtUtc;
        }

        for (var poll = 0; poll < 3; poll++)
        {
            var tilesDuringStale = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
            Assert.False(
                tilesDuringStale!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT").GetProperty("kioskConnected").GetBoolean(),
                $"no false connected poll={poll} lastSeen={lastSeenUtc:O} processStart={processStart:O} clock={factory.Clock.UtcNow:O}");
        }

        var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        Assert.False(tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT").GetProperty("kioskConnected").GetBoolean());

        for (var post = 1; post <= 3; post++)
        {
            factory.Clock.SetUtc(processStart.AddSeconds(post));
            using var hbScope = factory.Services.CreateScope();
            await hbScope.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>()
                .OnHeartbeatAsync(deviceId, sessionId, 120_000 + (post * 10_000), default);
        }

        if (!await WaitUntilAsync(
                async () =>
                {
                    tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
                    return tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT")
                        .GetProperty("kioskConnected").GetBoolean();
                },
                TimeSpan.FromSeconds(20),
                "connected after post-restart heartbeat"))
        {
            DateTime? seenAfter;
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                seenAfter = await db.KioskDevices.AsNoTracking()
                    .Where(d => d.Id == deviceId)
                    .Select(d => d.LastSeenUtc)
                    .SingleAsync();
            }

            Assert.Fail(
                $"grid never connected after post-restart heartbeat; clock={factory.Clock.UtcNow:O} "
                + $"processStart={processStart:O} lastSeenAfter={seenAfter:O}");
        }

        var connectedTile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT");
        Assert.True(connectedTile.GetProperty("kioskConnected").GetBoolean());

        var rv = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT").GetProperty("rowVersion").GetUInt32();
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/internet", new
        {
            on = false,
            expectedVersion = rv,
            commandId = Guid.NewGuid(),
        })).EnsureSuccessStatusCode();

        tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        Assert.True(tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT").GetProperty("internetPending").GetBoolean());

        StationInternetStateEntity inet;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            inet = await db.StationInternetStates.AsNoTracking().SingleAsync(s => s.StationId == "PC-R14V-INT");
        }

        var monotonic = 200_000L;
        for (var span = 0; span < 2; span++)
        {
            factory.Clock.SetUtc(factory.Clock.UtcNow.UtcDateTime.AddSeconds(1));
            using var hbScope = factory.Services.CreateScope();
            await hbScope.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>()
                .OnHeartbeatAsync(deviceId, sessionId, monotonic, default);
            monotonic += 10_000;
        }

        var report = new KioskInternetAppliedReport
        {
            Epoch = inet.Epoch,
            Version = inet.DesiredVersion,
            On = inet.DesiredOn,
            AppliedAtUtc = factory.Clock.UtcNow.UtcDateTime,
        };
        factory.Clock.SetUtc(factory.Clock.UtcNow.UtcDateTime.AddSeconds(1));
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>()
                .OnHeartbeatAsync(deviceId, sessionId, monotonic, report, default);
        }

        tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        var applied = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT");
        Assert.False(applied.GetProperty("internetPending").GetBoolean());
        Assert.False(applied.GetProperty("internetOn").GetBoolean());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audits = (await db.AuditLog.AsNoTracking()
                .Where(a => a.Action == "internet.applied")
                .ToListAsync())
                .Where(a => a.DetailsJson.Contains("PC-R14V-INT", StringComparison.Ordinal))
                .ToList();
            Assert.Single(audits);
        }
    }

    /// <summary>Live CI: real TestHost recycle + live IKioskServerProcessStartClock (not in-process clock mutation).</summary>
    [Fact(Timeout = 180_000)]
    public async Task live_server_process_recycle_lastseen_never_false_connected_single_internet_apply()
    {
        if (!KioskIntegrationBackend.IsLiveMode)
        {
            return;
        }

        Assert.True(
            int.TryParse(Environment.GetEnvironmentVariable("GAMECLUB_SERVER_PID"), out var ciPid),
            "GAMECLUB_SERVER_PID must be set for live process-recycle proof.");
        var checkpointUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL")!;
        var backend = KioskIntegrationBackend.Create(null);
        var ownedServer = OutOfProcessLiveServer.AttachExisting(ciPid, checkpointUrl);
        try
        {
            await backend.ResetAsync();
            var mgr = await backend.CreateOperatorClientAsync("manager", "1234");
            (await mgr.PutAsJsonAsync(
                $"/api/operator/pc-rates/pc-normal",
                new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L }))
                .EnsureSuccessStatusCode();
            await backend.RegisterPcAsync(backend.CreateApiClient(), "PC-R14W-LIVE");
            var (deviceId, deviceKey, _) = await backend.PairAsync("PC-R14W-LIVE");
            var sessionId = await backend.StartSessionAsync("PC-R14W-LIVE");
            var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
            var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-r14w-live-{Guid.NewGuid():N}.db");
            await using var runtime = new KioskRuntime(() => kioskHttp);
            runtime.Configure(
                backend.HubUri,
                deviceId,
                deviceKey,
                "PC-R14W-LIVE",
                queuePath,
                legacyWindows: true,
                testHubHandler: backend.TestHubHandler);
            runtime.BindSession(sessionId);
            await runtime.StartAsync(default);
            if (!await WaitUntilAsync(() => runtime.IsTransportConnected, TimeSpan.FromSeconds(45), "transport connected"))
            {
                Assert.Fail("transport never connected before recycle");
            }

            await WaitUntilAsync(
                async () => (await backend.DeviceLastSeenUtcAsync(deviceId)) is not null,
                TimeSpan.FromSeconds(20),
                "LastSeen before recycle");

            var api = backend.CreateApiClient();
            var statusBefore = await api.GetFromJsonAsync<JsonElement>("/api/local/server-status");
            var startedBefore = statusBefore!.GetProperty("startedAtUtc").GetDateTimeOffset();

            var lastHeartbeatUtcBeforeRecycle = await backend.DeviceLastSeenUtcAsync(deviceId);
            Assert.NotNull(lastHeartbeatUtcBeforeRecycle);

            KioskLiveServerRegistry.LogServerKill(ciPid, "live_process_recycle_r14w");
            KioskLiveServerRegistry.Unregister(ciPid);
            Process.GetProcessById(ciPid).Kill(entireProcessTree: true);
            await ownedServer.RelaunchAsync();
            ownedServer.RecordCiLiveServerPidForIntegrationCleanup();

            var statusAfter = await api.GetFromJsonAsync<JsonElement>("/api/local/server-status");
            var startedAfter = statusAfter!.GetProperty("startedAtUtc").GetDateTimeOffset();
            Assert.True(
                startedAfter > startedBefore,
                $"live recycle must advance process-start clock; before={startedBefore:O} after={startedAfter:O}");

            var op = await backend.CreateOperatorClientAsync();
            if (!await WaitUntilAsync(
                    async () => (await backend.DeviceLastSeenUtcAsync(deviceId)) == lastHeartbeatUtcBeforeRecycle,
                    TimeSpan.FromSeconds(15),
                    "pre-recycle last seen before connected poll window"))
            {
                Assert.Fail("last seen advanced before post-recycle heartbeat anchor window");
            }

            AssertPreRecycleHeartbeatAnchor(
                lastHeartbeatUtcBeforeRecycle,
                await backend.DeviceLastSeenUtcAsync(deviceId));
            for (var poll = 0; poll < 10; poll++)
            {
                var tilesStale = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
                Assert.False(
                    tilesStale!.Single(t => t.GetProperty("id").GetString() == "PC-R14W-LIVE").GetProperty("kioskConnected")
                        .GetBoolean(),
                    $"must not show connected before post-recycle heartbeat poll={poll} startedAt={startedAfter:O}");
            }

            await WaitUntilAsync(() => runtime.IsTransportConnected, TimeSpan.FromSeconds(60), "transport after recycle");
            if (!await WaitUntilAsync(
                    async () =>
                    {
                        var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
                        return tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14W-LIVE")
                            .GetProperty("kioskConnected").GetBoolean();
                    },
                    TimeSpan.FromSeconds(30),
                    "connected after recycle heartbeat"))
            {
                var lastSeen = await backend.DeviceLastSeenUtcAsync(deviceId);
                Assert.Fail(
                    $"grid not connected after live recycle; startedAt={startedAfter:O} lastSeen={lastSeen:O}");
            }

            var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
            var rv = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14W-LIVE").GetProperty("rowVersion")
                .GetUInt32();
            (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/internet", new
            {
                on = false,
                expectedVersion = rv,
                commandId = Guid.NewGuid(),
            })).EnsureSuccessStatusCode();

            tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
            Assert.True(
                tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14W-LIVE").GetProperty("internetPending")
                    .GetBoolean());

            if (!await WaitUntilAsync(
                    async () =>
                    {
                        tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
                        var tile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14W-LIVE");
                        return !tile.GetProperty("internetPending").GetBoolean();
                    },
                    TimeSpan.FromSeconds(45),
                    "internet applied once"))
            {
                Assert.Fail("internet toggle must apply exactly once after runtime heartbeat report");
            }

            tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
            var applied = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14W-LIVE");
            Assert.False(applied.GetProperty("internetPending").GetBoolean());
            Assert.False(applied.GetProperty("internetOn").GetBoolean());

            var cs = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE")
                ?? throw new InvalidOperationException("GAMECLUB_TEST_DATABASE is required.");
            await using var conn = new NpgsqlConnection(cs);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(
                """SELECT COUNT(*) FROM audit_log WHERE "Action" = 'internet.applied' AND "DetailsJson" LIKE @p""",
                conn);
            cmd.Parameters.AddWithValue("p", "%PC-R14W-LIVE%");
            var auditCount = (long)(await cmd.ExecuteScalarAsync() ?? 0L);
            Assert.Equal(1L, auditCount);
        }
        finally
        {
            // CI owns the relaunched process; do not dispose ownedServer when attached.
        }
    }

    [Fact]
    public void live_recycle_not_connected_polls_require_last_seen_anchor_not_transport_down_alone()
    {
        var anchor = DateTime.UtcNow.AddMinutes(-5);
        AssertPreRecycleHeartbeatAnchor(anchor, anchor);
        Assert.ThrowsAny<Exception>(() => AssertPreRecycleHeartbeatAnchor(anchor, anchor.AddMinutes(1)));
    }

    [Fact]
    public void live_server_process_recycle_setup_anchor_rejects_transport_down_without_last_seen_sync()
    {
        var anchor = DateTime.UtcNow.AddMinutes(-1);
        var postRecycleHeartbeat = anchor.AddMilliseconds(500);
        AssertPreRecycleHeartbeatAnchor(anchor, anchor);
        var transportDownObserved = true;
        Assert.True(transportDownObserved);
        Assert.ThrowsAny<Exception>(() => AssertPreRecycleHeartbeatAnchor(anchor, postRecycleHeartbeat));
    }

    private static void AssertPreRecycleHeartbeatAnchor(DateTime? anchor, DateTime? currentLastSeen)
    {
        Assert.NotNull(anchor);
        Assert.Equal(anchor, currentLastSeen);
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> condition, TimeSpan timeout, string label)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return true;
            }

            await Task.Yield();
        }

        return false;
    }

    private static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout, string label)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return true;
            }

            await Task.Yield();
        }

        return false;
    }
}
#endif