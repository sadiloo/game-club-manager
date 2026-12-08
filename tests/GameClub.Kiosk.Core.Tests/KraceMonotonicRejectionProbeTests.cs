using System.Collections.Concurrent;
using System.Threading;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

// r7 gate probes (Q1–Q3, K1–K3): بن ruling — rejected attempts publish nothing and leave last report untouched.
public sealed class KraceMonotonicRejectionProbeTests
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

    private static SignedInternetCommand Cmd(Guid e, long v, int minute) => new()
    {
        Payload = new InternetCommandPayload { StationId = "PC-1", Epoch = e, Version = v, On = false, IssuedAtUtc = T0.AddMinutes(minute) },
        SignatureBase64 = "dGVzdA==",
    };

    private static SignedInternetCommand InvalidAt(Guid e, long v) => new()
    {
        Payload = new InternetCommandPayload { StationId = "PC-1", Epoch = e, Version = v, On = false, IssuedAtUtc = default },
        SignatureBase64 = "dGVzdA==",
    };

    private sealed class Ctx
    {
        public KioskRuntime Rt = null!;
        public SemaphoreSlim Drains = new(0);
        public ConcurrentQueue<(Guid, long)> Calls = new();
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

    private static async Task Reject(Ctx c, SignedInternetCommand cmd, bool viaDequeue)
    {
        if (viaDequeue)
        {
            c.Rt.TestEnqueueInternetCommandForTests(cmd);
            Assert.True(await c.Drains.WaitAsync(W));
        }
        else
        {
            c.Rt.TestOfferInternetCommandForTests(cmd);
        }
    }

    private static async Task FirstInvalid(Guid e, bool dq)
    {
        var c = await Start(_ => """{"on":false}""");
        await Reject(c, InvalidAt(e, 1), dq);
        Assert.Null(c.Rt.LastInternetReportForTests);
        Assert.Empty(c.Calls);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task Q1_first_invalid_offer_lo() => FirstInvalid(Lo, false);
    [Fact] public Task Q1_first_invalid_offer_hi() => FirstInvalid(Hi, false);
    [Fact] public Task Q1_first_invalid_dequeue_lo() => FirstInvalid(Lo, true);
    [Fact] public Task Q1_first_invalid_dequeue_hi() => FirstInvalid(Hi, true);

    private static async Task NewerVersionInvalid(Guid e, bool dq)
    {
        var c = await Start(_ => """{"on":false}""");
        await OfferAndDrain(c, Cmd(e, 1, 1));
        var before = c.Rt.LastInternetReportForTests!;
        await Reject(c, InvalidAt(e, 5), dq);
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task Q2_newer_version_invalid_offer_lo() => NewerVersionInvalid(Lo, false);
    [Fact] public Task Q2_newer_version_invalid_offer_hi() => NewerVersionInvalid(Hi, false);
    [Fact] public Task Q2_newer_version_invalid_dequeue_lo() => NewerVersionInvalid(Lo, true);
    [Fact] public Task Q2_newer_version_invalid_dequeue_hi() => NewerVersionInvalid(Hi, true);

    private static async Task TransportThenInvalid(Guid x, bool dq)
    {
        var c = await Start(_ => throw new IOException("pipe"));
        await OfferAndDrain(c, Cmd(x, 1, 1));
        var before = c.Rt.LastInternetReportForTests!;
        await Reject(c, InvalidAt(x, 2), dq);
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task Q3_transport_then_invalid_offer_lo() => TransportThenInvalid(Lo, false);
    [Fact] public Task Q3_transport_then_invalid_offer_hi() => TransportThenInvalid(Hi, false);
    [Fact] public Task Q3_transport_then_invalid_dequeue_lo() => TransportThenInvalid(Lo, true);
    [Fact] public Task Q3_transport_then_invalid_dequeue_hi() => TransportThenInvalid(Hi, true);

    private static SignedInternetCommand Foreign(Guid e, long v, int minute) => new()
    {
        Payload = new InternetCommandPayload { StationId = "PC-2", Epoch = e, Version = v, On = false, IssuedAtUtc = T0.AddMinutes(minute) },
        SignatureBase64 = "dGVzdA==",
    };

    private static async Task K1(Guid d, Guid e, bool dq)
    {
        var c = await Start(cmd => cmd.Payload.Epoch == e ? throw new IOException("pipe") : """{"on":false}""");
        await OfferAndDrain(c, Cmd(d, 1, 1));
        await OfferAndDrain(c, Cmd(e, 1, 2));
        var before = c.Rt.LastInternetReportForTests!;
        Assert.Equal(e, before.Epoch);
        await Reject(c, InvalidAt(e, 2), dq);
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task K1_z2_offer_lo_hi() => K1(Lo, Hi, false);
    [Fact] public Task K1_z2_offer_hi_lo() => K1(Hi, Lo, false);
    [Fact] public Task K1_z2_dequeue_lo_hi() => K1(Lo, Hi, true);
    [Fact] public Task K1_z2_dequeue_hi_lo() => K1(Hi, Lo, true);

    private static async Task K2(Guid e, Guid w, long rejectedVersion, bool dq)
    {
        var c = await Start(cmd => cmd.Payload.Epoch == w ? throw new IOException("pipe") : """{"on":false}""");
        await OfferAndDrain(c, Cmd(e, 1, 1));
        await OfferAndDrain(c, Cmd(e, 2, 2));
        await OfferAndDrain(c, Foreign(w, 1, 3));
        var before = c.Rt.LastInternetReportForTests!;
        Assert.Equal(w, before.Epoch);
        await Reject(c, InvalidAt(e, rejectedVersion), dq);
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task K2_gm1_offer_lo_hi() => K2(Lo, Hi, 1, false);
    [Fact] public Task K2_gm1_offer_hi_lo() => K2(Hi, Lo, 1, false);
    [Fact] public Task K2_gm1_dequeue_lo_hi() => K2(Lo, Hi, 1, true);
    [Fact] public Task K2_gm1_dequeue_hi_lo() => K2(Hi, Lo, 1, true);

    [Fact] public Task K3_gy7_offer_lo_hi() => K2(Lo, Hi, 2, false);
    [Fact] public Task K3_gy7_offer_hi_lo() => K2(Hi, Lo, 2, false);
    [Fact] public Task K3_gy7_dequeue_lo_hi() => K2(Lo, Hi, 2, true);
    [Fact] public Task K3_gy7_dequeue_hi_lo() => K2(Hi, Lo, 2, true);

    // Q4 (WRD): dequeue of a never-seen older-IssuedAt epoch after A decided must not publish, must leave
    // last report untouched, and must not brick subsequent commands of A.
    private static async Task DequeueRejectedUnseen(Guid a, Guid cEpoch)
    {
        var c = await Start(_ => """{"on":false}""");
        await OfferAndDrain(c, Cmd(a, 1, 5));
        var before = c.Rt.LastInternetReportForTests!;
        await Reject(c, Cmd(cEpoch, 1, 1), true);
        Assert.DoesNotContain((cEpoch, 1L), c.Calls);
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await OfferAndDrain(c, Cmd(a, 2, 6));
        Assert.Contains((a, 2L), c.Calls);
        Assert.Equal(2, c.Rt.LastInternetReportForTests!.Version);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task Q4_dequeue_rejected_unseen_lo_hi() => DequeueRejectedUnseen(Lo, Hi);
    [Fact] public Task Q4_dequeue_rejected_unseen_hi_lo() => DequeueRejectedUnseen(Hi, Lo);

    // Q5 (RJ4): an invalid-IssuedAt attempt from an unseen epoch C registers nothing: A v1 decided; InvalidAt(C,1) rejected
    // (offer or dequeue); A v2 must still be admitted and applied; last report unchanged by the rejection.
    private static async Task InvalidUnseenDoesNotBrick(Guid a, Guid cE, bool dq)
    {
        var c = await Start(_ => """{"on":false}""");
        await OfferAndDrain(c, Cmd(a, 1, 1));
        var before = c.Rt.LastInternetReportForTests!;
        await Reject(c, InvalidAt(cE, 1), dq);
        Assert.Same(before, c.Rt.LastInternetReportForTests);
        await OfferAndDrain(c, Cmd(a, 2, 2));
        Assert.Contains((a, 2L), c.Calls);
        Assert.Equal(2, c.Rt.LastInternetReportForTests!.Version);
        await c.Rt.DisposeAsync();
    }

    [Fact] public Task Q5_invalid_unseen_offer_lo_hi() => InvalidUnseenDoesNotBrick(Lo, Hi, false);
    [Fact] public Task Q5_invalid_unseen_offer_hi_lo() => InvalidUnseenDoesNotBrick(Hi, Lo, false);
    [Fact] public Task Q5_invalid_unseen_dequeue_lo_hi() => InvalidUnseenDoesNotBrick(Lo, Hi, true);
    [Fact] public Task Q5_invalid_unseen_dequeue_hi_lo() => InvalidUnseenDoesNotBrick(Hi, Lo, true);
}
