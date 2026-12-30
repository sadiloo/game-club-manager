using System.Collections.Concurrent;
using System.Threading;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;
using GameClub.Kiosk.Core.Tests.Krace;

namespace GameClub.Kiosk.Core.Tests;

public sealed class KioskRuntimeInternetApplyTests
{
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

    /// <summary>
    /// ADJ-1: parks <see cref="KioskRuntime.TestHeartbeatIntervalDelayAsync"/> until the test releases beats explicitly.
    /// R2: Connected-kick cancel of <c>intervalToken</c> must not leave dead TCS for release to consume
    /// (orphaned holds previously made absolute entry waits hang at "delay entries 2/3").
    /// </summary>
    private sealed class ControlledDelayGate
    {
        private readonly object _sync = new();
        private readonly Queue<TaskCompletionSource<bool>> _parked = new();
        private int _entries;
        private TaskCompletionSource<bool> _liveSignal = NewTcs();

        public int Entries => Volatile.Read(ref _entries);

        /// <summary>Incomplete holds still in the park queue (canceled/released holds do not count).</summary>
        public int LiveParked
        {
            get
            {
                lock (_sync)
                {
                    PruneCompletedUnlocked();
                    return CountIncompleteUnlocked();
                }
            }
        }

        private int CountIncompleteUnlocked()
        {
            var n = 0;
            foreach (var hold in _parked)
            {
                if (!hold.Task.IsCompleted)
                {
                    n++;
                }
            }

            return n;
        }

        private void PruneCompletedUnlocked()
        {
            while (_parked.Count > 0 && _parked.Peek().Task.IsCompleted)
            {
                _parked.Dequeue();
            }
        }

        /// <summary>
        /// Pulse waiters when a live park exists. Only allocate a fresh signal while the queue is empty
        /// and the current signal is already completed — never replace an incomplete signal waiters hold.
        /// </summary>
        private Task CaptureLiveWaitUnlocked()
        {
            if (CountIncompleteUnlocked() == 0 && _liveSignal.Task.IsCompleted)
            {
                _liveSignal = NewTcs();
            }

            return _liveSignal.Task;
        }

        public async Task DelayAsync(TimeSpan _, CancellationToken ct)
        {
            var hold = NewTcs();
            lock (_sync)
            {
                _parked.Enqueue(hold);
                Interlocked.Increment(ref _entries);
                _liveSignal.TrySetResult(true);
            }

            // Link intervalToken cancel (Connected kick) to the hold itself. WaitAsync(ct) alone
            // throws OCE while leaving hold incomplete — that orphaned TCS was what Release wasted.
            using (ct.Register(() =>
                   {
                       hold.TrySetCanceled(ct);
                       lock (_sync)
                       {
                           PruneCompletedUnlocked();
                       }
                   }))
            {
                try
                {
                    await hold.Task.ConfigureAwait(false);
                }
                finally
                {
                    // Live = incomplete queue entries only. Dequeue-on-release drops live immediately,
                    // so WaitForLiveParkAsync cannot return on a stale post-release counter.
                    lock (_sync)
                    {
                        PruneCompletedUnlocked();
                    }
                }
            }
        }

        /// <summary>Wait until at least one incomplete (live) delay hold is parked.</summary>
        public async Task WaitForLiveParkAsync(int timeoutMs, string label)
        {
            var deadline = TimeSpan.FromMilliseconds(timeoutMs);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                Task signalTask;
                lock (_sync)
                {
                    PruneCompletedUnlocked();
                    if (CountIncompleteUnlocked() > 0)
                    {
                        return;
                    }

                    signalTask = CaptureLiveWaitUnlocked();
                }

                var remaining = deadline - sw.Elapsed;
                if (remaining <= TimeSpan.Zero)
                {
                    Assert.Fail($"{label}: no live parked delay within {timeoutMs}ms (entries={Entries}, live=0)");
                }

                try
                {
                    await signalTask.WaitAsync(remaining).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    Assert.Fail($"{label}: no live parked delay within {timeoutMs}ms (entries={Entries}, live={LiveParked})");
                }
            }
        }

        /// <summary>
        /// Atomically claim and complete one live parked delay (skips canceled orphans; retries if cancel wins the race).
        /// Prefer this over WaitForLiveParkAsync + separate release to avoid Connected-kick cancel between wait and release.
        /// Dequeues before completing so live count drops immediately (no finally-lag false WaitForLivePark).
        /// </summary>
        public async Task WaitAndReleaseOneAsync(int timeoutMs, string label)
        {
            var deadline = TimeSpan.FromMilliseconds(timeoutMs);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                TaskCompletionSource<bool>? hold = null;
                Task signalTask;
                lock (_sync)
                {
                    PruneCompletedUnlocked();
                    if (_parked.Count > 0)
                    {
                        hold = _parked.Dequeue();
                    }

                    signalTask = CaptureLiveWaitUnlocked();
                }

                if (hold is not null)
                {
                    if (hold.TrySetResult(true))
                    {
                        return;
                    }

                    // Lost race to intervalToken cancel — try the next live park.
                    continue;
                }

                var remaining = deadline - sw.Elapsed;
                if (remaining <= TimeSpan.Zero)
                {
                    Assert.Fail($"{label}: no live parked delay to release within {timeoutMs}ms (entries={Entries}, live={LiveParked})");
                }

                try
                {
                    await signalTask.WaitAsync(remaining).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    Assert.Fail($"{label}: no live parked delay to release within {timeoutMs}ms (entries={Entries}, live={LiveParked})");
                }
            }
        }
    }

    private static TaskCompletionSource<bool> NewTcs()
        => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static SignedInternetCommand Command(Guid epoch, long version, bool on = false)
        => new()
        {
            Payload = new InternetCommandPayload
            {
                StationId = "PC-1",
                Epoch = epoch,
                Version = version,
                On = on,
                IssuedAtUtc = DateTime.UtcNow,
            },
            SignatureBase64 = "dGVzdA==",
        };

    private static async Task AwaitTcs(Task task, int timeoutMs, string label)
    {
        try
        {
            await task.WaitAsync(TimeSpan.FromMilliseconds(timeoutMs));
        }
        catch (TimeoutException)
        {
            Assert.Fail($"{label}: not signalled within {timeoutMs}ms");
        }
    }

    private static KioskRuntime NewRuntime(FakeKioskHubTransport transport, ControlledDelayGate? delayGate = null)
    {
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromSeconds(60),
        };
        if (delayGate is not null)
        {
            runtime.TestHeartbeatIntervalDelayAsync = delayGate.DelayAsync;
        }

        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        return runtime;
    }

    [Fact]
    public async Task PcInternet_heartbeat_continues_during_slow_internet_apply_and_reports_result_on_later_beat()
    {
        // AC-1 + ADJ-1/3/5: event-driven beats; handler-side counter only; request InternetApplied log.
        var delayGate = new ControlledDelayGate();
        var applyBlock = NewTcs();
        var applyEntered = NewTcs();
        var reportReady = NewTcs();
        var laterBeatReport = NewTcs();
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate);
        var epoch = Guid.NewGuid();
        var command = Command(epoch, 1);
        var beat = 0;
        var enoughBeats = NewTcs();
        var beatTarget = int.MaxValue;
        var observed = new ConcurrentQueue<(int Beat, KioskInternetAppliedReport? Report)>();
        transport.HeartbeatRequestHandler = (request, _) =>
        {
            var n = Interlocked.Increment(ref beat);
            observed.Enqueue((n, request.InternetApplied));
            if (n >= Volatile.Read(ref beatTarget))
            {
                enoughBeats.TrySetResult(true);
            }

            if (request.InternetApplied is not null)
            {
                laterBeatReport.TrySetResult(true);
            }

            if (n == 1)
            {
                return Task.FromResult(new KioskHeartbeatAck
                {
                    SessionStatus = "Open",
                    Internet = command,
                });
            }

            return Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" });
        };
        runtime.TestGuardInternetApplyAsync = async (_, ct) =>
        {
            applyEntered.TrySetResult(true);
            await applyBlock.Task.WaitAsync(ct);
            return """{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
        };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            reportReady.TrySetResult(true);
            return Task.CompletedTask;
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        // First Invoke runs before any interval delay — apply enters on beat 1 without a gate release.
        await AwaitTcs(applyEntered.Task, 2_000, "apply entered");
        Assert.False(applyBlock.Task.IsCompleted);

        var beatAtApplyEntered = Volatile.Read(ref beat);
        Volatile.Write(ref beatTarget, beatAtApplyEntered + 3);
        // Release interval parks until ≥3 further heartbeats while apply still held (budget ≤ today's 5s).
        for (var i = 0; i < 8 && !enoughBeats.Task.IsCompleted; i++)
        {
            await delayGate.WaitAndReleaseOneAsync(5_000, $"hb-continues delay{i + 1}");
        }

        await AwaitTcs(enoughBeats.Task, 5_000, ">=3 further heartbeats");

        Assert.False(applyBlock.Task.IsCompleted);
        var beatAfterGate = Volatile.Read(ref beat);
        Assert.True(beatAfterGate >= beatAtApplyEntered + 3,
            $"expected >=3 heartbeats during slow apply; before={beatAtApplyEntered} after={beatAfterGate} delta={beatAfterGate - beatAtApplyEntered}");
        Assert.NotNull(runtime.LastSuccessfulHeartbeatAckUtc);
        Assert.Null(runtime.LastInternetReportForTests);

        // AC-2 / ADJ-1: every request observed while apply is still blocked carries InternetApplied == null.
        // Snapshot then freeze the blocked-window max from the handler counter immediately before release
        // (avoids racing a just-released in-flight Invoke against a stale maxBeat).
        var blockedSnapshot = observed.ToArray();
        Assert.True(blockedSnapshot.Length > 0, "expected heartbeat requests while apply blocked");
        foreach (var (b, report) in blockedSnapshot)
        {
            Assert.True(report is null, $"beat {b} carried InternetApplied while apply blocked");
        }

        var maxBeatWhileBlocked = Volatile.Read(ref beat);
        Assert.True(maxBeatWhileBlocked >= beatAtApplyEntered + 3,
            $"blocked-window beat counter {maxBeatWhileBlocked} must cover >=3 further beats after {beatAtApplyEntered}");
        applyBlock.TrySetResult(true);
        await AwaitTcs(reportReady.Task, 2_000, "report after apply");
        Assert.NotNull(runtime.LastInternetReportForTests);
        var reported = runtime.LastInternetReportForTests!;
        Assert.Equal(epoch, reported.Epoch);
        Assert.Equal(1, reported.Version);
        Assert.False(reported.On);
        Assert.Null(reported.Error);

        // AC-3 / ADJ-3: gate-release until handler sees first non-null InternetApplied (≤8).
        for (var i = 0; i < 8 && !laterBeatReport.Task.IsCompleted; i++)
        {
            await delayGate.WaitAndReleaseOneAsync(5_000, $"later-beat delay{i + 1}");
        }

        await AwaitTcs(laterBeatReport.Task, 5_000, "later beat InternetApplied");

        var later = observed.FirstOrDefault(x => x.Report is not null);
        Assert.True(later.Report is not null, "later beat InternetApplied missing from request log");
        Assert.True(later.Beat > maxBeatWhileBlocked,
            $"later-beat index {later.Beat} must be after blocked max {maxBeatWhileBlocked}");
        Assert.Equal(epoch, later.Report!.Epoch);
        Assert.Equal(1L, later.Report.Version);
        Assert.False(later.Report.On);
        Assert.Null(later.Report.Error);

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_internet_apply_fifo_without_reordering_or_duplicate_enqueue()
    {
        // AC-1/AC-2 + ADJ-1: controlled beats; thread-safe order; v2 must not start before gate0 release.
        var delayGate = new ControlledDelayGate();
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate);
        var epoch = Guid.NewGuid();
        var first = Command(epoch, 1, on: true);
        var second = Command(epoch, 2, on: false);
        var gates = new[] { NewTcs(), NewTcs() };
        var order = new ConcurrentQueue<long>();
        var v1Entered = NewTcs();
        var v2Entered = NewTcs();
        var drained = NewTcs();
        var beat = 0;
        transport.HeartbeatHandler = _ =>
        {
            var n = Interlocked.Increment(ref beat);
            return Task.FromResult(new KioskHeartbeatAck
            {
                SessionStatus = "Open",
                Internet = n == 1 ? first : n == 2 ? second : null,
            });
        };
        runtime.TestGuardInternetApplyAsync = async (cmd, ct) =>
        {
            order.Enqueue(cmd.Payload.Version);
            if (cmd.Payload.Version == 1)
            {
                v1Entered.TrySetResult(true);
                await gates[0].Task.WaitAsync(ct);
            }
            else if (cmd.Payload.Version == 2)
            {
                v2Entered.TrySetResult(true);
                await gates[1].Task.WaitAsync(ct);
            }

            return $$"""{"on":{{cmd.Payload.On.ToString().ToLowerInvariant()}},"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
        };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drained.TrySetResult(true);
            return Task.CompletedTask;
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        // Beat 1 is the immediate Invoke (before any delay).
        await AwaitTcs(v1Entered.Task, 2_000, "fifo v1 entered");
        await delayGate.WaitAndReleaseOneAsync(2_000, "fifo delay1"); // beat 2 → v2 queued behind in-flight v1
        await delayGate.WaitForLiveParkAsync(2_000, "fifo delay2 parked");

        Assert.False(v2Entered.Task.IsCompleted, "v2 must not start before gate0 is released");
        gates[0].TrySetResult(true);
        await AwaitTcs(v2Entered.Task, 2_000, "fifo v2 entered");
        gates[1].TrySetResult(true);
        await AwaitTcs(drained.Task, 2_000, "fifo drained");

        Assert.Equal(new long[] { 1, 2 }, order.ToArray());
        Assert.Equal(2, runtime.InternetApplyInvocationCountForTests);
        Assert.True(runtime.LastInternetReportForTests is { Version: 2, Error: null });

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_runtime_stop_during_internet_apply_publishes_report_and_skips_duplicate_on_restart()
    {
        // AC-1/AC-3 + ADJ-1: controlled beats for duplicate v1 phase (no 20ms wall-clock cadence).
        var delayGate1 = new ControlledDelayGate();
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate1);
        var epoch = Guid.NewGuid();
        var command = Command(epoch, 1);
        var applyEntered = NewTcs();
        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = command,
        });
        runtime.TestGuardInternetApplyAsync = async (_, ct) =>
        {
            applyEntered.TrySetResult(true);
            try
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }

            return "{}";
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);
        await AwaitTcs(applyEntered.Task, 2_000, "stop apply entered");

        await runtime.DisposeAsync();
        // DisposeAsync awaits the apply worker; pipe_error is published before it returns.
        Assert.NotNull(runtime.LastInternetReportForTests);
        Assert.Equal("pipe_error", runtime.LastInternetReportForTests!.Error);

        var delayGate2 = new ControlledDelayGate();
        var transport2 = new FakeKioskHubTransport();
        var runtime2 = NewRuntime(transport2, delayGate2);
        var applyCount = 0;
        var apply1Done = NewTcs();
        var apply2Done = NewTcs();
        var duplicateBeat3 = NewTcs();
        var duplicateBeats = 0;
        var offerV2 = 0;
        runtime2.TestGuardInternetApplyAsync = (_, _) =>
        {
            var n = Interlocked.Increment(ref applyCount);
            if (n == 1)
            {
                apply1Done.TrySetResult(true);
            }
            else if (n == 2)
            {
                apply2Done.TrySetResult(true);
            }

            return Task.FromResult("""{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""");
        };
        transport2.HeartbeatHandler = _ =>
        {
            if (Volatile.Read(ref offerV2) == 0)
            {
                var dup = Interlocked.Increment(ref duplicateBeats);
                // First beat applies v1; subsequent are duplicate re-offers after apply1Done.
                if (dup >= 4)
                {
                    duplicateBeat3.TrySetResult(true);
                }

                return Task.FromResult(new KioskHeartbeatAck
                {
                    SessionStatus = "Open",
                    Internet = command,
                });
            }

            return Task.FromResult(new KioskHeartbeatAck
            {
                SessionStatus = "Open",
                Internet = Command(epoch, 2),
            });
        };

        await runtime2.StartAsync(default);
        await transport2.StartAsync(default);

        // Immediate first Invoke applies v1.
        await AwaitTcs(apply1Done.Task, 2_000, "restart apply1");
        Assert.Equal(1, applyCount);

        // ≥3 further duplicate beats of v1 (event-driven), still exactly one apply.
        for (var i = 0; i < 3; i++)
        {
            await delayGate2.WaitAndReleaseOneAsync(2_000, $"restart dup delay{i}");
        }

        await AwaitTcs(duplicateBeat3.Task, 2_000, "≥3 duplicate beats");
        Assert.Equal(1, applyCount);

        Interlocked.Exchange(ref offerV2, 1);
        await delayGate2.WaitAndReleaseOneAsync(2_000, "restart v2 delay");
        await AwaitTcs(apply2Done.Task, 2_000, "restart apply2");
        Assert.Equal(2, applyCount);

        await runtime2.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_offer_while_apply_in_flight_queued_v2_v3_applies_exactly_once_fifo_under_controlled_delay_gate()
    {
        // AC-4 + ADJ-3: v1 in flight with v2+v3 queued → order [1,2,3], count 3 (kills M-03 LIFO).
        // Classification proof: controlled TestHeartbeatIntervalDelayAsync; never wall-clock cadence.
        var delayGate = new ControlledDelayGate();
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate);
        var epoch = Guid.NewGuid();
        var v1 = Command(epoch, 1, on: true);
        var v2 = Command(epoch, 2, on: false);
        var v3 = Command(epoch, 3, on: true);
        var gate1 = NewTcs();
        var order = new ConcurrentQueue<long>();
        var v1Entered = NewTcs();
        var v2Entered = NewTcs();
        var v3Entered = NewTcs();
        var drained = NewTcs();
        var peakConcurrent = 0;
        var concurrent = 0;

        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = v1,
        });
        runtime.TestGuardInternetApplyAsync = async (cmd, ct) =>
        {
            var depth = Interlocked.Increment(ref concurrent);
            try
            {
                var peak = Volatile.Read(ref peakConcurrent);
                while (depth > peak
                       && Interlocked.CompareExchange(ref peakConcurrent, depth, peak) != peak)
                {
                    peak = Volatile.Read(ref peakConcurrent);
                }

                order.Enqueue(cmd.Payload.Version);
                if (cmd.Payload.Version == 1)
                {
                    v1Entered.TrySetResult(true);
                    await gate1.Task.WaitAsync(ct);
                }
                else if (cmd.Payload.Version == 2)
                {
                    v2Entered.TrySetResult(true);
                }
                else if (cmd.Payload.Version == 3)
                {
                    v3Entered.TrySetResult(true);
                }

                return $$"""{"on":{{cmd.Payload.On.ToString().ToLowerInvariant()}},"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
            }
            finally
            {
                Interlocked.Decrement(ref concurrent);
            }
        };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drained.TrySetResult(true);
            return Task.CompletedTask;
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await delayGate.WaitAndReleaseOneAsync(2_000, "ac4 delay1");
        await AwaitTcs(v1Entered.Task, 2_000, "ac4 v1 entered");

        Assert.False(v2Entered.Task.IsCompleted, "v2 must not start before v1 gate release");
        runtime.TestOfferInternetCommandForTests(v2);
        runtime.TestOfferInternetCommandForTests(v3);
        Assert.False(v2Entered.Task.IsCompleted, "v2 must not start while v1 holds");
        Assert.False(v3Entered.Task.IsCompleted, "v3 must not start while v1 holds");

        gate1.TrySetResult(true);
        await AwaitTcs(v2Entered.Task, 2_000, "ac4 v2 entered");
        await AwaitTcs(v3Entered.Task, 2_000, "ac4 v3 entered");
        await AwaitTcs(drained.Task, 2_000, "ac4 drained");

        Assert.Equal(new long[] { 1, 2, 3 }, order.ToArray());
        Assert.Equal(3, runtime.InternetApplyInvocationCountForTests);
        Assert.True(peakConcurrent <= 1, $"peakConcurrent={peakConcurrent}");
        Assert.True(runtime.LastInternetReportForTests is { Version: 3, Error: null });

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_queue_dedup_keeps_single_v2_when_first_apply_is_non_guard_decided()
    {
        // ADJ-4 / M-01 needle: non-guard-decided path (throw → pipe_error); offer v2 twice while queued.
        var delayGate = new ControlledDelayGate();
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate);
        var epoch = Guid.NewGuid();
        var v1 = Command(epoch, 1);
        var v2 = Command(epoch, 2);
        var gate1 = NewTcs();
        var v1Entered = NewTcs();
        var v2Entered = NewTcs();
        var v2Invocations = 0;
        var drained = NewTcs();

        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = v1,
        });
        runtime.TestGuardInternetApplyAsync = async (cmd, ct) =>
        {
            if (cmd.Payload.Version == 1)
            {
                v1Entered.TrySetResult(true);
                await gate1.Task.WaitAsync(ct);
                throw new InvalidOperationException("force_non_guard_decided_pipe");
            }

            Interlocked.Increment(ref v2Invocations);
            v2Entered.TrySetResult(true);
            throw new InvalidOperationException("force_non_guard_decided_pipe_v2");
        };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drained.TrySetResult(true);
            return Task.CompletedTask;
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await delayGate.WaitAndReleaseOneAsync(2_000, "m01 delay1");
        await AwaitTcs(v1Entered.Task, 2_000, "m01 v1 entered");

        runtime.TestOfferInternetCommandForTests(v2);
        runtime.TestOfferInternetCommandForTests(v2); // duplicate enqueue must dedup
        gate1.TrySetResult(true);
        await AwaitTcs(v2Entered.Task, 2_000, "m01 v2 entered");
        await AwaitTcs(drained.Task, 2_000, "m01 drained");

        Assert.Equal(1, Volatile.Read(ref v2Invocations));
        Assert.Equal(2, runtime.InternetApplyInvocationCountForTests);

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_inflight_key_dedup_ignores_duplicate_v1_offers_when_apply_non_guard_decided()
    {
        // ADJ-4 / M-02 needle: v1 in flight (will throw); k≥2 further v1 offers via controlled beats; invocations == 1.
        var delayGate = new ControlledDelayGate();
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate);
        var epoch = Guid.NewGuid();
        var v1 = Command(epoch, 1);
        var gate1 = NewTcs();
        var v1Entered = NewTcs();
        var applyCount = 0;
        var drained = NewTcs();
        var beat = 0;

        transport.HeartbeatHandler = _ =>
        {
            Interlocked.Increment(ref beat);
            return Task.FromResult(new KioskHeartbeatAck
            {
                SessionStatus = "Open",
                Internet = v1,
            });
        };
        runtime.TestGuardInternetApplyAsync = async (cmd, ct) =>
        {
            Interlocked.Increment(ref applyCount);
            v1Entered.TrySetResult(true);
            await gate1.Task.WaitAsync(ct);
            throw new InvalidOperationException("force_non_guard_decided_pipe");
        };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drained.TrySetResult(true);
            return Task.CompletedTask;
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await delayGate.WaitAndReleaseOneAsync(2_000, "m02 delay1");
        await AwaitTcs(v1Entered.Task, 2_000, "m02 v1 entered");
        Assert.Equal(1, applyCount);

        // k≥2 further duplicate v1 offers during flight via controlled beats.
        for (var i = 0; i < 2; i++)
        {
            await delayGate.WaitAndReleaseOneAsync(2_000, $"m02 dup delay{i}");
        }

        await delayGate.WaitForLiveParkAsync(2_000, "m02 post-dup parked");
        Assert.Equal(1, applyCount);

        // Stop offering; release apply.
        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" });
        gate1.TrySetResult(true);
        await AwaitTcs(drained.Task, 2_000, "m02 drained");
        Assert.Equal(1, applyCount);
        Assert.Equal(1, runtime.InternetApplyInvocationCountForTests);

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap()
    {
        // Existing KRACE fact + ADJ-5 / M-04: drain seam offers v2; count 2; event-driven waits.
        KraceFrameworkProbe.LogAndAssertForCell();
        var delayGate = new ControlledDelayGate();
        var drainContinue = NewTcs();
        var reachedDrain = NewTcs();
        var v2Started = NewTcs();
        var successorDrained = NewTcs();
        var concurrent = 0;
        var peakConcurrent = 0;
        var appliesByGeneration = new Dictionary<int, List<long>>();
        var exitingGenerationTcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var drainPhase = 0;
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate);
        var epoch = Guid.NewGuid();
        var first = Command(epoch, 1);
        var second = Command(epoch, 2);
        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = first,
        });
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = async () =>
        {
            var phase = Interlocked.Increment(ref drainPhase);
            if (phase == 1)
            {
                exitingGenerationTcs.TrySetResult(runtime.TestInternetApplyWorkerExitingGenerationForTests);
                reachedDrain.TrySetResult(true);
                runtime.TestOfferInternetCommandForTests(second);
                await drainContinue.Task;
                return;
            }

            successorDrained.TrySetResult(true);
        };
        runtime.TestInternetApplyCommandStartedForTests = (gen, version) =>
        {
            lock (appliesByGeneration)
            {
                if (!appliesByGeneration.TryGetValue(gen, out var list))
                {
                    list = new List<long>();
                    appliesByGeneration[gen] = list;
                }

                list.Add(version);
            }

            if (version == 2)
            {
                v2Started.TrySetResult(true);
            }
        };
        runtime.TestGuardInternetApplyAsync = async (_, ct) =>
        {
            var depth = Interlocked.Increment(ref concurrent);
            try
            {
                var peak = Volatile.Read(ref peakConcurrent);
                while (depth > peak
                       && Interlocked.CompareExchange(ref peakConcurrent, depth, peak) != peak)
                {
                    peak = Volatile.Read(ref peakConcurrent);
                }

                await Task.Yield();
                ct.ThrowIfCancellationRequested();
                return """{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
            }
            finally
            {
                Interlocked.Decrement(ref concurrent);
            }
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await delayGate.WaitAndReleaseOneAsync(2_000, "krace delay1");
        await AwaitTcs(reachedDrain.Task, 2_000, "krace reached drain");
        drainContinue.TrySetResult(true);
        await AwaitTcs(v2Started.Task, 2_000, "krace/ADJ-5 v2 started");
        await AwaitTcs(successorDrained.Task, 2_000, "krace successor drained");

        var exitingGeneration = await exitingGenerationTcs.Task.WaitAsync(TimeSpan.FromMilliseconds(2_000));
        Assert.True(peakConcurrent <= 1, $"peakConcurrent={peakConcurrent}");
        Assert.True(
            runtime.InternetApplyInvocationCountForTests == 2,
            "KRACE production: expected exactly 2 guard apply invocations (v1 then v2); stale v1 replay must not add applies");
        Assert.True(runtime.LastInternetReportForTests is { Version: 2, Error: null });

        lock (appliesByGeneration)
        {
            Assert.True(appliesByGeneration.TryGetValue(exitingGeneration, out var exitingApplies));
            Assert.Equal(new long[] { 1 }, exitingApplies);
            var successorGens = appliesByGeneration.Keys.Where(g => g != exitingGeneration).ToList();
            Assert.Single(successorGens);
            Assert.Equal(new long[] { 2 }, appliesByGeneration[successorGens[0]]);
        }

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_heartbeat_restart_during_apply_preserves_single_flight_and_newer_report()
    {
        var delayGate = new ControlledDelayGate();
        var apply1Entered = NewTcs();
        var apply1Release = NewTcs();
        var v2Entered = NewTcs();
        var drained = NewTcs();
        var concurrent = 0;
        var peakConcurrent = 0;
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate);
        var epoch = Guid.NewGuid();
        var first = Command(epoch, 1);
        var second = Command(epoch, 2);
        var offerSecond = 0;
        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = Volatile.Read(ref offerSecond) == 0 ? first : second,
        });
        runtime.TestGuardInternetApplyAsync = async (cmd, ct) =>
        {
            var depth = Interlocked.Increment(ref concurrent);
            try
            {
                var peak = Volatile.Read(ref peakConcurrent);
                while (depth > peak
                       && Interlocked.CompareExchange(ref peakConcurrent, depth, peak) != peak)
                {
                    peak = Volatile.Read(ref peakConcurrent);
                }

                if (cmd.Payload.Version == 1)
                {
                    apply1Entered.TrySetResult(true);
                    await apply1Release.Task.WaitAsync(ct);
                }
                else
                {
                    v2Entered.TrySetResult(true);
                }

                return $$"""{"on":{{cmd.Payload.On.ToString().ToLowerInvariant()}},"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
            }
            finally
            {
                Interlocked.Decrement(ref concurrent);
            }
        };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            if (v2Entered.Task.IsCompleted)
            {
                drained.TrySetResult(true);
            }

            return Task.CompletedTask;
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);
        await delayGate.WaitAndReleaseOneAsync(2_000, "restart-hb delay1");
        await AwaitTcs(apply1Entered.Task, 2_000, "restart-hb apply1");

        Interlocked.Exchange(ref offerSecond, 1);
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);
        await delayGate.WaitAndReleaseOneAsync(2_000, "restart-hb delay2");

        apply1Release.TrySetResult(true);
        await AwaitTcs(v2Entered.Task, 2_000, "restart-hb v2");
        await AwaitTcs(drained.Task, 2_000, "restart-hb drained");
        Assert.True(peakConcurrent <= 1, $"peakConcurrent={peakConcurrent}");
        Assert.Equal(2, runtime.LastInternetReportForTests!.Version);
        Assert.Null(runtime.LastInternetReportForTests.Error);

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_restart_defers_v2_guard_apply_until_orphaned_v1_finishes()
    {
        var delayGate = new ControlledDelayGate();
        var v1Entered = NewTcs();
        var v1Release = NewTcs();
        var v2Entered = NewTcs();
        var drained = NewTcs();
        var concurrent = 0;
        var peakConcurrent = 0;
        var transport = new FakeKioskHubTransport();
        var runtime = NewRuntime(transport, delayGate);
        var epoch = Guid.NewGuid();
        var first = Command(epoch, 1);
        var second = Command(epoch, 2);
        var offerSecond = 0;
        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = Volatile.Read(ref offerSecond) == 0 ? first : second,
        });
        runtime.TestGuardInternetApplyAsync = async (cmd, _) =>
        {
            var depth = Interlocked.Increment(ref concurrent);
            try
            {
                var peak = Volatile.Read(ref peakConcurrent);
                while (depth > peak
                       && Interlocked.CompareExchange(ref peakConcurrent, depth, peak) != peak)
                {
                    peak = Volatile.Read(ref peakConcurrent);
                }

                if (cmd.Payload.Version == 1)
                {
                    v1Entered.TrySetResult(true);
                    await v1Release.Task;
                    return """{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
                }

                v2Entered.TrySetResult(true);
                return """{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
            }
            finally
            {
                Interlocked.Decrement(ref concurrent);
            }
        };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            if (v2Entered.Task.IsCompleted)
            {
                drained.TrySetResult(true);
            }

            return Task.CompletedTask;
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);
        await delayGate.WaitAndReleaseOneAsync(2_000, "defer delay1");
        await AwaitTcs(v1Entered.Task, 2_000, "defer v1");

        Interlocked.Exchange(ref offerSecond, 1);
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);
        await delayGate.WaitAndReleaseOneAsync(2_000, "defer delay2");

        Assert.False(v2Entered.Task.IsCompleted, "v2 must not enter guard while v1 still holds");

        v1Release.TrySetResult(true);
        await AwaitTcs(v2Entered.Task, 2_000, "defer v2");
        await AwaitTcs(drained.Task, 2_000, "defer drained");
        Assert.True(peakConcurrent <= 1, $"peakConcurrent={peakConcurrent}");
        Assert.True(runtime.LastInternetReportForTests is { Version: 2, Error: null });

        await runtime.DisposeAsync();
    }
}
