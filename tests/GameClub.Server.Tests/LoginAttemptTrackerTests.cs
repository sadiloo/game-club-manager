using GameClub.Server.Operator;

namespace GameClub.Server.Tests;

public sealed class LoginAttemptTrackerTests
{
    private static DateTimeOffset T(int minute = 0, int second = 0)
        => new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero).AddMinutes(minute).AddSeconds(second);

    [Fact]
    public void four_failures_do_not_lock()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u1";
        var now = T();
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, now.AddSeconds(i)));
        }

        var state = tracker.GetState(user, now);
        Assert.False(state.IsLocked);
        Assert.Equal(4, state.FailureCount);
    }

    [Fact]
    public void fifth_failure_locks_until_now_plus_15_minutes()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u2";
        var now = T();
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, now.AddSeconds(i));
        }

        var outcome = tracker.RegisterFailure(user, now.AddSeconds(4));
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, outcome);
        var state = tracker.GetState(user, now.AddSeconds(4));
        Assert.True(state.IsLocked);
        Assert.Equal(now.AddMinutes(LoginAttemptTracker.LockMinutes), state.LockedUntilUtc);
    }

    [Fact]
    public void locked_at_14m59s_open_at_15m00s()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u3";
        var t0 = T();
        LockAtFifth(tracker, user, t0);
        Assert.True(tracker.GetState(user, t0.AddMinutes(14).AddSeconds(59)).IsLocked);
        Assert.False(tracker.GetState(user, t0.AddMinutes(15)).IsLocked);
    }

    [Fact]
    public void expiry_resets_count_next_cycle_needs_five_again()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u4";
        var t0 = T();
        LockAtFifth(tracker, user, t0);
        var after = t0.AddMinutes(LoginAttemptTracker.LockMinutes);
        Assert.False(tracker.GetState(user, after).IsLocked);
        Assert.Equal(0, tracker.GetState(user, after).FailureCount);
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, after.AddSeconds(i)));
        }

        Assert.False(tracker.GetState(user, after.AddSeconds(3)).IsLocked);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, after.AddSeconds(4)));
    }

    [Fact]
    public void success_resets_count()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u5";
        var now = T();
        tracker.RegisterFailure(user, now);
        tracker.RegisterFailure(user, now.AddSeconds(1));
        tracker.RegisterSuccess(user);
        tracker.RegisterFailure(user, now.AddSeconds(2));
        Assert.Equal(1, tracker.GetState(user, now.AddSeconds(2)).FailureCount);
        Assert.False(tracker.GetState(user, now.AddSeconds(2)).IsLocked);
    }

    [Fact]
    public void failures_while_locked_do_not_extend_lock()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u6";
        var t0 = T();
        LockAtFifth(tracker, user, t0);
        var lockedUntil = tracker.GetState(user, t0).LockedUntilUtc;
        Assert.Equal(LoginAttemptTracker.FailureResult.IgnoredWhileLocked, tracker.RegisterFailure(user, t0.AddMinutes(5)));
        Assert.Equal(lockedUntil, tracker.GetState(user, t0.AddMinutes(5)).LockedUntilUtc);
    }

    [Fact]
    public void three_failures_then_one_15_minutes_later_does_not_lock()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u7";
        var t0 = T();
        tracker.RegisterFailure(user, t0);
        tracker.RegisterFailure(user, t0.AddSeconds(1));
        tracker.RegisterFailure(user, t0.AddSeconds(2));
        var later = t0.AddMinutes(15);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, later));
        Assert.False(tracker.GetState(user, later).IsLocked);
        Assert.Equal(1, tracker.GetState(user, later).FailureCount);
    }

    [Fact]
    public void failure_at_exactly_5_minutes_restarts_count_at_one()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u8";
        var t0 = T();
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, t0.AddSeconds(i));
        }

        var gap = t0.Add(LoginAttemptTracker.FailureWindow);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, gap));
        Assert.Equal(1, tracker.GetState(user, gap).FailureCount);
        Assert.False(tracker.GetState(user, gap).IsLocked);
    }

    [Fact]
    public void failure_at_4m59s_continues_the_count()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u9";
        var t0 = T();
        var tLast = t0;
        for (var i = 0; i < 4; i++)
        {
            tLast = t0.AddSeconds(i);
            tracker.RegisterFailure(user, tLast);
        }

        var next = tLast.Add(LoginAttemptTracker.FailureWindow - TimeSpan.FromSeconds(1));
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, next));
        Assert.True(tracker.GetState(user, next).IsLocked);
    }

    [Fact]
    public void five_failures_spaced_inside_the_window_lock()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u10";
        var t0 = T();
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, t0.AddMinutes(i));
        }

        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, t0.AddMinutes(4)));
        Assert.True(tracker.GetState(user, t0.AddMinutes(4)).IsLocked);
    }

    [Fact]
    public void after_5_minute_gap_count_restarts_at_one_and_four_more_inside_window_lock()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u11";
        var t0 = T();
        tracker.RegisterFailure(user, t0);
        var t1 = t0.Add(LoginAttemptTracker.FailureWindow);
        Assert.Equal(1, tracker.GetState(user, t1).FailureCount);
        for (var i = 0; i < 3; i++)
        {
            tracker.RegisterFailure(user, t1.AddSeconds(i + 1));
        }

        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, t1.AddSeconds(4)));
        Assert.True(tracker.GetState(user, t1.AddSeconds(4)).IsLocked);
    }

    [Fact]
    public void cap_evicts_oldest_non_locked_first_by_last_failure()
    {
        var tracker = new LoginAttemptTracker();
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
        {
            tracker.RegisterFailure($"cap-old-{i}", start.AddMilliseconds(i));
        }

        var oldestKey = "cap-old-0";
        Assert.True(tracker.GetState(oldestKey, start.AddHours(1)).FailureCount > 0);
        var outcome = tracker.RegisterFailure("cap-new-evict", start.AddHours(1));
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        Assert.Equal(0, tracker.GetState(oldestKey, start.AddHours(1)).FailureCount);
        Assert.Equal(1, tracker.GetState("cap-new-evict", start.AddHours(1)).FailureCount);
    }

    [Fact]
    public void cap_never_evicts_an_active_lock_when_full()
    {
        var tracker = new LoginAttemptTracker();
        var start = T();
        var lockedKey = "cap-locked-victim";
        for (var i = 0; i < LoginAttemptTracker.MaxEntries - 1; i++)
        {
            tracker.RegisterFailure($"cap-mix-{i}", start.AddMilliseconds(i));
        }

        LockAtFifth(tracker, lockedKey, start.AddMinutes(1));
        Assert.True(tracker.GetState(lockedKey, start.AddMinutes(2)).IsLocked);
        var outcome = tracker.RegisterFailure("cap-mix-overflow", start.AddMinutes(2));
        Assert.NotEqual(LoginAttemptTracker.FailureResult.NotTrackedCapacityFull, outcome);
        var victimState = tracker.GetState(lockedKey, start.AddMinutes(2));
        Assert.True(victimState.IsLocked);
        Assert.Equal(LoginAttemptTracker.WrongLimit, victimState.FailureCount);
        Assert.NotNull(victimState.LockedUntilUtc);
    }

    [Fact]
    public void cap_expired_lock_counts_as_non_locked_and_is_evictable()
    {
        var tracker = new LoginAttemptTracker();
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxEntries - 1; i++)
        {
            tracker.RegisterFailure($"cap-exp-{i}", start.AddMilliseconds(i));
        }

        LockAtFifth(tracker, "cap-exp-locked", start);
        var afterLock = start.AddMinutes(LoginAttemptTracker.LockMinutes + 1);
        Assert.False(tracker.GetState("cap-exp-locked", afterLock).IsLocked);
        var outcome = tracker.RegisterFailure("cap-exp-new", afterLock);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        Assert.Equal(0, tracker.GetState("cap-exp-locked", afterLock).FailureCount);
    }

    [Fact]
    public void cap_full_of_active_locks_does_not_track_new_name_and_does_not_throw()
    {
        var tracker = new LoginAttemptTracker();
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
        {
            LockAtFifth(tracker, $"cap-full-{i}", start.AddMilliseconds(i));
        }

        var outcome = tracker.RegisterFailure("cap-full-overflow", start.AddHours(1));
        Assert.Equal(LoginAttemptTracker.FailureResult.NotTrackedCapacityFull, outcome);
        Assert.False(tracker.GetState("cap-full-overflow", start.AddHours(1)).IsLocked);
    }

    [Fact]
    public void cap_stale_unlocked_entry_past_failure_window_is_evictable_and_next_failure_starts_at_one()
    {
        var tracker = new LoginAttemptTracker();
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
        {
            tracker.RegisterFailure($"cap-stale-{i}", start.AddMilliseconds(i));
        }

        var staleKey = "cap-stale-10";
        var staleAt = start.Add(LoginAttemptTracker.FailureWindow).AddMinutes(1);
        Assert.Equal(0, tracker.GetState(staleKey, staleAt).FailureCount);
        var outcome = tracker.RegisterFailure("cap-stale-new", staleAt);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        var restarted = tracker.RegisterFailure(staleKey, staleAt.AddSeconds(1));
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, restarted);
        Assert.Equal(1, tracker.GetState(staleKey, staleAt.AddSeconds(1)).FailureCount);
    }

    [Fact]
    public void tracker_has_its_own_constants_and_no_kiosk_types()
    {
        Assert.Equal(5, LoginAttemptTracker.WrongLimit);
        Assert.Equal(15, LoginAttemptTracker.LockMinutes);
        Assert.Equal(TimeSpan.FromMinutes(5), LoginAttemptTracker.FailureWindow);
        Assert.Equal(10_000, LoginAttemptTracker.MaxEntries);
        Assert.Equal("GameClub.Server.Operator", typeof(LoginAttemptTracker).Namespace);
        Assert.DoesNotContain("Kiosk", typeof(LoginAttemptTracker).FullName!, StringComparison.Ordinal);
    }

    [Fact]
    public void key_is_ordinal_exact_string_no_case_or_whitespace_folding()
    {
        var tracker = new LoginAttemptTracker();
        var now = T();
        LockAtFifth(tracker, "Manager", now);
        Assert.True(tracker.GetState("Manager", now).IsLocked);
        Assert.False(tracker.GetState("manager", now).IsLocked);
        LockAtFifth(tracker, " manager", now.AddMinutes(1));
        Assert.True(tracker.GetState(" manager", now.AddMinutes(1)).IsLocked);
        Assert.False(tracker.GetState("manager", now.AddMinutes(1)).IsLocked);
    }

    [Fact]
    public void concurrent_failures_report_exactly_one_lock_transition()
    {
        var tracker = new LoginAttemptTracker();
        var user = "u-conc";
        var now = T();
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, now.AddMicroseconds(i));
        }

        var results = new LoginAttemptTracker.FailureResult[32];
        Parallel.For(0, results.Length, i => results[i] = tracker.RegisterFailure(user, now.AddSeconds(1).AddMicroseconds(i)));
        Assert.Equal(1, results.Count(r => r == LoginAttemptTracker.FailureResult.NewlyLocked));
        Assert.True(tracker.GetState(user, now.AddSeconds(2)).IsLocked);
    }

    [Fact]
    public void usernames_are_independent()
    {
        var tracker = new LoginAttemptTracker();
        var now = T();
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure("user-a", now.AddSeconds(i));
            tracker.RegisterFailure("user-b", now.AddSeconds(i));
        }

        Assert.False(tracker.GetState("user-a", now).IsLocked);
        Assert.False(tracker.GetState("user-b", now).IsLocked);
        Assert.Equal(4, tracker.GetState("user-a", now).FailureCount);
        Assert.Equal(4, tracker.GetState("user-b", now).FailureCount);
    }

    [Fact]
    public void two_usernames_lock_independently()
    {
        var tracker = new LoginAttemptTracker();
        var now = T();
        LockAtFifth(tracker, "lock-a", now);
        Assert.True(tracker.GetState("lock-a", now).IsLocked);
        Assert.False(tracker.GetState("lock-b", now).IsLocked);
        LockAtFifth(tracker, "lock-b", now.AddMinutes(1));
        Assert.True(tracker.GetState("lock-b", now.AddMinutes(1)).IsLocked);
    }

    private static void LockAtFifth(LoginAttemptTracker tracker, string user, DateTimeOffset t0)
    {
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, t0.AddSeconds(i));
        }

        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, t0.AddSeconds(4)));
    }
}