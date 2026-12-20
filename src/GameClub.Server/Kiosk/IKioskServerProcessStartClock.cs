namespace GameClub.Server.Kiosk;

/// <summary>Process-start instant for LastSeen restart fencing (captured once per process).</summary>
public interface IKioskServerProcessStartClock
{
    DateTime ProcessStartedUtc { get; }
}
