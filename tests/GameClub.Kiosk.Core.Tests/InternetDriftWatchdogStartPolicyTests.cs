using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Core.Tests;

public sealed class InternetDriftWatchdogStartPolicyTests
{
    [Fact]
    public void off_path_waits_early_reassert_before_drift_loop()
    {
        Assert.Equal(
            InternetDriftWatchdogStartGate.EarlyReassertFinished,
            InternetDriftWatchdogStartPolicy.ResolveStartGate(internetOn: false));
    }

    /// <summary>Kills OFF drift start-point mutant that reverts to reconcile wait (net10/Linux).</summary>
    [Fact]
    public void off_path_start_gate_mutant_reconcile_wait_killed()
    {
        Assert.Equal(
            InternetDriftWatchdogStartGate.EarlyReassertFinished,
            InternetDriftWatchdogStartPolicy.OffPathDriftStartGate);
        Assert.NotEqual(
            InternetDriftWatchdogStartGate.ReconcileWorkFinished,
            InternetDriftWatchdogStartPolicy.OffPathDriftStartGate);
        Assert.NotEqual(
            InternetDriftWatchdogStartGate.ReconcileWorkFinished,
            InternetDriftWatchdogStartPolicy.ResolveStartGate(internetOn: false));
    }

    [Fact]
    public void on_path_waits_reconcile_before_drift_loop()
    {
        Assert.Equal(
            InternetDriftWatchdogStartGate.ReconcileWorkFinished,
            InternetDriftWatchdogStartPolicy.ResolveStartGate(internetOn: true));
    }
}