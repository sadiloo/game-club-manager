using System.Collections.Concurrent;
using System.Threading;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>r7: admission rejections must not write <c>LastInternetReport</c> (بن ruling).</summary>
public sealed class KraceRejectionPublishGuardTests
{
    private sealed class NoOpQueue : IOfflineEventQueue
    {
        public Task EnqueueAsync(Guid eventId, string type, string payloadJson, DateTime createdUtc, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<QueuedEvent>> PendingAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<QueuedEvent>>(Array.Empty<QueuedEvent>());
        public Task AckAsync(Guid eventId, CancellationToken ct = default) => Task.CompletedTask;
        public void Close() { }
    }

    private static string ReadKioskRuntimeSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir.FullName, "src", "GameClub.Kiosk.Core", "Runtime", "KioskRuntime.cs"));
    }

    [Fact]
    public void KioskRuntime_does_not_publish_synthetic_stale_on_admission_reject()
    {
        var text = ReadKioskRuntimeSource();
        Assert.DoesNotContain("PublishSyntheticStaleReport(admission.SyntheticStaleReport)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("PublishSyntheticStaleReport(skipReport)", text, StringComparison.Ordinal);
    }

    private static SignedInternetCommand InvalidOffer()
    {
        var epoch = Guid.NewGuid();
        return new SignedInternetCommand
        {
            Payload = new InternetCommandPayload
            {
                StationId = "PC-1",
                Epoch = epoch,
                Version = 1,
                On = false,
                IssuedAtUtc = default,
            },
            SignatureBase64 = "dGVzdA==",
        };
    }

    [Fact]
    public async Task Offer_reject_invalid_issued_at_leaves_last_report_null()
    {
        var drains = new SemaphoreSlim(0);
        var runtime = new KioskRuntime(() => new HttpClient()) { TestHeartbeatInterval = TimeSpan.FromMilliseconds(1) };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () => { drains.Release(); return Task.CompletedTask; };
        runtime.ConfigureForTests(
            new FakeKioskHubTransport { HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" }) },
            new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        await runtime.StartAsync(CancellationToken.None);
        KioskInternetAppliedReport? synth = null;
        runtime.TestSyntheticStalePublishedForTests = r => synth = r;
        runtime.TestOfferInternetCommandForTests(InvalidOffer());
        Assert.NotNull(synth);
        Assert.Null(runtime.LastInternetReportForTests);
        await runtime.DisposeAsync();
    }

    [Fact]
    public async Task Dequeue_reject_invalid_issued_at_leaves_last_report_null()
    {
        var drains = new SemaphoreSlim(0);
        var runtime = new KioskRuntime(() => new HttpClient()) { TestHeartbeatInterval = TimeSpan.FromMilliseconds(1) };
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = () => { drains.Release(); return Task.CompletedTask; };
        runtime.ConfigureForTests(
            new FakeKioskHubTransport { HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" }) },
            new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        await runtime.StartAsync(CancellationToken.None);
        runtime.TestEnqueueInternetCommandForTests(InvalidOffer());
        Assert.True(await drains.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Null(runtime.LastInternetReportForTests);
        await runtime.DisposeAsync();
    }

    private static readonly DateTime GuardT0 = new(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan GuardWait = TimeSpan.FromSeconds(10);

    private static SignedInternetCommand MakeCmd(Guid epoch, long version, int minute) => new()
    {
        Payload = new InternetCommandPayload
        {
            StationId = "PC-1",
            Epoch = epoch,
            Version = version,
            On = false,
            IssuedAtUtc = GuardT0.AddMinutes(minute),
        },
        SignatureBase64 = "dGVzdA==",
    };

    private static SignedInternetCommand MakeInvalidIssuedAt(Guid epoch, long version) => new()
    {
        Payload = new InternetCommandPayload
        {
            StationId = "PC-1",
            Epoch = epoch,
            Version = version,
            On = false,
            IssuedAtUtc = default,
        },
        SignatureBase64 = "dGVzdA==",
    };

    private sealed class GuardCtx
    {
        public KioskRuntime Rt = null!;
        public SemaphoreSlim Drains = new(0);
        public ConcurrentQueue<(Guid Epoch, long Version)> Calls = new();
        public ConcurrentQueue<KioskInternetAppliedReport> RejectedHooks = new();
    }

    private static async Task<GuardCtx> StartGuardRuntime()
    {
        var ctx = new GuardCtx();
        ctx.Rt = new KioskRuntime(() => new HttpClient()) { TestHeartbeatInterval = TimeSpan.FromMilliseconds(1) };
        ctx.Rt.TestInternetApplyWorkerOnQueueDrainedAsync = () => { ctx.Drains.Release(); return Task.CompletedTask; };
        ctx.Rt.TestGuardInternetApplyAsync = (cmd, _) =>
        {
            ctx.Calls.Enqueue((cmd.Payload.Epoch, cmd.Payload.Version));
            return Task.FromResult("""{"on":false}""");
        };
        ctx.Rt.TestSyntheticStalePublishedForTests = r => ctx.RejectedHooks.Enqueue(r);
        ctx.Rt.ConfigureForTests(
            new FakeKioskHubTransport { HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" }) },
            new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        await ctx.Rt.StartAsync(CancellationToken.None);
        return ctx;
    }

    private static async Task OfferAndDrainGuard(GuardCtx ctx, SignedInternetCommand cmd)
    {
        ctx.Rt.TestOfferInternetCommandForTests(cmd);
        Assert.True(await ctx.Drains.WaitAsync(GuardWait));
    }

    private static async Task RejectGuard(GuardCtx ctx, SignedInternetCommand cmd, bool viaDequeue)
    {
        if (viaDequeue)
        {
            ctx.Rt.TestEnqueueInternetCommandForTests(cmd);
            Assert.True(await ctx.Drains.WaitAsync(GuardWait));
        }
        else
        {
            ctx.Rt.TestOfferInternetCommandForTests(cmd);
        }
    }

    private static async Task AssertLowerSequenceRejectsWithoutPublish(bool viaDequeue)
    {
        var ctx = await StartGuardRuntime();
        var epochA = new Guid("00000000-0000-0000-0000-000000000001");
        var epochB = new Guid("ffffffff-ffff-ffff-ffff-fffffffffffe");
        await OfferAndDrainGuard(ctx, MakeCmd(epochA, 1, 1));
        await OfferAndDrainGuard(ctx, MakeCmd(epochB, 1, 2));
        var before = ctx.Rt.LastInternetReportForTests!;
        var callsBefore = ctx.Calls.Count;
        await RejectGuard(ctx, MakeCmd(epochA, 2, 3), viaDequeue);
        Assert.Equal(callsBefore, ctx.Calls.Count);
        Assert.Contains(ctx.RejectedHooks, r => r.Epoch == epochA && r.Version == 2 && r.Error == "rejected_stale");
        Assert.Same(before, ctx.Rt.LastInternetReportForTests);
        await ctx.Rt.DisposeAsync();
    }

    [Fact]
    public Task Offer_reject_lower_sequence_leaves_last_report_unchanged() => AssertLowerSequenceRejectsWithoutPublish(false);

    [Fact]
    public Task Dequeue_reject_lower_sequence_leaves_last_report_unchanged() => AssertLowerSequenceRejectsWithoutPublish(true);

    private static async Task AssertWatermarkRejectsWithoutPublish(bool viaDequeue)
    {
        var ctx = await StartGuardRuntime();
        var epochA = new Guid("00000000-0000-0000-0000-000000000001");
        await OfferAndDrainGuard(ctx, MakeCmd(epochA, 1, 1));
        await OfferAndDrainGuard(ctx, MakeCmd(epochA, 2, 2));
        var before = ctx.Rt.LastInternetReportForTests!;
        var callsBefore = ctx.Calls.Count;
        await RejectGuard(ctx, MakeCmd(epochA, 1, 3), viaDequeue);
        Assert.Equal(callsBefore, ctx.Calls.Count);
        Assert.Contains(ctx.RejectedHooks, r => r.Epoch == epochA && r.Version == 1 && r.Error == "rejected_stale");
        Assert.Same(before, ctx.Rt.LastInternetReportForTests);
        await ctx.Rt.DisposeAsync();
    }

    [Fact]
    public Task Offer_reject_watermark_leaves_last_report_unchanged() => AssertWatermarkRejectsWithoutPublish(false);

    [Fact]
    public Task Dequeue_reject_watermark_leaves_last_report_unchanged() => AssertWatermarkRejectsWithoutPublish(true);

    private static async Task AssertCrossEpochIssuedAtRejectsWithoutPublish(bool viaDequeue)
    {
        var ctx = await StartGuardRuntime();
        var epochA = new Guid("00000000-0000-0000-0000-000000000001");
        var epochC = new Guid("ffffffff-ffff-ffff-ffff-fffffffffffe");
        await OfferAndDrainGuard(ctx, MakeCmd(epochA, 1, 5));
        var before = ctx.Rt.LastInternetReportForTests!;
        var callsBefore = ctx.Calls.Count;
        await RejectGuard(ctx, MakeCmd(epochC, 1, 1), viaDequeue);
        Assert.Equal(callsBefore, ctx.Calls.Count);
        Assert.Contains(ctx.RejectedHooks, r => r.Epoch == epochC && r.Version == 1 && r.Error == "rejected_stale");
        Assert.Same(before, ctx.Rt.LastInternetReportForTests);
        await OfferAndDrainGuard(ctx, MakeCmd(epochA, 2, 6));
        Assert.Contains((epochA, 2L), ctx.Calls);
        Assert.Equal(2, ctx.Rt.LastInternetReportForTests!.Version);
        await ctx.Rt.DisposeAsync();
    }

    [Fact]
    public Task Offer_reject_cross_epoch_issued_at_leaves_last_report_unchanged() => AssertCrossEpochIssuedAtRejectsWithoutPublish(false);

    [Fact]
    public Task Dequeue_reject_cross_epoch_issued_at_leaves_last_report_unchanged() => AssertCrossEpochIssuedAtRejectsWithoutPublish(true);

    private static async Task AssertUnseenEpochInvalidIssuedAtRejectsWithoutPublish(bool viaDequeue)
    {
        var ctx = await StartGuardRuntime();
        var epochA = new Guid("00000000-0000-0000-0000-000000000001");
        var epochC = new Guid("ffffffff-ffff-ffff-ffff-fffffffffffe");
        await OfferAndDrainGuard(ctx, MakeCmd(epochA, 1, 1));
        var before = ctx.Rt.LastInternetReportForTests!;
        var callsBefore = ctx.Calls.Count;
        await RejectGuard(ctx, MakeInvalidIssuedAt(epochC, 1), viaDequeue);
        Assert.Equal(callsBefore, ctx.Calls.Count);
        Assert.Contains(ctx.RejectedHooks, r => r.Epoch == epochC && r.Version == 1 && r.Error == "rejected_stale");
        Assert.Same(before, ctx.Rt.LastInternetReportForTests);
        await OfferAndDrainGuard(ctx, MakeCmd(epochA, 2, 2));
        Assert.Contains((epochA, 2L), ctx.Calls);
        Assert.Equal(2, ctx.Rt.LastInternetReportForTests!.Version);
        await ctx.Rt.DisposeAsync();
    }

    [Fact]
    public Task Offer_reject_unseen_epoch_leaves_last_report_unchanged() => AssertUnseenEpochInvalidIssuedAtRejectsWithoutPublish(false);

    [Fact]
    public Task Dequeue_reject_unseen_epoch_leaves_last_report_unchanged() => AssertUnseenEpochInvalidIssuedAtRejectsWithoutPublish(true);
}
