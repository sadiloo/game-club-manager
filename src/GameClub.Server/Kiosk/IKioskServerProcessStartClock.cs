namespace GameClub.Server.Kiosk;

public interface IKioskServerProcessStartClock
{
    DateTimeOffset? ProcessStartedAtUtc { get; }
}