using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

[Collection("kiosk-heartbeat-kick")]
public sealed class KioskHeartbeatConnectedKickTests
{
    [Fact(Timeout = 15_000)]
    public async Task connected_kick_invokes_heartbeat_before_interval_elapses()
    {
        var transport = new FakeKioskHubTransport();
        var intervalGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var delayEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromSeconds(5),
            TestDisableHeartbeatSupervisorRestart = true,
            TestDelayAsync = async (_, _) => await Task.Yield(),
            TestHeartbeatIntervalDelayAsync = async (_, ct) =>
            {
                delayEntered.TrySetResult(true);
                await WaitTcsAsync(intervalGate, ct);
            },
        };
        runtime.ConfigureForTests(transport, new KickQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-KICK");
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => delayEntered.Task.IsCompleted, 5000);
        var before = transport.HeartbeatCallCount;

        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitUntil(() => transport.HeartbeatCallCount > before, 2000);

        Assert.Equal(before + 1, transport.HeartbeatCallCount);
        intervalGate.TrySetResult(true);
        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 15_000)]
    public async Task n_connected_events_wake_existing_loop_without_second_loop()
    {
        // M-10: N Connected edges while parked in interval delay → N kicks, still one loop.
        var transport = new FakeKioskHubTransport();
        var delayCount = 0;
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromSeconds(5),
            TestDisableHeartbeatSupervisorRestart = true,
            TestDelayAsync = async (_, _) => await Task.Yield(),
            TestHeartbeatIntervalDelayAsync = async (_, ct) =>
            {
                Interlocked.Increment(ref delayCount);
                try
                {
                    await Task.Delay(60_000, ct);
                }
                catch (OperationCanceledException)
                {
                }
            },
        };
        runtime.ConfigureForTests(transport, new KickQueue(), "http://x", Guid.NewGuid(), "k", "PC-N");
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayCount) >= 1, 2000);
        var before = transport.HeartbeatCallCount;
        var loopStarts = runtime.HeartbeatLoopStartCount;

        for (var i = 0; i < 3; i++)
        {
            var delaysBeforeKick = Volatile.Read(ref delayCount);
            runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
            await WaitUntil(() => transport.HeartbeatCallCount >= before + i + 1, 2000);
            await WaitUntil(() => Volatile.Read(ref delayCount) > delaysBeforeKick, 2000);
        }

        Assert.Equal(1, runtime.HeartbeatLoopStartCount);
        Assert.Equal(loopStarts, runtime.HeartbeatLoopStartCount);
        Assert.Equal(before + 3, transport.HeartbeatCallCount);
        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 15_000)]
    public async Task kick_while_invoke_in_flight_does_not_start_parallel_invoke()
    {
        // M-11: Connected while Invoke held → max concurrent Invokes stays 1.
        var transport = new FakeKioskHubTransport();
        var hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var maxConcurrent = 0;
        var concurrent = 0;
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.HeartbeatHandler = async _ =>
        {
            var now = Interlocked.Increment(ref concurrent);
            Interlocked.Exchange(ref maxConcurrent, Math.Max(Volatile.Read(ref maxConcurrent), now));
            entered.TrySetResult(true);
            try
            {
                await hold.Task;
                return new KioskHeartbeatAck { SessionStatus = "Locked" };
            }
            finally
            {
                Interlocked.Decrement(ref concurrent);
            }
        };

        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromSeconds(5),
            TestDisableHeartbeatSupervisorRestart = true,
            TestDelayAsync = async (_, _) => await Task.Yield(),
            TestHeartbeatIntervalDelayAsync = async (_, ct) =>
            {
                try
                {
                    await Task.Delay(60_000, ct);
                }
                catch (OperationCanceledException)
                {
                }
            },
        };
        runtime.ConfigureForTests(transport, new KickQueue(), "http://x", Guid.NewGuid(), "k", "PC-IF");
        try
        {
            await runtime.StartAsync(default);
            await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
            await WaitUntil(() => entered.Task.IsCompleted, 2000);

            runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
            await Task.Delay(50);
            Assert.Equal(1, maxConcurrent);
            Assert.Equal(1, transport.HeartbeatCallCount);
            Assert.Equal(1, runtime.HeartbeatLoopStartCount);
        }
        finally
        {
            hold.TrySetResult(true);
            await runtime.StopAsync();
            await runtime.DisposeAsync();
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task stop_async_then_connected_does_not_invoke()
    {
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
            TestDisableHeartbeatSupervisorRestart = true,
            TestDelayAsync = async (_, _) => await Task.Yield(),
        };
        runtime.ConfigureForTests(transport, new KickQueue(), "http://x", Guid.NewGuid(), "k", "PC-STOP");
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => transport.HeartbeatCallCount >= 1, 2000);
        await runtime.StopAsync();
        var afterStop = transport.HeartbeatCallCount;

        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await Task.Delay(100);
        Assert.Equal(afterStop, transport.HeartbeatCallCount);
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 15_000)]
    public async Task down_state_attempts_use_interval_delay()
    {
        var transport = new FakeKioskHubTransport();
        var intervalDelays = 0;
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(5),
            TestDisableHeartbeatSupervisorRestart = true,
            TestDelayAsync = async (_, _) => await Task.Yield(),
            TestHeartbeatIntervalDelayAsync = async (_, _) =>
            {
                Interlocked.Increment(ref intervalDelays);
                await Task.Yield();
            },
        };
        runtime.ConfigureForTests(transport, new KickQueue(), "http://x", Guid.NewGuid(), "k", "PC-DOWN");
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => transport.HeartbeatCallCount >= 1, 2000);

        transport.StartHandler = (_, _) => throw new HttpRequestException("server down");
        transport.ForceClose(new Exception("server down"));
        await WaitUntil(() => !runtime.IsTransportConnected, 2000);

        var before = Volatile.Read(ref intervalDelays);
        await WaitUntil(() => Volatile.Read(ref intervalDelays) >= before + 6, 2000);
        var after = Volatile.Read(ref intervalDelays);
        Assert.True(after - before >= 6, $"expected >=6 paced delays after disconnect, got {after - before}");

        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 15_000)]
    public async Task consecutive_failures_reset_on_ack()
    {
        var fails = 0;
        var transport = new FakeKioskHubTransport
        {
            HeartbeatHandler = _ =>
            {
                if (Interlocked.Increment(ref fails) <= 2)
                {
                    throw new InvalidOperationException("fail");
                }

                return Task.FromResult(new KioskHeartbeatAck
                {
                    SessionStatus = "Open",
                    Display = new KioskDisplayDto { EstimatedRemainingSeconds = 600 },
                });
            },
        };
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(40),
        };
        runtime.ConfigureForTests(transport, new KickQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-RST");
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => runtime.ConsecutiveHeartbeatFailures >= 2, 3000);
        await WaitUntil(() => runtime.ConsecutiveHeartbeatFailures == 0, 5000);
        Assert.Equal(0, runtime.ConsecutiveHeartbeatFailures);
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 15_000)]
    public async Task reconnect_keeps_session_id_on_heartbeat_request()
    {
        Guid? seenSession = null;
        var transport = new FakeKioskHubTransport
        {
            HeartbeatRequestHandler = (req, _) =>
            {
                seenSession = req.SessionId;
                return Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" });
            },
        };
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
            TestDisableHeartbeatSupervisorRestart = true,
            TestDelayAsync = async (_, _) => await Task.Yield(),
        };
        var sessionId = Guid.NewGuid();
        runtime.ConfigureForTests(transport, new KickQueue(), "http://x", Guid.NewGuid(), "k", "PC-SID");
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        runtime.BindSession(sessionId);
        Assert.Equal(KioskRuntimeState.Playing, runtime.State);

        transport.ForceClose(new Exception("drop"));
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => seenSession == sessionId, 3000);
        Assert.Equal(sessionId, runtime.BoundSessionId);
        Assert.Equal(KioskRuntimeState.Playing, runtime.State);
        await runtime.DisposeAsync();
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline && !condition())
        {
            await Task.Delay(10);
        }

        Assert.True(condition(), "condition not met before timeout");
    }

    private static async Task WaitTcsAsync(TaskCompletionSource<bool> tcs, CancellationToken ct)
    {
        using (ct.Register(() => tcs.TrySetCanceled(ct)))
        {
            await tcs.Task.ConfigureAwait(false);
        }
    }

    private sealed class KickQueue : IOfflineEventQueue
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
}

[CollectionDefinition("kiosk-heartbeat-kick", DisableParallelization = true)]
public sealed class KioskHeartbeatKickCollection;
