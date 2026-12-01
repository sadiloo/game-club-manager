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