using GameClub.Server.Time;

namespace GameClub.Server.Kiosk;

/// <summary>Captures <see cref="IClock.UtcNow"/> once at construction (DI singleton).</summary>
internal sealed class KioskServerProcessStartClock : IKioskServerProcessStartClock
{
    public KioskServerProcessStartClock(IClock clock)
    {
        ProcessStartedUtc = clock.UtcNow.UtcDateTime;
    }

    public DateTime ProcessStartedUtc { get; }
}
