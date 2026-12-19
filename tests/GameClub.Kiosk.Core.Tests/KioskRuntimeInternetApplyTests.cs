using System.Threading;
using GameClub.Kiosk.Core.Connection;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;
using GameClub.Kiosk.Core.Tests.Krace;
using Microsoft.AspNetCore.SignalR.Client;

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

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline && !condition())
        {
            await Task.Yield();
        }

        Assert.True(condition(), "condition not met before deadline");
    }

    [Fact]
    public async Task PcInternet_heartbeat_continues_during_slow_internet_apply_and_reports_result_on_later_beat()
    {
        var interval = TimeSpan.FromMilliseconds(25);
        var applyBlock = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var applyEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = interval,
        };
        var epoch = Guid.NewGuid();
        var command = Command(epoch, 1);
        var beat = 0;
        transport.HeartbeatHandler = _ =>
        {
            beat++;
            if (beat == 1)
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
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await applyEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
        var hbBeforeRelease = transport.HeartbeatCallCount;
        await WaitUntilAsync(
            () => transport.HeartbeatCallCount >= hbBeforeRelease + 3 && !applyBlock.Task.IsCompleted,
            5_000);

        var hbAfterGate = transport.HeartbeatCallCount;
        Assert.False(applyBlock.Task.IsCompleted);
        Assert.True(hbAfterGate >= hbBeforeRelease + 3,
            $"expected >=3 heartbeats during slow apply; before={hbBeforeRelease} after={hbAfterGate} delta={hbAfterGate - hbBeforeRelease}");
        Assert.NotNull(runtime.LastSuccessfulHeartbeatAckUtc);
        Assert.Null(runtime.LastInternetReportForTests);

        applyBlock.TrySetResult(true);
        await WaitUntilAsync(() => runtime.LastInternetReportForTests is not null, 2_000);
        var reported = runtime.LastInternetReportForTests!;
        Assert.Equal(epoch, reported.Epoch);
        Assert.Equal(1, reported.Version);
        Assert.False(reported.On);
        Assert.Null(reported.Error);

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_internet_apply_fifo_without_reordering_or_duplicate_enqueue()
    {
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
        };
        var epoch = Guid.NewGuid();
        var first = Command(epoch, 1, on: true);
        var second = Command(epoch, 2, on: false);
        var gates = new[]
        {
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        var order = new List<long>();
        var beat = 0;
        transport.HeartbeatHandler = _ =>
        {
            beat++;
            return Task.FromResult(new KioskHeartbeatAck
            {
                SessionStatus = "Open",
                Internet = beat == 1 ? first : beat == 2 ? second : null,
            });
        };
        runtime.TestGuardInternetApplyAsync = async (cmd, ct) =>
        {
            order.Add(cmd.Payload.Version);
            var idx = order.Count - 1;
            await gates[idx].Task.WaitAsync(ct);
            return $$"""{"on":{{cmd.Payload.On.ToString().ToLowerInvariant()}},"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
        };
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await WaitUntilAsync(() => order.Count >= 1, 2_000);
        gates[0].TrySetResult(true);
        await WaitUntilAsync(() => order.Count >= 2, 2_000);
        gates[1].TrySetResult(true);

        await WaitUntilAsync(
            () => runtime.LastInternetReportForTests is { Version: 2, Error: null },
            2_000);
        Assert.Equal(new long[] { 1, 2 }, order);
        Assert.Equal(2, runtime.InternetApplyInvocationCountForTests);

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_runtime_stop_during_internet_apply_publishes_report_and_skips_duplicate_on_restart()
    {
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
        };
        var epoch = Guid.NewGuid();
        var command = Command(epoch, 1);
        var applyEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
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
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);
        await applyEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

        await runtime.DisposeAsync();
        await WaitUntilAsync(() => runtime.LastInternetReportForTests is not null, 2_000);
        Assert.Equal("pipe_error", runtime.LastInternetReportForTests!.Error);

        var transport2 = new FakeKioskHubTransport();
        var runtime2 = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
        };
        var applyCount = 0;
        runtime2.TestGuardInternetApplyAsync = (_, _) =>
        {
            Interlocked.Increment(ref applyCount);
            return Task.FromResult("""{"on":false}""");
        };
        transport2.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = command,
        });
        runtime2.ConfigureForTests(transport2, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        await runtime2.StartAsync(default);
        await transport2.StartAsync(default);

        await WaitUntilAsync(() => applyCount >= 1, 2_000);
        // Gate stays held on the side-counter; fix waits on transport HeartbeatCallCount (counted
        // before the handler body in FakeKioskHubTransport.InvokeAsync) instead of that counter.
        InternetApplyDuplicateBeatRaceGate.ResetAndHoldSideCounter();
        var hbAtSwap = transport2.HeartbeatCallCount;
        transport2.HeartbeatHandler = _ =>
        {
            InternetApplyDuplicateBeatRaceGate.NoteSideBeat();
            return Task.FromResult(new KioskHeartbeatAck
            {
                SessionStatus = "Open",
                Internet = command,
            });
        };
        await WaitUntilAsync(() => transport2.HeartbeatCallCount >= hbAtSwap + 3, 2_000);
        Assert.Equal(1, applyCount);

        var v2 = Command(epoch, 2);
        transport2.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = v2,
        });
        await WaitUntilAsync(() => applyCount >= 2, 2_000);

        await runtime2.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap()
    {
        KraceFrameworkProbe.LogAndAssertForCell();
        var drainContinue = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reachedDrain = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var concurrent = 0;
        var peakConcurrent = 0;
        var appliesByGeneration = new Dictionary<int, List<long>>();
        var exitingGenerationCaptured = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
        };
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
            exitingGenerationCaptured.TrySetResult(runtime.TestInternetApplyWorkerExitingGenerationForTests);
            reachedDrain.TrySetResult(true);
            runtime.TestOfferInternetCommandForTests(second);
            await drainContinue.Task;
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
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await reachedDrain.Task.WaitAsync(TimeSpan.FromSeconds(2));
        drainContinue.TrySetResult(true);

        await WaitUntilAsync(() => runtime.LastInternetReportForTests is { Version: 2, Error: null }, 2_000);
        var exitingGeneration = await exitingGenerationCaptured.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(peakConcurrent <= 1, $"peakConcurrent={peakConcurrent}");
        Assert.True(
            runtime.InternetApplyInvocationCountForTests == 2,
            "KRACE production: expected exactly 2 guard apply invocations (v1 then v2); stale v1 replay must not add applies");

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
        var apply1Entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var apply1Release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var concurrent = 0;
        var peakConcurrent = 0;
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
        };
        var epoch = Guid.NewGuid();
        var first = Command(epoch, 1);
        var second = Command(epoch, 2);
        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = first,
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

                return $$"""{"on":{{cmd.Payload.On.ToString().ToLowerInvariant()}},"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
            }
            finally
            {
                Interlocked.Decrement(ref concurrent);
            }
        };
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);
        await apply1Entered.Task.WaitAsync(TimeSpan.FromSeconds(2));

        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = second,
        });
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await WaitUntilAsync(() => runtime.LastInternetReportForTests is { Version: 2, Error: null }, 2_000);
        Assert.True(peakConcurrent <= 1, $"peakConcurrent={peakConcurrent}");

        apply1Release.TrySetResult(true);
        await Task.Yield();
        await Task.Yield();

        Assert.Equal(2, runtime.LastInternetReportForTests!.Version);
        Assert.Null(runtime.LastInternetReportForTests.Error);

        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task PcInternet_restart_defers_v2_guard_apply_until_orphaned_v1_finishes()
    {
        var v1Entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var v1Release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var v2Entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var concurrent = 0;
        var peakConcurrent = 0;
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
        };
        var epoch = Guid.NewGuid();
        var first = Command(epoch, 1);
        var second = Command(epoch, 2);
        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = first,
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
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);
        await v1Entered.Task.WaitAsync(TimeSpan.FromSeconds(2));

        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = second,
        });
        await runtime.StartAsync(cts.Token);
        await transport.StartAsync(default);

        await Task.Yield();
        Assert.False(v2Entered.Task.IsCompleted, "v2 must not enter guard while v1 still holds");

        v1Release.TrySetResult(true);
        await v2Entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await WaitUntilAsync(() => runtime.LastInternetReportForTests is { Version: 2, Error: null }, 2_000);
        Assert.True(peakConcurrent <= 1, $"peakConcurrent={peakConcurrent}");

        await runtime.DisposeAsync();
    }
}
