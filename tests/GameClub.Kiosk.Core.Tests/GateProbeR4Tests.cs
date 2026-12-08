using System.Threading;
using GameClub.Kiosk.Core.Internet;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>r5 gate probes: epoch recency must not depend on GUID byte order (verdict-r4 B1).</summary>
public sealed class GateProbeR4Tests
{
    private const string StationId = "PC-1";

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

    private static readonly DateTime T0 = new(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Guid Lo = new("00000000-0000-0000-0000-000000000001");

    private static readonly Guid Hi = new("ffffffff-ffff-ffff-ffff-fffffffffffe");

    private static SignedInternetCommand Cmd(Guid e, long v, int minute = 0)
        => new()
        {
            Payload = new InternetCommandPayload
            {
                StationId = StationId,
                Epoch = e,
                Version = v,
                On = false,
                IssuedAtUtc = T0.AddMinutes(minute),
            },
            SignatureBase64 = "dGVzdA==",
        };

    private static SignedInternetCommand Invalid(Guid e, long v)
        => new()
        {
            Payload = new InternetCommandPayload
            {
                StationId = StationId,
                Epoch = e,
                Version = v,
                On = false,
                IssuedAtUtc = default,
            },
            SignatureBase64 = "dGVzdA==",
        };

    private static async Task<(KioskRuntime Rt, SemaphoreSlim Drains)> StartAsync(
        Func<SignedInternetCommand, string> guard,
        CancellationToken ct)
    {
        var drains = new SemaphoreSlim(0);
        var rt = new KioskRuntime(() => new HttpClient()) { TestHeartbeatInterval = TimeSpan.FromMilliseconds(1) };
        rt.TestInternetApplyWorkerOnQueueDrainedAsync = () =>
        {
            drains.Release();
            return Task.CompletedTask;
        };
        rt.TestGuardInternetApplyAsync = (c, _) => Task.FromResult(guard(c));
        rt.ConfigureForTests(
            new FakeKioskHubTransport { HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" }) },
            new NoOpQueue(),
            "http://127.0.0.1:5000",
            Guid.NewGuid(),
            "key",
            StationId);
        await rt.StartAsync(ct);
        return (rt, drains);
    }

    private static async Task<KioskInternetAppliedReport> RunOfferProbeAsync(Guid a, Guid b)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var (rt, drains) = await StartAsync(
            c => c.Payload.Epoch == b ? throw new IOException("pipe") : """{"on":false}""",
            cts.Token);
        rt.TestOfferInternetCommandForTests(Cmd(a, 5, 1));
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        rt.TestOfferInternetCommandForTests(Cmd(b, 1, 2));
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        var before = rt.LastInternetReportForTests!;
        Assert.Equal(b, before.Epoch);
        rt.TestOfferInternetCommandForTests(Invalid(a, 9));
        var last = rt.LastInternetReportForTests!;
        Assert.Equal(before.Epoch, last.Epoch);
        Assert.Equal(before.Version, last.Version);
        Assert.Equal(before.Error, last.Error);
        Assert.Equal(before.On, last.On);
        await rt.DisposeAsync();
        return last;
    }

    private static async Task<KioskInternetAppliedReport> RunDequeueProbeAsync(Guid a, Guid b)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var (rt, drains) = await StartAsync(
            c => c.Payload.Epoch == b ? throw new IOException("pipe") : """{"on":false}""",
            cts.Token);
        rt.TestOfferInternetCommandForTests(Cmd(a, 5, 1));
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        rt.TestOfferInternetCommandForTests(Cmd(b, 1, 2));
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        var before = rt.LastInternetReportForTests!;
        Assert.Equal(b, before.Epoch);
        rt.TestEnqueueInternetCommandForTests(Invalid(a, 9));
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        var last = rt.LastInternetReportForTests!;
        Assert.Equal(before.Epoch, last.Epoch);
        Assert.Equal(before.Version, last.Version);
        Assert.Equal(before.Error, last.Error);
        Assert.Equal(before.On, last.On);
        await rt.DisposeAsync();
        return last;
    }

    [Fact]
    public async Task R5_G1_offer_A_low_B_high_invalid_old_epoch_keeps_B_transport_report()
        => await RunOfferProbeAsync(Lo, Hi);

    [Fact]
    public async Task R5_G2_offer_A_high_B_low_invalid_old_epoch_keeps_B_transport_report()
        => await RunOfferProbeAsync(Hi, Lo);

    [Fact]
    public async Task R5_G1_dequeue_A_low_B_high_invalid_old_epoch_keeps_B_transport_report()
        => await RunDequeueProbeAsync(Lo, Hi);

    [Fact]
    public async Task R5_G2_dequeue_A_high_B_low_invalid_old_epoch_keeps_B_transport_report()
        => await RunDequeueProbeAsync(Hi, Lo);

    private static async Task<bool> RunNoDecidedOfferProbeAsync(Guid x, Guid y)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var (rt, drains) = await StartAsync(_ => throw new IOException("pipe"), cts.Token);
        rt.TestOfferInternetCommandForTests(Cmd(x, 1, 1));
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        var before = rt.LastInternetReportForTests!;
        rt.TestOfferInternetCommandForTests(Invalid(y, 1));
        var last = rt.LastInternetReportForTests!;
        Assert.Equal(before.Epoch, last.Epoch);
        Assert.Equal(before.Version, last.Version);
        await rt.DisposeAsync();
        return last.Error == "rejected_stale";
    }

    private static async Task<bool> RunNoDecidedDequeueProbeAsync(Guid x, Guid y)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var (rt, drains) = await StartAsync(_ => throw new IOException("pipe"), cts.Token);
        rt.TestOfferInternetCommandForTests(Cmd(x, 1, 1));
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        var before = rt.LastInternetReportForTests!;
        rt.TestEnqueueInternetCommandForTests(Invalid(y, 1));
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        var last = rt.LastInternetReportForTests!;
        Assert.Equal(before.Epoch, last.Epoch);
        await rt.DisposeAsync();
        return last.Error == "rejected_stale";
    }

    [Fact]
    public async Task R5_G3_no_decided_offer_same_suppression_both_guid_orders()
    {
        var a = await RunNoDecidedOfferProbeAsync(Lo, Hi);
        var b = await RunNoDecidedOfferProbeAsync(Hi, Lo);
        Assert.Equal(a, b);
    }

    [Fact]
    public async Task R5_G3_no_decided_dequeue_same_suppression_both_guid_orders()
    {
        var a = await RunNoDecidedDequeueProbeAsync(Lo, Hi);
        var b = await RunNoDecidedDequeueProbeAsync(Hi, Lo);
        Assert.Equal(a, b);
    }

    [Fact]
    public void R5_gate_Y2_pin_reoffer_highest_final_in_its_epoch_after_multi_epoch_finals()
    {
        var a = Hi;
        var b = Lo;
        var gate = new InternetOfferMonotonicGate();
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = a, Version = 9, On = false },
            Cmd(a, 9).Payload);
        gate.RecordGuardDecided(
            new KioskInternetAppliedReport { Epoch = b, Version = 1, On = false },
            Cmd(b, 1).Payload);
        var result = gate.TryOffer(Cmd(b, 1, 3), StationId);
        Assert.Equal(InternetOfferDecision.RepublishGuardFinal, result.Decision);
        Assert.NotNull(result.FinalGuardReport);
        Assert.Equal(1, result.FinalGuardReport!.Version);
        Assert.Equal(b, result.FinalGuardReport.Epoch);
    }
}
