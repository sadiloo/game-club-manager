namespace GameClub.Kiosk.Core.Guard;

/// <summary>Which gate must clear before the internet drift watchdog loop starts.</summary>
public enum InternetDriftWatchdogStartGate
{
    EarlyReassertFinished,
    ReconcileWorkFinished,
}

public static class InternetDriftWatchdogStartPolicy
{
    public static InternetDriftWatchdogStartGate OffPathDriftStartGate { get; } =
        InternetDriftWatchdogStartGate.EarlyReassertFinished;

    public static InternetDriftWatchdogStartGate OnPathDriftStartGate { get; } =
        InternetDriftWatchdogStartGate.ReconcileWorkFinished;

    public static InternetDriftWatchdogStartGate ResolveStartGate(bool internetOn)
        => internetOn ? OnPathDriftStartGate : OffPathDriftStartGate;
}