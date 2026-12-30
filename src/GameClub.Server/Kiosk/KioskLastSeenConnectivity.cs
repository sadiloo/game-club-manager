namespace GameClub.Server.Kiosk;

/// <summary>Shared restart-fenced kiosk connectivity / live-contact rule (AC-1).</summary>
public static class KioskLastSeenConnectivity
{
    public const int ConnectedWithinSeconds = 15;

    public static bool IsConnected(DateTime? lastSeenUtc, DateTime nowUtc, DateTime processStartedUtc)
        => lastSeenUtc is DateTime seen
           && seen >= processStartedUtc
           && seen >= nowUtc.AddSeconds(-ConnectedWithinSeconds);

    /// <summary>
    /// Maps persisted LastSeen to a live-contact timestamp for free-use presence.
    /// Pre-process-start LastSeen is treated as absent.
    /// </summary>
    public static DateTime? EffectiveLastContactUtc(DateTime? lastSeenUtc, DateTime processStartedUtc)
        => lastSeenUtc is DateTime seen && seen >= processStartedUtc ? seen : null;
}
