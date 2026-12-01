using System;

namespace GameClub.Server.Tests;

/// <summary>Shared test harness env resolution (no process-global side effects).</summary>
public static class GameClubTestHarness
{
    public static string ResolveApiKey()
        => Environment.GetEnvironmentVariable("GAMECLUB_API_KEY") ?? "dev-key";

    public static string RequireTestDatabaseConnectionString()
    {
        var value = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("GAMECLUB_TEST_DATABASE is not set.");
        }

        return value;
    }
}