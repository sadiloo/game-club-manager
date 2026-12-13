using System.Collections.Concurrent;
using System.Threading;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

// Box gate r5 probes (not part of the agent's tree): arrival-sequence epoch recency.
public sealed class GateBoxR5Tests
{
    private sealed class NoOpQueue : IOfflineEventQueue
    {
        public Task EnqueueAsync(Guid eventId, string type, string payloadJson, DateTime createdUtc, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<QueuedEvent>> PendingAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<QueuedEvent>>(Array.Empty<QueuedEvent>());
        public Task AckAsync(Guid eventId, CancellationToken ct = default) => Task.CompletedTask;
        public void Close() { }
    }

    private static readonly DateTime T0 = new(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Lo = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Hi = new("ffffffff-ffff-ffff-ffff-fffffffffffe");
    private static readonly TimeSpan W = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan NoDrain = TimeSpan.FromSeconds(2);

    private static SignedInternetCommand Cmd(Guid e, long v, int minute) => new()
    {
        Payload = new InternetCommandPayload { StationId = "PC-1", Epoch = e, Version = v, On = false, IssuedAtUtc = T0.AddMinutes(minute) },
        SignatureBase64 = "dGVzdA==",
    };

    private sealed class Ctx
    {
        public KioskRuntime Rt = null!;
        public SemaphoreSlim Drains = new(0);
        public ConcurrentQueue<(Guid, long)> Calls = new();
        public bool Called(Guid e, long v) => Calls.Contains((e, v));
    }

    private static async Task<Ctx> Start(Func<SignedInternetCommand, string> guard)
    {
        var c = new Ctx();
        c.Rt = new KioskRuntime(() => new HttpClient()) { TestHeartbeatInterval = TimeSpan.FromMilliseconds(1) };
        c.Rt.TestInternetApplyWorkerOnQueueDrainedAsync = () => { c.Drains.Release(); return Task.CompletedTask; };
        c.Rt.TestGuardInternetApplyAsync = (cmd, _) => { c.Calls.Enqueue((cmd.Payload.Epoch, cmd.Payload.Version)); return Task.FromResult(guard(cmd)); };
        c.Rt.ConfigureForTests(new FakeKioskHubTransport { HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" }) },
            new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        await c.Rt.StartAsync(CancellationToken.None);
        return c;
    }

    private static async Task OfferAndDrain(Ctx c, SignedInternetCommand cmd)
    {
        c.Rt.TestOfferInternetCommandForTests(cmd);
        Assert.True(await c.Drains.WaitAsync(W));
    }

    private static async Task EnqueueAndDrain(Ctx c, SignedInternetCommand cmd)
    {
        c.Rt.TestEnqueueInternetCommandForTests(cmd);
        Assert.True(await c.Drains.WaitAsync(W));
    }

    private static string Pipe(Guid bad, SignedInternetCommand cmd) => cmd.Payload.Epoch == bad ? throw new IOException("pipe") : """{"on":false}""";

    // P1: a VALID (good IssuedAt) re-offer of older decided epoch A after newer B v1 transport error: rejected_stale, nothing published, guard not called.
    private static async Task ValidOldEpoch(Guid a, Guid b, bool viaDequeue)
    {
        var c = await Start(cmd => Pipe(b, cmd));
        await OfferAndDrain(c, Cmd(a, 5, 1));
        await OfferAndDrain(c, Cmd(b, 1, 2));
        var before = c.Rt.LastInternetReportForTests!;
        Assert.Equal(b, before.Epoch);
        if (viaDequeue) { await EnqueueAndDrain(c, Cmd(a, 9, 3)); }
        else { c.Rt.TestOfferInternetCommandForTests(Cmd(a, 9, 3)); Assert.False(await c.Drains.WaitAsync(NoDrain)); }
        Assert.False(c.Called(a, 9));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P1_valid_old_epoch_offer_lo_hi() => ValidOldEpoch(Lo, Hi, false);
    [Fact] public Task P1_valid_old_epoch_offer_hi_lo() => ValidOldEpoch(Hi, Lo, false);
    [Fact] public Task P1_valid_old_epoch_dequeue_lo_hi() => ValidOldEpoch(Lo, Hi, true);
    [Fact] public Task P1_valid_old_epoch_dequeue_hi_lo() => ValidOldEpoch(Hi, Lo, true);

    // P2: ruling (a): an offer whose epoch sequence is lower than the highest seen is rejected_stale,
    // even when that older epoch was never guard-decided (X v1 and Y v1 both transport errors).
    private static async Task UndecidedOlder(Guid x, Guid y, bool viaDequeue)
    {
        var c = await Start(_ => throw new IOException("pipe"));
        await OfferAndDrain(c, Cmd(x, 1, 1));
        await OfferAndDrain(c, Cmd(y, 1, 2));
        var before = c.Rt.LastInternetReportForTests!;
        Assert.Equal(y, before.Epoch);
        if (viaDequeue) { await EnqueueAndDrain(c, Cmd(x, 2, 3)); }
        else { c.Rt.TestOfferInternetCommandForTests(Cmd(x, 2, 3)); await c.Drains.WaitAsync(NoDrain); }
        Assert.False(c.Called(x, 2));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P2_undecided_older_epoch_offer_lo_hi() => UndecidedOlder(Lo, Hi, false);
    [Fact] public Task P2_undecided_older_epoch_offer_hi_lo() => UndecidedOlder(Hi, Lo, false);
    [Fact] public Task P2_undecided_older_epoch_dequeue_lo_hi() => UndecidedOlder(Lo, Hi, true);
    [Fact] public Task P2_undecided_older_epoch_dequeue_hi_lo() => UndecidedOlder(Hi, Lo, true);

    // P3: a rejected_stale offer must change nothing. A v1 decided; C v1 (never seen, IssuedAt older than A) is
    // rejected_stale at admission; it must not make the current decided epoch A stale: A v2 must still apply.
    private static async Task RejectedUnseenDoesNotBrick(Guid a, Guid cEpoch)
    {
        var c = await Start(_ => """{"on":false}""");
        await OfferAndDrain(c, Cmd(a, 1, 5));
        var before = c.Rt.LastInternetReportForTests!;
        c.Rt.TestOfferInternetCommandForTests(Cmd(cEpoch, 1, 1));
        Assert.False(await c.Drains.WaitAsync(NoDrain));
        Assert.False(c.Called(cEpoch, 1));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        c.Rt.TestOfferInternetCommandForTests(Cmd(a, 2, 6));
        await c.Drains.WaitAsync(NoDrain);
        Assert.True(c.Called(a, 2), "current decided epoch A was bricked by a rejected_stale offer of an unseen epoch");
        Assert.Equal(2, c.Rt.LastInternetReportForTests!.Version);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P3_rejected_unseen_epoch_does_not_brick_lo_hi() => RejectedUnseenDoesNotBrick(Lo, Hi);
    [Fact] public Task P3_rejected_unseen_epoch_does_not_brick_hi_lo() => RejectedUnseenDoesNotBrick(Hi, Lo);

    // P4: epoch first seen via dequeue (never offered) is the newest; then older A re-offer is stale, B report kept.
    private static async Task FirstSeenViaDequeue(Guid a, Guid b)
    {
        var c = await Start(cmd => Pipe(b, cmd));
        await OfferAndDrain(c, Cmd(a, 5, 1));
        await EnqueueAndDrain(c, Cmd(b, 1, 2));
        Assert.True(c.Called(b, 1));
        var before = c.Rt.LastInternetReportForTests!;
        Assert.Equal(b, before.Epoch);
        c.Rt.TestOfferInternetCommandForTests(Cmd(a, 9, 3));
        Assert.False(await c.Drains.WaitAsync(NoDrain));
        Assert.False(c.Called(a, 9));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        // interleaved: older A via dequeue too
        await EnqueueAndDrain(c, Cmd(a, 10, 4));
        Assert.False(c.Called(a, 10));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P4_first_seen_via_dequeue_lo_hi() => FirstSeenViaDequeue(Lo, Hi);
    [Fact] public Task P4_first_seen_via_dequeue_hi_lo() => FirstSeenViaDequeue(Hi, Lo);

    // P5: arrival order, not GUID: same two epochs decided in opposite arrival orders; the first-arrived is stale in both.
    private static async Task ArrivalOrder(Guid first, Guid second)
    {
        var c = await Start(_ => """{"on":false}""");
        await OfferAndDrain(c, Cmd(first, 1, 1));
        await OfferAndDrain(c, Cmd(second, 1, 2));
        var before = c.Rt.LastInternetReportForTests!;
        Assert.Equal(second, before.Epoch);
        c.Rt.TestOfferInternetCommandForTests(Cmd(first, 2, 3));
        Assert.False(await c.Drains.WaitAsync(NoDrain));
        Assert.False(c.Called(first, 2));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await OfferAndDrain(c, Cmd(second, 2, 4));
        Assert.True(c.Called(second, 2));
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P5_arrival_lo_then_hi() => ArrivalOrder(Lo, Hi);
    [Fact] public Task P5_arrival_hi_then_lo() => ArrivalOrder(Hi, Lo);

    // P6: persistence: heartbeat restart (StartAsync again, same instance) keeps the sequence together with the last report.
    private static async Task Restart(Guid a, Guid b)
    {
        var c = await Start(cmd => Pipe(b, cmd));
        await OfferAndDrain(c, Cmd(a, 5, 1));
        await OfferAndDrain(c, Cmd(b, 1, 2));
        var before = c.Rt.LastInternetReportForTests!;
        await c.Rt.StartAsync(CancellationToken.None);
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        c.Rt.TestOfferInternetCommandForTests(Cmd(a, 9, 3));
        Assert.False(await c.Drains.WaitAsync(NoDrain));
        Assert.False(c.Called(a, 9));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P6_restart_keeps_sequence_lo_hi() => Restart(Lo, Hi);
    [Fact] public Task P6_restart_keeps_sequence_hi_lo() => Restart(Hi, Lo);

    // P7 (Z2 killer): A v1 decided; seen-but-rejected B v1 (older IssuedAt) must not publish over A's report.
    private static async Task CrossEpochStaleNoPublish(Guid a, Guid b)
    {
        var c = await Start(_ => """{"on":false}""");
        await OfferAndDrain(c, Cmd(a, 1, 5));
        var before = c.Rt.LastInternetReportForTests!;
        c.Rt.TestOfferInternetCommandForTests(Cmd(b, 1, 1));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P7_cross_epoch_stale_no_publish_lo_hi() => CrossEpochStaleNoPublish(Lo, Hi);
    [Fact] public Task P7_cross_epoch_stale_no_publish_hi_lo() => CrossEpochStaleNoPublish(Hi, Lo);

    private static SignedInternetCommand InvalidAt(Guid e, long v) => new()
    {
        Payload = new InternetCommandPayload { StationId = "PC-1", Epoch = e, Version = v, On = false, IssuedAtUtc = default },
        SignatureBase64 = "dGVzdA==",
    };

    // P8 (GY7 behavioural difference): X v1 transport; E v1 decided; X v2 (lower-sequence, undecided -> accepted on HEAD) transport;
    // then invalid-IssuedAt E v1 (rejected) must not publish over the last report.
    private static async Task RejectedHighestFinalNoPublish(Guid x, Guid e)
    {
        var c = await Start(cmd => Pipe(x, cmd));
        await OfferAndDrain(c, Cmd(x, 1, 1));
        await OfferAndDrain(c, Cmd(e, 1, 2));
        c.Rt.TestOfferInternetCommandForTests(Cmd(x, 2, 3));
        await c.Drains.WaitAsync(NoDrain);
        var before = c.Rt.LastInternetReportForTests!;
        c.Rt.TestOfferInternetCommandForTests(InvalidAt(e, 1));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P8_rejected_highest_final_no_publish_lo_hi() => RejectedHighestFinalNoPublish(Lo, Hi);
    [Fact] public Task P8_rejected_highest_final_no_publish_hi_lo() => RejectedHighestFinalNoPublish(Hi, Lo);

    // P9 (GM1-noprev behavioural difference): as P8 but E has finals v1,v2; invalid-IssuedAt E v1 must not publish.
    private static async Task RejectedOlderFinalNoPublish(Guid x, Guid e)
    {
        var c = await Start(cmd => Pipe(x, cmd));
        await OfferAndDrain(c, Cmd(x, 1, 1));
        await OfferAndDrain(c, Cmd(e, 1, 2));
        await OfferAndDrain(c, Cmd(e, 2, 3));
        c.Rt.TestOfferInternetCommandForTests(Cmd(x, 2, 4));
        await c.Drains.WaitAsync(NoDrain);
        var before = c.Rt.LastInternetReportForTests!;
        c.Rt.TestOfferInternetCommandForTests(InvalidAt(e, 1));
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task P9_rejected_older_final_no_publish_lo_hi() => RejectedOlderFinalNoPublish(Lo, Hi);
    [Fact] public Task P9_rejected_older_final_no_publish_hi_lo() => RejectedOlderFinalNoPublish(Hi, Lo);
}
