using System.Text;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]
[assembly: TestCollectionOrderer(
    "GameClub.Server.Tests.ZzzLeftoverCollectionOrderer",
    "GameClub.Server.Tests")]

namespace GameClub.Server.Tests;

public sealed class GameClubTestDatabaseRequiredTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void g1_unset_or_empty_gameclub_test_database_fails_loud_naming_variable(string? raw)
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => GameClubPrefixedTestDatabase.EnsureGameClubTestDatabaseRequired(raw));
        Assert.Contains("GAMECLUB_TEST_DATABASE", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Host=localhost;Port=5432;Database=gameclub_test_abcd1234ef00;Username=gameclub;Password=gameclub")]
    [InlineData("Host=localhost;Database=gameclub_test_abcd1234ef00;Username=gameclub;Password=gameclub")]
    public void g2_effective_port_5432_is_refused_before_connect(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.Equal(5432, builder.Port);
        var ex = Assert.Throws<InvalidOperationException>(
            () => GameClubPrefixedTestDatabase.EnsureAllowedTestPort(builder));
        Assert.Contains("5432", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("gameclub_test_ci")]
    [InlineData("postgres")]
    public void g3_shared_or_unprefixed_database_name_is_refused(string databaseName)
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => GameClubPrefixedTestDatabase.EnsureAllowedTestDatabaseName(databaseName));
        Assert.Contains(databaseName, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void resolve_dedicated_mints_unique_12hex_not_env_database_name()
    {
        var envRaw = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        Assert.False(string.IsNullOrWhiteSpace(envRaw));
        var envDb = new NpgsqlConnectionStringBuilder(envRaw!).Database;

        using var database = new GameClubPrefixedTestDatabase();
        var cs = GameClubPrefixedTestDatabase.ResolveDedicatedConnectionStringOrCreate(database);
        var minted = new NpgsqlConnectionStringBuilder(cs).Database;

        Assert.False(string.IsNullOrWhiteSpace(minted));
        Assert.NotEqual(envDb, minted);
        Assert.StartsWith(GameClubPrefixedTestDatabase.NamePrefix, minted, StringComparison.Ordinal);
        Assert.Equal(GameClubPrefixedTestDatabase.NamePrefix.Length + 12, minted!.Length);
    }

    [Fact]
    public void leftover_gameclub_test_databases_fail_loud_in_ci_or_release()
    {
        var leftovers = new[] { "gameclub_test_deadbeef001a", "gameclub_test_deadbeef001b" };
        using var failOut = new StringWriter();
        var ex = Assert.Throws<InvalidOperationException>(
            () => GameClubPrefixedTestDatabase.ReportLeftoverDatabases(leftovers, failLoud: true, failOut));
        Assert.Contains("gameclub_test_deadbeef001a", ex.Message, StringComparison.Ordinal);
        Assert.Contains("LEFTOVER_GAMECLUB_TEST_DATABASES", failOut.ToString(), StringComparison.Ordinal);

        using var listOut = new StringWriter();
        GameClubPrefixedTestDatabase.ReportLeftoverDatabases(leftovers, failLoud: false, listOut);
        Assert.Contains("count=2", listOut.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void leftover_suite_check_line_is_written_for_minted_databases()
    {
        var marker = Path.Combine(AppContext.BaseDirectory, "LEFTOVER_GAMECLUB_TEST_DATABASES.txt");
        if (File.Exists(marker))
        {
            File.Delete(marker);
        }

        GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(Console.Out, failLoudOverride: false);
        Assert.True(File.Exists(marker), "expected leftover marker file from RunSuiteLeftoverCheck");
        var line = File.ReadAllText(marker).Trim();
        Assert.StartsWith("LEFTOVER_GAMECLUB_TEST_DATABASES", line, StringComparison.Ordinal);
        Assert.Contains("count=", line, StringComparison.Ordinal);
    }
}

/// <summary>
/// Last collection (see <see cref="ZzzLeftoverCollectionOrderer"/>): drop DBs still tracked after
/// undisposed factories, then assert zero minted leftovers.
/// </summary>
[Collection("zzz-leftover-suite")]
public sealed class ZzzLeftoverGameClubTestDatabaseSuiteTests
{
    [Fact]
    public void zzz_suite_teardown_disposes_leaks_and_reports_zero_minted_leftovers()
    {
        GameClubPrefixedTestDatabase.DropTrackedMintedDatabasesForSuiteTeardown();
        var marker = Path.Combine(AppContext.BaseDirectory, "LEFTOVER_GAMECLUB_TEST_DATABASES.txt");
        if (File.Exists(marker))
        {
            File.Delete(marker);
        }

        GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(Console.Out, failLoudOverride: false);
        Assert.True(File.Exists(marker), "expected leftover marker file");
        var line = File.ReadAllText(marker).Trim();
        Assert.True(
            line.StartsWith("LEFTOVER_GAMECLUB_TEST_DATABASES count=0", StringComparison.Ordinal),
            line);
    }
}

[CollectionDefinition("zzz-leftover-suite", DisableParallelization = true)]
public sealed class ZzzLeftoverSuiteCollection;

public sealed class ZzzLeftoverCollectionOrderer : ITestCollectionOrderer
{
    public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> testCollections)
        => testCollections.OrderBy(c =>
            c.DisplayName.Contains("zzz-leftover-suite", StringComparison.Ordinal) ? 1 : 0);
}
