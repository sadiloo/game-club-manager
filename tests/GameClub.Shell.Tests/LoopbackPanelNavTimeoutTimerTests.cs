using System;
using System.Collections.Generic;
using System.Linq;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

/// <summary>
/// Pins for the loopback panel-nav deadline timer (CI 1131: DispatcherTimer ticked at 9.985 s, the tick found the
/// navigation "not due" and the deadline was dropped). Virtual clock + manual one-shot scheduler; no real time.
/// The confirm step mirrors LoopbackPanelNavTimeoutCoordinator.TryConfirmDue with the real registry and policy.
/// </summary>
public sealed class LoopbackPanelNavTimeoutTimerTests
{
    private const long T0Ms = 0;
    private const ulong NavId = 2;
    private const string PanelUri = "http://127.0.0.1:5000/operator/";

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

        public IEnumerable<Entry> Live => Entries.Where(e => !e.Disposed);

        public IDisposable Schedule(TimeSpan dueIn, Action onFire)
        {
            var entry = new Entry { ScheduledAtMs = _clock.NowMs, DueIn = dueIn, OnFire = onFire };
            Entries.Add(entry);
            return entry;
        }
    }

    private sealed class Harness
    {
        public readonly FakeMonotonicClock Clock = new() { NowMs = T0Ms };
        public readonly PanelNavigationPendingRegistry Registry = new();
        public readonly HashSet<ulong> TimedOutIds = new();
        public readonly List<string> Log = new();
        public readonly ManualScheduler Scheduler;
        public readonly LoopbackPanelNavTimeoutTimer Timer;
        public bool Closed;
        public bool CycleConsumed;
        public long? OfflineShownAtMs;

        public Harness()
        {
            Scheduler = new ManualScheduler(Clock);
            Timer = new LoopbackPanelNavTimeoutTimer(
                Scheduler,
                () => Clock.NowMs,
                () => Closed,
                id => CycleConsumed || TimedOutIds.Contains(id),
                TryConfirmTimedOut,
                (long now, out TimeSpan age, out ulong id) =>
                    Registry.TryGetOldestPendingLoopbackPanelNavigation(IsLoopback, Clock, now, out age, out id),
                (branch, reason) => Log.Add($"branch={branch} reason={reason}"));
        }

        private static bool IsLoopback(string uri) => uri.Contains("127.0.0.1", StringComparison.Ordinal);

        private bool TryConfirmTimedOut(long now)
        {
            var deadline = PendingLoopbackPanelNavigationTimeoutPolicy.Deadline;
            if (!Registry.TryGetOldestPendingLoopbackPanelNavigation(IsLoopback, Clock, now, out var age, out var id)
                || !PendingLoopbackPanelNavigationExpiryPolicy.HasReachedDeadline(age, deadline)
                || !TimedOutIds.Add(id))
            {
                return false;
            }

            Registry.TryRemovePendingLoopbackNavigation(id);
            OfflineShownAtMs = now;
            return true;
        }

        public void StartNavigation()
        {
            Registry.RecordNavigationStarting(NavId, PanelUri, Clock.NowMs);
            CycleConsumed = false;
            Timer.Arm(NavId);
        }

        /// <summary>Fires the single live timer at <paramref name="atMs"/> (default: exactly its due time).</summary>
        public ManualScheduler.Entry Fire(long? atMs = null)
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
    public void early_tick_at_9_985s_rearms_for_remaining_time_and_shows_offline_at_10s()
    {
        var h = new Harness();
        h.StartNavigation();
        var first = Assert.Single(h.Scheduler.Live);
        Assert.Equal(PendingLoopbackPanelNavigationTimeoutPolicy.Deadline, first.DueIn);

        h.Fire(T0Ms + 9_985); // DispatcherTimer 15 ms early (CI 1131)

        Assert.Null(h.OfflineShownAtMs);
        var rearmed = Assert.Single(h.Scheduler.Live);
        Assert.NotSame(first, rearmed);
        Assert.Equal(TimeSpan.FromMilliseconds(15), rearmed.DueIn);
        Assert.Contains(h.Log, l => l.Contains("reason=not-due pendingId=2 ageSec=9.985 rearmMs=15", StringComparison.Ordinal));
        Assert.Contains(h.Log, l => l.Contains("branch=panel-nav-timeout-arm reason=id=2 deadlineSec=10 rearmMs=15", StringComparison.Ordinal));

        h.Fire();

        Assert.Equal(T0Ms + (long)PendingLoopbackPanelNavigationTimeoutPolicy.Deadline.TotalMilliseconds, h.OfflineShownAtMs);
        Assert.Contains(NavId, h.TimedOutIds);
        Assert.Empty(h.Scheduler.Live);
    }

    [Fact]
    public void on_time_tick_at_10s_shows_offline_without_rearm()
    {
        var h = new Harness();
        h.StartNavigation();

        h.Fire();

        Assert.Equal(T0Ms + (long)PendingLoopbackPanelNavigationTimeoutPolicy.Deadline.TotalMilliseconds, h.OfflineShownAtMs);
        Assert.Single(h.Scheduler.Entries);
        Assert.Empty(h.Scheduler.Live);
        Assert.DoesNotContain(h.Log, l => l.Contains("not-due", StringComparison.Ordinal));
    }

    [Fact]
    public void repeated_early_ticks_keep_rearming_until_the_deadline_is_enforced()
    {
        var h = new Harness();
        h.StartNavigation();

        h.Fire(T0Ms + 9_985);
        h.Fire(T0Ms + 9_999); // re-armed tick also early
        Assert.Null(h.OfflineShownAtMs);
        Assert.Equal(TimeSpan.FromMilliseconds(1), Assert.Single(h.Scheduler.Live).DueIn);

        h.Fire();

        Assert.Equal(T0Ms + (long)PendingLoopbackPanelNavigationTimeoutPolicy.Deadline.TotalMilliseconds, h.OfflineShownAtMs);
        Assert.Empty(h.Scheduler.Live);
    }

    [Fact]
    public void tick_after_navigation_completed_does_not_rearm()
    {
        var h = new Harness();
        h.StartNavigation();
        Assert.True(h.Registry.TryTakeNavigationCompleted(NavId, out _));

        h.Fire(T0Ms + 9_985);

        Assert.Null(h.OfflineShownAtMs);
        Assert.Empty(h.Scheduler.Live);
        Assert.Contains(h.Log, l => l.Contains("reason=no-pending", StringComparison.Ordinal));
    }

    [Fact]
    public void tick_after_close_or_consumed_cycle_does_not_rearm()
    {
        var closed = new Harness();
        closed.StartNavigation();
        closed.Closed = true;
        closed.Fire(T0Ms + 9_985);
        Assert.Empty(closed.Scheduler.Live);
        Assert.Contains(closed.Log, l => l.Contains("reason=closed", StringComparison.Ordinal));

        var consumed = new Harness();
        consumed.StartNavigation();
        consumed.CycleConsumed = true;
        consumed.Fire(T0Ms + 9_985);
        Assert.Empty(consumed.Scheduler.Live);
        Assert.Contains(consumed.Log, l => l.Contains("reason=cycleConsumed", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(9_985, 15)]
    [InlineData(10_000, 1)]
    [InlineData(12_000, 1)]
    [InlineData(0, 10_000)]
    public void remaining_until_deadline_is_never_below_one_millisecond(int ageMs, int expectedMs)
        => Assert.Equal(
            TimeSpan.FromMilliseconds(expectedMs),
            LoopbackPanelNavTimeoutTimer.RemainingUntilDeadline(
                TimeSpan.FromMilliseconds(ageMs),
                PendingLoopbackPanelNavigationTimeoutPolicy.Deadline));

    [Fact]
    public void arm_twice_cancels_first_handle_so_only_one_live()
    {
        var h = new Harness();
        h.StartNavigation();
        var first = Assert.Single(h.Scheduler.Live);
        h.Timer.Arm(NavId);
        Assert.True(first.Disposed);
        Assert.Single(h.Scheduler.Live);
    }
}
