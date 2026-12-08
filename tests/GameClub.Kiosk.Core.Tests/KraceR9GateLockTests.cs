using System.Threading;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// r9 B2: worker dequeue <c>ShouldSkipDequeuedCommand</c> must not interleave with locked offer
/// on the monotonic gate. Deterministic barriers force the unlocked window (avoids false green
/// from Monitor reentrancy while TestEnqueue still holds <c>_internetApplyGate</c>).
/// </summary>
public sealed class KraceR9GateLockTests
{
    private sealed class NoOpQueue : IOfflineEventQueue
    {
        public Task EnqueueAsync(Guid eventId, string type, string payloadJson, DateTime createdUtc, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<QueuedEvent>> PendingAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<QueuedEvent>>(Array.Empty<QueuedEvent>());
        public Task AckAsync(Guid eventId, CancellationToken ct = default) => Task.CompletedTask;
        public void Close() { }
    }

    private static readonly DateTime T0 = new(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan W = TimeSpan.FromSeconds(10);

    private static SignedInternetCommand Cmd(Guid e, long v) => new()
    {
        Payload = new InternetCommandPayload
        {
            StationId = "PC-1",
            Epoch = e,
            Version = v,
            On = false,
            IssuedAtUtc = T0.AddMinutes(v),
        },
        SignatureBase64 = "dGVzdA==",
    };

    [Fact]
    public async Task dequeue_should_skip_runs_under_internet_apply_gate()
    {
        Console.WriteLine("KRACE_R9_B2_MARKER_BODY_RAN");
        var drains = new SemaphoreSlim(0);
        var firstApplyEntered = new ManualResetEventSlim(false);
        var firstApplyRelease = new ManualResetEventSlim(false);
        var workerAtGate = new ManualResetEventSlim(false);
        var releaseWorkerGate = new ManualResetEventSlim(false);
        var concurrentGateEntry = false;
        var gateDepth = 0;
        var applyCount = 0;

        var rt = new KioskRuntime(() => new HttpClient()) { TestHeartbeatInterval = TimeSpan.FromMilliseconds(1) };
        rt.TestInternetApplyWorkerOnQueueDrainedAsync = () => { drains.Release(); return Task.CompletedTask; };
        rt.TestGuardInternetApplyAsync = async (_, _) =>
        {
            if (Interlocked.Increment(ref applyCount) == 1)
            {
                firstApplyEntered.Set();
                if (!firstApplyRelease.Wait(W))
                {
                    throw new TimeoutException("KRACE_R9_B2: first apply was not released");
                }
            }

            await Task.Yield();
            return """{"on":false}""";
        };
        rt.ConfigureForTests(
            new FakeKioskHubTransport { HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Open" }) },
            new NoOpQueue(),
            "http://127.0.0.1:5000",
            Guid.NewGuid(),
            "key",
            "PC-1");
        await rt.StartAsync(CancellationToken.None);

        var e1 = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
        var e2 = Guid.Parse("00000000-0000-0000-0000-0000000000b2");

        rt.TestOfferInternetCommandForTests(Cmd(e1, 1));
        Assert.True(firstApplyEntered.Wait(W), "KRACE_R9_B2: first apply did not enter");

        // Arm gate enter seam only for the second command's ShouldSkip → TryOffer.
        rt.TestInternetOfferGateForTests.TestOnGateEnterForTests = () =>
        {
            var depth = Interlocked.Increment(ref gateDepth);
            if (depth > 1)
            {
                concurrentGateEntry = true;
            }

            if (depth == 1)
            {
                workerAtGate.Set();
                if (!releaseWorkerGate.Wait(W))
                {
                    throw new TimeoutException("KRACE_R9_B2: worker gate seam was not released");
                }
            }

            Interlocked.Decrement(ref gateDepth);
        };

        rt.TestEnqueueInternetCommandForTests(Cmd(e2, 1));
        firstApplyRelease.Set();

        Assert.True(workerAtGate.Wait(W), "KRACE_R9_B2: worker did not reach dequeue gate seam");

        // While worker is inside TryOffer (dequeue path), attempt a locked offer.
        // Unlocked dequeue → offer enters the gate concurrently (depth > 1).
        // Locked dequeue → offer blocks on _internetApplyGate until the worker releases.
        var offerThread = new Thread(() =>
        {
            rt.TestOfferInternetCommandForTests(Cmd(Guid.NewGuid(), 99));
        });
        offerThread.IsBackground = true;
        offerThread.Start();
        var offerJoined = offerThread.Join(TimeSpan.FromSeconds(1));
        releaseWorkerGate.Set();
        if (!offerJoined)
        {
            offerThread.Join(W);
        }

        Assert.True(await drains.WaitAsync(W), "KRACE_R9_B2: worker did not drain");

        Assert.False(
            concurrentGateEntry,
            "KRACE_R9_B2_CONCURRENT_GATE_ENTRY: offer TryOffer interleaved with unlocked dequeue ShouldSkipDequeuedCommand");

        await rt.DisposeAsync();
    }
}
