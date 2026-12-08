using System.Net;
using System.Security.Cryptography;
using System.Text;
using GameClub.Server.Operator;

namespace GameClub.Server.Tests;

public sealed class LoginAttemptTrackerTests
{
    private static DateTimeOffset T(int minute = 0, int second = 0)
        => new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero).AddMinutes(minute).AddSeconds(second);

    [Fact]
    public void four_failures_do_not_lock()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u1";
        var now = T();
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, now));
        }

        var state = tracker.GetState(user, now);
        Assert.False(state.IsLocked);
        Assert.Equal(4, state.FailureCount);
    }

    [Fact]
    public void fifth_failure_locks_until_now_plus_15_minutes()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u2";
        var now = T();
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, now);
        }

        var fifthAt = now;
        var outcome = tracker.RegisterFailure(user, fifthAt);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, outcome);
        var state = tracker.GetState(user, fifthAt);
        Assert.True(state.IsLocked);
        Assert.Equal(fifthAt.AddMinutes(LoginAttemptTracker.LockMinutes), state.LockedUntilUtc);
    }

    [Fact]
    public void locked_at_14m59s_open_at_15m00s()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u3";
        var t0 = T();
        var fifthAt = t0;
        LockAtFifth(tracker, user, t0);
        Assert.True(tracker.GetState(user, fifthAt.AddMinutes(14).AddSeconds(59)).IsLocked);
        Assert.False(tracker.GetState(user, fifthAt.AddMinutes(15)).IsLocked);
    }

    [Fact]
    public void expiry_resets_count_next_cycle_needs_five_again()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u4";
        var t0 = T();
        var fifthAt = t0;
        LockAtFifth(tracker, user, t0);
        var after = fifthAt.AddMinutes(LoginAttemptTracker.LockMinutes);
        Assert.False(tracker.GetState(user, after).IsLocked);
        Assert.Equal(0, tracker.GetState(user, after).FailureCount);
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, after));
        }

        Assert.False(tracker.GetState(user, after).IsLocked);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, after));
    }

    [Fact]
    public void success_resets_count()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u5";
        var now = T();
        tracker.RegisterFailure(user, now);
        tracker.RegisterFailure(user, now.AddSeconds(1));
        tracker.RegisterSuccess(user, now.AddSeconds(2));
        tracker.RegisterFailure(user, now.AddSeconds(2));
        Assert.Equal(1, tracker.GetState(user, now.AddSeconds(2)).FailureCount);
        Assert.False(tracker.GetState(user, now.AddSeconds(2)).IsLocked);
    }

    [Fact]
    public void failures_while_locked_do_not_extend_lock()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u6";
        var t0 = T();
        var fifthAt = t0;
        LockAtFifth(tracker, user, t0);
        var lockedUntil = tracker.GetState(user, fifthAt).LockedUntilUtc;
        Assert.Equal(LoginAttemptTracker.FailureResult.IgnoredWhileLocked, tracker.RegisterFailure(user, fifthAt.AddMinutes(5)));
        Assert.Equal(lockedUntil, tracker.GetState(user, fifthAt.AddMinutes(5)).LockedUntilUtc);
    }

    [Fact]
    public void three_failures_then_one_15_minutes_later_does_not_lock()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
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
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u8";
        var t0 = T();
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, t0);
        }

        var tLast = t0;
        var gap = tLast.Add(LoginAttemptTracker.FailureWindow);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, gap));
        Assert.Equal(1, tracker.GetState(user, gap).FailureCount);
        Assert.False(tracker.GetState(user, gap).IsLocked);
        for (var i = 1; i <= 3; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, gap.AddSeconds(i)));
        }

        Assert.Equal(4, tracker.GetState(user, gap.AddSeconds(3)).FailureCount);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, gap.AddSeconds(4)));
        Assert.True(tracker.GetState(user, gap.AddSeconds(4)).IsLocked);
    }

    [Fact]
    public void failure_at_4m59s_continues_the_count()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u9";
        var t0 = T();
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, t0);
        }

        var tLast = t0;
        var next = tLast.Add(LoginAttemptTracker.FailureWindow - TimeSpan.FromSeconds(1));
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, next));
        Assert.True(tracker.GetState(user, next).IsLocked);
    }

    [Fact]
    public void five_failures_spaced_inside_the_window_lock()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u10";
        var t0 = T();
        var gap = TimeSpan.FromSeconds(75);
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, t0.Add(gap * i));
        }

        var fifthAt = t0.Add(gap * 4);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, fifthAt));
        Assert.True(tracker.GetState(user, fifthAt).IsLocked);
        Assert.Equal(fifthAt.AddMinutes(LoginAttemptTracker.LockMinutes), tracker.GetState(user, fifthAt).LockedUntilUtc);
    }

    [Fact]
    public void after_5_minute_gap_count_restarts_at_one_and_four_more_inside_window_lock()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u11";
        var t0 = T();
        tracker.RegisterFailure(user, t0);
        var t1 = t0.Add(LoginAttemptTracker.FailureWindow);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, t1));
        Assert.Equal(1, tracker.GetState(user, t1).FailureCount);
        for (var i = 1; i <= 3; i++)
        {
            tracker.RegisterFailure(user, t1.AddSeconds(i));
        }

        Assert.Equal(4, tracker.GetState(user, t1.AddSeconds(3)).FailureCount);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, t1.AddSeconds(4)));
        Assert.True(tracker.GetState(user, t1.AddSeconds(4)).IsLocked);
    }

    [Fact]
    public void cap_evicts_oldest_non_locked_first_by_last_failure()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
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
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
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
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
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
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
        {
            LockAtFifth(tracker, $"cap-full-{i}", start.AddMilliseconds(i));
        }

        var probeAt = start.AddMinutes(1);
        var outcome = tracker.RegisterFailure("cap-full-overflow", probeAt);
        Assert.Equal(LoginAttemptTracker.FailureResult.NotTrackedCapacityFull, outcome);
        Assert.False(tracker.GetState("cap-full-overflow", probeAt).IsLocked);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7E3")]
    public void reserve_pin_verify_slot_at_username_capacity_returns_not_trackable_capacity_full()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
        {
            LockAtFifth(tracker, $"cap-rsv-{i}", start.AddMilliseconds(i));
        }

        var probeAt = start.AddMinutes(1);
        Console.WriteLine("R7E3-MARKER body-ran reserve_at_capacity");
        var reservation = tracker.ReservePinVerifySlot("cap-rsv-new", probeAt);
        Console.WriteLine("R7E3-MARKER reservation=" + reservation);
        Assert.Equal(
            LoginAttemptTracker.VerifyReservation.NotTrackableCapacityFull,
            reservation);
    }

    [Fact]
    public void cap_stale_unlocked_entry_past_failure_window_is_evictable_and_next_failure_starts_at_one()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
        {
            tracker.RegisterFailure($"cap-stale-{i}", start.AddMilliseconds(i));
        }

        var staleKey = "cap-stale-10";
        var staleAt = start.AddMilliseconds(10).Add(LoginAttemptTracker.FailureWindow).AddMinutes(1);
        Assert.Equal(1, tracker.GetState(staleKey, staleAt).FailureCount);
        var outcome = tracker.RegisterFailure("cap-stale-new", staleAt);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        var restarted = tracker.RegisterFailure(staleKey, staleAt);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, restarted);
        Assert.Equal(1, tracker.GetState(staleKey, staleAt).FailureCount);
    }

    [Fact]
    public void tracker_has_its_own_constants_and_no_kiosk_types()
    {
        Assert.Equal(5, LoginAttemptTracker.WrongLimit);
        Assert.Equal(15, LoginAttemptTracker.LockMinutes);
        Assert.Equal(TimeSpan.FromMinutes(5), LoginAttemptTracker.FailureWindow);
        Assert.Equal(10_000, LoginAttemptTracker.MaxEntries);
        Assert.Equal(20, LoginAttemptTracker.ClientIpWrongLimit);
        Assert.Equal(15, LoginAttemptTracker.ClientIpLockMinutes);
        Assert.Equal(TimeSpan.FromMinutes(15), LoginAttemptTracker.ClientIpFailureWindow);
        Assert.Equal(LoginAttemptTracker.MaxEntries, LoginAttemptTracker.MaxClientIpEntries);
        Assert.Equal("GameClub.Server.Operator", typeof(LoginAttemptTracker).Namespace);
        Assert.DoesNotContain("Kiosk", typeof(LoginAttemptTracker).FullName!, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("PanelLoginLock", "F1GateCancel")]
    public async Task cancelled_login_decision_does_not_leave_idle_gates()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var now = T();
        var tasks = Enumerable.Range(0, 10_000).Select(i =>
        {
            var cts = new CancellationTokenSource();
            cts.Cancel();
            return Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            {
                using var _ = await tracker.EnterLoginDecisionAsync($"cancel-{i}", now, cts.Token);
            });
        });
        await Task.WhenAll(tasks);
        Assert.Equal(0, tracker.KeyGateCountForTests);
    }

    [Fact]
    [Trait("PanelLoginLock", "F1R5NormalizerParity")]
    public void failure_tracker_key_uses_login_lookup_normalization_then_sha256()
    {
        Assert.Equal(
            LoginAttemptTracker.TrackingKey("CaseDup"),
            OperatorLoginUsername.FailureTrackerKey(OperatorLoginUsername.NormalizeForLoginLookup("CaseDup")));
        Assert.Equal("CaseDup", OperatorLoginUsername.NormalizeForLoginLookup("CaseDup"));
        Assert.NotEqual(
            LoginAttemptTracker.TrackingKey("CaseDup"),
            LoginAttemptTracker.TrackingKey("CASEDUP"));
        var longName = new string('z', 70);
        Assert.Equal(64, LoginAttemptTracker.TrackingKey(longName).Length);
        Assert.NotEqual(LoginAttemptTracker.TrackingKey(longName), longName);
        Assert.NotEqual(
            LoginAttemptTracker.TrackingKey(longName),
            Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(longName.ToUpperInvariant()))));
    }

    [Fact]
    public void key_is_ordinal_exact_string_no_case_or_whitespace_folding()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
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
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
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
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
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
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var now = T();
        LockAtFifth(tracker, "lock-a", now);
        Assert.True(tracker.GetState("lock-a", now).IsLocked);
        Assert.False(tracker.GetState("lock-b", now).IsLocked);
        LockAtFifth(tracker, "lock-b", now.AddMinutes(1));
        Assert.True(tracker.GetState("lock-b", now.AddMinutes(1)).IsLocked);
    }

    [Fact]
    public void cap_eviction_tie_breaks_on_ordinal_key_when_last_failure_equal()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var at = T();
        for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
        {
            tracker.RegisterFailure($"cap-tie-{i:D5}", at);
        }

        var outcome = tracker.RegisterFailure("cap-tie-new", at);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        var evicted = Enumerable.Range(0, LoginAttemptTracker.MaxEntries)
            .Select(i => $"cap-tie-{i:D5}")
            .MinBy(n => LoginAttemptTracker.TrackingKey(n), StringComparer.Ordinal)!;
        var survivor = Enumerable.Range(0, LoginAttemptTracker.MaxEntries)
            .Select(i => $"cap-tie-{i:D5}")
            .Where(n => !string.Equals(n, evicted, StringComparison.Ordinal))
            .MinBy(n => LoginAttemptTracker.TrackingKey(n), StringComparer.Ordinal)!;
        Assert.Equal(0, tracker.GetState(evicted, at).FailureCount);
        Assert.Equal(1, tracker.GetState(survivor, at).FailureCount);
    }

    [Fact]
    public void forty_eight_wrong_spaced_76_seconds_over_one_hour_locks()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u-48";
        var t0 = T();
        var step = TimeSpan.FromSeconds(76);
        for (var i = 0; i < 48; i++)
        {
            tracker.RegisterFailure(user, t0.Add(step * i));
        }

        Assert.True(tracker.GetState(user, t0.Add(step * 47)).IsLocked);
        Assert.Equal(LoginAttemptTracker.FailureResult.IgnoredWhileLocked, tracker.RegisterFailure(user, t0.AddHours(1)));
    }

    /// <summary>Concurrency smoke only — does not kill mutant X7 (see specs/001-panel-login-lock/follow-ups.md and X7-BLOCKER.md).</summary>
    [Fact]
    [Trait("Category", "PanelLoginLockSmoke")]
    [Trait("PanelLoginLock", "X7SmokeNotKill")]
    public void register_failure_parallel_smoke_x7_not_killed()
    {
        const int waves = 32;
        const int contestants = 2;
        for (var wave = 0; wave < waves; wave++)
        {
            var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
            var user = $"x7-{wave}";
            var now = T().AddMinutes(wave % 60);
            var startGate = new Barrier(contestants);
            for (var i = 0; i < 4; i++)
            {
                Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, now.AddMicroseconds(i)));
            }

            var results = new LoginAttemptTracker.FailureResult[contestants];
            var threads = new Thread[contestants];
            for (var t = 0; t < contestants; t++)
            {
                var index = t;
                threads[t] = new Thread(() =>
                {
                    startGate.SignalAndWait();
                    results[index] = tracker.RegisterFailure(user, now.AddSeconds(1));
                });
                threads[t].Start();
            }

            foreach (var thread in threads)
            {
                thread.Join();
            }
            var probeAt = now.AddSeconds(2);
            var state = tracker.GetState(user, probeAt);
            Assert.Equal(5, state.FailureCount);
            Assert.True(state.IsLocked);
            Assert.Equal(1, results.Count(r => r == LoginAttemptTracker.FailureResult.NewlyLocked));
            Assert.Equal(0, results.Count(r => r == LoginAttemptTracker.FailureResult.Counted));
            Assert.Equal(1, results.Count(r => r == LoginAttemptTracker.FailureResult.IgnoredWhileLocked));
        }
    }

    [Fact]
    public async Task key_gates_are_bounded_and_long_names_use_hashed_tracking_key()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var now = T();
        const string evictedKey = "gate-000000";
        var longName = new string('z', 65);
        Assert.False(tracker.HasGateForKey(longName));
        using (await tracker.EnterLoginDecisionAsync(longName, now))
        {
            tracker.RegisterFailure(longName, now);
        }

        Assert.True(tracker.HasGateForKey(longName));
        Assert.Equal(1, tracker.GetState(longName, now).FailureCount);

        for (var i = 0; i < LoginAttemptTracker.MaxEntries + 500; i++)
        {
            var name = $"gate-{i:D6}";
            using (await tracker.EnterLoginDecisionAsync(name, now.AddMilliseconds(i)))
            {
                tracker.RegisterFailure(name, now.AddMilliseconds(i));
            }
        }

        Assert.False(tracker.HasGateForKey(evictedKey));
        Assert.Equal(0, tracker.GetState(evictedKey, now.AddHours(1)).FailureCount);
        Assert.InRange(tracker.KeyGateCountForTests, 1, LoginAttemptTracker.MaxEntries);
        Assert.True(tracker.HasGateForKey($"gate-{(LoginAttemptTracker.MaxEntries + 499):D6}"));
    }

    [Fact]
    public void wrong_pin_at_exactly_locked_until_expires_and_counts_not_ignored()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var user = "u-x12";
        var t0 = T();
        LockAtFifth(tracker, user, t0);
        var lockedUntil = tracker.GetState(user, t0).LockedUntilUtc!.Value;
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterFailure(user, lockedUntil));
        Assert.False(tracker.GetState(user, lockedUntil).IsLocked);
        Assert.Equal(1, tracker.GetState(user, lockedUntil).FailureCount);
    }

    [Fact]
    public void client_ip_cap_never_evicts_an_active_lock_when_full()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        var lockedIp = IPAddress.Parse("198.18.250.1");
        for (var i = 0; i < LoginAttemptTracker.MaxClientIpEntries - 1; i++)
        {
            var ip = IPAddress.Parse($"198.18.{i / 256}.{i % 256}");
            tracker.RegisterClientIpFailure(ip, start.AddMilliseconds(i));
        }

        for (var j = 0; j < LoginAttemptTracker.ClientIpWrongLimit - 1; j++)
        {
            tracker.RegisterClientIpFailure(lockedIp, start.AddMilliseconds(10_000 + j));
        }

        Assert.Equal(
            LoginAttemptTracker.FailureResult.NewlyLocked,
            tracker.RegisterClientIpFailure(lockedIp, start.AddMilliseconds(20_000)));
        var newcomer = IPAddress.Parse("198.19.0.0");
        var outcome = tracker.RegisterClientIpFailure(newcomer, start.AddMilliseconds(30_000));
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        Assert.True(tracker.GetClientIpState(lockedIp, start.AddMilliseconds(30_000)).IsLocked);
    }

    [Fact]
    public void client_ip_map_bounded_at_max_entries()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxClientIpEntries; i++)
        {
            var ip = System.Net.IPAddress.Parse($"198.18.{i / 256}.{i % 256}");
            tracker.RegisterClientIpFailure(ip, start.AddMilliseconds(i));
        }

        var oldestIp = System.Net.IPAddress.Parse("198.18.0.0");
        Assert.True(tracker.GetClientIpState(oldestIp, start.AddHours(1)).FailureCount > 0);
        var newcomer = System.Net.IPAddress.Parse("198.19.0.0");
        var outcome = tracker.RegisterClientIpFailure(newcomer, start.AddHours(1));
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        Assert.Equal(0, tracker.GetClientIpState(oldestIp, start.AddHours(1)).FailureCount);
        Assert.Equal(1, tracker.GetClientIpState(newcomer, start.AddHours(1)).FailureCount);
        Assert.InRange(tracker.ClientIpEntryCountForTests, 1, LoginAttemptTracker.MaxClientIpEntries);
    }

    [Fact]
    public void client_ip_cap_full_of_active_locks_returns_not_tracked_capacity_full_and_keeps_oldest_lock()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        for (var i = 0; i < LoginAttemptTracker.MaxClientIpEntries; i++)
        {
            var ip = IPAddress.Parse($"198.18.{i / 256}.{i % 256}");
            for (var k = 0; k < LoginAttemptTracker.ClientIpWrongLimit; k++)
            {
                tracker.RegisterClientIpFailure(ip, start.AddMilliseconds(i));
            }
        }

        var probeAt = start.AddMinutes(1);
        var oldestLocked = IPAddress.Parse("198.18.0.0");
        Assert.True(tracker.GetClientIpState(oldestLocked, probeAt).IsLocked);

        var outcome = tracker.RegisterClientIpFailure(IPAddress.Parse("198.19.0.0"), probeAt);
        Assert.Equal(LoginAttemptTracker.FailureResult.NotTrackedCapacityFull, outcome);
        Assert.True(tracker.GetClientIpState(oldestLocked, probeAt).IsLocked);
        Assert.Equal(LoginAttemptTracker.MaxClientIpEntries, tracker.ClientIpEntryCountForTests);
    }

    [Fact]
    public void client_ip_eviction_preserves_oldest_active_lock_and_evicts_oldest_non_locked_entry()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        var oldestLocked = IPAddress.Parse("198.18.0.0");
        for (var k = 0; k < LoginAttemptTracker.ClientIpWrongLimit; k++)
        {
            tracker.RegisterClientIpFailure(oldestLocked, start);
        }

        for (var i = 1; i < LoginAttemptTracker.MaxClientIpEntries; i++)
        {
            var ip = IPAddress.Parse($"198.18.{i / 256}.{i % 256}");
            tracker.RegisterClientIpFailure(ip, start.AddMilliseconds(i));
        }

        var probeAt = start.AddMinutes(1);
        var oldestNonLocked = IPAddress.Parse("198.18.0.1");
        Assert.True(tracker.GetClientIpState(oldestLocked, probeAt).IsLocked);
        Assert.Equal(1, tracker.GetClientIpState(oldestNonLocked, probeAt).FailureCount);

        var newcomer = IPAddress.Parse("198.19.0.1");
        var outcome = tracker.RegisterClientIpFailure(newcomer, probeAt);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        Assert.True(tracker.GetClientIpState(oldestLocked, probeAt).IsLocked);
        Assert.Equal(0, tracker.GetClientIpState(oldestNonLocked, probeAt).FailureCount);
        Assert.Equal(1, tracker.GetClientIpState(newcomer, probeAt).FailureCount);
        Assert.Equal(LoginAttemptTracker.MaxClientIpEntries, tracker.ClientIpEntryCountForTests);
    }

    [Fact]
    public void no_public_test_seams_on_tracker_or_ip_policy()
    {
        var resetMethod = typeof(PanelLoginClientIpPolicyState).GetMethod(
            "ResetForTests",
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        Assert.Null(resetMethod);

        var parameterlessCtor = typeof(LoginAttemptTracker).GetConstructor(Type.EmptyTypes);
        Assert.Null(parameterlessCtor);
    }

    [Fact]
    public void short_username_tracking_key_is_sha256_hex_of_raw_name()
    {
        var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("CaseDup")));
        Assert.Equal(expected, LoginAttemptTracker.TrackingKey("CaseDup"));
    }

    [Fact]
    public void sixty_four_hex_username_equal_to_another_tracking_key_does_not_collide()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var now = T();
        var otherKeyAsUsername = LoginAttemptTracker.TrackingKey("other");
        Assert.Equal(64, otherKeyAsUsername.Length);
        LockAtFifth(tracker, otherKeyAsUsername, now);

        Assert.True(tracker.GetState(otherKeyAsUsername, now).IsLocked);
        Assert.False(tracker.GetState("other", now).IsLocked);
        Assert.Equal(0, tracker.GetState("other", now).FailureCount);
    }

    [Fact]
    public async Task username_eviction_never_evicts_entry_whose_gate_is_held()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        var heldUser = "held-oldest";
        tracker.RegisterFailure(heldUser, start);
        for (var i = 1; i < LoginAttemptTracker.MaxEntries; i++)
        {
            tracker.RegisterFailure($"evict-u-{i}", start.AddMilliseconds(i));
        }

        var probeAt = start.AddMinutes(1);
        using (await tracker.EnterLoginDecisionAsync(heldUser, probeAt))
        {
            var outcome = tracker.RegisterFailure("evict-newcomer", probeAt);
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
            Assert.Equal(1, tracker.GetState(heldUser, probeAt).FailureCount);
            Assert.Equal(0, tracker.GetState("evict-u-1", probeAt).FailureCount);
            Assert.Equal(1, tracker.GetState("evict-newcomer", probeAt).FailureCount);
        }
    }

    [Fact]
    public async Task client_ip_clear_list_and_policy_change_race_with_failures_bounded()
    {
        var policy = new PanelLoginClientIpPolicyState();
        var tracker = new LoginAttemptTracker(policy);
        var now = T();
        var ips = Enumerable.Range(0, 64).Select(i => IPAddress.Parse($"198.51.100.{i}")).ToArray();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var writers = Enumerable.Range(0, 4).Select(w => Task.Run(() =>
        {
            var n = 0;
            while (!cts.IsCancellationRequested)
            {
                tracker.RegisterClientIpFailure(ips[(n++ + w) % ips.Length], now);
            }
        })).ToArray();
        var admin = Task.Run(() =>
        {
            var n = 0;
            while (!cts.IsCancellationRequested)
            {
                tracker.ClearClientIp(ips[n++ % ips.Length], now);
                _ = tracker.ListLockedClientIps(now);
                policy.Apply(new PanelLoginClientIpThresholds(1 + n % 30, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15)));
            }
        });
        await Task.WhenAll(writers.Append(admin));
        foreach (var ip in ips)
        {
            tracker.ClearClientIp(ip, now);
            Assert.False(tracker.GetClientIpState(ip, now).IsLocked);
        }

        Assert.Empty(tracker.ListLockedClientIps(now));
        Assert.True(tracker.ClientIpEntryCountForTests <= LoginAttemptTracker.MaxClientIpEntries);
    }

    [Fact]
    public void lock_policy_rounds_up_minutes_formats_persian_digits_and_picks_max_lock()
    {
        var t0 = T();
        Assert.Equal(1, PanelLoginLockPolicy.RemainingLockMinutes(t0, t0.AddSeconds(1)));
        Assert.Equal(1, PanelLoginLockPolicy.RemainingLockMinutes(t0, t0.AddSeconds(60)));
        Assert.Equal(2, PanelLoginLockPolicy.RemainingLockMinutes(t0, t0.AddSeconds(61)));
        Assert.Equal(15, PanelLoginLockPolicy.RemainingLockMinutes(t0, t0.AddMinutes(15)));
        Assert.Equal(1, PanelLoginLockPolicy.RemainingLockMinutes(t0, t0));

        Assert.Equal(
            "ورود موقتاً امکان‌پذیر نیست. لطفاً ۱ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.",
            PanelLoginLockPolicy.FormatLockMessage(t0, t0.AddSeconds(1)));
        Assert.Equal(
            "ورود موقتاً امکان‌پذیر نیست. لطفاً ۱ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.",
            PanelLoginLockPolicy.FormatLockMessage(t0, t0.AddSeconds(60)));
        Assert.Equal(
            "ورود موقتاً امکان‌پذیر نیست. لطفاً ۲ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.",
            PanelLoginLockPolicy.FormatLockMessage(t0, t0.AddSeconds(61)));

        var shortUntil = t0.AddMinutes(5);
        var longUntil = t0.AddMinutes(45);
        Assert.Equal(longUntil, PanelLoginLockPolicy.MaxActiveLockUntil(shortUntil, longUntil));
        Assert.Equal(longUntil, PanelLoginLockPolicy.MaxActiveLockUntil(longUntil, shortUntil));
        Assert.Equal(shortUntil, PanelLoginLockPolicy.MaxActiveLockUntil(shortUntil, null));
        Assert.Equal(longUntil, PanelLoginLockPolicy.MaxActiveLockUntil(null, longUntil));
        Assert.Null(PanelLoginLockPolicy.MaxActiveLockUntil(null, null));
    }

    private static void LockAtFifth(LoginAttemptTracker tracker, string user, DateTimeOffset t0)
    {
        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(user, t0);
        }

        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, tracker.RegisterFailure(user, t0));
    }

    [Fact]
    [Trait("PanelLoginLock", "R7O3")]
    public void ipv4_mapped_ipv6_shares_client_ip_entry_with_plain_ipv4()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var t0 = T();
        var v4 = IPAddress.Parse("203.0.113.40");
        var mapped = IPAddress.Parse("::ffff:203.0.113.40");
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(mapped, t0));
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(v4, t0.AddSeconds(1)));
        Console.WriteLine("R7O3-MARKER shared_fc=" + tracker.GetClientIpState(v4, t0.AddSeconds(1)).FailureCount);
        Assert.Equal(2, tracker.GetClientIpState(v4, t0.AddSeconds(1)).FailureCount);
        Assert.Equal(2, tracker.GetClientIpState(mapped, t0.AddSeconds(1)).FailureCount);
        Assert.Equal(1, tracker.ClientIpEntryCountForTests);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7O3")]
    public void normalize_client_ip_maps_ipv4_mapped_and_keeps_plain_ipv6()
    {
        Assert.Equal("203.0.113.41", LoginAttemptTracker.NormalizeClientIp(IPAddress.Parse("::ffff:203.0.113.41")));
        Assert.Equal("203.0.113.41", LoginAttemptTracker.NormalizeClientIp(IPAddress.Parse("203.0.113.41")));
        var plainV6 = IPAddress.Parse("2001:db8::1");
        Assert.Equal(plainV6.ToString(), LoginAttemptTracker.NormalizeClientIp(plainV6));
        Console.WriteLine("R7O3-MARKER normalize ok");
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N4N5")]
    public void tracker_has_no_public_max_trackable_username_length_or_register_client_ip_success()
    {
        var type = typeof(LoginAttemptTracker);
        var maxLen = type.GetMember("MaxTrackableUsernameLength");
        var registerSuccess = type.GetMember("RegisterClientIpSuccess");
        Console.WriteLine("R7N4N5-MARKER MaxTrackableUsernameLength_count=" + maxLen.Length + " RegisterClientIpSuccess_count=" + registerSuccess.Length);
        Assert.Empty(maxLen);
        Assert.Empty(registerSuccess);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N6")]
    public void client_ip_eviction_equal_last_failure_evicts_ordinal_smallest_unlocked_key()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var start = T();
        var lockedIp = IPAddress.Parse("198.18.255.255");
        for (var k = 0; k < LoginAttemptTracker.ClientIpWrongLimit; k++)
        {
            tracker.RegisterClientIpFailure(lockedIp, start);
        }

        Assert.True(tracker.GetClientIpState(lockedIp, start).IsLocked);

        for (var i = 0; i < LoginAttemptTracker.MaxClientIpEntries - 1; i++)
        {
            var ip = IPAddress.Parse($"198.18.{i / 256}.{i % 256}");
            tracker.RegisterClientIpFailure(ip, start);
        }

        Assert.Equal(LoginAttemptTracker.MaxClientIpEntries, tracker.ClientIpEntryCountForTests);
        var newcomer = IPAddress.Parse("198.19.0.1");
        var outcome = tracker.RegisterClientIpFailure(newcomer, start.AddMilliseconds(1));
        var smallest = IPAddress.Parse("198.18.0.0");
        Console.WriteLine("R7N6-MARKER m28b outcome=" + outcome + " smallest_fc=" + tracker.GetClientIpState(smallest, start.AddMilliseconds(1)).FailureCount);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        Assert.Equal(0, tracker.GetClientIpState(smallest, start.AddMilliseconds(1)).FailureCount);
        Assert.True(tracker.GetClientIpState(lockedIp, start.AddMilliseconds(1)).IsLocked);
        Assert.Equal(1, tracker.GetClientIpState(newcomer, start.AddMilliseconds(1)).FailureCount);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public void client_ip_sliding_19_at_t0_plus_one_at_14m59s_locks()
    {
        // 1 at T0 + 18 at T0+14:58 + 1 at T0+14:59 => 20 still inside the sliding window => lock.
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var ip = IPAddress.Parse("198.51.100.10");
        var t0 = T();
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(ip, t0));
        for (var i = 0; i < LoginAttemptTracker.ClientIpWrongLimit - 2; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(ip, t0.AddMinutes(14).AddSeconds(58)));
        }

        var twentieth = t0.AddMinutes(14).AddSeconds(59);
        var outcome = tracker.RegisterClientIpFailure(ip, twentieth);
        Console.WriteLine("R7N7-MARKER unit_14m59 outcome=" + outcome);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, outcome);
        Assert.True(tracker.GetClientIpState(ip, twentieth).IsLocked);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public void client_ip_sliding_19_at_t0_plus_one_at_exactly_15m00_does_not_lock()
    {
        // 1 at T0 + 18 at T0+14:58 + 1 at T0+15:00 => T0 ages out under sliding (count=19) => not locked.
        // Gap rule would keep counting and lock on the 20th — must RED on 9b4239a.
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var ip = IPAddress.Parse("198.51.100.11");
        var t0 = T();
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(ip, t0));
        for (var i = 0; i < LoginAttemptTracker.ClientIpWrongLimit - 2; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(ip, t0.AddMinutes(14).AddSeconds(58)));
        }

        var twentieth = t0.Add(LoginAttemptTracker.ClientIpFailureWindow);
        var outcome = tracker.RegisterClientIpFailure(ip, twentieth);
        Console.WriteLine("R7N7-MARKER unit_15m00 outcome=" + outcome + " count=" + tracker.GetClientIpState(ip, twentieth).FailureCount);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        Assert.False(tracker.GetClientIpState(ip, twentieth).IsLocked);
        Assert.Equal(LoginAttemptTracker.ClientIpWrongLimit - 1, tracker.GetClientIpState(ip, twentieth).FailureCount);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public void client_ip_sliding_20_failures_spaced_10_minutes_never_locks()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var ip = IPAddress.Parse("198.51.100.12");
        var t0 = T();
        LoginAttemptTracker.FailureResult last = LoginAttemptTracker.FailureResult.Counted;
        for (var i = 0; i < LoginAttemptTracker.ClientIpWrongLimit; i++)
        {
            last = tracker.RegisterClientIpFailure(ip, t0.AddMinutes(10 * i));
            Console.WriteLine("R7N7-MARKER spaced10 i=" + i + " outcome=" + last);
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, last);
        }

        Assert.False(tracker.GetClientIpState(ip, t0.AddMinutes(10 * 19)).IsLocked);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public void client_ip_sliding_20_failures_spaced_14_minutes_never_locks()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var ip = IPAddress.Parse("198.51.100.13");
        var t0 = T();
        for (var i = 0; i < LoginAttemptTracker.ClientIpWrongLimit; i++)
        {
            var outcome = tracker.RegisterClientIpFailure(ip, t0.AddMinutes(14 * i));
            Console.WriteLine("R7N7-MARKER spaced14 i=" + i + " outcome=" + outcome);
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, outcome);
        }

        Assert.False(tracker.GetClientIpState(ip, t0.AddMinutes(14 * 19)).IsLocked);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public void client_ip_sliding_failures_age_out_one_by_one_then_lock_on_next()
    {
        // Limit 5 for a compact age-out oracle (same sliding rule as defaults).
        var policy = new PanelLoginClientIpPolicyState();
        policy.Apply(new PanelLoginClientIpThresholds(5, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15)));
        var tracker = new LoginAttemptTracker(policy);
        var ip = IPAddress.Parse("198.51.100.14");
        var u0 = T(minute: 40);
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(ip, u0.AddMinutes(i)));
        }

        // At u0+15:00 the first failure ages out; four remain after adding the new one → still Counted.
        var aged = u0.AddMinutes(15);
        var counted = tracker.RegisterClientIpFailure(ip, aged);
        Console.WriteLine("R7N7-MARKER age_out counted=" + counted + " fc=" + tracker.GetClientIpState(ip, aged).FailureCount);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, counted);
        Assert.Equal(4, tracker.GetClientIpState(ip, aged).FailureCount);
        var locked = tracker.RegisterClientIpFailure(ip, aged.AddSeconds(1));
        Console.WriteLine("R7N7-MARKER age_out lock=" + locked);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, locked);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public void client_ip_sliding_lowered_limit_and_shortened_window_apply_live()
    {
        var policy = new PanelLoginClientIpPolicyState();
        var tracker = new LoginAttemptTracker(policy);
        var ip = IPAddress.Parse("198.51.100.16");
        var t0 = T();
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(ip, t0.AddSeconds(i)));
        }

        policy.Apply(new PanelLoginClientIpThresholds(5, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(15)));
        var next = tracker.RegisterClientIpFailure(ip, t0.AddSeconds(30));
        Console.WriteLine("R7N7-MARKER live_limit outcome=" + next);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, next);

        policy.Apply(new PanelLoginClientIpThresholds(20, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15)));
        var ip2 = IPAddress.Parse("198.51.100.17");
        for (var i = 0; i < 3; i++)
        {
            tracker.RegisterClientIpFailure(ip2, t0.AddMinutes(i));
        }

        policy.Apply(new PanelLoginClientIpThresholds(20, TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(15)));
        var afterShortWindow = tracker.RegisterClientIpFailure(ip2, t0.AddMinutes(3));
        Console.WriteLine("R7N7-MARKER short_window outcome=" + afterShortWindow + " fc=" + tracker.GetClientIpState(ip2, t0.AddMinutes(3)).FailureCount);
        Assert.Equal(LoginAttemptTracker.FailureResult.Counted, afterShortWindow);
        Assert.Equal(2, tracker.GetClientIpState(ip2, t0.AddMinutes(3)).FailureCount); // only last within 2 min + new? t0+1 and t0+2 within 2 min of t0+3; t0 aged; +new = 3?
        // now=t0+3, window=2min: keep failures with age < 2 => t0+2 (age1), t0+1 (age2) age==2 >= window drops; t0+2 + new = 2. Good.
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public void client_ip_sliding_tolerates_out_of_order_now_without_throwing()
    {
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        var ip = IPAddress.Parse("198.51.100.18");
        var t0 = T();
        var stamps = new[]
        {
            t0.AddMinutes(10),
            t0.AddMinutes(5),
            t0,
            t0.AddMinutes(12),
            t0.AddMinutes(3),
        };
        foreach (var stamp in stamps)
        {
            Assert.Equal(LoginAttemptTracker.FailureResult.Counted, tracker.RegisterClientIpFailure(ip, stamp));
        }

        for (var i = 0; i < LoginAttemptTracker.ClientIpWrongLimit - stamps.Length - 1; i++)
        {
            Assert.Equal(
                LoginAttemptTracker.FailureResult.Counted,
                tracker.RegisterClientIpFailure(ip, t0.AddMinutes(10).AddSeconds(i + 1)));
        }

        var lockAt = t0.AddMinutes(10).AddSeconds(30);
        var outcome = tracker.RegisterClientIpFailure(ip, lockAt);
        Console.WriteLine("R7N7-MARKER ooo outcome=" + outcome);
        Assert.Equal(LoginAttemptTracker.FailureResult.NewlyLocked, outcome);
        Assert.True(tracker.GetClientIpState(ip, lockAt).IsLocked);
    }
}
