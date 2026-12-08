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
}