using System.Reflection;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests;

public sealed class KioskMonotonicAckNoResponseTests
{
    private static readonly string ConnNoResponse = KioskStatusMessages.DisplayText(KioskStatusMessages.Keys.ConnNoResponse);

    [Fact(Timeout = 15_000)]
    public async Task wall_clock_jump_does_not_create_or_hide_no_response()
    {
        var transport = new FakeKioskHubTransport
        {
            HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
            {
                SessionStatus = "Open",
                Display = new KioskDisplayDto { EstimatedRemainingSeconds = 600 },
            }),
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
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://x", Guid.NewGuid(), "k", "PC-MONO");
        await runtime.StartAsync(default);
        await runtime.WaitForTransportConnectedAsync(TimeSpan.FromSeconds(5), default);
        runtime.BindSession(Guid.NewGuid());
        await WaitUntil(() => runtime.LastSuccessfulHeartbeatAckUtc is not null, 3000);

        // Monotonic age 3 s, but wall ack stamped 1 h ago — wall-based mutant would show NoResponse.
        SetMonotonicAckAgeMs(runtime, ageMs: 3_000);
        SetLastAckUtc(runtime, DateTime.UtcNow.AddHours(-1));
        var young = Resolve(runtime);
        Assert.DoesNotContain(ConnNoResponse, young, StringComparison.Ordinal);

        // Monotonic age 13 s, wall ack stamped "now" — wall-based mutant would hide NoResponse.
        SetMonotonicAckAgeMs(runtime, ageMs: 13_000);
        SetLastAckUtc(runtime, DateTime.UtcNow);
        var stale = Resolve(runtime);
        Assert.Contains(ConnNoResponse, stale, StringComparison.Ordinal);

        await runtime.StopAsync();
        await runtime.DisposeAsync();
    }

    private static string Resolve(KioskRuntime runtime)
        => KioskStationStatus.Resolve(
            "PC-MONO",
            KioskTransportPhase.Connected,
            hubTransportConnected: true,
            signalRAutoReconnecting: false,
            pairingJustFailed: false,
            hasOpenSession: true,
            consecutiveHeartbeatFailures: 0,
            ageSinceLastSuccessfulAck: runtime.AgeSinceLastSuccessfulHeartbeatAck,
            estimatedRemainingSeconds: 600L,
            lastErrorDetail: null);

    private static void SetMonotonicAckAgeMs(KioskRuntime runtime, long ageMs)
    {
        var mono = typeof(KioskRuntime).GetField("_monotonic", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(runtime)!;
        var elapsed = (long)mono.GetType().GetProperty("ElapsedMilliseconds")!.GetValue(mono)!;
        typeof(KioskRuntime).GetField("_lastSuccessfulHeartbeatAckMonotonicMs", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, elapsed - ageMs);
    }

    private static void SetLastAckUtc(KioskRuntime runtime, DateTime utc)
    {
        typeof(KioskRuntime).GetProperty(nameof(KioskRuntime.LastSuccessfulHeartbeatAckUtc))!
            .SetValue(runtime, utc);
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline && !condition())
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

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
}
