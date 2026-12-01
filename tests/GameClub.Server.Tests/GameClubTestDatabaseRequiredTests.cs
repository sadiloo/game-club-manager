using System;
using System.IO;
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