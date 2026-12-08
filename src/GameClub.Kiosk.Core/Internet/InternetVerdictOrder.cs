namespace GameClub.Kiosk.Core.Internet;

internal static class InternetVerdictOrder
{
    public static int Compare(Guid epoch1, long version1, Guid epoch2, long version2)
    {
        var epochCompare = epoch1.CompareTo(epoch2);
        return epochCompare != 0 ? epochCompare : version1.CompareTo(version2);
    }
}
