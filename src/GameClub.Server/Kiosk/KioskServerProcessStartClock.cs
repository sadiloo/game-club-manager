namespace GameClub.Server.Kiosk;

public sealed class KioskServerProcessStartClock : IKioskServerProcessStartClock
{
    public DateTimeOffset? ProcessStartedAtUtc { get; set; }
}