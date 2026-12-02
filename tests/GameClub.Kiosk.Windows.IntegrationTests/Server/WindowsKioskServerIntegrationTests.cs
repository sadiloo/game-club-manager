#if NET10_0_OR_GREATER
using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Server.Kiosk;
using GameClub.Server.Testing;
using GameClub.Server.Tests;

namespace GameClub.Kiosk.Windows.IntegrationTests.Server;

/// <summary>Kiosk runtime against in-process factory (Linux proof) or live server (Windows proof when CHECKPOINT_SERVER_URL is set).</summary>
[Collection("windows-kiosk-server")]
[Trait("Category", "WindowsServer")]
public sealed class WindowsKioskServerIntegrationTests
{
    private readonly WindowsIntegrationApplicationFactory _factory;
    private readonly KioskIntegrationBackend _backend;

    public WindowsKioskServerIntegrationTests(WindowsIntegrationApplicationFactory factory)
    {
        _factory = factory;
        _backend = KioskIntegrationBackend.Create(factory);
    }

    [Fact(Timeout = 180_000)]
    public async Task live_server_pair_f6_lock_and_heartbeat_rows()
    {
        await _backend.ResetAsync();
        await _backend.RegisterPcAsync(_backend.CreateApiClient(), "PC-WIN");
        var customerId = await _backend.SeedCustomerWithCredentialAsync("winkiosk", "good-pass", 500_000);

        var (deviceId, deviceKey, _) = await _backend.PairAsync("PC-WIN");
        await _backend.AssertDevicePairedAsync(deviceId, "PC-WIN");
        var kioskHttp = _backend.CreateKioskHttpClient(deviceId, deviceKey);

        for (var i = 0; i < 5; i++)
        {
            var bad = await kioskHttp.PostAsJsonAsync("/api/kiosk/auth/login", new { loginName = "winkiosk", password = "wrong", stationId = "PC-WIN" });
            Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        }

        var locked = await kioskHttp.PostAsJsonAsync("/api/kiosk/auth/login", new { loginName = "winkiosk", password = "wrong", stationId = "PC-WIN" });
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        await _backend.AssertCredentialLockedAsync(customerId, locked: true);

        var op = await _backend.CreateOperatorClientAsync();
        await op.PutAsJsonAsync($"/api/operator/customers/{customerId}/credential", new { loginName = "winkiosk", password = "good-pass" });
        var good = await kioskHttp.PostAsJsonAsync("/api/kiosk/auth/login", new { loginName = "winkiosk", password = "good-pass", stationId = "PC-WIN" });
        good.EnsureSuccessStatusCode();
        var sessionId = (await good.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetGuid();

        var heartbeatBefore = await _backend.CountHeartbeatsAsync();
        var lastSeenBefore = await _backend.DeviceLastSeenUtcAsync(deviceId);

        var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-win-{Guid.NewGuid():N}.db");
        var runtime = new KioskRuntime(() => kioskHttp);
        runtime.Configure(
            _backend.HubUri,
            deviceId,
            deviceKey,
            "PC-WIN",
            queuePath,
            legacyWindows: true,
            testHubHandler: _backend.TestHubHandler);
        runtime.BindSession(sessionId);
        await runtime.StartAsync(default);
        await WaitForHeartbeatAdvanceAsync(_backend, deviceId, heartbeatBefore, lastSeenBefore);
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 180_000)]
    public async Task live_server_login_waits_for_transport_before_session_starts()
    {
        await _backend.ResetAsync();
        await _backend.RegisterPcAsync(_backend.CreateApiClient(), "PC-TRANSPORT");
        await _backend.SeedCustomerWithCredentialAsync("tranlogin", "pass", 100_000);
        var (deviceId, deviceKey, _) = await _backend.PairAsync("PC-TRANSPORT");
        var kioskHttp = _backend.CreateKioskHttpClient(deviceId, deviceKey);
        var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-transport-{Guid.NewGuid():N}.db");
        var runtime = new KioskRuntime(() => kioskHttp);
        runtime.Configure(
            _backend.HubUri,
            deviceId,
            deviceKey,
            "PC-TRANSPORT",
            queuePath,
            legacyWindows: true,
            testHubHandler: _backend.TestHubHandler);
        await runtime.StartAsync(default);
        await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(45));
        var login = await kioskHttp.PostAsJsonAsync(
            "/api/kiosk/auth/login",
            new { loginName = "tranlogin", password = "pass", stationId = "PC-TRANSPORT" });
        login.EnsureSuccessStatusCode();
        runtime.BindSession((await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetGuid());
        Assert.NotEqual(Guid.Empty, await _backend.OpenSessionIdAsync());
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 180_000)]
    public async Task live_server_kiosk_reconnects_when_server_unreachable_at_start()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GAMECLUB_DATABASE"))
            && !KioskIntegrationBackend.IsLiveMode)
        {
            throw new InvalidOperationException("Postgres or CHECKPOINT_SERVER_URL required for B-7(a) proof.");
        }

        OutOfProcessLiveServer? ownedServer = null;
        OutOfProcessTestDatabase? oopDatabase = null;
        KioskIntegrationBackend backend;
        var priorCheckpointUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL");
        var ciPid = 0;
        var usesCiServer = KioskIntegrationBackend.IsLiveMode
            && int.TryParse(Environment.GetEnvironmentVariable("GAMECLUB_SERVER_PID"), out ciPid);
        KioskRuntime? runtime = null;
        using var leaseCts = new CancellationTokenSource();
        var serverStoppedForOutage = false;
        var failedStarts = 0;
        KioskHeartbeatAck? lastAck = null;
        try
        {
            if (KioskIntegrationBackend.IsLiveMode)
            {
                Assert.True(usesCiServer, "GAMECLUB_SERVER_PID must be set on windows-2022 kiosk integration.");
                backend = KioskIntegrationBackend.Create(null);
                ownedServer = OutOfProcessLiveServer.AttachExisting(ciPid, priorCheckpointUrl!);
            }
            else
            {
                oopDatabase = await OutOfProcessTestDatabase.CreateAndMigrateAsync();
                ownedServer = await OutOfProcessLiveServer.StartNewAsync(oopDatabase);
                Environment.SetEnvironmentVariable("CHECKPOINT_SERVER_URL", ownedServer.BaseUrl);
                backend = KioskIntegrationBackend.CreateForOutOfProcessServer(
                    ownedServer.BaseUrl,
                    oopDatabase.ConnectionString);
            }

            if (KioskIntegrationBackend.IsLiveMode)
            {
                await backend.ResetAsync();
            }
            await backend.SetPcNormalOfflineRatesAsync();
            await backend.RegisterPcAsync(backend.CreateApiClient(), "PC-UNREACH");
            await backend.SeedCustomerWithCredentialAsync("unreach", "pass", 200_000);
            var (deviceId, deviceKey, leasePem) = await backend.PairAsync("PC-UNREACH");
            Console.WriteLine(GameClub.Server.Testing.KioskLeaseSigningKeyDiagnostics.FormatFingerprintLine(leasePem));
            var leaseKeyBefore = GameClub.Server.Testing.KioskLeaseSigningKeyDiagnostics.Sha256Prefix16(leasePem);
            var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
            var login = await kioskHttp.PostAsJsonAsync(
                "/api/kiosk/auth/login",
                new { loginName = "unreach", password = "pass", stationId = "PC-UNREACH" });
            login.EnsureSuccessStatusCode();
            var sessionId = await backend.OpenSessionIdAsync();
            const long startWalletToman = 200_000;
            var sessionStartedUtc = DateTime.UtcNow;
            var rateCard = new RateCardBuilder().AddBase(PilotSeed.PcNormalGroupId, PlayMode.Online, null, PilotSeed.PcNormalHourly).Build();
            var fundedPlaySeconds = (int)TimeSpan.FromMinutes(
                RemainingTimeEstimator.Estimate(
                    new PcAccount("unreach", startWalletToman),
                    PilotSeed.PcNormalGroupId,
                    PlayMode.Online,
                    1,
                    DateTime.UtcNow,
                    rateCard,
                    graceMinuteEnabled: true).MoneyMinutes!.Value).TotalSeconds;

            if (usesCiServer)
            {
                KioskLiveServerRegistry.LogServerKill(ciPid, "live_server_unreachable_ci_outage");
                KioskLiveServerRegistry.Unregister(ciPid);
                Process.GetProcessById(ciPid).Kill(entireProcessTree: true);
            }
            else
            {
                ownedServer!.Stop();
            }

            serverStoppedForOutage = true;

            var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-unreach-{Guid.NewGuid():N}.db");
            var orchestrator = new KioskShellOrchestrator();
            orchestrator.ConfigureLeaseVerifier(leasePem);
            runtime = new KioskRuntime(() => kioskHttp);
            runtime.Configure(
                backend.HubUri,
                deviceId,
                deviceKey,
                "PC-UNREACH",
                queuePath,
                legacyWindows: true,
                testHubHandler: backend.TestHubHandler);
            orchestrator.BindOfflineQueue(runtime.GetQueue());
            runtime.BindSession(sessionId);
            runtime.ConnectionStatusChanged += (phase, _) =>
            {
                if (phase == KioskTransportPhase.LastError)
                {
                    Interlocked.Increment(ref failedStarts);
                }
            };
            runtime.HeartbeatAcknowledged += ack =>
            {
                lastAck = ack;
                orchestrator.OnHeartbeatAck(ack, sessionId, runtime.ClientMonotonicMs);
            };
            runtime.HeartbeatTransportFailed += () =>
                orchestrator.EnqueuePoweredSegmentOnDisconnect(sessionId, runtime.ClientMonotonicMs);

            _ = Task.Run(async () =>
            {
                while (!leaseCts.IsCancellationRequested)
                {
                    orchestrator.TickLease(
                        sessionId,
                        runtime.ClientMonotonicMs,
                        DateTime.UtcNow,
                        transportDown: sessionId != Guid.Empty && !runtime.IsTransportConnected);
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), leaseCts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }, leaseCts.Token);

            await runtime.StartAsync(default);
            await Task.Delay(TimeSpan.FromSeconds(20));
            Assert.True(failedStarts >= 2, $"expected >=2 failed starts while server down, saw {failedStarts}");

            await ownedServer!.RelaunchAsync();
            serverStoppedForOutage = false;
            Console.WriteLine($"LEASE_BUILD_SERVER pid={ownedServer.ProcessId}");

            await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(30));
            Assert.True(runtime.IsTransportConnected, "Transport must connect within 30 seconds after server returns.");

            var ackDeadline = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < ackDeadline)
            {
                if (lastAck?.Lease is not null
                    && lastAck.Display?.EstimatedRemainingSeconds is > 0
                    && orchestrator.Phase == KioskShellPhase.Playing)
                {
                    break;
                }

                await Task.Delay(500);
            }

            var leaseKeyAfter = await backend.LeaseSigningKeyFingerprintFromDatabaseAsync();
            if (lastAck?.Lease is null)
            {
                Console.WriteLine(
                    $"LEASE_VERIFY lease=null sig_ok=false authorizedUntilUtc= nowUtc={DateTime.UtcNow:O} "
                    + $"phase={orchestrator.Phase} lease_key_k1={leaseKeyBefore} lease_key_k2={leaseKeyAfter} "
                    + $"keys_match={string.Equals(leaseKeyBefore, leaseKeyAfter, StringComparison.Ordinal)}");
            }
            else
            {
                var sigOk = new GameClub.Kiosk.Core.Lease.LeaseVerifier(leasePem).TryVerify(lastAck.Lease);
                Console.WriteLine(
                    $"LEASE_VERIFY sig_ok={sigOk} authorizedUntilUtc={lastAck.Lease.Payload.AuthorizedUntilUtc:O} "
                    + $"nowUtc={DateTime.UtcNow:O} phase={orchestrator.Phase} lease_key_k1={leaseKeyBefore} lease_key_k2={leaseKeyAfter} "
                    + $"keys_match={string.Equals(leaseKeyBefore, leaseKeyAfter, StringComparison.Ordinal)}");
            }

            Assert.NotNull(lastAck);
            Assert.NotNull(lastAck.Lease);
            // Upper bound = funded play seconds (RemainingTimeEstimator + RateCardBuilder on real wallet/rate) + 5 s one heartbeat tick.
            Assert.True(lastAck.Display!.EstimatedRemainingSeconds > 0);
            var elapsedSeconds = (int)(DateTime.UtcNow - sessionStartedUtc).TotalSeconds;
            Assert.True(lastAck.Display.EstimatedRemainingSeconds <= fundedPlaySeconds + 5);
            Assert.True(lastAck.Display.EstimatedRemainingSeconds >= fundedPlaySeconds - elapsedSeconds - 60);
            Assert.Equal(KioskShellPhase.Playing, orchestrator.Phase);

            var stop = await backend.CreateApiClient().PostAsync($"/api/sessions/{sessionId}/stop", null);
            stop.EnsureSuccessStatusCode();
            var lockDeadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < lockDeadline)
            {
                if (lastAck?.SessionStatus == "AwaitingPayment"
                    && lastAck.Lease is null
                    && orchestrator.Phase is KioskShellPhase.Ended or KioskShellPhase.Locked)
                {
                    break;
                }

                await Task.Delay(500);
            }

            Assert.Equal("AwaitingPayment", lastAck?.SessionStatus);
            Assert.Null(lastAck?.Lease);
            Assert.True(orchestrator.Phase is KioskShellPhase.Ended or KioskShellPhase.Locked);

            await runtime.DisposeAsync();
            runtime = null;
        }
        finally
        {
            leaseCts.Cancel();
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }

            await FinalizeCiOwnedServerAsync(ownedServer, usesCiServer, serverStoppedForOutage, priorCheckpointUrl);
            if (oopDatabase is not null)
            {
                await oopDatabase.DisposeAsync();
            }
        }
    }

    [Fact(Timeout = 180_000)]
    public async Task live_server_pairing_registers_device_on_station()
    {
        await _backend.ResetAsync();
        await _backend.RegisterPcAsync(_backend.CreateApiClient(), "PC-PAIR");
        var (deviceId, _, _) = await _backend.PairAsync("PC-PAIR");
        await _backend.AssertDevicePairedAsync(deviceId, "PC-PAIR");
    }

    [Fact(Timeout = 180_000)]
    public async Task live_server_dead_pc_sweep_after_checkpoint_gap()
    {
        await _backend.ResetAsync();
        await _backend.RegisterPcAsync(_backend.CreateApiClient(), "PC-10M");
        var api = _backend.CreateApiClient();
        var sessionId = await _backend.StartSessionAsync("PC-10M");
        await _backend.BackdateOpenSessionForDeadPcSweepAsync(sessionId);

        var sweep = await api.PostAsync("/api/internal/dead-pc-sweep", null);
        sweep.EnsureSuccessStatusCode();
        var closed = (await sweep.Content.ReadFromJsonAsync<JsonElement>())!.GetProperty("closed").GetInt32();
        Assert.Equal(1, closed);
        Assert.Equal(80_000, await _backend.PendingBillCollectibleAsync());
    }

    [Fact(Timeout = 360_000)]
    public async Task live_server_z_disconnect_reconnect_same_session_no_double_debit()
    {
        OutOfProcessLiveServer? ownedServer = null;
        OutOfProcessTestDatabase? oopDatabase = null;
        var priorCheckpointUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL");
        var ciPid = 0;
        var usesCiServer = KioskIntegrationBackend.IsLiveMode
            && int.TryParse(Environment.GetEnvironmentVariable("GAMECLUB_SERVER_PID"), out ciPid);
        KioskIntegrationBackend backend;
        if (KioskIntegrationBackend.IsLiveMode)
        {
            Assert.True(usesCiServer, "GAMECLUB_SERVER_PID must be set on windows-2022 kiosk integration.");
            backend = KioskIntegrationBackend.Create(null);
            ownedServer = OutOfProcessLiveServer.AttachExisting(ciPid, priorCheckpointUrl!);
        }
        else if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE")))
        {
            oopDatabase = await OutOfProcessTestDatabase.CreateAndMigrateAsync();
            ownedServer = await OutOfProcessLiveServer.StartNewAsync(oopDatabase);
            Environment.SetEnvironmentVariable("CHECKPOINT_SERVER_URL", ownedServer.BaseUrl);
            backend = KioskIntegrationBackend.CreateForOutOfProcessServer(
                ownedServer.BaseUrl,
                oopDatabase.ConnectionString);
        }
        else
        {
            throw new InvalidOperationException("Out-of-process GameClub.Server with Postgres is required for reconnect proof.");
        }

        KioskRuntime? runtime = null;
        using var leaseCts = new CancellationTokenSource();
        var serverStoppedForOutage = false;
        try
        {
            if (KioskIntegrationBackend.IsLiveMode)
            {
                await backend.ResetAsync();
            }
            await backend.RegisterPcAsync(backend.CreateApiClient(), "PC-DISC");
            var customerId = await backend.SeedCustomerWithCredentialAsync("disc", "pass", 200_000);
            var (deviceId, deviceKey, leasePem) = await backend.PairAsync("PC-DISC");
            var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
            var login = await kioskHttp.PostAsJsonAsync(
                "/api/kiosk/auth/login",
                new { loginName = "disc", password = "pass", stationId = "PC-DISC" });
            login.EnsureSuccessStatusCode();
            var sessionId = await backend.OpenSessionIdAsync();
            var debitBefore = await backend.WalletDebitTotalAsync(customerId);

            var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-disc-{Guid.NewGuid():N}.db");
            var orchestrator = new KioskShellOrchestrator();
            orchestrator.ConfigureLeaseVerifier(leasePem);
            runtime = new KioskRuntime(() => kioskHttp);
            runtime.Configure(
                backend.HubUri,
                deviceId,
                deviceKey,
                "PC-DISC",
                queuePath,
                legacyWindows: true,
                testHubHandler: backend.TestHubHandler);
            orchestrator.BindOfflineQueue(runtime.GetQueue());
            runtime.BindSession(sessionId);
            runtime.HeartbeatAcknowledged += ack =>
                orchestrator.OnHeartbeatAck(ack, sessionId, runtime.ClientMonotonicMs);
            runtime.HeartbeatTransportFailed += () =>
                orchestrator.EnqueuePoweredSegmentOnDisconnect(sessionId, runtime.ClientMonotonicMs);

            _ = Task.Run(async () =>
            {
                while (!leaseCts.IsCancellationRequested)
                {
                    orchestrator.TickLease(
                        sessionId,
                        runtime.ClientMonotonicMs,
                        DateTime.UtcNow,
                        transportDown: sessionId != Guid.Empty && !runtime.IsTransportConnected);
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), leaseCts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }, leaseCts.Token);

            await runtime.StartAsync(default);
            await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(45));
            var heartbeatBefore = await backend.CountHeartbeatsAsync();
            await WaitForHeartbeatAdvanceAsync(backend, deviceId, heartbeatBefore, await backend.DeviceLastSeenUtcAsync(deviceId));

            if (usesCiServer)
            {
                KioskLiveServerRegistry.LogServerKill(ciPid, "live_server_z_disconnect_ci_outage");
                KioskLiveServerRegistry.Unregister(ciPid);
                Process.GetProcessById(ciPid).Kill(entireProcessTree: true);
            }
            else
            {
                ownedServer!.Stop();
            }

            serverStoppedForOutage = true;

            var outageStart = DateTime.UtcNow;
            var sawDisconnected = false;
            while (DateTime.UtcNow - outageStart < TimeSpan.FromSeconds(20))
            {
                if (!runtime.IsTransportConnected)
                {
                    sawDisconnected = true;
                }

                if (sawDisconnected && DateTime.UtcNow - outageStart >= TimeSpan.FromSeconds(12))
                {
                    break;
                }

                await Task.Delay(500);
            }

            Assert.True(sawDisconnected, "IsTransportConnected must be false during a real server outage.");
            var pending = await runtime.GetQueue().PendingAsync();
            Assert.Contains(pending, p => p.Type == "offline_play_segment");

            await ownedServer!.RelaunchAsync();
            serverStoppedForOutage = false;

            await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(60));
            Assert.True(runtime.IsTransportConnected, "IsTransportConnected must be true after the server restarts.");

            async Task<int> SubmitDrainAsync()
            {
                return await orchestrator.DrainOfflineQueueAsync(async events =>
                {
                    var payload = JsonSerializer.Serialize(events.Select(e => new KioskOutboundEvent
                    {
                        EventId = e.EventId,
                        Type = e.Type,
                        PayloadJson = e.PayloadJson,
                        CreatedUtc = e.CreatedUtc,
                    }));
                    var response = await kioskHttp.PostAsync(
                        "/api/kiosk/devices/events",
                        new StringContent(payload, Encoding.UTF8, "application/json"));
                    if (!response.IsSuccessStatusCode)
                    {
                        return Array.Empty<Guid>();
                    }

                    var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    if (!body.RootElement.TryGetProperty("ackedEventIds", out var ids))
                    {
                        return Array.Empty<Guid>();
                    }

                    return ids.EnumerateArray().Select(e => e.GetGuid()).ToList();
                }, default);
            }

            var totalDrained = 0;
            var drainDeadline = DateTime.UtcNow.AddSeconds(90);
            while (DateTime.UtcNow < drainDeadline)
            {
                totalDrained += await SubmitDrainAsync();
                var stillPending = await runtime.GetQueue().PendingAsync();
                if (!stillPending.Any(p => p.Type == "offline_play_segment"))
                {
                    break;
                }

                await Task.Delay(500);
            }

            Assert.True(totalDrained > 0, "Offline queue must drain through production /api/kiosk/devices/events after reconnect.");

            Assert.Equal(sessionId, await backend.OpenSessionIdAsync());
            Assert.Equal(debitBefore, await backend.WalletDebitTotalAsync(customerId));
        }
        finally
        {
            leaseCts.Cancel();
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }

            await FinalizeCiOwnedServerAsync(ownedServer, usesCiServer, serverStoppedForOutage, priorCheckpointUrl);
            if (oopDatabase is not null)
            {
                await oopDatabase.DisposeAsync();
            }
        }
    }

    [Fact(Timeout = 300_000)]
    public async Task live_server_re_pair_new_device_key_heartbeats_resume()
    {
        await _backend.ResetAsync();
        await _backend.RegisterPcAsync(_backend.CreateApiClient(), "PC-REKEY");
        var (deviceId, deviceKey1, leasePem) = await _backend.PairAsync("PC-REKEY");
        var kioskHttp = _backend.CreateKioskHttpClient(deviceId, deviceKey1);
        var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-rekey-{Guid.NewGuid():N}.db");
        var deviceHeartbeatsBeforePair = await _backend.CountHeartbeatsForDeviceAsync(deviceId);
        var runtime = new KioskRuntime(() => kioskHttp);
        runtime.Configure(_backend.HubUri, deviceId, deviceKey1, "PC-REKEY", queuePath, legacyWindows: true, testHubHandler: _backend.TestHubHandler);
        var acks = 0;
        var firstAckGate = new TaskCompletionSource<DateTime>(TaskCreationOptions.RunContinuationsAsynchronously);
        DateTime? transportConnectedUtc = null;
        runtime.ConnectionStatusChanged += (phase, _) =>
        {
            if (phase == KioskTransportPhase.Connected && transportConnectedUtc is null)
            {
                transportConnectedUtc = DateTime.UtcNow;
            }
        };
        runtime.HeartbeatAcknowledged += _ =>
        {
            Interlocked.Increment(ref acks);
            firstAckGate.TrySetResult(DateTime.UtcNow);
        };
        await runtime.StartAsync(default);
        await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(45));
        if (transportConnectedUtc is null && runtime.IsTransportConnected)
        {
            transportConnectedUtc = DateTime.UtcNow;
        }

        var ackWait = firstAckGate.Task;
        var ackDeadline = Task.Delay(TimeSpan.FromSeconds(45));
        var completed = await Task.WhenAny(ackWait, ackDeadline);
        var acksBefore = Interlocked.CompareExchange(ref acks, 0, 0);
        DateTime? firstClientAckUtc = null;
        if (completed == ackWait && ackWait.IsCompletedSuccessfully)
        {
            firstClientAckUtc = await ackWait;
        }

        if (acksBefore >= 1 && transportConnectedUtc is not null && firstClientAckUtc is not null)
        {
            var msConnectedToFirstAck = (firstClientAckUtc.Value - transportConnectedUtc.Value).TotalMilliseconds;
            Console.WriteLine(
                $"RE_PAIR_HEARTBEAT ms_connected_to_first_ack={msConnectedToFirstAck:F0} "
                + $"connected_utc={transportConnectedUtc.Value:O} first_ack_utc={firstClientAckUtc.Value:O}");
        }

        if (acksBefore < 1)
        {
            var diag = await BuildHeartbeatAssertDiagnosticsAsync(
                runtime,
                _backend,
                deviceId,
                deviceKey1,
                deviceHeartbeatsBeforePair,
                acksBefore,
                lastProbe: null,
                "heartbeats must work before re-pair (client HeartbeatAcknowledged required)");
            Assert.Fail(diag);
        }

        var deviceHeartbeatsAfterFirstAck = await _backend.CountHeartbeatsForDeviceAsync(deviceId);
        Console.WriteLine(
            $"RE_PAIR_HEARTBEAT device_heartbeat_rows before={deviceHeartbeatsBeforePair} after_first_ack={deviceHeartbeatsAfterFirstAck}");

        var op = await _backend.CreateOperatorClientAsync();
        var codeBody = await op.PostAsync("/api/operator/stations/PC-REKEY/pairing-code", null);
        codeBody.EnsureSuccessStatusCode();
        var code = (await codeBody.Content.ReadFromJsonAsync<JsonElement>())!.GetProperty("code").GetString()!;
        var pair = await _backend.CreateApiClient().PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var pairDoc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        var deviceKey2 = pairDoc.RootElement.GetProperty("deviceKey").GetString()!;
        Assert.Equal(deviceId, pairDoc.RootElement.GetProperty("deviceId").GetGuid());
        Assert.NotEqual(deviceKey1, deviceKey2);

        kioskHttp = _backend.CreateKioskHttpClient(deviceId, deviceKey2);
        await runtime.ResetForReconfigureAsync();
        runtime.Configure(_backend.HubUri, deviceId, deviceKey2, "PC-REKEY", queuePath, legacyWindows: true, testHubHandler: _backend.TestHubHandler);
        await runtime.StartAsync(default);
        await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(45));
        var acksBeforeRePair = Interlocked.CompareExchange(ref acks, 0, 0);
        var rePairDeadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < rePairDeadline
            && Volatile.Read(ref acks) <= acksBeforeRePair)
        {
            await Task.Yield();
        }

        Assert.True(Volatile.Read(ref acks) > acksBeforeRePair, "heartbeats must resume after re-pair with new device key");
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 1_800_000)]
    [Trait("Category", "UbuntuG2Oracle")]
    public async Task live_server_two_outages_bill_matches_main_g2_oracle()
    {
        OutOfProcessLiveServer? ownedServer = null;
        OutOfProcessTestDatabase? oopDatabase = null;
        Task? leaseTickTask = null;
        var priorCheckpointUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL");
        const int g2ExpectedRunMinutes = 25;
        var g2RunStartUtc = DateTime.UtcNow;
        var g2HarnessBand = PcSpecialBandHarnessSchedule.BandAwayFromUtcWindow(
            g2RunStartUtc,
            g2RunStartUtc.AddMinutes(g2ExpectedRunMinutes),
            TimeSpan.FromHours(3));
        var g2HostArgs = PcSpecialBandHarnessEnv.HostArgsFromBand(g2HarnessBand);
        var g2HarnessTimeBand = new TimeBand(
            "g2-harness",
            PilotSeed.PcNormalGroupId,
            "g2-harness",
            g2HarnessBand.Start,
            g2HarnessBand.End);
        try
        {
            oopDatabase = await OutOfProcessTestDatabase.CreateAndMigrateAsync();
            ownedServer = await OutOfProcessLiveServer.StartNewAsync(oopDatabase, g2HostArgs);
            Environment.SetEnvironmentVariable("CHECKPOINT_SERVER_URL", ownedServer.BaseUrl);
            Console.WriteLine(
                $"G2_HARNESS_BAND start={g2HarnessBand.Start.Hour:00}:{g2HarnessBand.Start.Minute:00} "
                + $"end={g2HarnessBand.End.Hour:00}:{g2HarnessBand.End.Minute:00} hostArgs={g2HostArgs}");
            var backend = KioskIntegrationBackend.CreateForOutOfProcessServer(
                ownedServer.BaseUrl,
                oopDatabase.ConnectionString);
            await backend.ConfigurePcNormalOfflineRate40KForG2Async();
            await backend.RegisterPcAsync(backend.CreateApiClient(), "PC-G2");
            var customerId = await backend.SeedCustomerWithCredentialAsync("g2user", "pass", 500_000);
            var (deviceId, deviceKey, leasePem) = await backend.PairAsync("PC-G2");
            var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
            var bandEdges = G2BandAlignWait.BandEdges(g2HarnessTimeBand);
            var alignNowUtc = DateTimeOffset.UtcNow;
            var alignPlan = G2BandAlignWait.ComputePlan(alignNowUtc, bandEdges);
            if (alignPlan.WaitMilliseconds <= 0)
            {
                Console.WriteLine("G2_BAND_ALIGN none");
            }
            else
            {
                Console.WriteLine(
                    $"G2_BAND_ALIGN now={alignNowUtc:O} edge={alignPlan.TriggeringEdgeTehran:O} waitMs={alignPlan.WaitMilliseconds}");
                await Task.Delay(TimeSpan.FromMilliseconds(alignPlan.WaitMilliseconds));
            }

            var login = await kioskHttp.PostAsJsonAsync(
                "/api/kiosk/auth/login",
                new { loginName = "g2user", password = "pass", stationId = "PC-G2" });
            login.EnsureSuccessStatusCode();
            var sessionId = await backend.OpenSessionIdAsync();
            var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-g2-{Guid.NewGuid():N}.db");
            var orchestrator = new KioskShellOrchestrator();
            orchestrator.ConfigureLeaseVerifier(leasePem);
            var runtime = new KioskRuntime(() => kioskHttp);
            runtime.Configure(backend.HubUri, deviceId, deviceKey, "PC-G2", queuePath, legacyWindows: true, testHubHandler: backend.TestHubHandler);
            orchestrator.BindOfflineQueue(runtime.GetQueue());
            runtime.BindSession(sessionId);
            runtime.HeartbeatAcknowledged += ack =>
            {
                orchestrator.OnHeartbeatAck(ack, sessionId, runtime.ClientMonotonicMs);
                _ = DrainG2QueueOnAckAsync(orchestrator, kioskHttp, runtime);
            };
            runtime.HeartbeatTransportFailed += () =>
                orchestrator.EnqueuePoweredSegmentOnDisconnect(sessionId, runtime.ClientMonotonicMs);
            using var leaseCts = new CancellationTokenSource();
            leaseTickTask = Task.Run(async () =>
            {
                while (!leaseCts.IsCancellationRequested)
                {
                    orchestrator.TickLease(
                        sessionId,
                        runtime.ClientMonotonicMs,
                        DateTime.UtcNow,
                        transportDown: !runtime.IsTransportConnected);
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), leaseCts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }, leaseCts.Token);
            await runtime.StartAsync(default);
            await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(60));
            AssertG2HarnessDayBandPutsSessionInOnlineDay(g2HarnessBand);
            var poweredSpanStartUtc = DateTime.UtcNow;
            var poweredSpanMonotonic = Stopwatch.StartNew();
            await Task.Delay(TimeSpan.FromMinutes(6));

            ownedServer.Stop();
            await Task.Delay(TimeSpan.FromSeconds(120));
            await ownedServer.RelaunchAsync();
            await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(180));
            await Task.Delay(TimeSpan.FromSeconds(90));

            var afterOutage1 = (await runtime.GetQueue().PendingAsync()).Count(e => e.Type == "offline_play_segment");

            ownedServer.Stop();
            await Task.Delay(TimeSpan.FromSeconds(120));
            var afterOutage2 = (await runtime.GetQueue().PendingAsync()).Count(e => e.Type == "offline_play_segment");
            Assert.True(afterOutage2 > afterOutage1, "outage 2 must enqueue offline_play_segment evidence");

            await WaitForG2MinuteBoundaryHeadroomBeforeSpanEndAsync(poweredSpanStartUtc);
            var wallBeforeEnd = DateTime.UtcNow - poweredSpanStartUtc;
            AssertG2PoweredSpanWallMonotonicConsistency(wallBeforeEnd, poweredSpanMonotonic.Elapsed, logOnPass: true);
            var poweredSpanEndUtc = DateTime.UtcNow;
            G2BandAlignWait.AssertSameSideOfAllBandEdges(
                g2HarnessTimeBand,
                new DateTimeOffset(poweredSpanStartUtc, TimeSpan.Zero),
                new[] { poweredSpanEndUtc },
                new DateTimeOffset(poweredSpanEndUtc, TimeSpan.Zero));
            var poweredSpanSeconds = (poweredSpanEndUtc - poweredSpanStartUtc).TotalSeconds;
            var secondsPastMinute = poweredSpanSeconds % 60;
            var marginToNearestMinute = Math.Min(secondsPastMinute, secondsPastMinute == 0 ? 60 : 60 - secondsPastMinute);
            Console.WriteLine(
                $"G2_MINUTE_BOUNDARY_MARGIN measured_seconds={poweredSpanSeconds:F3} margin_s={marginToNearestMinute:F3}");
            if (marginToNearestMinute < 10)
            {
                throw new InvalidOperationException(
                    $"INCONCLUSIVE: G2 span margin to nearest minute boundary is {marginToNearestMinute:F1}s (need >= 10s)");
            }

            leaseCts.Cancel();
            await KioskIntegrationBackend.AwaitBackgroundTaskBestEffortAsync(leaseTickTask);
            await runtime.DisposeAsync();
            await ownedServer.RelaunchAsync();
            await Task.Delay(TimeSpan.FromSeconds(3));

            var queueOnly = new SqliteOfflineEventQueue(queuePath);
            orchestrator.BindOfflineQueue(queueOnly);
            var drained = await orchestrator.DrainOfflineQueueAsync(async events =>
            {
                var payload = JsonSerializer.Serialize(events.Select(e => new KioskOutboundEvent
                {
                    EventId = e.EventId,
                    Type = e.Type,
                    PayloadJson = e.PayloadJson,
                    CreatedUtc = e.CreatedUtc,
                }));
                var response = await kioskHttp.PostAsync(
                    "/api/kiosk/devices/events",
                    new StringContent(payload, Encoding.UTF8, "application/json"));
                if (!response.IsSuccessStatusCode)
                {
                    return Array.Empty<Guid>();
                }

                var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                return body.RootElement.TryGetProperty("ackedEventIds", out var ids)
                    ? ids.EnumerateArray().Select(x => x.GetGuid()).ToList()
                    : (IReadOnlyList<Guid>)Array.Empty<Guid>();
            }, default);
            Assert.True(drained > 0);

            await backend.PostSessionStopWithFailureDiagnosticsAsync(sessionId);
            var evidence = await backend.CollectG2EvidenceAsync(sessionId, poweredSpanSeconds);
            AssertG2PoweredSpanWallMonotonicConsistency(
                DateTime.UtcNow - poweredSpanStartUtc,
                poweredSpanMonotonic.Elapsed,
                logOnPass: true);
            Console.WriteLine("G2_ROW_DUMP " + evidence.ToDumpLine());
            Console.WriteLine(
                $"G2_ORACLE measured_seconds={poweredSpanSeconds:F1} minutes={evidence.ExpectedBillableMinutes} expected_collectible={evidence.ExpectedCollectibleToman}");
            Assert.Equal(80_000, evidence.PcNormalOnlineDayHourlyToman);
            Assert.Equal(40_000, evidence.PcNormalOfflineDayHourlyToman);
            Assert.Equal(0, evidence.OfflinePlaySegmentCount);
            Assert.Equal(evidence.ExpectedBillableMinutes, evidence.CheckpointCount);
            Assert.Equal(0, evidence.DuplicateCheckpointMinuteBuckets);
            G2BandAlignWait.AssertSameSideOfAllBandEdges(
                g2HarnessTimeBand,
                new DateTimeOffset(evidence.SessionStartedAtUtc, TimeSpan.Zero),
                evidence.CheckpointAtUtc,
                new DateTimeOffset(poweredSpanEndUtc, TimeSpan.Zero));
            Assert.Equal(evidence.ExpectedCollectibleToman, evidence.PendingBillCollectibleToman);
        }
        finally
        {
            if (ownedServer is not null)
            {
                await ownedServer.DisposeAsync();
                Environment.SetEnvironmentVariable("CHECKPOINT_SERVER_URL", priorCheckpointUrl);
            }

            if (oopDatabase is not null)
            {
                await oopDatabase.DisposeAsync();
            }
        }
    }

    private static void AssertG2HarnessDayBandPutsSessionInOnlineDay((TimeOfDay Start, TimeOfDay End) harnessBand)
    {
        var (start, end) = harnessBand;
        var now = TehranTime.FromUtc(DateTime.UtcNow);
        if (IsInsideHarnessSpecialBand(now, start, end))
        {
            Assert.Fail(
                $"G2 requires test-host --pc-band day; now {now:yyyy-MM-dd HH:mm} Tehran is inside harness special {start.Hour:00}:{start.Minute:00}–{end.Hour:00}:{end.Minute:00}.");
        }
    }

    private static bool IsInsideHarnessSpecialBand(DateTimeOffset tehranLocal, TimeOfDay bandStart, TimeOfDay bandEnd)
    {
        var minuteOfDay = (tehranLocal.Hour * 60) + tehranLocal.Minute;
        var startMinute = (bandStart.Hour * 60) + bandStart.Minute;
        var endMinute = (bandEnd.Hour * 60) + bandEnd.Minute;
        return startMinute <= endMinute
            ? minuteOfDay >= startMinute && minuteOfDay < endMinute
            : minuteOfDay >= startMinute || minuteOfDay < endMinute;
    }

    private static async Task DrainG2QueueOnAckAsync(
        KioskShellOrchestrator orchestrator,
        HttpClient kioskHttp,
        KioskRuntime runtime)
    {
        if (!runtime.IsTransportConnected)
        {
            return;
        }

        try
        {
            await orchestrator.DrainOfflineQueueAsync(async events =>
            {
                var payload = JsonSerializer.Serialize(events.Select(e => new KioskOutboundEvent
                {
                    EventId = e.EventId,
                    Type = e.Type,
                    PayloadJson = e.PayloadJson,
                    CreatedUtc = e.CreatedUtc,
                }));
                var response = await kioskHttp.PostAsync(
                    "/api/kiosk/devices/events",
                    new StringContent(payload, Encoding.UTF8, "application/json"));
                if (!response.IsSuccessStatusCode)
                {
                    return Array.Empty<Guid>();
                }

                var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                return body.RootElement.TryGetProperty("ackedEventIds", out var ids)
                    ? ids.EnumerateArray().Select(x => x.GetGuid()).ToList()
                    : (IReadOnlyList<Guid>)Array.Empty<Guid>();
            }, default);
        }
        catch
        {
            // drain is best-effort on ack, same as QA harness
        }
    }

    private static async Task FinalizeCiOwnedServerAsync(
        OutOfProcessLiveServer? ownedServer,
        bool usesCiServer,
        bool serverStoppedForOutage,
        string? priorCheckpointUrl)
    {
        if (ownedServer is null)
        {
            return;
        }

        if (!usesCiServer)
        {
            await ownedServer.DisposeAsync();
            Environment.SetEnvironmentVariable("CHECKPOINT_SERVER_URL", priorCheckpointUrl);
            return;
        }

        if (serverStoppedForOutage)
        {
            try
            {
                await ownedServer.RelaunchAsync();
            }
            catch
            {
                return;
            }
        }

        ownedServer.RecordCiLiveServerPidForIntegrationCleanup();
    }

    internal static void AssertG2PoweredSpanWallMonotonicConsistency(
        TimeSpan wallSpan,
        TimeSpan monotonicSpan,
        double maxDeltaSeconds = 30,
        bool logOnPass = false)
    {
        var driftSeconds = Math.Abs(wallSpan.TotalSeconds - monotonicSpan.TotalSeconds);
        if (logOnPass)
        {
            Console.WriteLine(
                $"G2_WALL_MONOTONIC_DRIFT measured_wall_s={wallSpan.TotalSeconds:F3} monotonic_s={monotonicSpan.TotalSeconds:F3} drift_s={driftSeconds:F3}");
        }

        if (driftSeconds > maxDeltaSeconds)
        {
            throw new InvalidOperationException(
                $"INCONCLUSIVE: G2 powered span wall vs monotonic drift {driftSeconds:F1}s (max {maxDeltaSeconds}s)");
        }
    }

    [Fact]
    public void g2_powered_span_wall_monotonic_guard_fails_when_drift_exceeds_30_seconds()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            AssertG2PoweredSpanWallMonotonicConsistency(TimeSpan.FromSeconds(100), TimeSpan.FromSeconds(50)));
        Assert.StartsWith("INCONCLUSIVE:", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void g2_powered_span_wall_monotonic_guard_passes_when_drift_within_30_seconds()
    {
        AssertG2PoweredSpanWallMonotonicConsistency(TimeSpan.FromSeconds(400), TimeSpan.FromSeconds(385));
    }

    private static async Task WaitForG2MinuteBoundaryHeadroomBeforeSpanEndAsync(DateTime poweredSpanStartUtc)
    {
        const double minMarginSeconds = 10;
        var deadline = DateTime.UtcNow.AddSeconds(120);
        while (DateTime.UtcNow < deadline)
        {
            var poweredSpanSeconds = (DateTime.UtcNow - poweredSpanStartUtc).TotalSeconds;
            var secondsPastMinute = poweredSpanSeconds % 60;
            var marginToNearestMinute = Math.Min(secondsPastMinute, secondsPastMinute == 0 ? 60 : 60 - secondsPastMinute);
            if (marginToNearestMinute >= minMarginSeconds)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        throw new InvalidOperationException("Timed out waiting for G2 span minute-boundary headroom before span end.");
    }

    private static async Task WaitUntilTransportConnectedAsync(KioskRuntime runtime, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < deadline)
        {
            if (runtime.IsTransportConnected)
            {
                return;
            }

            await Task.Delay(500);
        }

        Assert.Fail("Kiosk runtime transport did not connect before timeout.");
    }

    private static async Task WaitForHeartbeatAdvanceAsync(KioskIntegrationBackend backend, Guid deviceId, int heartbeatBefore, DateTime? lastSeenBefore)
    {
        for (var attempt = 0; attempt < 12; attempt++)
        {
            await Task.Delay(TimeSpan.FromSeconds(6));
            var count = await backend.CountHeartbeatsAsync();
            var lastSeen = await backend.DeviceLastSeenUtcAsync(deviceId);
            if (count < heartbeatBefore + 3)
            {
                continue;
            }

            if (lastSeenBefore is null || !lastSeen.HasValue)
            {
                return;
            }

            if (lastSeen > lastSeenBefore)
            {
                return;
            }
        }

        Assert.Fail("Expected at least 3 advancing kiosk heartbeats on the server.");
    }

    /// <summary>Brief §10.4.7 (b) — server outage while internet OFF; station desired stays OFF (L3 firewall proof in net48 guard tests).</summary>
    [Trait("Category", "LiveCheckpointServer")]
    [Fact(Timeout = 180_000)]
    public async Task live_server_pc_internet_off_unaffected_by_server_outage()
    {
        if (!KioskIntegrationBackend.IsLiveMode)
        {
            IntegrationTestCi.FailIfActive("CHECKPOINT_SERVER_URL must be set in CI for live_server_pc_internet_off_unaffected_by_server_outage.");
            return;
        }

        OutOfProcessLiveServer? ownedServer = null;
        var priorCheckpointUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL");
        var ciPid = 0;
        var usesCiServer = KioskIntegrationBackend.IsLiveMode
            && int.TryParse(Environment.GetEnvironmentVariable("GAMECLUB_SERVER_PID"), out ciPid);
        var serverStopped = false;
        try
        {
            var backend = KioskIntegrationBackend.Create(null);
            ownedServer = OutOfProcessLiveServer.AttachExisting(ciPid, priorCheckpointUrl!);
            await backend.ResetAsync();
            await backend.SetPcNormalOfflineRatesAsync();
            await backend.RegisterPcAsync(backend.CreateApiClient(), "PC-OUTAGE");
            await backend.SeedCustomerWithCredentialAsync("inetout", "pass", 200_000);
            var (deviceId, deviceKey, _) = await backend.PairAsync("PC-OUTAGE");
            var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
            (await kioskHttp.PostAsJsonAsync(
                "/api/kiosk/auth/login",
                new { loginName = "inetout", password = "pass", stationId = "PC-OUTAGE" })).EnsureSuccessStatusCode();
            var sessionId = await backend.OpenSessionIdAsync();
            var op = await backend.CreateOperatorClientAsync();
            var rv = (await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid"))!
                .Single(t => t.GetProperty("id").GetString() == "PC-OUTAGE").GetProperty("rowVersion").GetUInt32();
            (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/internet", new
            {
                on = false,
                expectedVersion = rv,
                commandId = Guid.NewGuid(),
            })).EnsureSuccessStatusCode();

            KioskLiveServerRegistry.LogServerKill(ciPid, "live_server_pc_internet_off_outage_b");
            KioskLiveServerRegistry.Unregister(ciPid);
            Process.GetProcessById(ciPid).Kill(entireProcessTree: true);
            serverStopped = true;

            await ownedServer.RelaunchAsync();
            serverStopped = false;

            op = await backend.CreateOperatorClientAsync();
            var tile = (await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid"))!
                .Single(t => t.GetProperty("id").GetString() == "PC-OUTAGE");
            Assert.False(tile.GetProperty("internetOn").GetBoolean());
            Assert.False(tile.GetProperty("internetDesiredOn").GetBoolean());
            _ = deviceKey;
            _ = sessionId;
        }
        finally
        {
            if (usesCiServer && ownedServer is not null && serverStopped)
            {
                try
                {
                    await ownedServer.RelaunchAsync();
                }
                catch
                {
                    /* best-effort */
                }
            }
            else if (usesCiServer && ownedServer is not null)
            {
                await FinalizeCiOwnedServerAsync(ownedServer, usesCiServer, false, priorCheckpointUrl);
            }
        }
    }

    /// <summary>Brief §10.4.7 (c) — kiosk killed while disconnected; ON press queues until reconnect, segment at press.</summary>
    [Trait("Category", "LiveCheckpointServer")]
    [Fact(Timeout = 240_000)]
    public async Task live_server_pc_internet_on_while_kiosk_killed_shows_pending_then_applied_on_reconnect()
    {
        if (!KioskIntegrationBackend.IsLiveMode)
        {
            IntegrationTestCi.FailIfActive(
                "CHECKPOINT_SERVER_URL must be set in CI for live_server_pc_internet_on_while_kiosk_killed_shows_pending_then_applied_on_reconnect.");
            return;
        }

        OutOfProcessLiveServer? ownedServer = null;
        var priorCheckpointUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL");
        var ciPid = 0;
        var usesCiServer = KioskIntegrationBackend.IsLiveMode
            && int.TryParse(Environment.GetEnvironmentVariable("GAMECLUB_SERVER_PID"), out ciPid);
        KioskRuntime? runtime = null;
        var serverStopped = false;
        try
        {
            var backend = KioskIntegrationBackend.Create(null);
            ownedServer = OutOfProcessLiveServer.AttachExisting(ciPid, priorCheckpointUrl!);
            await backend.ResetAsync();
            await backend.SetPcNormalOfflineRatesAsync();
            await backend.RegisterPcAsync(backend.CreateApiClient(), "PC-KILL");
            await backend.SeedCustomerWithCredentialAsync("inetkill", "pass", 200_000);
            var (deviceId, deviceKey, _) = await backend.PairAsync("PC-KILL");
            var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
            var login = await kioskHttp.PostAsJsonAsync(
                "/api/kiosk/auth/login",
                new { loginName = "inetkill", password = "pass", stationId = "PC-KILL" });
            login.EnsureSuccessStatusCode();
            var sessionId = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetGuid();

            var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-inet-kill-{Guid.NewGuid():N}.db");
            runtime = new KioskRuntime(() => kioskHttp);
            runtime.Configure(
                backend.HubUri,
                deviceId,
                deviceKey,
                "PC-KILL",
                queuePath,
                legacyWindows: true,
                testHubHandler: backend.TestHubHandler);
            runtime.BindSession(sessionId);
            await runtime.StartAsync(default);
            await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(45));

            var op = await backend.CreateOperatorClientAsync();
            var rv0 = (await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid"))!
                .Single(t => t.GetProperty("id").GetString() == "PC-KILL").GetProperty("rowVersion").GetUInt32();
            var offPressAt = DateTime.UtcNow;
            (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/internet", new
            {
                on = false,
                expectedVersion = rv0,
                commandId = Guid.NewGuid(),
            })).EnsureSuccessStatusCode();

            KioskLiveServerRegistry.LogServerKill(ciPid, "live_server_pc_internet_kiosk_kill_c");
            KioskLiveServerRegistry.Unregister(ciPid);
            Process.GetProcessById(ciPid).Kill(entireProcessTree: true);
            serverStopped = true;
            await runtime.DisposeAsync();
            runtime = null;

            await ownedServer.RelaunchAsync();
            serverStopped = false;
            await Task.Delay(TimeSpan.FromSeconds(3));

            op = await backend.CreateOperatorClientAsync();
            var tile = (await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid"))!
                .Single(t => t.GetProperty("id").GetString() == "PC-KILL");
            var rv = tile.GetProperty("rowVersion").GetUInt32();
            var pressAt = DateTime.UtcNow;
            (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/internet", new
            {
                on = true,
                expectedVersion = rv,
                commandId = Guid.NewGuid(),
            })).EnsureSuccessStatusCode();

            var afterPress = (await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid"))!
                .Single(t => t.GetProperty("id").GetString() == "PC-KILL");
            Assert.True(afterPress.GetProperty("internetPending").GetBoolean());
            Assert.False(afterPress.GetProperty("kioskConnected").GetBoolean());
            Assert.True(afterPress.GetProperty("internetOn").GetBoolean());

            var segmentsBeforeReconnect = await backend.ReadPlaySegmentsAsync(sessionId);
            Assert.Contains(
                segmentsBeforeReconnect,
                s => string.Equals(s.Mode, nameof(PlayMode.Online), StringComparison.Ordinal));

            runtime = new KioskRuntime(() => kioskHttp);
            runtime.Configure(
                backend.HubUri,
                deviceId,
                deviceKey,
                "PC-KILL",
                queuePath,
                legacyWindows: true,
                testHubHandler: backend.TestHubHandler);
            runtime.BindSession(sessionId);
            await runtime.StartAsync(default);
            await WaitUntilTransportConnectedAsync(runtime, TimeSpan.FromSeconds(45));

            var appliedDeadline = DateTime.UtcNow.AddSeconds(45);
            JsonElement? lastTile = null;
            while (DateTime.UtcNow < appliedDeadline)
            {
                var grid = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
                lastTile = grid!.Single(t => t.GetProperty("id").GetString() == "PC-KILL");
                if (!lastTile.Value.GetProperty("internetPending").GetBoolean()
                    && lastTile.Value.GetProperty("internetOn").GetBoolean())
                {
                    break;
                }

                await Task.Delay(1_000);
            }

            Assert.NotNull(lastTile);
            Assert.True(lastTile!.Value.GetProperty("internetOn").GetBoolean());

            var segments = await backend.ReadPlaySegmentSequenceAsync(sessionId);
            Assert.Equal(3, segments.Count);
            Assert.All(segments, s => Assert.True(s.StartUtc <= (s.EndUtc ?? DateTime.UtcNow.AddMinutes(5)), "segment end must not precede start"));
            Assert.Equal(nameof(PlayMode.Online), segments[0].Mode);
            Assert.Equal(nameof(PlayMode.Offline), segments[1].Mode);
            Assert.Equal(nameof(PlayMode.Online), segments[2].Mode);
            Assert.True(segments[1].StartUtc.ToUniversalTime() >= offPressAt.AddSeconds(-5), "Offline segment must start at OFF press (brief L11).");
            Assert.True(segments[1].StartUtc.ToUniversalTime() <= offPressAt.AddSeconds(5), "Offline segment must start at OFF press (brief L11).");
            Assert.True(segments[2].StartUtc.ToUniversalTime() >= pressAt.AddSeconds(-5), "Online segment must start at ON press while disconnected (brief §10.4.7(c), L11).");
            Assert.True(segments[2].StartUtc.ToUniversalTime() <= pressAt.AddSeconds(5), "Online segment must start at ON press while disconnected (brief §10.4.7(c), L11).");
            Assert.True(segments[2].EndUtc is null, "final online segment remains open until session end");
            Assert.True(
                segments[0].StartUtc < segments[1].StartUtc && segments[1].StartUtc < segments[2].StartUtc,
                "segment sequence must be strictly ordered by press boundaries");
            _ = deviceKey;
        }
        finally
        {
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }

            if (usesCiServer && ownedServer is not null && serverStopped)
            {
                try
                {
                    await ownedServer.RelaunchAsync();
                }
                catch
                {
                    /* best-effort */
                }
            }
            else if (usesCiServer && ownedServer is not null)
            {
                await FinalizeCiOwnedServerAsync(ownedServer, usesCiServer, false, priorCheckpointUrl);
            }
        }
    }

    /// <summary>Brief §10.4.7 (a),(d),(e) — live server internet desired/applied without cafe hardware.</summary>
    [Trait("Category", "LiveCheckpointServer")]
    [Fact(Timeout = 120_000)]
    public async Task live_server_pc_internet_toggle_off_report_applied_then_session_end_on()
    {
        if (!KioskIntegrationBackend.IsLiveMode)
        {
            IntegrationTestCi.FailIfActive("CHECKPOINT_SERVER_URL must be set in CI for live_server_pc_internet_toggle_off_report_applied_then_session_end_on.");
            return;
        }

        await _backend.ResetAsync();
        await _backend.SetPcNormalOfflineRatesAsync();
        await _backend.RegisterPcAsync(_backend.CreateApiClient(), "PC-INET");
        await _backend.SeedCustomerWithCredentialAsync("inete2e", "pass", 200_000);
        var (deviceId, deviceKey, _) = await _backend.PairAsync("PC-INET");
        var kioskHttp = _backend.CreateKioskHttpClient(deviceId, deviceKey);
        var login = await kioskHttp.PostAsJsonAsync(
            "/api/kiosk/auth/login",
            new { loginName = "inete2e", password = "pass", stationId = "PC-INET" });
        login.EnsureSuccessStatusCode();
        var sessionId = await _backend.OpenSessionIdAsync();
        var op = await _backend.CreateOperatorClientAsync();
        var startGrid = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        var rv = startGrid!.Single(t => t.GetProperty("id").GetString() == "PC-INET").GetProperty("rowVersion").GetUInt32();
        var off = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/internet", new
        {
            on = false,
            expectedVersion = rv,
            commandId = Guid.NewGuid(),
        });
        off.EnsureSuccessStatusCode();
        var offBody = await off.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(offBody!.GetProperty("internetOn").GetBoolean());
        var gridAfterOff = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        var tileAfterOff = gridAfterOff!.Single(t => t.GetProperty("id").GetString() == "PC-INET");
        Assert.True(tileAfterOff.GetProperty("internetPending").GetBoolean() || !tileAfterOff.GetProperty("internetOn").GetBoolean());

        var stop = await _backend.CreateApiClient().PostAsync($"/api/sessions/{sessionId}/stop", null);
        stop.EnsureSuccessStatusCode();
        var endGrid = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        var endTile = endGrid!.Single(t => t.GetProperty("id").GetString() == "PC-INET");
        Assert.True(endTile.GetProperty("internetDesiredOn").GetBoolean());
    }

    private readonly record struct HeartbeatProbeSnapshot(
        DateTime Utc,
        int ServerHeartbeatCount,
        DateTime? DeviceLastSeenUtc,
        DateTime? LastSuccessfulClientAckUtc,
        int ConsecutiveHeartbeatFailures,
        KioskTransportPhase TransportPhase,
        string LastTransportError,
        int HeartbeatLoopStarts);

    private static async Task<HeartbeatProbeSnapshot> ProbeHeartbeatOnceAsync(
        KioskRuntime runtime,
        KioskIntegrationBackend backend,
        Guid deviceId,
        string deviceKey)
    {
        return new HeartbeatProbeSnapshot(
            DateTime.UtcNow,
            await backend.CountHeartbeatsForDeviceAsync(deviceId),
            await backend.DeviceLastSeenUtcAsync(deviceId),
            runtime.LastSuccessfulHeartbeatAckUtc,
            runtime.ConsecutiveHeartbeatFailures,
            runtime.TransportPhase,
            runtime.LastTransportErrorDetail,
            runtime.HeartbeatLoopStartCount);
    }

    private async Task<string> BuildHeartbeatAssertDiagnosticsAsync(
        KioskRuntime runtime,
        KioskIntegrationBackend backend,
        Guid deviceId,
        string deviceKey,
        int heartbeatBefore,
        int clientAcks,
        HeartbeatProbeSnapshot? lastProbe,
        string summary)
    {
        var probe = lastProbe ?? await ProbeHeartbeatOnceAsync(runtime, backend, deviceId, deviceKey);
        var queueErrors = new List<string>();
        foreach (var item in await runtime.GetQueue().PendingAsync())
        {
            if (item.Type == "heartbeat_error")
            {
                queueErrors.Add(item.PayloadJson);
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine(summary);
        sb.AppendLine($"device_id={deviceId} device_key_prefix={deviceKey[..Math.Min(8, deviceKey.Length)]}...");
        sb.AppendLine($"device_heartbeat_rows_before={heartbeatBefore} now={probe.ServerHeartbeatCount}");
        sb.AppendLine($"client_acks={clientAcks} last_client_ack_utc={probe.LastSuccessfulClientAckUtc:O}");
        sb.AppendLine($"device_last_seen_utc={probe.DeviceLastSeenUtc:O}");
        sb.AppendLine($"transport_phase={probe.TransportPhase} connected={runtime.IsTransportConnected}");
        sb.AppendLine($"consecutive_heartbeat_failures={probe.ConsecutiveHeartbeatFailures} loop_starts={probe.HeartbeatLoopStarts}");
        sb.AppendLine($"last_transport_error={probe.LastTransportError}");
        sb.AppendLine("queue_heartbeat_errors:");
        foreach (var err in queueErrors)
        {
            sb.AppendLine("  " + err);
        }

        sb.AppendLine("server_log_tail:");
        sb.AppendLine(TryReadLiveServerLogTail(80));
        return sb.ToString();
    }

    private static string TryReadLiveServerLogTail(int maxLines)
    {
        var candidates = new List<string>();
        var repoRoot = FindRepoRoot();
        if (repoRoot is not null)
        {
            var logDir = Path.Combine(repoRoot, "artifacts", "kiosk-windows-logs");
            candidates.Add(Path.Combine(logDir, "server-day-out.log"));
            candidates.Add(Path.Combine(logDir, "server-day-err.log"));
            candidates.Add(Path.Combine(logDir, "live-checkpoint-server-out.log"));
            if (Directory.Exists(logDir))
            {
                candidates.AddRange(Directory.GetFiles(logDir, "server-relaunch-*-out.log"));
            }
        }

        foreach (var path in candidates.Distinct())
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                var lines = File.ReadAllLines(path);
                var tail = lines.Skip(Math.Max(0, lines.Length - maxLines));
                return string.Join(Environment.NewLine, tail);
            }
            catch
            {
                /* try next */
            }
        }

        return "(no server log found)";
    }

    [Fact(Timeout = 120_000)]
    public async Task net10_in_process_waf_can_start_while_oop_server_running()
    {
        if (KioskIntegrationBackend.IsLiveMode)
        {
            return;
        }

        await using var oopDb = await OutOfProcessTestDatabase.CreateAndMigrateAsync();
        var ownedServer = await OutOfProcessLiveServer.StartNewAsync(oopDb);
        try
        {
            var backend = KioskIntegrationBackend.CreateForOutOfProcessServer(ownedServer.BaseUrl, oopDb.ConnectionString);
            await backend.ResetAsync();
            _ = _factory.CreateClientWithKey();
            var probe = backend.CreateApiClient();
            var response = await probe.GetAsync("/api/stations");
            response.EnsureSuccessStatusCode();
        }
        finally
        {
            ownedServer.Stop();
        }
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}

public sealed class WindowsIntegrationApplicationFactory : GameClubWebApplicationFactory
{
    public WindowsIntegrationApplicationFactory()
    {
        HarnessPcSpecialBand = GameClub.Server.Testing.PcSpecialBandHarnessSchedule.OptionsForBand("day");
        IsolateDatabaseFromEnvironment = true;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting(WebHostDefaults.ServerUrlsKey, "http://127.0.0.1:0");
    }
}

[CollectionDefinition("windows-kiosk-server")]
public sealed class WindowsKioskServerCollection
    : ICollectionFixture<WindowsIntegrationApplicationFactory>, ICollectionFixture<KioskLiveServerAssemblyFixture>;

#endif
