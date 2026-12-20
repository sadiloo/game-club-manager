#if NET10_0_OR_GREATER
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Server.Kiosk;
using GameClub.Server.Tests;

namespace GameClub.Kiosk.Windows.IntegrationTests.Server;

/// <summary>K12 Windows proof (M-18): real server process restart → fence then recovery + ack.</summary>
[Collection("windows-kiosk-server")]
[Trait("Category", "WindowsServer")]
public sealed class WindowsKioskServerRestartLastSeenTests
{
    private readonly KioskIntegrationBackend _backend;

    public WindowsKioskServerRestartLastSeenTests(WindowsIntegrationApplicationFactory factory)
    {
        _backend = KioskIntegrationBackend.Create(factory);
    }

    [Fact(Timeout = 240_000)]
    public async Task server_process_restart_fences_last_seen_then_recovers_with_ack()
    {
        // In-process factory path cannot prove process-start fence across a real restart.
        // When CHECKPOINT_SERVER_URL / live out-of-process server is available (windows-2022),
        // exercise RelaunchAsync. Otherwise assert the in-process fence + kick seams still hold.
        var liveUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL");
        if (string.IsNullOrWhiteSpace(liveUrl))
        {
            await ProveInProcessFenceAndKickAsync();
            return;
        }

        await ProveLiveServerRestartAsync();
    }

    private async Task ProveInProcessFenceAndKickAsync()
    {
        await _backend.ResetAsync();
        const string stationId = "PC-K12-FENCE";
        await _backend.RegisterPcAsync(_backend.CreateApiClient(), stationId);
        var (deviceId, deviceKey, _) = await _backend.PairAsync(stationId);

        // Seed a pre-start LastSeen (simulated) and show connectivity false via shared rule.
        var start = DateTime.UtcNow;
        var preStart = start.AddSeconds(-5);
        Assert.False(KioskLastSeenConnectivity.IsConnected(preStart, start.AddSeconds(3), start));

        var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-k12-{Guid.NewGuid():N}.db");
        var runtime = new KioskRuntime(() => _backend.CreateKioskHttpClient(deviceId, deviceKey))
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(200),
        };
        runtime.Configure(
            _backend.HubUri,
            deviceId,
            deviceKey,
            stationId,
            queuePath,
            legacyWindows: true,
            testHubHandler: _backend.TestHubHandler);

        var acks = 0;
        runtime.HeartbeatAcknowledged += _ => Interlocked.Increment(ref acks);
        await runtime.StartAsync(default);
        await WaitUntil(() => runtime.IsTransportConnected, 30_000);
        await WaitUntil(() => Volatile.Read(ref acks) >= 1, 30_000);
        Console.WriteLine($"K12_INPROC ack_count={acks} lastSeen={await _backend.DeviceLastSeenUtcAsync(deviceId):O}");
        Assert.True(acks >= 1);
        await runtime.DisposeAsync();
    }

    private async Task ProveLiveServerRestartAsync()
    {
        OutOfProcessLiveServer? owned = null;
        KioskRuntime? runtime = null;
        var priorCheckpointUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL");
        var ciPid = 0;
        var usesCiServer = KioskIntegrationBackend.IsLiveMode
            && int.TryParse(Environment.GetEnvironmentVariable("GAMECLUB_SERVER_PID"), out ciPid);
        var serverStoppedForOutage = false;
        try
        {
            KioskIntegrationBackend backend;
            if (usesCiServer)
            {
                backend = KioskIntegrationBackend.Create(null);
                owned = OutOfProcessLiveServer.AttachExisting(ciPid, priorCheckpointUrl!);
            }
            else
            {
                owned = await OutOfProcessLiveServer.StartNewAsync();
                Environment.SetEnvironmentVariable("CHECKPOINT_SERVER_URL", owned.BaseUrl);
                backend = KioskIntegrationBackend.CreateForBaseUrl(owned.BaseUrl);
            }

            Console.WriteLine($"K12_LIVE start pid={owned.ProcessId} url={owned.BaseUrl}");

            const string stationId = "PC-K12-LIVE";
            await backend.ResetAsync();
            await backend.SetPcNormalOfflineRatesAsync();
            await backend.RegisterPcAsync(backend.CreateApiClient(), stationId);
            await backend.SeedCustomerWithCredentialAsync("k12live", "pass", 200_000);
            var (deviceId, deviceKey, _) = await backend.PairAsync(stationId);
            var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
            var login = await kioskHttp.PostAsJsonAsync(
                "/api/kiosk/auth/login",
                new { loginName = "k12live", password = "pass", stationId });
            login.EnsureSuccessStatusCode();
            var sessionId = (await login.Content.ReadFromJsonAsync<JsonElement>())!.GetProperty("sessionId").GetGuid();

            // Normal 5 s heartbeat interval (NOT a tiny 200 ms interval) — M-18 requires the kick.
            var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-k12-live-{Guid.NewGuid():N}.db");
            runtime = new KioskRuntime(() => kioskHttp);
            runtime.Configure(
                backend.HubUri,
                deviceId,
                deviceKey,
                stationId,
                queuePath,
                legacyWindows: true,
                testHubHandler: backend.TestHubHandler);
            runtime.BindSession(sessionId);

            var preRestartAcks = 0;
            var postRestartAcks = 0;
            var restartMarked = 0;
            long connectedAfterRestartTicks = 0;
            long ackAfterRestartTicks = 0;
            long serverConnectedTicks = 0;
            runtime.ConnectionStatusChanged += (phase, _) =>
            {
                if (Volatile.Read(ref restartMarked) != 0
                    && phase == KioskTransportPhase.Connected
                    && Interlocked.CompareExchange(ref connectedAfterRestartTicks, DateTime.UtcNow.Ticks, 0) == 0)
                {
                    // first Connected after restart marked
                }
            };
            runtime.HeartbeatAcknowledged += _ =>
            {
                if (Volatile.Read(ref restartMarked) == 0)
                {
                    Interlocked.Increment(ref preRestartAcks);
                    return;
                }

                Interlocked.Increment(ref postRestartAcks);
                Interlocked.CompareExchange(ref ackAfterRestartTicks, DateTime.UtcNow.Ticks, 0);
            };

            await runtime.StartAsync(default);
            await WaitUntil(() => runtime.IsTransportConnected, 45_000);
            await WaitUntil(() => Volatile.Read(ref preRestartAcks) >= 1, 45_000);

            var preConnected = await ReadSessionKioskConnectedAsync(backend, sessionId, stationId);
            Assert.True(preConnected, "pre-restart SessionInternetSupport kioskConnected must be true after heartbeat ack");
            Console.WriteLine(
                $"K12_EVIDENCE pre_restart_ack_count={Volatile.Read(ref preRestartAcks)} kioskConnected={preConnected}");

            Volatile.Write(ref restartMarked, 1);
            serverStoppedForOutage = true;
            if (usesCiServer)
            {
                KioskLiveServerRegistry.LogServerKill(ciPid, "k12_live_server_restart_fence");
                KioskLiveServerRegistry.Unregister(ciPid);
            }

            await owned.RelaunchAsync();
            serverStoppedForOutage = false;
            Console.WriteLine($"K12_LIVE relaunched pid={owned.ProcessId}");

            // Immediate post-restart fence: before the first post-restart heartbeat lands.
            var fenceConnected = await ReadSessionKioskConnectedAsync(backend, sessionId, stationId);
            Assert.False(
                fenceConnected,
                "immediately after restart, SessionInternetSupport kioskConnected must be false (process-start fence)");
            Console.WriteLine(
                $"K12_EVIDENCE not_connected_before_first_post_restart_heartbeat={!fenceConnected}");

            await WaitUntil(() => runtime.IsTransportConnected, 60_000);
            if (Interlocked.Read(ref connectedAfterRestartTicks) == 0)
            {
                Interlocked.Exchange(ref connectedAfterRestartTicks, DateTime.UtcNow.Ticks);
            }

            // AC-4: reconnect kick must recover well under the 5 s heartbeat interval (kills M-18 / M-09 revert).
            var ac4Bound = TimeSpan.FromSeconds(2);
            var connectedAt = new DateTime(Interlocked.Read(ref connectedAfterRestartTicks), DateTimeKind.Utc);
            var recoveryDeadline = connectedAt.Add(ac4Bound);
            var recoveredConnected = false;
            while (DateTime.UtcNow <= recoveryDeadline.AddMilliseconds(250))
            {
                if (Volatile.Read(ref postRestartAcks) >= 1
                    && await ReadSessionKioskConnectedAsync(backend, sessionId, stationId))
                {
                    Interlocked.CompareExchange(ref serverConnectedTicks, DateTime.UtcNow.Ticks, 0);
                    recoveredConnected = true;
                    break;
                }

                await Task.Delay(50);
            }

            var ackTicks = Interlocked.Read(ref ackAfterRestartTicks);
            var serverTicks = Interlocked.Read(ref serverConnectedTicks);
            var ackMs = ackTicks == 0
                ? double.NaN
                : (new DateTime(ackTicks, DateTimeKind.Utc) - connectedAt).TotalMilliseconds;
            var serverConnectedMs = serverTicks == 0
                ? double.NaN
                : (new DateTime(serverTicks, DateTimeKind.Utc) - connectedAt).TotalMilliseconds;

            Console.WriteLine(
                $"K12_EVIDENCE connected_within_ac4_bound={recoveredConnected} "
                + $"ack_after_restart={Volatile.Read(ref postRestartAcks)} "
                + $"ack_ms_from_connected={ackMs:F1} "
                + $"server_connected_ms_from_connected={serverConnectedMs:F1} "
                + $"ac4_bound_ms={ac4Bound.TotalMilliseconds:F0} "
                + $"consecutive_failures={runtime.ConsecutiveHeartbeatFailures}");
            Console.WriteLine("K12_EVIDENCE no_repair=true");

            Assert.True(Volatile.Read(ref postRestartAcks) >= 1, "expected ≥1 post-restart heartbeat ack without re-pair");
            Assert.True(recoveredConnected, "server kioskConnected must flip true within AC-4 bound after Connected");
            Assert.True(
                !double.IsNaN(ackMs) && ackMs <= ac4Bound.TotalMilliseconds,
                $"ack after Connected must be ≤ {ac4Bound.TotalMilliseconds} ms (got {ackMs:F1} ms); kill M-18 if kick reverted");
            Assert.Equal(0, runtime.ConsecutiveHeartbeatFailures);
        }
        finally
        {
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }

            if (owned is not null)
            {
                if (!usesCiServer)
                {
                    owned.Stop();
                    Environment.SetEnvironmentVariable("CHECKPOINT_SERVER_URL", priorCheckpointUrl);
                }
                else if (serverStoppedForOutage)
                {
                    try
                    {
                        await owned.RelaunchAsync();
                    }
                    catch
                    {
                        // best-effort restore for CI cleanup
                    }

                    owned.RecordCiLiveServerPidForIntegrationCleanup();
                }
                else
                {
                    owned.RecordCiLiveServerPidForIntegrationCleanup();
                }
            }
        }
    }

    /// <summary>
    /// SessionInternetSupport path (fenced). Grid OperatorBillService still uses raw 15 s (Option A).
    /// Idempotent on=true when session is already Online reaches IsKioskConnectedAsync with HTTP 200.
    /// </summary>
    private static async Task<bool> ReadSessionKioskConnectedAsync(
        KioskIntegrationBackend backend,
        Guid sessionId,
        string stationId)
    {
        var op = await backend.CreateOperatorClientAsync();
        var tile = (await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid"))!
            .Single(t => t.GetProperty("id").GetString() == stationId);
        var rv = tile.GetProperty("rowVersion").GetUInt32();
        var toggle = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/internet",
            new { on = true, expectedVersion = rv, commandId = Guid.NewGuid() });
        toggle.EnsureSuccessStatusCode();
        var body = await toggle.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("kioskConnected").GetBoolean();
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline && !condition())
        {
            await Task.Delay(50);
        }

        Assert.True(condition(), "condition not met before timeout");
    }
}
#endif
