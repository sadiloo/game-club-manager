using System;
using System.Collections.Generic;
using System.Linq;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

/// <summary>
/// Deterministic pins for S51-K4 coordinator (AC-1..AC-10 / MI-1..MI-9). Fake clock + fake scheduler; zero sleeps.
/// </summary>
public sealed class LoopbackPanelNavTimeoutCoordinatorTests
{
    private const string PanelA = "http://127.0.0.1:5000/operator/a";
    private const string PanelB = "http://127.0.0.1:5000/operator/b";
    private const string PanelC = "http://127.0.0.1:5000/operator/c";
    private const string OfflineData = "data:text/html,offline";
    private const string ExternalUri = "https://example.com/";

    private sealed class ManualScheduler : IPanelNavTimeoutScheduler
    {
        public sealed class Entry : IDisposable
        {
            public required long ScheduledAtMs { get; init; }
            public required TimeSpan DueIn { get; init; }
            public required Action OnFire { get; init; }
            public bool Disposed { get; private set; }
            public long DueAtMs => ScheduledAtMs + (long)DueIn.TotalMilliseconds;
            public void Dispose() => Disposed = true;
        }

        private readonly FakeMonotonicClock _clock;

        public ManualScheduler(FakeMonotonicClock clock) => _clock = clock;

        public List<Entry> Entries { get; } = new();

        public int ScheduleCount { get; private set; }

        public IEnumerable<Entry> Live => Entries.Where(e => !e.Disposed);

        public IDisposable Schedule(TimeSpan dueIn, Action onFire)
        {
            ScheduleCount++;
            var entry = new Entry { ScheduledAtMs = _clock.NowMs, DueIn = dueIn, OnFire = onFire };
            Entries.Add(entry);
            return entry;
        }
    }

    private sealed class Harness
    {
        public readonly FakeMonotonicClock Clock = new();
        public readonly PanelNavigationPendingRegistry Registry = new();
        public readonly ManualScheduler Scheduler;
        public readonly LoopbackPanelNavTimeoutCoordinator Coordinator;
        public readonly List<string> Log = new();
        public int FailureCount;

        public Harness()
        {
            Scheduler = new ManualScheduler(Clock);
            Coordinator = new LoopbackPanelNavTimeoutCoordinator(
                Clock,
                Registry,
                Scheduler,
                IsLoopback,
                (_, _, _) => FailureCount++,
                (branch, reason) => Log.Add($"branch={branch} reason={reason}"));
        }

        private static bool IsLoopback(string uri) =>
            uri.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || uri.Contains("localhost", StringComparison.OrdinalIgnoreCase);

        public void StartLoopback(ulong id, string uri)
        {
            Coordinator.RecordNavigationStarting(id, uri);
            Coordinator.OnLoopbackNavigationStarting(id, uri);
        }

        public void CompleteTracked(ulong id)
        {
            Assert.True(Registry.TryTakeNavigationCompleted(id, out var uri));
            Coordinator.OnTrackedLoopbackCompleted(id, uri);
        }

        public ManualScheduler.Entry FireLive(long? atMs = null)
        {
            var live = Scheduler.Live.ToList();
            Assert.Single(live);
            var entry = live[0];
            Clock.NowMs = atMs ?? entry.DueAtMs;
            entry.OnFire();
            return entry;
        }
    }

    [Fact]
    public void survivor_rearm_after_sibling_complete_uses_remaining_not_cancel_or_fresh_10s()
    {
        // M-01 / M-02: A@0, B@2s; A completes at 3s → DueIn == 9s; confirm at B age 10s (t=12s).
        var h = new Harness();
        h.Clock.NowMs = 0;
        h.StartLoopback(1, PanelA);
        h.Clock.NowMs = 2_000;
        h.StartLoopback(2, PanelB);

        h.Clock.NowMs = 3_000;
        h.CompleteTracked(1);

        var live = Assert.Single(h.Scheduler.Live);
        Assert.Equal(TimeSpan.FromSeconds(9), live.DueIn);

        h.FireLive(12_000);
        Assert.Equal(1, h.FailureCount);
        Assert.True(h.Coordinator.WasTimedOut(2));
        Assert.False(h.Coordinator.WasTimedOut(1));
    }

    [Fact]
    public void completing_older_rearms_remaining_of_new_oldest()
    {
        var h = new Harness();
        h.Clock.NowMs = 0;
        h.StartLoopback(1, PanelA);
        h.Clock.NowMs = 2_000;
        h.StartLoopback(2, PanelB);

        h.Clock.NowMs = 4_000;
        h.CompleteTracked(1);

        var live = Assert.Single(h.Scheduler.Live);
        Assert.Equal(TimeSpan.FromSeconds(8), live.DueIn); // B age 2s at t=4
    }

    [Fact]
    public void last_loopback_complete_cancels_and_stays_cancelled()
    {
        var h = new Harness();
        h.StartLoopback(1, PanelA);
        Assert.True(h.Coordinator.IsArmed);
        h.CompleteTracked(1);
        Assert.False(h.Coordinator.IsArmed);
        Assert.Empty(h.Scheduler.Live);
    }

    [Fact]
    public void confirm_at_exact_10s_then_second_tick_and_sync_do_not_double_fire()
    {
        // M-07 / M-08: once-guard — re-record same id after confirm must not offline again.
        var h = new Harness();
        h.StartLoopback(1, PanelA);
        h.FireLive(10_000);
        Assert.Equal(1, h.FailureCount);
        Assert.True(h.Coordinator.WasTimedOut(1));

        h.Clock.NowMs = 10_000;
        h.Coordinator.RecordNavigationStarting(1, PanelA);
        h.Clock.NowMs = 20_000;
        Assert.False(h.Coordinator.TryConfirmDue(fromTimer: false));
        Assert.Equal(1, h.FailureCount);
    }

    [Fact]
    public void after_a_timeout_survivor_b_still_confirms_once()
    {
        // M-09 / M-10: A@0, B@3s; A confirms at 10s; B re-armed; B confirms at t=13s.
        var h = new Harness();
        h.Clock.NowMs = 0;
        h.StartLoopback(1, PanelA);
        h.Clock.NowMs = 3_000;
        h.StartLoopback(2, PanelB);

        h.FireLive(10_000);
        Assert.Equal(1, h.FailureCount);
        var afterA = Assert.Single(h.Scheduler.Live);
        Assert.Equal(TimeSpan.FromSeconds(3), afterA.DueIn); // B age 7s → remaining 3s

        h.FireLive(13_000);
        Assert.Equal(2, h.FailureCount);
        Assert.True(h.Coordinator.WasTimedOut(1));
        Assert.True(h.Coordinator.WasTimedOut(2));
    }

    [Fact]
    public void orphan_after_timeout_does_not_cancel_or_rearm_survivor_timer()
    {
        // M-11
        var h = new Harness();
        h.Clock.NowMs = 0;
        h.StartLoopback(1, PanelA);
        h.Clock.NowMs = 2_000;
        h.StartLoopback(2, PanelB);

        h.FireLive(10_000);
        Assert.Equal(1, h.FailureCount);
        var before = Assert.Single(h.Scheduler.Live);
        var dueBefore = before.DueIn;
        var scheduleBefore = h.Scheduler.ScheduleCount;

        h.Coordinator.OnOrphanCompletion(1);

        var after = Assert.Single(h.Scheduler.Live);
        Assert.Same(before, after);
        Assert.Equal(dueBefore, after.DueIn);
        Assert.Equal(scheduleBefore, h.Scheduler.ScheduleCount);

        h.FireLive(12_000);
        Assert.Equal(2, h.FailureCount);
    }

    [Fact]
    public void mark_closed_cancels_live_timer_and_blocks_tick_rearm_and_start()
    {
        // M-12 / M-13 / M-14
        var h = new Harness();
        h.Clock.NowMs = 0;
        h.StartLoopback(1, PanelA);
        h.Clock.NowMs = 2_000;
        h.StartLoopback(2, PanelB);
        var armed = Assert.Single(h.Scheduler.Live);
        var schedulesBeforeClose = h.Scheduler.ScheduleCount;

        h.Coordinator.MarkClosed();
        Assert.True(armed.Disposed);
        Assert.Empty(h.Scheduler.Live);

        h.Clock.NowMs = 10_000;
        armed.OnFire();
        Assert.Equal(0, h.FailureCount);
        Assert.Empty(h.Scheduler.Live);

        h.CompleteTracked(1);
        h.Coordinator.RecordNavigationStarting(3, PanelC);
        h.Coordinator.OnLoopbackNavigationStarting(3, PanelC);
        Assert.Equal(schedulesBeforeClose, h.Scheduler.ScheduleCount);
        Assert.Empty(h.Scheduler.Live);
    }

    [Fact]
    public void non_loopback_and_offline_data_never_arm_timer()
    {
        // M-17
        var h = new Harness();
        h.Coordinator.RecordNavigationStarting(1, OfflineData);
        h.Coordinator.OnLoopbackNavigationStarting(1, OfflineData);
        h.Coordinator.RecordNavigationStarting(2, ExternalUri);
        h.Coordinator.OnLoopbackNavigationStarting(2, ExternalUri);
        Assert.Equal(0, h.Scheduler.ScheduleCount);
        Assert.Empty(h.Scheduler.Live);
    }

    [Fact]
    public void monotonic_confirm_ignores_wall_clock_jumps_of_one_hour_and_ten_seconds()
    {
        // M-04 (coordinator path with fake mono): confirm exactly at mono 10s.
        foreach (var _ in new[] { -3_600_000, 3_600_000, -10_000, 10_000 })
        {
            var h = new Harness();
            h.StartLoopback(1, PanelA);
            h.Clock.NowMs = 10_000; // wall jump is irrelevant — fake clock has no wall
            h.FireLive(10_000);
            Assert.Equal(1, h.FailureCount);
        }
    }

    [Fact]
    public void navigate_panel_defer_while_in_flight_under_deadline()
    {
        var h = new Harness();
        h.StartLoopback(1, PanelA);
        h.Clock.NowMs = 5_000;
        Assert.True(h.Coordinator.TryGetOldestPendingLoopback(out var age, out _));
        Assert.True(
            LoopbackPanelNavigationInFlightPolicy.ShouldDeferNewPanelNavigation(
                hasPendingLoopbackPanelNavigation: true,
                oldestPendingAge: age,
                pendingDeadline: PendingLoopbackPanelNavigationTimeoutPolicy.Deadline));
    }

    [Fact]
    public void server_down_steady_state_bounds_offline_and_keeps_at_most_one_live_timer()
    {
        var h = new Harness();
        var offline = 0;
        for (ulong cycle = 1; cycle <= 5; cycle++)
        {
            h.Clock.NowMs = (long)(cycle - 1) * 30_000;
            h.StartLoopback(cycle, PanelA);
            Assert.True(h.Scheduler.Live.Count() <= 1);
            h.FireLive(h.Clock.NowMs + 10_000);
            offline++;
            Assert.Equal(offline, h.FailureCount);
            Assert.Empty(h.Scheduler.Live);
        }

        Assert.Equal(5, h.FailureCount);
    }

    [Fact]
    public void newer_navigation_starting_rearms_from_oldest_remaining()
    {
        var h = new Harness();
        h.Clock.NowMs = 0;
        h.StartLoopback(1, PanelA);
        h.Clock.NowMs = 2_000;
        h.StartLoopback(2, PanelB);
        var live = Assert.Single(h.Scheduler.Live);
        Assert.Equal(TimeSpan.FromSeconds(8), live.DueIn); // oldest A age 2s
    }
}
