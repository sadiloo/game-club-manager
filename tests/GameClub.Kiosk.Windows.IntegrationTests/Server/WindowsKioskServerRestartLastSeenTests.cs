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

    [Fact(Timeout = 300_000)]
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
        Exception? restoreFailure = null;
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
            var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-k12-live-{Guid.NewGuid():N}.db");

            // ── Phase A: deterministic process-start fence (G1 / AC-1) ─────────────────
            // Runtime writes LastSeen, then is stopped so no post-restart heartbeat can race.
            runtime = CreateLiveRuntime(kioskHttp, backend, deviceId, deviceKey, stationId, queuePath, sessionId);
            var fenceAcks = 0;
            runtime.HeartbeatAcknowledged += _ => Interlocked.Increment(ref fenceAcks);
            await runtime.StartAsync(default);
            await WaitUntil(() => runtime.IsTransportConnected, 45_000);
            await WaitUntil(() => Volatile.Read(ref fenceAcks) >= 1, 45_000);
            var lastSeenBeforeFenceRestart = await backend.DeviceLastSeenUtcAsync(deviceId);
            Assert.NotNull(lastSeenBeforeFenceRestart);
            var preFenceConnected = await ReadSessionKioskConnectedAsync(backend, sessionId, stationId);
            Assert.True(preFenceConnected, "phase A: kioskConnected must be true before fence restart");
            Console.WriteLine(
                $"K12_EVIDENCE phase_a_pre_restart_ack_count={Volatile.Read(ref fenceAcks)} "
                + $"lastSeen={lastSeenBeforeFenceRestart:O} kioskConnected={preFenceConnected}");

            await runtime.DisposeAsync();
            runtime = null;

            serverStoppedForOutage = true;
            if (usesCiServer)
            {
                KioskLiveServerRegistry.LogServerKill(ciPid, "k12_live_fence_restart");
                KioskLiveServerRegistry.Unregister(ciPid);
            }

            await owned.RelaunchAsync();
            serverStoppedForOutage = false;
            Console.WriteLine($"K12_LIVE fence_relaunched pid={owned.ProcessId}");

            var fenceConnected = await ReadSessionKioskConnectedAsync(backend, sessionId, stationId);
            Assert.False(
                fenceConnected,
                "phase A: after real restart with stopped kiosk, SessionInternetSupport kioskConnected must be false "
                + "(process-start fence) even when LastSeenUtc is within wall 15 s");
            var ageMs = (DateTime.UtcNow - lastSeenBeforeFenceRestart.Value).TotalMilliseconds;
            Console.WriteLine(
                $"K12_EVIDENCE not_connected_before_first_post_restart_heartbeat={!fenceConnected} "
                + $"lastSeen_age_ms_at_check={ageMs:F1}");

            // ── Phase B: live automatic reconnect kick (AC-4 / M-18) — no re-pair ─────
            // Normal 5 s heartbeat interval (NOT 200 ms). Runtime stays alive across relaunch.
            runtime = CreateLiveRuntime(kioskHttp, backend, deviceId, deviceKey, stationId, queuePath, sessionId);
            var preRestartAcks = 0;
            var postRestartAcks = 0;
            var restartMarked = 0;
            var outageObserved = 0;
            long connectedAfterRestartTicks = 0;
            long ackAfterRestartTicks = 0;
            runtime.ConnectionStatusChanged += (phase, _) =>
            {
                if (Volatile.Read(ref restartMarked) == 0)
                {
                    return;
                }

                if (phase is KioskTransportPhase.Disconnected or KioskTransportPhase.Reconnecting
                    || !runtime.IsTransportConnected)
                {
                    Interlocked.Exchange(ref outageObserved, 1);
                }

                // Capture Connected only after an observed outage (never a stale pre-outage Connected).
                if (phase == KioskTransportPhase.Connected
                    && Volatile.Read(ref outageObserved) != 0
                    && Interlocked.CompareExchange(ref connectedAfterRestartTicks, DateTime.UtcNow.Ticks, 0) == 0)
                {
                    // first post-outage Connected
                }
            };
            runtime.HeartbeatAcknowledged += _ =>
            {
                if (Volatile.Read(ref restartMarked) == 0)
                {
                    Interlocked.Increment(ref preRestartAcks);
                    return;
                }

                // Only count acks after Connected-after-outage is recorded (kick proof window).
                if (Interlocked.Read(ref connectedAfterRestartTicks) == 0)
                {
                    return;
                }

                Interlocked.Increment(ref postRestartAcks);
                Interlocked.CompareExchange(ref ackAfterRestartTicks, DateTime.UtcNow.Ticks, 0);
            };

            await runtime.StartAsync(default);
            await WaitUntil(() => runtime.IsTransportConnected, 45_000);
            await WaitUntil(() => Volatile.Read(ref preRestartAcks) >= 1, 45_000);
            var preKickConnected = await ReadSessionKioskConnectedAsync(backend, sessionId, stationId);
            Assert.True(preKickConnected, "phase B: kioskConnected must be true before kick-proof restart");
            Console.WriteLine(
                $"K12_EVIDENCE phase_b_pre_restart_ack_count={Volatile.Read(ref preRestartAcks)} "
                + $"kioskConnected={preKickConnected}");

            Volatile.Write(ref restartMarked, 1);
            serverStoppedForOutage = true;
            if (usesCiServer)
            {
                KioskLiveServerRegistry.LogServerKill(owned.ProcessId ?? ciPid, "k12_live_kick_restart");
                if (owned.ProcessId is int pid)
                {
                    KioskLiveServerRegistry.Unregister(pid);
                }
            }

            // Poll transport during relaunch so a missed ConnectionStatusChanged cannot skip outage proof.
            var outagePollCts = new CancellationTokenSource();
            var outagePoll = Task.Run(async () =>
            {
                while (!outagePollCts.IsCancellationRequested)
                {
                    if (!runtime.IsTransportConnected)
                    {
                        Interlocked.Exchange(ref outageObserved, 1);
                        return;
                    }

                    try
                    {
                        await Task.Delay(50, outagePollCts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            }, outagePollCts.Token);

            await owned.RelaunchAsync();
            serverStoppedForOutage = false;
            Console.WriteLine($"K12_LIVE kick_relaunched pid={owned.ProcessId}");

            // Require observed outage before accepting Connected / ack timings.
            await WaitUntil(() => Volatile.Read(ref outageObserved) != 0, 60_000);
            outagePollCts.Cancel();
            try
            {
                await outagePoll;
            }
            catch (OperationCanceledException)
            {
                // expected
            }
            await WaitUntil(() => Interlocked.Read(ref connectedAfterRestartTicks) != 0, 60_000);
            await WaitUntil(() => Volatile.Read(ref postRestartAcks) >= 1, 15_000);

            var connectedAt = new DateTime(Interlocked.Read(ref connectedAfterRestartTicks), DateTimeKind.Utc);
            var ackTicks = Interlocked.Read(ref ackAfterRestartTicks);
            Assert.True(ackTicks != 0, "phase B: expected ≥1 post-restart heartbeat ack without re-pair");
            var ackAt = new DateTime(ackTicks, DateTimeKind.Utc);
            var ackMs = (ackAt - connectedAt).TotalMilliseconds;
            const double ac4AckBoundMs = 2500;
            Assert.True(
                ackMs >= 0 && ackMs <= ac4AckBoundMs,
                $"phase B: ack−connected must be ≤ {ac4AckBoundMs} ms (got {ackMs:F1} ms); kill M-18 if M-09 kick reverted");

            // Server kioskConnected flip may include HTTP polling overhead — generous 5 s window.
            var serverConnectedDeadline = DateTime.UtcNow.AddSeconds(5);
            var recoveredConnected = false;
            long serverConnectedTicks = 0;
            while (DateTime.UtcNow <= serverConnectedDeadline)
            {
                if (await ReadSessionKioskConnectedAsync(backend, sessionId, stationId))
                {
                    Interlocked.CompareExchange(ref serverConnectedTicks, DateTime.UtcNow.Ticks, 0);
                    recoveredConnected = true;
                    break;
                }

                await Task.Delay(100);
            }

            var serverConnectedMs = serverConnectedTicks == 0
                ? double.NaN
                : (new DateTime(serverConnectedTicks, DateTimeKind.Utc) - connectedAt).TotalMilliseconds;

            Console.WriteLine(
                $"K12_EVIDENCE connected_within_ac4_bound={recoveredConnected} "
                + $"ack_after_restart={Volatile.Read(ref postRestartAcks)} "
                + $"ack_ms_from_connected={ackMs:F1} "
                + $"server_connected_ms_from_connected={serverConnectedMs:F1} "
                + $"ac4_ack_bound_ms={ac4AckBoundMs:F0} "
                + $"outage_observed={Volatile.Read(ref outageObserved) != 0} "
                + $"consecutive_failures={runtime.ConsecutiveHeartbeatFailures}");
            Console.WriteLine("K12_EVIDENCE no_repair=true");

            Assert.True(recoveredConnected, "phase B: server kioskConnected must flip true after post-restart ack");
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
                        owned.RecordCiLiveServerPidForIntegrationCleanup();
                    }
                    catch (Exception ex)
                    {
                        restoreFailure = ex;
                        Console.WriteLine(
                            $"K12_LIVE ERROR restoring CI server after outage: {ex.GetType().Name}: {ex.Message}");
                    }
                }
                else
                {
                    owned.RecordCiLiveServerPidForIntegrationCleanup();
                }
            }
        }

        if (restoreFailure is not null)
        {
            throw new InvalidOperationException(
                "Failed to restore shared CI GameClub.Server after K12 live outage; "
                + "refusing to leave step 9 against a dead server.",
                restoreFailure);
        }
    }

    private static KioskRuntime CreateLiveRuntime(
        HttpClient kioskHttp,
        KioskIntegrationBackend backend,
        Guid deviceId,
        string deviceKey,
        string stationId,
        string queuePath,
        Guid sessionId)
    {
        // Default TestHeartbeatInterval is 5 s — do not shrink it (M-18 requires the Connected kick).
        var runtime = new KioskRuntime(() => kioskHttp);
        runtime.Configure(
            backend.HubUri,
            deviceId,
            deviceKey,
            stationId,
            queuePath,
            legacyWindows: true,
            testHubHandler: backend.TestHubHandler);
        runtime.BindSession(sessionId);
        return runtime;
    }

    /// <summary>
    /// SessionInternetSupport path (fenced). Grid OperatorBillService still uses raw 15 s (Option A).
    /// Idempotent on=true when session is already Online reaches IsKioskConnectedAsync with HTTP 200.
    /// expectedVersion: /api/operator/grid tile.rowVersion == session.RowVersion
    /// (OperatorBillService.cs assigns rowVersion = session.RowVersion; SessionInternetSupport compares session.RowVersion).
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
