using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

public sealed class KioskRuntimeHeartbeatKickTests
{
    [Fact]
    public void heartbeat_kick_only_on_connected_phase()
    {
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient());
        runtime.ConfigureForTests(transport, new ThrowingOfflineEventQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-PHASE");
        runtime.TestPublishConnectionStatus(KioskTransportPhase.Reconnecting);
        Assert.Equal(0, runtime.HeartbeatKickRequestsForTests);
        runtime.TestPublishConnectionStatus(KioskTransportPhase.LastError, "err");
        Assert.Equal(0, runtime.HeartbeatKickRequestsForTests);
        runtime.TestPublishConnectionStatus(KioskTransportPhase.Connected);
        Assert.Equal(1, runtime.HeartbeatKickRequestsForTests);
    }

    [Fact]
    public async Task heartbeat_kick_survives_delay_while_supervisor_waits_inter_beat()
    {
        var transport = new FakeKioskHubTransport();
        var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDelay = new TaskCompletionSource();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatDelayAsync = async (_, ct) =>
            {
                delayEntered.TrySetResult();
                await releaseDelay.Task.WaitAsync(ct).ConfigureAwait(false);
            },
        };
        runtime.ConfigureForTests(transport, new ThrowingOfflineEventQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-RACE");
        runtime.TestHeartbeatInterval = TimeSpan.FromMinutes(5);
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var beforeKick = transport.HeartbeatCallCount;
        Assert.True(beforeKick >= 1);
        runtime.TestPublishConnectionStatus(KioskTransportPhase.Connected);
        releaseDelay.TrySetResult();
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && transport.HeartbeatCallCount <= beforeKick)
        {
            await Task.Yield();
        }

        Assert.True(transport.HeartbeatCallCount > beforeKick);
    }

    /// <summary>Kills mutant H-nopending (skip Volatile.Write on kick during in-flight heartbeat delay).</summary>
    [Fact]
    public async Task heartbeat_kick_during_in_flight_delay_sets_pending_before_extra_beat_kills_mutant_H_nopending()
    {
        var transport = new FakeKioskHubTransport();
        var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDelay = new TaskCompletionSource();
        await using var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatDelayAsync = async (_, ct) =>
            {
                delayEntered.TrySetResult();
                await releaseDelay.Task.WaitAsync(ct).ConfigureAwait(false);
            },
        };
        runtime.ConfigureForTests(transport, new ThrowingOfflineEventQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-HNOP");
        runtime.TestHeartbeatInterval = TimeSpan.FromMinutes(5);
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var beforeKick = transport.HeartbeatCallCount;
        var kickBefore = runtime.HeartbeatKickRequestsForTests;
        Assert.Equal(0, runtime.HeartbeatKickPendingForTests);
        runtime.TestPublishConnectionStatus(KioskTransportPhase.Connected);
        Assert.Equal(kickBefore + 1, runtime.HeartbeatKickRequestsForTests);
        Assert.Equal(1, runtime.HeartbeatKickPendingForTests);
        Assert.Equal(beforeKick, transport.HeartbeatCallCount);
        releaseDelay.TrySetResult();
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && transport.HeartbeatCallCount <= beforeKick)
        {
            await Task.Yield();
        }

        Assert.True(transport.HeartbeatCallCount > beforeKick);
        Assert.Equal(0, runtime.HeartbeatKickPendingForTests);
    }

    /// <summary>Kills mutant that omits Cancel on heartbeat-delay CTS when kick arrives during WaitHeartbeatIntervalAsync.</summary>
    [Fact]
    public async Task heartbeat_kick_during_delay_aborts_wait_without_release_kills_cancel_in_lock_mutant()
    {
        var transport = new FakeKioskHubTransport();
        var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDelay = new TaskCompletionSource();
        await using var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatDelayAsync = async (_, ct) =>
            {
                delayEntered.TrySetResult();
                await releaseDelay.Task.WaitAsync(ct).ConfigureAwait(false);
            },
        };
        runtime.ConfigureForTests(transport, new ThrowingOfflineEventQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-CANCEL");
        runtime.TestHeartbeatInterval = TimeSpan.FromMinutes(5);
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var beforeKick = transport.HeartbeatCallCount;
        runtime.TestPublishConnectionStatus(KioskTransportPhase.Connected);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && transport.HeartbeatCallCount <= beforeKick)
        {
            await Task.Yield();
        }

        Assert.True(
            transport.HeartbeatCallCount > beforeKick,
            "kick must cancel in-flight delay and send an extra beat without releasing the delay handle");
        Assert.False(releaseDelay.Task.IsCompleted);
    }
}