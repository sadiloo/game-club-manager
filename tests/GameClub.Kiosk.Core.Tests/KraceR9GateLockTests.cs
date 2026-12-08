using System.Threading;
using GameClub.Kiosk.Core.Internet;
using GameClub.Kiosk.Core.Protocol;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// r9 B2: every TryOffer (offer path and dequeue ShouldSkip) is serialised under the gate's
/// internal lock. Deterministic hold via observation-only ManualResetEventSlim fields
/// (null by default); a second TryOffer must block until release.
/// </summary>
public sealed class KraceR9GateLockTests
{
    private static SignedInternetCommand Cmd(Guid e, long v) => new()
    {
        Payload = new InternetCommandPayload
        {
            StationId = "PC-1",
            Epoch = e,
            Version = v,
            On = false,
            IssuedAtUtc = new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc).AddMinutes(v),
        },
        SignatureBase64 = "dGVzdA==",
    };

    [Fact]
    public void dequeue_should_skip_runs_under_internet_apply_gate()
    {
        Console.WriteLine("KRACE_R9_B2_MARKER_BODY_RAN");
        var gate = new InternetOfferMonotonicGate();
        var hold = new ManualResetEventSlim(false);
        var release = new ManualResetEventSlim(false);
        gate.TestHoldGateEnterForTests = hold;
        gate.TestReleaseGateEnterForTests = release;

        // First admission (mirrors dequeue ShouldSkip → TryOffer).
        var first = new Thread(() => gate.ShouldSkipDequeuedCommand(Cmd(Guid.NewGuid(), 1), "PC-1", out _, out _));
        first.IsBackground = true;
        first.Start();
        Assert.True(hold.Wait(TimeSpan.FromSeconds(5)), "KRACE_R9_B2: first ShouldSkip/TryOffer did not reach hold");

        // Concurrent offer TryOffer must block while the first holds the gate lock.
        var offer = new Thread(() => gate.TryOffer(Cmd(Guid.NewGuid(), 99), "PC-1"));
        offer.IsBackground = true;
        offer.Start();
        var offerJoinedBeforeRelease = offer.Join(TimeSpan.FromMilliseconds(500));
        Console.WriteLine($"KRACE_R9_B2_OFFER_JOINED_BEFORE_RELEASE={offerJoinedBeforeRelease}");

        release.Set();
        Assert.True(first.Join(TimeSpan.FromSeconds(5)), "KRACE_R9_B2: first thread did not finish");
        Assert.True(offer.Join(TimeSpan.FromSeconds(5)), "KRACE_R9_B2: offer thread did not finish");

        Assert.False(
            offerJoinedBeforeRelease,
            "KRACE_R9_B2_CONCURRENT_GATE_ENTRY: offer TryOffer interleaved with unlocked dequeue ShouldSkipDequeuedCommand");
    }
}
