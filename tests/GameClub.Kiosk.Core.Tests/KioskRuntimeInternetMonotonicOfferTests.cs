using System.Threading;
using GameClub.Kiosk.Core.Connection;
using GameClub.Kiosk.Core.Internet;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

public sealed class KioskRuntimeInternetMonotonicOfferTests
{
    private const string StationId = "PC-1";
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(10);

    private sealed class NoOpQueue : IOfflineEventQueue
    {
        public Task EnqueueAsync(Guid eventId, string type, string payloadJson, DateTime createdUtc, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task<IReadOnlyList<QueuedEvent>> PendingAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<QueuedEvent>>(Array.Empty<QueuedEvent>());

        public Task AckAsync(Guid eventId, CancellationToken ct = default) => Task.CompletedTask;

        public void Close()
        {
        }
    }

    private static SignedInternetCommand Command(Guid epoch, long version, bool on = false, DateTime? issuedAtUtc = null)
        => new()
        {
            Payload = new InternetCommandPayload
            {
                StationId = StationId,
                Epoch = epoch,
                Version = version,
                On = on,
                IssuedAtUtc = issuedAtUtc ?? DateTime.UtcNow,
            },
            SignatureBase64 = "dGVzdA==",
        };

    private static KioskRuntime NewRuntime(SemaphoreSlim drains)
    {
        var transport = new FakeKioskHubTransport
        {
            HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" }),
        };
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(1),
        };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", StationId);
        return runtime;
    }

    private static async Task AwaitAsync(SemaphoreSlim gate, string what)
        => Assert.True(await gate.WaitAsync(GateTimeout), $"timed out waiting for {what}");

    [Fact]
    public async Task PcInternet_monotonic_stale_offer_rejected_synchronously_at_offer_no_worker_start()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
            Task.FromResult("""{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""");
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        var workerStarts = runtime.TestInternetApplyWorkerStartCountForTests;
        var activeGen = runtime.InternetApplyActiveWorkerGenerationForTests;
        KioskInternetAppliedReport? synth = null;
        runtime.TestSyntheticStalePublishedForTests = r => synth = r;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        Assert.NotNull(synth);
        Assert.Equal(workerStarts, runtime.TestInternetApplyWorkerStartCountForTests);
        Assert.Equal(activeGen, runtime.InternetApplyActiveWorkerGenerationForTests);
        Assert.NotNull(synth);
        Assert.Equal("rejected_stale", synth!.Error);
        Assert.Equal(1, synth.Version);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_stale_v1_after_v2_no_extra_guard_apply()
    {
        var epoch = Guid.NewGuid();
        var v1 = Command(epoch, 1);
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return Task.FromResult("""{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        Assert.Equal(1, guardCalls);
        var before = runtime.InternetApplyInvocationCountForTests;
        KioskInternetAppliedReport? synth = null;
        runtime.TestSyntheticStalePublishedForTests = r => synth = r;
        runtime.TestOfferInternetCommandForTests(v1);
        Assert.Equal(before, runtime.InternetApplyInvocationCountForTests);
        Assert.Equal(1, guardCalls);
        Assert.NotNull(synth);
        Assert.Equal("rejected_stale", synth!.Error);
        Assert.Equal(1, synth.Version);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_stale_v1_after_v2_last_report_stays_v2_success()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
            Task.FromResult("""{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""");
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        var last = runtime.LastInternetReportForTests;
        Assert.NotNull(last);
        Assert.Equal(2, last!.Version);
        Assert.Null(last.Error);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        last = runtime.LastInternetReportForTests;
        Assert.Equal(2, last!.Version);
        Assert.Null(last.Error);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_transport_error_v1_then_v2_decided_then_v1_offer_is_stale()
    {
        var epoch = Guid.NewGuid();
        var v1 = Command(epoch, 1);
        var v2 = Command(epoch, 2);
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var faults = 0;
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            if (Interlocked.Increment(ref faults) == 1)
            {
                throw new IOException("pipe");
            }

            return Task.FromResult("""{"on":false}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(v1);
        await AwaitAsync(drains, "v1 transport");
        Assert.Equal(1, guardCalls);
        runtime.TestOfferInternetCommandForTests(v1);
        await AwaitAsync(drains, "v1 retry");
        Assert.Equal(2, guardCalls);
        runtime.TestOfferInternetCommandForTests(v2);
        await AwaitAsync(drains, "v2");
        Assert.Equal(3, guardCalls);
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(v1);
        Assert.Equal(before, guardCalls);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_apply_failed_v5_then_v3_offer_is_stale()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (cmd, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            if (cmd.Payload.Version == 5)
            {
                return Task.FromResult("""{"error":"apply_failed:test"}""");
            }

            return Task.FromResult("""{"on":true}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        await AwaitAsync(drains, "v5 fail");
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 3));
        Assert.Equal(before, guardCalls);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_success_watermark_blocks_older_offer()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return Task.FromResult("""{"on":false}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        Assert.Equal(before, guardCalls);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_guard_json_error_watermark_blocks_older_offer()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (cmd, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return cmd.Payload.Version == 4
                ? Task.FromResult("""{"error":"apply_failed:json"}""")
                : Task.FromResult("""{"on":true}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 4));
        await AwaitAsync(drains, "v4 err");
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 3));
        Assert.Equal(before, guardCalls);
        await runtime.DisposeAsync();
    }

    [Fact]
    public void PcInternet_monotonic_gate_equal_version_at_watermark_is_stale()
    {
        var epoch = Guid.NewGuid();
        var gate = new InternetOfferMonotonicGate();
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = epoch, Version = 1, On = false },
            Command(epoch, 1).Payload);
        var result = gate.TryOffer(Command(epoch, 1), StationId);
        Assert.Equal(InternetOfferDecision.RepublishGuardFinal, result.Decision);
        Assert.NotNull(result.FinalGuardReport);
        Assert.Equal(1, result.FinalGuardReport!.Version);
    }

    [Fact]
    public void PcInternet_monotonic_purges_stale_from_queue_when_watermark_rises()
    {
        var epoch = Guid.NewGuid();
        var gate = new InternetOfferMonotonicGate();
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = epoch, Version = 2, On = false },
            Command(epoch, 2).Payload);
        var queue = new Queue<SignedInternetCommand>();
        queue.Enqueue(Command(epoch, 1));
        queue.Enqueue(Command(epoch, 3));
        gate.PurgeStaleFromQueue(queue);
        Assert.Single(queue);
        Assert.Equal(3, queue.Peek().Payload.Version);
    }

    [Fact]
    public async Task PcInternet_monotonic_dequeue_skips_stale_without_guard()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return Task.FromResult("""{"on":false}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        var before = guardCalls;
        KioskInternetAppliedReport? synth = null;
        runtime.TestSyntheticStalePublishedForTests = r => synth = r;
        runtime.TestEnqueueInternetCommandForTests(Command(epoch, 1));
        await AwaitAsync(drains, "stale dequeue");
        Assert.Equal(before, guardCalls);
        Assert.NotNull(synth);
        Assert.Equal(1, synth!.Version);
        Assert.Equal("rejected_stale", synth.Error);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_watermark_survives_heartbeat_start_async()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return Task.FromResult("""{"on":false}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        await runtime.StartAsync(cts.Token);
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        Assert.Equal(before, guardCalls);
        Assert.Equal(2, runtime.TestInternetOfferGateForTests.WatermarkForTests(epoch));
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_cross_epoch_issued_at_stale_at_offer()
    {
        var olderEpoch = Guid.NewGuid();
        var olderPayload = new InternetCommandPayload
        {
            StationId = StationId,
            Epoch = olderEpoch,
            Version = 3,
            On = true,
            IssuedAtUtc = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
        };
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
            Task.FromResult("""{"on":false}""");
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(new SignedInternetCommand
        {
            Payload = olderPayload,
            SignatureBase64 = "dGVzdA==",
        });
        await AwaitAsync(drains, "older epoch");
        var newerEpoch = Guid.NewGuid();
        var stale = Command(newerEpoch, 1, issuedAtUtc: olderPayload.IssuedAtUtc.AddMinutes(-1));
        var guardCalls = 0;
        runtime.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return Task.FromResult("""{"on":true}""");
        };
        runtime.TestOfferInternetCommandForTests(stale);
        Assert.Equal(0, guardCalls);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_apply_failed_v5_not_masked_by_stale_v3_reoffer_v5_republishes_verdict()
    {
        const string fail = "apply_failed:x";
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (cmd, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return cmd.Payload.Version == 5
                ? Task.FromResult($$"""{"error":"{{fail}}"}""")
                : Task.FromResult("""{"on":true}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        await AwaitAsync(drains, "v5 fail");
        Assert.Equal(fail, runtime.LastInternetReportForTests?.Error);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 3));
        Assert.Equal(fail, runtime.LastInternetReportForTests?.Error);
        Assert.Equal(5, runtime.LastInternetReportForTests?.Version);
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        Assert.Equal(fail, runtime.LastInternetReportForTests?.Error);
        Assert.Equal(5, runtime.LastInternetReportForTests?.Version);
        Assert.Equal(before, guardCalls);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_success_v2_not_masked_by_stale_v1_reoffer_v2_republishes_success()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return Task.FromResult("""{"on":false}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        Assert.Null(runtime.LastInternetReportForTests?.Error);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        Assert.Null(runtime.LastInternetReportForTests?.Error);
        Assert.Equal(2, runtime.LastInternetReportForTests?.Version);
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        Assert.Null(runtime.LastInternetReportForTests?.Error);
        Assert.Equal(2, runtime.LastInternetReportForTests?.Version);
        Assert.Equal(before, guardCalls);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_invalid_issued_at_fail_closed()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        var audited = false;
        runtime.TestInternetOfferGateForTests.IssuedAtAuditHook = (_, _) => audited = true;
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        var bad = new SignedInternetCommand
        {
            Payload = new InternetCommandPayload
            {
                StationId = StationId,
                Epoch = epoch,
                Version = 1,
                On = false,
                IssuedAtUtc = default,
            },
            SignatureBase64 = "dGVzdA==",
        };
        var guardCalls = 0;
        KioskInternetAppliedReport? synth = null;
        runtime.TestSyntheticStalePublishedForTests = r => synth = r;
        runtime.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            return Task.FromResult("{}");
        };
        runtime.TestOfferInternetCommandForTests(bad);
        Assert.True(audited);
        Assert.NotNull(synth);
        Assert.Equal("rejected_stale", synth!.Error);
        Assert.Equal(0, guardCalls);
        await runtime.DisposeAsync();
    }
}