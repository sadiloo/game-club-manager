namespace GameClub.Kiosk.Core.Guard;

/// <summary>R3: OFF drift repair runs only when persisted internet state is OFF.</summary>
public static class InternetDriftOffPassPolicy
{
    public static bool ShouldRunOffDriftRepair(bool persistedOn)
        => !persistedOn;
}
