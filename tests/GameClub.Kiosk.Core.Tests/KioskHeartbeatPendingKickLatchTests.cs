using System.Threading;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// AC-1..AC-9 for S51-K3 FU-1 pending-kick latch (ADJ-1..ADJ-6).
/// Same collection as <see cref="KioskHeartbeatConnectedKickTests"/> — do not weaken those facts.
/// </summary>
[Collection("kiosk-heartbeat-kick")]
public sealed class KioskHeartbeatPendingKickLatchTests
{
    [Fact(Timeout = 20_000)]
    public async Task ac1_pre_publish_connected_kick_invokes_without_interval_delay()
    {
        // AC-1 / M-01 / M-02 / M-03: kick while held before CTS publish → prompt Invoke; 60s seam never completes.
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var delayFullyElapsed = 0;
        var parked = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var beforePublishEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBeforePublish = new ManualResetEventSlim(false);

        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            parked.TrySetResult(true);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
                Interlocked.Exchange(ref delayFullyElapsed, 1);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);
        await WaitTcs(parked.Task, 5000, "expected park in interval delay before AC-1 window");

        // Arm one-shot hold for the next Delay entry (after we wake the park).
        ArmOneShotBeforePublishHold(runtime, beforePublishEntered, releaseBeforePublish, TimeSpan.FromSeconds(8));

        var delaysBeforeWake = Volatile.Read(ref delayEntryCount);
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitTcs(beforePublishEntered.Task, 5000, "expected before-publish hold after wake Invoke");

        var before = transport.HeartbeatCallCount;
        var delaysAtHold = Volatile.Read(ref delayEntryCount);
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected); // kick in pre-publish window
        releaseBeforePublish.Set();

        await WaitUntil(() => transport.HeartbeatCallCount > before, 5000);
        Assert.Equal(before + 1, transport.HeartbeatCallCount);
        Assert.Equal(0, Volatile.Read(ref delayFullyElapsed));
        // After the prompt Invoke the loop may park again; that delay entry is expected.
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) > delaysAtHold, 5000);
        Assert.Equal(before + 1, transport.HeartbeatCallCount);
        Assert.True(Volatile.Read(ref delayEntryCount) > delaysBeforeWake);

        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task ac2_dekker_interleave_prompt_invoke_without_intervening_delay()
    {
        // AC-2 / M-08: kick sets latch + reads null CTS, held in before-cancel; loop publishes+consumes; release on delay|invoke.
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var parked = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var beforePublishEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBeforePublish = new ManualResetEventSlim(false);
        var beforeCancelEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBeforeCancel = new ManualResetEventSlim(false);
        var nextInvokeStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var delayEnteredAfterPublish = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        // Park once so initial Connected latch (if any) is consumed.
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            parked.TrySetResult(true);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);

        // Next Delay: hold before publish so kick observes null CTS.
        ArmOneShotBeforePublishHold(runtime, beforePublishEntered, releaseBeforePublish, TimeSpan.FromSeconds(8));

        var delaysAtArm = Volatile.Read(ref delayEntryCount);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            var n = Interlocked.Increment(ref delayEntryCount);
            if (n > delaysAtArm)
            {
                delayEnteredAfterPublish.TrySetResult(true);
                releaseBeforeCancel.Set(); // ADJ-2: release held kick on delay entry
            }

            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        // Wake park → Invoke → Delay hits before-publish hold (before-cancel / invoke-signal not armed yet).
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitTcs(beforePublishEntered.Task, 5000, "expected before-publish hold for Dekker window");

        ArmOneShotBeforeCancelHold(runtime, beforeCancelEntered, releaseBeforeCancel, TimeSpan.FromSeconds(8));
        // R1-B1: snapshot delayEntryCount at prompted Invoke start; hold handler until asserts finish
        // so the loop cannot re-park and bump delayEntryCount before the test thread observes it.
        var delayCountAtPromptedInvoke = -1;
        var assertGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.HeartbeatHandler = async _ =>
        {
            Interlocked.Exchange(ref delayCountAtPromptedInvoke, Volatile.Read(ref delayEntryCount));
            nextInvokeStarted.TrySetResult(true);
            releaseBeforeCancel.Set(); // ADJ-2: release held kick on next Invoke start
            var hold = assertGate.Task;
            var winner = await Task.WhenAny(hold, Task.Delay(8000));
            if (!ReferenceEquals(winner, hold) || hold.Status != TaskStatus.RanToCompletion)
            {
                throw new TimeoutException("ac2 assert gate hold timed out.");
            }

            return new KioskHeartbeatAck { SessionStatus = "Locked" };
        };

        var delaysWhileHeld = Volatile.Read(ref delayEntryCount);
        var invokesBefore = transport.HeartbeatCallCount;

        // ADJ-1: raise held kick from Task.Run so the test thread never stalls in before-cancel.
        var kickTask = Task.Run(() => runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected));
        await WaitTcs(beforeCancelEntered.Task, 5000, "expected before-cancel hold (latch set, CTS null)");

        // Loop may now publish + consume latch (kick still held before Cancel).
        releaseBeforePublish.Set();

        // Next Invoke must start with zero intervening delay entries (fast path).
        await WaitTcs(nextInvokeStarted.Task, 5000, "expected next Invoke via latch fast path");
        Assert.Equal(invokesBefore + 1, transport.HeartbeatCallCount);
        Assert.Equal(delaysWhileHeld, Volatile.Read(ref delayCountAtPromptedInvoke));
        Assert.False(delayEnteredAfterPublish.Task.IsCompleted);
        assertGate.TrySetResult(true);

        await WaitTcsOrTimeout(kickTask, 5000, "kick Task.Run must finish after release");
        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task ac3_one_kick_yields_exactly_one_invoke_then_parks()
    {
        // AC-3 / M-04 / M-05: one wake → +1 Invoke → park; later kick → +1 more; no spin.
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);
        var before = transport.HeartbeatCallCount;
        var delaysBefore = Volatile.Read(ref delayEntryCount);

        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitUntil(() => transport.HeartbeatCallCount >= before + 1, 5000);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) > delaysBefore, 5000);
        Assert.Equal(before + 1, transport.HeartbeatCallCount);

        var afterFirst = transport.HeartbeatCallCount;
        var delaysParked = Volatile.Read(ref delayEntryCount);
        await Task.Yield();
        Assert.Equal(afterFirst, transport.HeartbeatCallCount);
        Assert.Equal(delaysParked, Volatile.Read(ref delayEntryCount));

        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitUntil(() => transport.HeartbeatCallCount >= afterFirst + 1, 5000);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) > delaysParked, 5000);
        Assert.Equal(afterFirst + 1, transport.HeartbeatCallCount);

        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task ac3_pre_publish_fast_path_exactly_one_then_park()
    {
        // AC-3 fast-path variant / M-04: pre-publish kick → +1 then park (no spin).
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var beforePublishEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBeforePublish = new ManualResetEventSlim(false);
        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);

        ArmOneShotBeforePublishHold(runtime, beforePublishEntered, releaseBeforePublish, TimeSpan.FromSeconds(8));
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitTcs(beforePublishEntered.Task, 5000, "before-publish hold");

        var before = transport.HeartbeatCallCount;
        var delaysAtHold = Volatile.Read(ref delayEntryCount);
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        releaseBeforePublish.Set();
        await WaitUntil(() => transport.HeartbeatCallCount > before, 5000);
        Assert.Equal(before + 1, transport.HeartbeatCallCount);

        await WaitUntil(() => Volatile.Read(ref delayEntryCount) > delaysAtHold, 5000);
        var after = transport.HeartbeatCallCount;
        var delaysParked = Volatile.Read(ref delayEntryCount);
        await Task.Yield();
        Assert.Equal(after, transport.HeartbeatCallCount);
        Assert.Equal(delaysParked, Volatile.Read(ref delayEntryCount));

        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task ac4_n_kicks_in_pre_publish_window_coalesce_to_one_invoke()
    {
        // AC-4 / M-10: N≥3 Connected in one pre-publish window → exactly one extra Invoke then park.
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var beforePublishEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBeforePublish = new ManualResetEventSlim(false);
        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);

        ArmOneShotBeforePublishHold(runtime, beforePublishEntered, releaseBeforePublish, TimeSpan.FromSeconds(8));
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitTcs(beforePublishEntered.Task, 5000, "before-publish hold");

        var before = transport.HeartbeatCallCount;
        for (var i = 0; i < 3; i++)
        {
            runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        }

        releaseBeforePublish.Set();
        await WaitUntil(() => transport.HeartbeatCallCount >= before + 1, 5000);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 2, 5000);
        Assert.Equal(before + 1, transport.HeartbeatCallCount);

        var parkedCount = transport.HeartbeatCallCount;
        await Task.Yield();
        Assert.Equal(parkedCount, transport.HeartbeatCallCount);

        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task ac5_inflight_connected_does_not_latch_immediate_second_invoke()
    {
        // AC-5 / M-07: kick while Invoke held → max concurrent 1; after release park at count 1 (no latched second).
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var maxConcurrent = 0;
        var concurrent = 0;
        transport.HeartbeatHandler = async _ =>
        {
            var now = Interlocked.Increment(ref concurrent);
            Interlocked.Exchange(ref maxConcurrent, Math.Max(Volatile.Read(ref maxConcurrent), now));
            entered.TrySetResult(true);
            try
            {
                await hold.Task.ConfigureAwait(false);
                return new KioskHeartbeatAck { SessionStatus = "Locked" };
            }
            finally
            {
                Interlocked.Decrement(ref concurrent);
            }
        };

        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        try
        {
            await runtime.StartAsync(default);
            await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
            await WaitTcs(entered.Task, 5000, "first Invoke held");

            runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
            Assert.Equal(1, Volatile.Read(ref maxConcurrent));
            Assert.Equal(1, transport.HeartbeatCallCount);

            hold.TrySetResult(true);
            await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);
            Assert.Equal(1, transport.HeartbeatCallCount);
            Assert.Equal(1, Volatile.Read(ref maxConcurrent));
        }
        finally
        {
            hold.TrySetResult(true);
            await runtime.StopAsync();
            await runtime.DisposeAsync();
        }
    }

    [Fact(Timeout = 20_000)]
    public async Task ac6_start_async_clears_stale_pending_latch()
    {
        // AC-6 / M-06 / ADJ-3: stale latch must not force immediate second Invoke after Stop→Start.
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestSingleHeartbeatIteration = true;
        runtime.TestDisableHeartbeatSupervisorRestart = true; // ADJ-3
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => transport.HeartbeatCallCount >= 1, 5000);

        // Latch a kick that cannot be consumed (single-iteration loop already returned).
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await Task.Yield();

        await runtime.StopAsync();
        transport = new FakeKioskHubTransport();
        // Reconfigure transport for the restarted runtime lifecycle.
        runtime.ConfigureForTests(transport, new LatchQueue(), "http://x", Guid.NewGuid(), "k", "PC-AC6");
        runtime.TestSingleHeartbeatIteration = false;
        runtime.TestDisableHeartbeatSupervisorRestart = true;
        delayEntryCount = 0;
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => transport.HeartbeatCallCount >= 1, 5000);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);

        // Exactly one post-restart Invoke then park — not an immediate second from stale latch.
        Assert.Equal(1, transport.HeartbeatCallCount);
        var parked = transport.HeartbeatCallCount;
        await Task.Yield();
        Assert.Equal(parked, transport.HeartbeatCallCount);

        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task ac7_steady_state_passes_configured_interval_and_parks()
    {
        // AC-7 / M-11 / ADJ-5: every delay entry gets exact TestHeartbeatInterval; Invoke stable while parked.
        // After a kick wake, the next Delay entry must park again (M-11 inverted fast-path would spin instead).
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var lastDelay = TimeSpan.Zero;
        var runtime = NewRuntime(transport);
        var expected = TimeSpan.FromSeconds(7);
        runtime.TestHeartbeatInterval = expected;
        runtime.TestHeartbeatIntervalDelayAsync = async (delay, ct) =>
        {
            lastDelay = delay;
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        try
        {
            await runtime.StartAsync(default);
            await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);

            // First park must happen. M-11 with latch==0 spins Invokes and never enters the delay seam.
            var startInvokes = transport.HeartbeatCallCount;
            var parkDeadline = DateTime.UtcNow.AddMilliseconds(5000);
            while (DateTime.UtcNow < parkDeadline && Volatile.Read(ref delayEntryCount) < 1)
            {
                Assert.True(
                    transport.HeartbeatCallCount < startInvokes + 30,
                    $"M-11-style spin before first park: Invokes={transport.HeartbeatCallCount}");
                await Task.Delay(10);
            }

            Assert.True(Volatile.Read(ref delayEntryCount) >= 1, "expected steady-state park");
            Assert.Equal(expected, lastDelay);

            var invokesWhileParked = transport.HeartbeatCallCount;
            var delays = Volatile.Read(ref delayEntryCount);
            Assert.Equal(invokesWhileParked, transport.HeartbeatCallCount);
            Assert.Equal(expected, lastDelay);

            // Wake once; next Delay must park (not spin).
            runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
            await WaitUntil(() => transport.HeartbeatCallCount > invokesWhileParked, 5000);
            var reparkDeadline = DateTime.UtcNow.AddMilliseconds(5000);
            while (DateTime.UtcNow < reparkDeadline && Volatile.Read(ref delayEntryCount) <= delays)
            {
                Assert.True(
                    transport.HeartbeatCallCount <= invokesWhileParked + 3,
                    $"M-11-style spin after wake: Invokes={transport.HeartbeatCallCount} delays={Volatile.Read(ref delayEntryCount)}");
                await Task.Delay(10);
            }

            Assert.True(Volatile.Read(ref delayEntryCount) > delays, "expected re-park after kick wake");
            Assert.Equal(expected, lastDelay);
            var afterReparkInvokes = transport.HeartbeatCallCount;
            var afterReparkDelays = Volatile.Read(ref delayEntryCount);
            await Task.Yield();
            Assert.Equal(afterReparkInvokes, transport.HeartbeatCallCount);
            Assert.Equal(afterReparkDelays, Volatile.Read(ref delayEntryCount));
            Assert.True(afterReparkInvokes - invokesWhileParked <= 2, "steady state must not spin Invokes");
        }
        finally
        {
            var stop = runtime.StopAsync();
            var winner = await Task.WhenAny(stop, Task.Delay(2000));
            Assert.True(ReferenceEquals(winner, stop), "StopAsync must end the heartbeat loop");
            await runtime.DisposeAsync();
        }
    }

    [Fact(Timeout = 20_000)]
    public async Task ac8_cancel_on_disposed_cts_does_not_throw()
    {
        // AC-8 / M-09: dispose captured CTS inside before-cancel hook; Connected must not throw.
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var parkedGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var beforeCancelEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            var entry = Interlocked.Increment(ref delayEntryCount);
            if (entry == 1)
            {
                using (ct.Register(() => parkedGate.TrySetCanceled(ct)))
                {
                    try
                    {
                        await parkedGate.Task.ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }

                return;
            }

            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);

        runtime.TestHeartbeatKickBeforeCancelHook = cts =>
        {
            runtime.TestHeartbeatKickBeforeCancelHook = null; // ADJ-1 one-shot
            cts?.Dispose();
            beforeCancelEntered.TrySetResult(true);
        };

        var beforeInvoke = transport.HeartbeatCallCount;
        var ex = Record.Exception(() => runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected));
        Assert.Null(ex);
        await WaitTcs(beforeCancelEntered.Task, 5000, "before-cancel hook should run");

        // Dispose does not cancel the token; release the parked delay and show the loop still Invokes.
        parkedGate.TrySetResult(true);
        await WaitUntil(() => transport.HeartbeatCallCount > beforeInvoke, 5000);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 2, 5000);

        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task ac9_stop_with_pending_latch_ends_loop_cleanly()
    {
        // AC-9: pending latch + StopAsync → no Invoke after stop; existing stop fact stays separately green.
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var beforePublishEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBeforePublish = new ManualResetEventSlim(false);
        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);

        ArmOneShotBeforePublishHold(runtime, beforePublishEntered, releaseBeforePublish, TimeSpan.FromSeconds(8));
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitTcs(beforePublishEntered.Task, 5000, "before-publish hold");
        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected); // latch pending
        var afterStopBaseline = transport.HeartbeatCallCount;

        await runtime.StopAsync();
        releaseBeforePublish.Set();
        await Task.Delay(100);
        Assert.Equal(afterStopBaseline, transport.HeartbeatCallCount);

        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await Task.Delay(100);
        Assert.Equal(afterStopBaseline, transport.HeartbeatCallCount);

        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task heartbeat_failure_recorded_on_disconnected_else_branch()
    {
        // R3: else-branch failures raise HeartbeatFailureRecorded with 1, 2, ...
        var transport = new FakeKioskHubTransport();
        var failures = new List<int>();
        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromMilliseconds(20);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, _) => await Task.Yield();
        runtime.HeartbeatFailureRecorded += n =>
        {
            lock (failures)
            {
                failures.Add(n);
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => transport.HeartbeatCallCount >= 1, 5000);

        transport.StartHandler = (_, _) => throw new HttpRequestException("server down");
        transport.ForceClose(new Exception("server down"));
        await WaitUntil(() => !runtime.IsTransportConnected, 2000);
        await WaitUntil(() =>
        {
            lock (failures)
            {
                return failures.Count >= 2;
            }
        }, 5000);

        int[] snapshot;
        lock (failures)
        {
            snapshot = failures.ToArray();
        }

        Assert.True(snapshot.Length >= 2, $"expected >=2 failure events, got {snapshot.Length}");
        Assert.Equal(1, snapshot[0]);
        Assert.Equal(2, snapshot[1]);
        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task heartbeat_failure_recorded_on_invoke_throw_catch_branch()
    {
        // R3: InvokeAsync throw path raises HeartbeatFailureRecorded with 1, 2, ...
        var transport = new FakeKioskHubTransport();
        var failures = new List<int>();
        var attempts = 0;
        transport.HeartbeatHandler = _ =>
        {
            Interlocked.Increment(ref attempts);
            throw new InvalidOperationException("heartbeat invoke throw");
        };

        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromMilliseconds(20);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, _) => await Task.Yield();
        runtime.HeartbeatFailureRecorded += n =>
        {
            lock (failures)
            {
                failures.Add(n);
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() =>
        {
            lock (failures)
            {
                return failures.Count >= 2;
            }
        }, 5000);

        int[] snapshot;
        lock (failures)
        {
            snapshot = failures.ToArray();
        }

        Assert.True(Volatile.Read(ref attempts) >= 2);
        Assert.True(snapshot.Length >= 2, $"expected >=2 failure events, got {snapshot.Length}");
        Assert.Equal(1, snapshot[0]);
        Assert.Equal(2, snapshot[1]);
        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    [Fact(Timeout = 20_000)]
    public async Task latch_fast_path_does_not_resume_on_captured_synchronization_context()
    {
        // R3-B1 / R4: install CountingSynchronizationContext on the heartbeat LOOP thread
        // (inside before-publish hook) so DelayHeartbeatIntervalAsync's fast-path await sees it.
        // Task.Yield would Post (PostCount > 0); Task.Run+ConfigureAwait(false) must leave PostCount == 0.
        var transport = new FakeKioskHubTransport();
        var delayEntryCount = 0;
        var beforePublishEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBeforePublish = new ManualResetEventSlim(false);
        var counting = new CountingSynchronizationContext();
        var installPhase = 0; // 0=idle, 1=SC installed awaiting fast path, 2=done
        SynchronizationContext? loopPrevious = null;

        void TryRestoreLoopScIfPresent()
        {
            if (SynchronizationContext.Current == counting)
            {
                SynchronizationContext.SetSynchronizationContext(loopPrevious);
            }
        }

        var runtime = NewRuntime(transport);
        runtime.TestHeartbeatInterval = TimeSpan.FromSeconds(60);
        runtime.TestHeartbeatIntervalDelayAsync = async (_, ct) =>
        {
            Interlocked.Increment(ref delayEntryCount);
            try
            {
                await Task.Delay(60_000, ct);
            }
            catch (OperationCanceledException)
            {
            }
        };

        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await WaitUntil(() => Volatile.Read(ref delayEntryCount) >= 1, 5000);

        // Before-publish on the loop thread: install SC and keep it through the fast-path await.
        // Next before-publish (after prompted Invoke) restores SC on the loop path.
        runtime.TestHeartbeatDelayBeforePublishHook = () =>
        {
            if (Interlocked.CompareExchange(ref installPhase, 1, 0) == 0)
            {
                loopPrevious = SynchronizationContext.Current;
                SynchronizationContext.SetSynchronizationContext(counting);
                beforePublishEntered.TrySetResult(true);
                if (!releaseBeforePublish.Wait(TimeSpan.FromSeconds(8)))
                {
                    TryRestoreLoopScIfPresent();
                    Interlocked.Exchange(ref installPhase, 2);
                    throw new TimeoutException("TestHeartbeatDelayBeforePublishHook hold timed out.");
                }

                // SC stays current for the latch fast-path await that follows this hook.
                return;
            }

            // Later Delay entry: restore if this thread still carries the counting SC.
            TryRestoreLoopScIfPresent();
            Interlocked.Exchange(ref installPhase, 2);
        };

        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        await WaitTcs(beforePublishEntered.Task, 5000, "before-publish hold");
        Assert.Equal(1, Volatile.Read(ref installPhase));

        var postsAtPromptedInvokeEntry = -1;
        var promptedHandlerEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.HeartbeatHandler = _ =>
        {
            Interlocked.Exchange(ref postsAtPromptedInvokeEntry, counting.PostCount);
            promptedHandlerEntered.TrySetResult(true);
            TryRestoreLoopScIfPresent();
            return Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Locked" });
        };

        runtime.TestRaiseConnectionStatusForTests(KioskTransportPhase.Connected);
        releaseBeforePublish.Set();
        try
        {
            // ADJ-1: wait for handler entry after postsAtPromptedInvokeEntry is written (not HeartbeatCallCount).
            await WaitTcs(promptedHandlerEntered.Task, 5000, "prompted Invoke did not enter handler");
            Assert.True(Volatile.Read(ref postsAtPromptedInvokeEntry) >= 0, "prompted Invoke did not enter handler");
            Assert.Equal(0, Volatile.Read(ref postsAtPromptedInvokeEntry));
        }
        finally
        {
            await runtime.StopAsync();
            await runtime.DisposeAsync();
            TryRestoreLoopScIfPresent();
            Interlocked.Exchange(ref installPhase, 2);
        }
    }

    private static KioskRuntime NewRuntime(FakeKioskHubTransport transport)
    {
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestDisableHeartbeatSupervisorRestart = true,
            TestDelayAsync = async (_, _) => await Task.Yield(),
        };
        runtime.ConfigureForTests(transport, new LatchQueue(), "http://x", Guid.NewGuid(), "k", "PC-LATCH");
        return runtime;
    }

    /// <summary>Counts Post calls; runs callbacks on the thread pool (net48-safe).</summary>
    private sealed class CountingSynchronizationContext : SynchronizationContext
    {
        private int _postCount;

        public int PostCount => Volatile.Read(ref _postCount);

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref _postCount);
            ThreadPool.QueueUserWorkItem(_ => d(state));
        }

        public override void Send(SendOrPostCallback d, object? state) => d(state);

        public override SynchronizationContext CreateCopy() => this;
    }

    /// <summary>ADJ-1: one-shot before-publish hold with bounded Wait; disarms itself.</summary>
    private static void ArmOneShotBeforePublishHold(
        KioskRuntime runtime,
        TaskCompletionSource<bool> entered,
        ManualResetEventSlim release,
        TimeSpan waitTimeout)
    {
        runtime.TestHeartbeatDelayBeforePublishHook = () =>
        {
            runtime.TestHeartbeatDelayBeforePublishHook = null;
            entered.TrySetResult(true);
            if (!release.Wait(waitTimeout))
            {
                throw new TimeoutException("TestHeartbeatDelayBeforePublishHook hold timed out.");
            }
        };
    }

    /// <summary>ADJ-1: one-shot before-cancel hold with bounded Wait; disarms itself.</summary>
    private static void ArmOneShotBeforeCancelHold(
        KioskRuntime runtime,
        TaskCompletionSource<bool> entered,
        ManualResetEventSlim release,
        TimeSpan waitTimeout)
    {
        runtime.TestHeartbeatKickBeforeCancelHook = _ =>
        {
            runtime.TestHeartbeatKickBeforeCancelHook = null;
            entered.TrySetResult(true);
            if (!release.Wait(waitTimeout))
            {
                throw new TimeoutException("TestHeartbeatKickBeforeCancelHook hold timed out.");
            }
        };
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline && !condition())
        {
            await Task.Delay(10).ConfigureAwait(false);
        }

        Assert.True(condition(), "condition not met before timeout");
    }

    /// <summary>ADJ-6: bounded wait without Task.WaitAsync (net48).</summary>
    private static async Task WaitTcs(Task task, int timeoutMs, string message)
    {
        var winner = await Task.WhenAny(task, Task.Delay(timeoutMs)).ConfigureAwait(false);
        Assert.True(ReferenceEquals(winner, task) && task.Status == TaskStatus.RanToCompletion, message);
    }

    private static async Task WaitTcsOrTimeout(Task task, int timeoutMs, string message)
    {
        var winner = await Task.WhenAny(task, Task.Delay(timeoutMs)).ConfigureAwait(false);
        Assert.True(ReferenceEquals(winner, task) && !task.IsFaulted && !task.IsCanceled, message);
        if (task.IsFaulted)
        {
            await task.ConfigureAwait(false);
        }
    }

    private sealed class LatchQueue : IOfflineEventQueue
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
