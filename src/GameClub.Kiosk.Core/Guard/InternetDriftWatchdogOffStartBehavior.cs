namespace GameClub.Kiosk.Core.Guard;

public static class InternetDriftWatchdogOffStartBehavior
{
    /// <summary>OFF drift always starts unless the pipe run is shutting down.</summary>
    public static bool ShouldStartWatchdog(bool cancelled) => !cancelled;

    public static string ResolveStartLogLine(bool earlyReassertFinished)
        => earlyReassertFinished
            ? "drift_watchdog_start"
            : "drift_watchdog_start reason=early_reassert_timeout";

    public static bool RunImmediateReassertBeforeFirstInterval(bool internetOn)
        => !internetOn;
}