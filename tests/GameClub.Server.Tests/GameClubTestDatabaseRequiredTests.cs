using System.Text;
using GameClub.Server.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

// Process-wide GAMECLUB_TEST_DATABASE rewrite (GameClubWebApplicationFactory), process-level
// template statics, LiveFactories/LiveMintedNames, and the cluster-wide leftover scan make
// parallel execution unsafe without redesign. Keep this assembly serial (OC-3 / AC-6).
[assembly: CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]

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
        var marker = Path.Combine(Path.GetTempPath(), "LEFTOVER_GAMECLUB_TEST_DATABASES.txt");
        if (File.Exists(marker))
        {
            File.Delete(marker);
        }

        GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(Console.Out, failLoudOverride: false);
        Assert.True(File.Exists(marker), "expected leftover marker file from RunSuiteLeftoverCheck");
        var line = File.ReadAllText(marker).Trim().Split('\n').Last().Trim();
        Assert.StartsWith("LEFTOVER_GAMECLUB_TEST_DATABASES", line, StringComparison.Ordinal);
        Assert.Contains("count=", line, StringComparison.Ordinal);
    }

    [Fact]
    public void leftover_marker_write_tolerates_missing_base_directory()
    {
        // Installer B-6 published layout: collection cleanup must not throw DirectoryNotFoundException.
        GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(Console.Out, failLoudOverride: false);
    }

    [Fact]
    public void assembly_teardown_disposes_leaked_factories_and_reports_zero_minted_leftovers()
    {
        // Behavioural stand-in for suite hook: same steps as GameClubTestDatabaseAssemblyTeardown.
        // Leaked factory (no Dispose) must be cleaned by DisposeLeakedFactories — not by zzz ordering.
        var leaked = new GameClubWebApplicationFactory();
        _ = leaked.Services; // force CreateHost → mint DB

        // failLoudOverride false: assert the leftover line ourselves (CI FailFast path covered by suite hook).
        GameClubTestDatabaseAssemblyTeardown.RunSuiteTeardown(failLoudOverride: false);

        var marker = Path.Combine(Path.GetTempPath(), "LEFTOVER_GAMECLUB_TEST_DATABASES.txt");
        Assert.True(File.Exists(marker), "expected leftover marker after assembly teardown");
        var line = File.ReadAllText(marker).Trim().Split('\n').Last().Trim();
        Assert.True(
            line.StartsWith("LEFTOVER_GAMECLUB_TEST_DATABASES count=0", StringComparison.Ordinal),
            line);
    }

    /// <summary>
    /// Mechanism of the ubuntu net10 leftover race: after DROP, Migrator.Exists is false and
    /// Migrator.Create recreates the same minted name (EF Core Relational Migrator).
    /// </summary>
    [Fact]
    public void post_drop_migrate_against_minted_cs_recreates_database_mechanism()
    {
        var template = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        Assert.False(string.IsNullOrWhiteSpace(template));
        var adminCs = new NpgsqlConnectionStringBuilder(template!) { Database = "postgres" }.ConnectionString;

        using var database = new GameClubPrefixedTestDatabase();
        var mintedCs = GameClubPrefixedTestDatabase.ResolveDedicatedConnectionStringOrCreate(database);
        var mintedName = new NpgsqlConnectionStringBuilder(mintedCs).Database!;
        Assert.True(GameClubPrefixedTestDatabase.IsMintedGameClubTestDatabaseName(mintedName));

        database.Dispose(); // DROP — same moment as factory teardown drop in CI

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(mintedCs).Options;
        using (var db = new AppDbContext(options))
        {
            // Orphan OOP TestHost / LiveDatabaseMigration after parent DROP.
            db.Database.Migrate();
        }

        try
        {
            var leftovers = GameClubPrefixedTestDatabase.ListLeftoverGameClubTestDatabases(adminCs);
            Assert.Contains(mintedName, leftovers);
        }
        finally
        {
            // Do not poison the suite leftover gate.
            NpgsqlConnection.ClearPool(new NpgsqlConnection(mintedCs));
            using var conn = new NpgsqlConnection(adminCs);
            conn.Open();
            using var drop = new NpgsqlCommand($"""DROP DATABASE IF EXISTS "{mintedName}" WITH (FORCE)""", conn);
            drop.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// GREEN for the factory env-restore fix: Dispose restores the process template so a late
    /// Migrate against GAMECLUB_TEST_DATABASE cannot recreate the dropped minted DB name.
    /// </summary>
    [Fact]
    public void factory_dispose_restores_template_env_so_post_drop_env_migrate_skips_minted_name()
    {
        var template = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        Assert.False(string.IsNullOrWhiteSpace(template));
        var templateDb = new NpgsqlConnectionStringBuilder(template!).Database;
        Assert.False(
            GameClubPrefixedTestDatabase.IsMintedGameClubTestDatabaseName(templateDb ?? ""),
            "test requires admin/template GAMECLUB_TEST_DATABASE, not a minted 12-hex name");
        var adminCs = new NpgsqlConnectionStringBuilder(template!) { Database = "postgres" }.ConnectionString;

        string mintedName;
        {
            using var factory = new GameClubWebApplicationFactory();
            _ = factory.Services;
            mintedName = new NpgsqlConnectionStringBuilder(factory.ConnectionString).Database!;
            Assert.True(GameClubPrefixedTestDatabase.IsMintedGameClubTestDatabaseName(mintedName));
            Assert.Equal(factory.ConnectionString, Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE"));
        }

        var restoredCs = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        Assert.False(string.IsNullOrWhiteSpace(restoredCs));
        var restoredDb = new NpgsqlConnectionStringBuilder(restoredCs!).Database;
        Assert.False(
            GameClubPrefixedTestDatabase.IsMintedGameClubTestDatabaseName(restoredDb ?? ""),
            "Dispose must restore admin/template env, not leave the dropped minted connection string");

        var leftovers = GameClubPrefixedTestDatabase.ListLeftoverGameClubTestDatabases(adminCs);
        Assert.DoesNotContain(mintedName, leftovers);
    }
}
