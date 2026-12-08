using System.Threading;
using GameClub.Kiosk.Core.Connection;
using GameClub.Kiosk.Core.Internet;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;
using GameClub.Kiosk.Core.Tests.Krace;

namespace GameClub.Kiosk.Core.Tests;

public sealed class KioskRuntimeInternetMonotonicOfferTests
{
    private const string StationId = "PC-1";
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(10);
    private static readonly Guid CrossEpochA = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid CrossEpochB = Guid.Parse("00000000-0000-0000-0000-000000000002");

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
        KraceFrameworkProbe.LogAndAssertForCell();
        var epoch = Guid.NewGuid();
        var v1 = Command(epoch, 1);
        var v2 = Command(epoch, 2);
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
        runtime.TestOfferInternetCommandForTests(v1);
        await AwaitAsync(drains, "v1");
        runtime.TestOfferInternetCommandForTests(v2);
        await AwaitAsync(drains, "v2");
        Assert.Equal(2, guardCalls);
        var before = runtime.InternetApplyInvocationCountForTests;
        KioskInternetAppliedReport? synth = null;
        runtime.TestSyntheticStalePublishedForTests = r => synth = r;
        runtime.TestOfferInternetCommandForTests(v1);
        Assert.Equal(before, runtime.InternetApplyInvocationCountForTests);
        Assert.Equal(2, guardCalls);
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
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        await AwaitAsync(drains, "v1");
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        var last = runtime.LastInternetReportForTests;
        Assert.NotNull(last);
        Assert.Equal(2, last!.Version);
        Assert.Null(last.Error);
        KioskInternetAppliedReport? synth = null;
        runtime.TestSyntheticStalePublishedForTests = r => synth = r;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        last = runtime.LastInternetReportForTests;
        Assert.Equal(2, last!.Version);
        Assert.Null(last.Error);
        Assert.NotNull(synth);
        Assert.Equal("rejected_stale", synth!.Error);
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
    public void PcInternet_monotonic_gate_equal_version_at_watermark_republishes_when_highest_final()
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
    public void PcInternet_monotonic_gate_reoffer_v5_is_stale_when_v7_is_highest_final()
    {
        var epoch = Guid.NewGuid();
        var gate = new InternetOfferMonotonicGate();
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = epoch, Version = 5, Error = "apply_failed:x", On = false },
            Command(epoch, 5).Payload);
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = epoch, Version = 7, On = false },
            Command(epoch, 7).Payload);
        var result = gate.TryOffer(Command(epoch, 5), StationId);
        Assert.Equal(InternetOfferDecision.RejectSyntheticStale, result.Decision);
    }

    [Fact]
    public void PcInternet_monotonic_gate_cross_epoch_old_epoch_at_watermark_is_stale_when_newer_epoch_decided()
    {
        var gate = new InternetOfferMonotonicGate();
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = CrossEpochA, Version = 5, On = false },
            Command(CrossEpochA, 5).Payload);
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = CrossEpochB, Version = 1, On = false },
            Command(CrossEpochB, 1).Payload);
        var result = gate.TryOffer(Command(CrossEpochA, 5), StationId);
        Assert.Equal(InternetOfferDecision.RejectSyntheticStale, result.Decision);
        Assert.NotNull(result.SyntheticStaleReport);
        Assert.Equal(CrossEpochA, result.SyntheticStaleReport!.Epoch);
    }

    [Fact]
    public void PcInternet_monotonic_gate_lower_version_at_watermark_is_rejected_stale()
    {
        var epoch = Guid.NewGuid();
        var gate = new InternetOfferMonotonicGate();
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = epoch, Version = 2, On = false },
            Command(epoch, 2).Payload);
        var result = gate.TryOffer(Command(epoch, 1), StationId);
        Assert.Equal(InternetOfferDecision.RejectSyntheticStale, result.Decision);
        Assert.NotNull(result.SyntheticStaleReport);
        Assert.Equal(1, result.SyntheticStaleReport!.Version);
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
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        await AwaitAsync(drains, "v1");
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        Assert.Equal(2, guardCalls);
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
    public async Task PcInternet_monotonic_probe_p9_v1_ok_v2_ok_delayed_v1_last_report_stays_v2()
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
            return Task.FromResult("""{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        await AwaitAsync(drains, "v1");
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        Assert.Equal(2, guardCalls);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        var last = runtime.LastInternetReportForTests;
        Assert.NotNull(last);
        Assert.Equal(2, last!.Version);
        Assert.Null(last.Error);
        Assert.Equal(2, guardCalls);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_probe_p6_v5_apply_failed_v7_ok_reoffer_v5_last_report_stays_v7()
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
        runtime.TestOfferInternetCommandForTests(Command(epoch, 7));
        await AwaitAsync(drains, "v7 ok");
        Assert.Equal(2, guardCalls);
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        Assert.Equal(before, guardCalls);
        var last = runtime.LastInternetReportForTests;
        Assert.NotNull(last);
        Assert.Equal(7, last!.Version);
        Assert.Null(last.Error);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_dequeue_probe_p9_skips_stale_v1_after_v2()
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
        runtime.TestOfferInternetCommandForTests(Command(epoch, 1));
        await AwaitAsync(drains, "v1");
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await AwaitAsync(drains, "v2");
        Assert.Equal(2, guardCalls);
        KioskInternetAppliedReport? synth = null;
        runtime.TestSyntheticStalePublishedForTests = r => synth = r;
        runtime.TestEnqueueInternetCommandForTests(Command(epoch, 1));
        await AwaitAsync(drains, "dequeue stale v1");
        Assert.Equal(2, guardCalls);
        Assert.NotNull(synth);
        Assert.Equal("rejected_stale", synth!.Error);
        Assert.Equal(2, runtime.LastInternetReportForTests?.Version);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_dequeue_probe_p6_skips_stale_v5_after_v7()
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
        await AwaitAsync(drains, "v5");
        runtime.TestOfferInternetCommandForTests(Command(epoch, 7));
        await AwaitAsync(drains, "v7");
        var before = guardCalls;
        runtime.TestEnqueueInternetCommandForTests(Command(epoch, 5));
        await AwaitAsync(drains, "dequeue stale v5");
        Assert.Equal(before, guardCalls);
        Assert.Equal(7, runtime.LastInternetReportForTests?.Version);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_offer_path_republishes_highest_final_when_last_report_is_other_version()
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
            if (cmd.Payload.Version == 5)
            {
                return Task.FromResult($$"""{"error":"{{fail}}"}""");
            }

            if (cmd.Payload.Version == 6)
            {
                throw new IOException("pipe");
            }

            return Task.FromResult("""{"on":true}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        await AwaitAsync(drains, "v5 fail");
        runtime.TestOfferInternetCommandForTests(Command(epoch, 6));
        await AwaitAsync(drains, "v6 transport");
        Assert.Equal(2, guardCalls);
        var before = guardCalls;
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        Assert.Equal(before, guardCalls);
        Assert.Equal(fail, runtime.LastInternetReportForTests?.Error);
        Assert.Equal(5, runtime.LastInternetReportForTests?.Version);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_stale_v2_after_v5_transport_error_does_not_republish_older_v3_final()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (cmd, _) =>
            cmd.Payload.Version == 3
                ? Task.FromResult("""{"error":"apply_failed:x"}""")
                : throw new TimeoutException("pipe");
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 3));
        await AwaitAsync(drains, "v3 fail");
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        await AwaitAsync(drains, "v5 transport");
        var mid = runtime.LastInternetReportForTests;
        Assert.NotNull(mid);
        Assert.Equal(5, mid!.Version);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        var last = runtime.LastInternetReportForTests;
        Assert.NotNull(last);
        Assert.Equal(5, last!.Version);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_purges_stale_from_queue_at_runtime_when_watermark_rises()
    {
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var v2Started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseV2 = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var syntheticVersions = new List<long>();
        var runtime = NewRuntime(drains);
        runtime.TestSyntheticStalePublishedForTests = r => syntheticVersions.Add(r.Version);
        var guardCalls = 0;
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = async (cmd, _) =>
        {
            Interlocked.Increment(ref guardCalls);
            if (cmd.Payload.Version == 2)
            {
                v2Started.TrySetResult(true);
                await releaseV2.Task.ConfigureAwait(false);
            }

            return """{"on":false}""";
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 2));
        await v2Started.Task.WaitAsync(GateTimeout);
        runtime.TestEnqueueInternetCommandForTests(Command(epoch, 1));
        runtime.TestEnqueueInternetCommandForTests(Command(epoch, 3));
        releaseV2.TrySetResult(true);
        await AwaitAsync(drains, "v2 and v3");
        Assert.Equal(2, guardCalls);
        Assert.Equal(3, runtime.LastInternetReportForTests?.Version);
        Assert.DoesNotContain(1L, syntheticVersions);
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
    public async Task PcInternet_monotonic_cross_epoch_delayed_old_epoch_v5_ok_keeps_new_epoch_v1_on_offer()
    {
        var epochA = CrossEpochA;
        var epochB = CrossEpochB;
        var t0 = new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);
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
        runtime.TestOfferInternetCommandForTests(Command(epochA, 5, issuedAtUtc: t0.AddMinutes(1)));
        await AwaitAsync(drains, "A v5");
        runtime.TestOfferInternetCommandForTests(Command(epochB, 1, issuedAtUtc: t0.AddMinutes(2)));
        await AwaitAsync(drains, "B v1");
        var before = runtime.LastInternetReportForTests;
        Assert.NotNull(before);
        Assert.Equal(epochB, before!.Epoch);
        runtime.TestOfferInternetCommandForTests(Command(epochA, 5, issuedAtUtc: t0.AddMinutes(1)));
        var last = runtime.LastInternetReportForTests;
        Assert.Equal(2, guardCalls);
        Assert.Equal(epochB, last!.Epoch);
        Assert.Equal(1, last.Version);
        Assert.Equal(before.On, last.On);
        Assert.Equal(before.Error, last.Error);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_cross_epoch_delayed_old_epoch_v5_apply_failed_keeps_new_epoch_ok_on_offer()
    {
        var epochA = CrossEpochA;
        var epochB = CrossEpochB;
        var t0 = new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (cmd, _) =>
            cmd.Payload.Epoch == epochA
                ? Task.FromResult("""{"error":"apply_failed:x"}""")
                : Task.FromResult("""{"on":false}""");
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epochA, 5, issuedAtUtc: t0.AddMinutes(1)));
        await AwaitAsync(drains, "A v5 fail");
        runtime.TestOfferInternetCommandForTests(Command(epochB, 1, issuedAtUtc: t0.AddMinutes(2)));
        await AwaitAsync(drains, "B v1");
        runtime.TestOfferInternetCommandForTests(Command(epochA, 5, issuedAtUtc: t0.AddMinutes(1)));
        var last = runtime.LastInternetReportForTests;
        Assert.NotNull(last);
        Assert.Equal(epochB, last!.Epoch);
        Assert.Null(last.Error);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_cross_epoch_dequeue_old_epoch_v5_ok_keeps_new_epoch_v1()
    {
        var epochA = CrossEpochA;
        var epochB = CrossEpochB;
        var t0 = new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);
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
        runtime.TestOfferInternetCommandForTests(Command(epochA, 5, issuedAtUtc: t0.AddMinutes(1)));
        await AwaitAsync(drains, "A v5");
        runtime.TestOfferInternetCommandForTests(Command(epochB, 1, issuedAtUtc: t0.AddMinutes(2)));
        await AwaitAsync(drains, "B v1");
        var before = runtime.LastInternetReportForTests;
        runtime.TestEnqueueInternetCommandForTests(Command(epochA, 5, issuedAtUtc: t0.AddMinutes(1)));
        await AwaitAsync(drains, "dequeue A v5");
        Assert.Equal(2, guardCalls);
        var last = runtime.LastInternetReportForTests;
        Assert.Equal(before!.Epoch, last!.Epoch);
        Assert.Equal(before.Version, last.Version);
        Assert.Equal(before.Error, last.Error);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_cross_epoch_dequeue_old_epoch_v5_apply_failed_keeps_new_epoch_ok()
    {
        var epochA = CrossEpochA;
        var epochB = CrossEpochB;
        var t0 = new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);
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
            return cmd.Payload.Epoch == epochA
                ? Task.FromResult("""{"error":"apply_failed:x"}""")
                : Task.FromResult("""{"on":false}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epochA, 5, issuedAtUtc: t0.AddMinutes(1)));
        await AwaitAsync(drains, "A v5 fail");
        runtime.TestOfferInternetCommandForTests(Command(epochB, 1, issuedAtUtc: t0.AddMinutes(2)));
        await AwaitAsync(drains, "B v1");
        runtime.TestEnqueueInternetCommandForTests(Command(epochA, 5, issuedAtUtc: t0.AddMinutes(1)));
        await AwaitAsync(drains, "dequeue A v5");
        Assert.Equal(2, guardCalls);
        var last = runtime.LastInternetReportForTests;
        Assert.Equal(epochB, last!.Epoch);
        Assert.Null(last.Error);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_rejected_reoffer_invalid_issued_at_does_not_overwrite_highest_final()
    {
        const string fail = "apply_failed:y7";
        var epoch = Guid.NewGuid();
        var drains = new SemaphoreSlim(0);
        var runtime = NewRuntime(drains);
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        runtime.TestGuardInternetApplyAsync = (_, _) =>
            Task.FromResult($$"""{"error":"{{fail}}"}""");
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        await AwaitAsync(drains, "v5 fail");
        var before = runtime.LastInternetReportForTests;
        Assert.NotNull(before);
        var badReoffer = new SignedInternetCommand
        {
            Payload = new InternetCommandPayload
            {
                StationId = StationId,
                Epoch = epoch,
                Version = 5,
                On = false,
                IssuedAtUtc = default,
            },
            SignatureBase64 = "dGVzdA==",
        };
        var synthCount = 0;
        runtime.TestSyntheticStalePublishedForTests = _ => Interlocked.Increment(ref synthCount);
        runtime.TestOfferInternetCommandForTests(badReoffer);
        var last = runtime.LastInternetReportForTests;
        Assert.Equal(before!.Epoch, last!.Epoch);
        Assert.Equal(before.Version, last.Version);
        Assert.Equal(before.Error, last.Error);
        Assert.Equal(before.On, last.On);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_monotonic_dequeue_highest_final_republishes_without_synthetic_hook()
    {
        const string fail = "apply_failed:n3";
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
            return Task.FromResult($$"""{"error":"{{fail}}"}""");
        };
        using var cts = new CancellationTokenSource(GateTimeout);
        await runtime.StartAsync(cts.Token);
        runtime.TestOfferInternetCommandForTests(Command(epoch, 5));
        await AwaitAsync(drains, "v5 fail");
        var synth = 0;
        runtime.TestSyntheticStalePublishedForTests = _ => Interlocked.Increment(ref synth);
        runtime.TestEnqueueInternetCommandForTests(Command(epoch, 5));
        await AwaitAsync(drains, "dequeue v5");
        Assert.Equal(1, guardCalls);
        Assert.Equal(0, synth);
        Assert.Equal(fail, runtime.LastInternetReportForTests?.Error);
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
