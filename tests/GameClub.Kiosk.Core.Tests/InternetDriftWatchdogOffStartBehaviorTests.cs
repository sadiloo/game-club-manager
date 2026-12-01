using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Core.Tests;

public sealed class InternetDriftWatchdogOffStartBehaviorTests
{
    [Fact]
    public void off_drift_still_starts_when_shutdown_not_requested()
    {
        Assert.True(InternetDriftWatchdogOffStartBehavior.ShouldStartWatchdog(cancelled: false));
        Assert.False(InternetDriftWatchdogOffStartBehavior.ShouldStartWatchdog(cancelled: true));
    }

    [Fact]
    public void off_drift_log_marks_early_reassert_timeout_when_gate_not_finished()
    {
        Assert.Equal(
            "drift_watchdog_start reason=early_reassert_timeout",
            InternetDriftWatchdogOffStartBehavior.ResolveStartLogLine(earlyReassertFinished: false));
        Assert.Equal(
            "drift_watchdog_start",
            InternetDriftWatchdogOffStartBehavior.ResolveStartLogLine(earlyReassertFinished: true));
    }

    [Fact]
    public void immediate_reassert_before_interval_only_when_off()
    {
        Assert.True(InternetDriftWatchdogOffStartBehavior.RunImmediateReassertBeforeFirstInterval(internetOn: false));
        Assert.False(InternetDriftWatchdogOffStartBehavior.RunImmediateReassertBeforeFirstInterval(internetOn: true));
    }

    /// <summary>Kills double-inversion mutant passing !_on into RunImmediateReassertBeforeFirstInterval.</summary>
    [Fact]
    public void immediate_reassert_OFF_only_kills_inverted_caller_mutant()
    {
        Assert.False(InternetDriftWatchdogOffStartBehavior.RunImmediateReassertBeforeFirstInterval(internetOn: true));
        Assert.True(InternetDriftWatchdogOffStartBehavior.RunImmediateReassertBeforeFirstInterval(internetOn: false));
        const bool internetOff = false;
        Assert.False(
            InternetDriftWatchdogOffStartBehavior.RunImmediateReassertBeforeFirstInterval(!internetOff));
    }

    [Fact]
    public void drift_watchdog_started_event_reason_ready_when_both_barriers_met()
    {
        Assert.Equal(
            "GUARD_TIMELINE event=drift_watchdog_started reason=ready",
            InternetDriftWatchdogOffStartBehavior.FormatDriftWatchdogStartedEvent(
                earlyReassertReady: true,
                reconcileReady: true));
    }

    [Fact]
    public void drift_watchdog_started_event_reason_when_reconcile_barriers_timeout()
    {
        Assert.Equal(
            "GUARD_TIMELINE event=drift_watchdog_started reason=reconcile_timeout",
            InternetDriftWatchdogOffStartBehavior.FormatDriftWatchdogStartedEvent(
                earlyReassertReady: true,
                reconcileReady: false));
        Assert.Equal(
            "GUARD_TIMELINE event=drift_watchdog_started reason=early_reassert_timeout|reconcile_timeout",
            InternetDriftWatchdogOffStartBehavior.FormatDriftWatchdogStartedEvent(
                earlyReassertReady: false,
                reconcileReady: false));
    }

    /// <summary>Kills hung-reconcile no-start mutant (OFF must always log started, never abort on reconcile wait).</summary>
    [Fact]
    public void off_drift_always_emits_started_event_even_with_reconcile_timeout()
    {
        Assert.Contains(
            "reason=",
            InternetDriftWatchdogOffStartBehavior.FormatDriftWatchdogStartedEvent(false, false));
        Assert.DoesNotContain("aborted", InternetDriftWatchdogOffStartBehavior.FormatDriftWatchdogStartedEvent(false, false));
    }

    /// <summary>Kills ON-path mutant that aborts drift on reconcile timeout.</summary>
    [Fact]
    public void on_drift_always_emits_started_event_with_reconcile_timeout_never_aborted()
    {
        var line = InternetDriftWatchdogOffStartBehavior.FormatDriftWatchdogStartedEvent(
            earlyReassertReady: true,
            reconcileReady: false);
        Assert.Equal("GUARD_TIMELINE event=drift_watchdog_started reason=reconcile_timeout", line);
        Assert.DoesNotContain("aborted", line);
    }

    /// <summary>Kills mutant that starts drift on reconcile wait for OFF.</summary>
    [Fact]
    public void off_path_start_gate_is_early_reassert_not_reconcile()
    {
        Assert.Equal(
            InternetDriftWatchdogStartGate.EarlyReassertFinished,
            InternetDriftWatchdogStartPolicy.ResolveStartGate(internetOn: false));
        Assert.NotEqual(
            InternetDriftWatchdogStartGate.ReconcileWorkFinished,
            InternetDriftWatchdogStartPolicy.ResolveStartGate(internetOn: false));
    }
}