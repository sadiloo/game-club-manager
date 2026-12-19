namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// Test-owned gate for <c>PcInternet_runtime_stop_during_internet_apply_publishes_report_and_skips_duplicate_on_restart</c>.
/// When held, side-counter increments used by the unfixed wait are suppressed while the transport's
/// <c>HeartbeatCallCount</c> still advances (InvokeAsync counts before the handler body).
/// </summary>
internal static class InternetApplyDuplicateBeatRaceGate
{
    private static int _holdSideCounter;
    private static int _sideCounter;

    internal static void ResetAndHoldSideCounter()
    {
        Volatile.Write(ref _sideCounter, 0);
        Volatile.Write(ref _holdSideCounter, 1);
    }

    internal static void ReleaseSideCounter() => Volatile.Write(ref _holdSideCounter, 0);

    internal static bool SideCounterHeld => Volatile.Read(ref _holdSideCounter) != 0;

    internal static int SideCounter => Volatile.Read(ref _sideCounter);

    internal static int NoteSideBeat()
    {
        if (SideCounterHeld)
        {
            return SideCounter;
        }

        return Interlocked.Increment(ref _sideCounter);
    }
}
