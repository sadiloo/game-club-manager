namespace GameClub.Server.Operator;

/// <summary>PostgreSQL transaction advisory lock keys for working-day money serialization.</summary>
public static class WorkingDayAdvisoryLocks
{
    public const int CloseKey = 884_2002;
}
