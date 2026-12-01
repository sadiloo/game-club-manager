using System.Collections.Generic;

namespace GameClub.Kiosk.Core.Guard;

public static class InternetDriftWatchdogOffStartBehavior
{
    /// <summary>OFF drift always starts unless the pipe run is shutting down.</summary>
    public static bool ShouldStartWatchdog(bool cancelled) => !cancelled;

    public static string ResolveStartLogLine(bool earlyReassertFinished)
        => earlyReassertFinished
            ? "drift_watchdog_start"
            : "drift_watchdog_start reason=early_reassert_timeout";

    public static string FormatDriftWatchdogStartedEvent(bool earlyReassertReady, bool reconcileReady)
    {
        if (earlyReassertReady && reconcileReady)
        {
            return $"{InternetDriftWatchdogTimeline.StartedEvent} reason=ready";
        }

        var parts = new List<string>(2);
        if (!earlyReassertReady)
        {
            parts.Add("early_reassert_timeout");
        }

        if (!reconcileReady)
        {
            parts.Add("reconcile_timeout");
        }

        return $"{InternetDriftWatchdogTimeline.StartedEvent} reason={string.Join("|", parts)}";
    }

    public static bool RunImmediateReassertBeforeFirstInterval(bool internetOn)
        => !internetOn;
}