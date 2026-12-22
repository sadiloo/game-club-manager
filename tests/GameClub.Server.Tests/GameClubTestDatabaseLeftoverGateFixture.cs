namespace GameClub.Server.Tests;

/// <summary>
/// xUnit collection fixture: leftover fail-loud throw runs in Dispose before vstest finalizes
/// (unlike ProcessExit FailFast, which cannot redden the run).
/// Read-only: never drops databases — ProcessExit teardown still disposes leaked factories
/// and drops tracked DBs as a backup after results are finalized.
/// </summary>
public sealed class GameClubTestDatabaseLeftoverGateFixture : IDisposable
{
    private int _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        // ADJ-1: durable precleanup marker before any throw (ProcessExit alone can be truncated).
        // Do not DisposeLeaked/DropTracked here: that would hide leaked factories before the check.
        GameClubPrefixedTestDatabase.RecordPrecleanupLeftoverCheck(
            Console.Out,
            failLoudOverride: true,
            throwOnLeftover: false);
        // Throw path — Collection Cleanup Failure → dotnet test exit ≠ 0.
        GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(
            Console.Out,
            failLoudOverride: true,
            throwOnLeftover: true);
    }
}
