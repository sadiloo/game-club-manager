namespace GameClub.Server.Kiosk;

/// <summary>Test/host seam: process start can be fixed without reconstructing the DI graph.</summary>
public sealed class MutableKioskServerProcessStartClock : IKioskServerProcessStartClock
{
    public MutableKioskServerProcessStartClock(DateTime processStartedUtc)
    {
        ProcessStartedUtc = processStartedUtc;
    }

    public DateTime ProcessStartedUtc { get; set; }
}
