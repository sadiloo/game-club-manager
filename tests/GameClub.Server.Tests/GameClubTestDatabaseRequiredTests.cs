using System;
using System.IO;
using Npgsql;
using Xunit;

namespace GameClub.Server.Tests;

[Collection(nameof(GameClubTestDatabaseRequiredTests))]
[Trait("Category", "ServerHarness")]
public sealed class GameClubTestDatabaseRequiredTests
{
    [Fact]
    public void web_application_factory_throws_when_gameclub_test_database_unset()
    {
        var priorTest = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        var priorDb = Environment.GetEnvironmentVariable("GAMECLUB_DATABASE");
        try
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", null);
            Environment.SetEnvironmentVariable("GAMECLUB_DATABASE", null);
            using var factory = new GameClubWebApplicationFactory();
            var ex = Assert.Throws<InvalidOperationException>(() => _ = factory.CreateClient());
            Assert.Contains("GAMECLUB_TEST_DATABASE", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", priorTest);
            Environment.SetEnvironmentVariable("GAMECLUB_DATABASE", priorDb);
        }
    }

    [Fact]
    public void gameclub_web_application_factory_has_no_process_global_database_write()
    {
        var path = Path.Combine(FindRepoRoot(), "tests/GameClub.Server.Tests/GameClubWebApplicationFactory.cs");
        var text = File.ReadAllText(path);
        Assert.DoesNotContain("SetEnvironmentVariable(\"GAMECLUB_DATABASE\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void test_harness_resolve_api_key_does_not_write_gameclub_database_environment()
    {
        var before = Environment.GetEnvironmentVariable("GAMECLUB_DATABASE");
        _ = GameClubTestHarness.ResolveApiKey();
        Assert.Equal(before, Environment.GetEnvironmentVariable("GAMECLUB_DATABASE"));
    }

    [Fact]
    public void web_application_factory_create_client_does_not_set_gameclub_database_process_global()
    {
        var priorDb = Environment.GetEnvironmentVariable("GAMECLUB_DATABASE");
        var priorTest = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        try
        {
            if (string.IsNullOrWhiteSpace(priorTest))
            {
                throw new InvalidOperationException("GAMECLUB_TEST_DATABASE is required for this proof.");
            }

            using var factory = new GameClubWebApplicationFactory();
            _ = factory.CreateClientWithKey();
            Assert.Equal(priorDb, Environment.GetEnvironmentVariable("GAMECLUB_DATABASE"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("GAMECLUB_DATABASE", priorDb);
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", priorTest);
        }
    }

    [Fact]
    public void web_application_factory_uses_isolated_database_when_test_equals_database_env()
    {
        var priorDb = Environment.GetEnvironmentVariable("GAMECLUB_DATABASE");
        var priorTest = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        try
        {
            if (string.IsNullOrWhiteSpace(priorTest))
            {
                throw new InvalidOperationException("GAMECLUB_TEST_DATABASE is required for this proof.");
            }

            var sharedBuilder = new NpgsqlConnectionStringBuilder(priorTest) { Database = "gameclub_test_shared_ci" };
            var shared = sharedBuilder.ConnectionString;
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", shared);
            Environment.SetEnvironmentVariable("GAMECLUB_DATABASE", shared);
            using var factory = new GameClubWebApplicationFactory { IsolateDatabaseFromEnvironment = true };
            _ = factory.CreateClientWithKey();
            Assert.Equal(shared, Environment.GetEnvironmentVariable("GAMECLUB_DATABASE"));
            Assert.Contains("gameclub_test_", factory.ConnectionString, StringComparison.Ordinal);
            Assert.DoesNotContain("Database=gameclub_test_shared_ci", factory.ConnectionString, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GAMECLUB_DATABASE", priorDb);
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", priorTest);
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("repository root not found");
    }
}

[CollectionDefinition(nameof(GameClubTestDatabaseRequiredTests), DisableParallelization = true)]
public sealed class GameClubTestDatabaseRequiredCollection
{
}