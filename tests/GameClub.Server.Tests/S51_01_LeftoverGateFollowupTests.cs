using Npgsql;

namespace GameClub.Server.Tests;

/// <summary>Issue #87 / S51-01 leftover gate follow-ups — real-path guards and scan filters (AC-4, AC-3).</summary>
public sealed class S51_01_LeftoverGateFollowupTests
{
    [Fact]
    public void real_path_factory_with_unset_env_throws_naming_gameclub_test_database()
    {
        var prior = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        try
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", null);
            var ex = Assert.ThrowsAny<InvalidOperationException>(() =>
            {
                using var factory = new GameClubWebApplicationFactory();
                _ = factory.Services;
            });
            Assert.Contains("GAMECLUB_TEST_DATABASE", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", prior);
        }
    }

    [Fact]
    public void real_path_factory_port_5432_is_refused_before_connect()
    {
        var prior = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        Assert.False(string.IsNullOrWhiteSpace(prior), "test requires GAMECLUB_TEST_DATABASE template");
        var bad = new NpgsqlConnectionStringBuilder(prior!)
        {
            Port = 5432,
            Database = "gameclub_test_a1b2c3d4e5f6",
        }.ConnectionString;

        var ex = Assert.ThrowsAny<InvalidOperationException>(() =>
        {
            using var factory = new GameClubWebApplicationFactory
            {
                ConnectionStringOverride = bad,
            };
            _ = factory.Services;
        });
        Assert.Contains("5432", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("gameclub_test")]
    [InlineData("gameclub_test_ci")]
    [InlineData("gameclub_test_123_1_linux")]
    [InlineData("gameclub_test_99_2_win")]
    [InlineData("gameclub_test_1_1_shell")]
    [InlineData("gameclub_test_foo_localdev")]
    public void leftover_scan_excludes_template_and_shared_labels(string name)
    {
        Assert.True(GameClubPrefixedTestDatabase.IsCiOrLocalTemplateDatabaseName(name), name);
        Assert.False(GameClubPrefixedTestDatabase.ShouldCountAsLeftoverDatabaseName(name), name);
    }

    [Theory]
    [InlineData("gameclub_test_deadbeef001a")]
    [InlineData("gameclub_test_sqlchk_aabbccddeeff")]
    [InlineData("gameclub_test_harnesssql_aabbccddeeff")]
    [InlineData("gc_pr4_mig_aabbccddeeff")]
    [InlineData("gameclub_test_pr52r5_aabbccddeeff")]
    public void leftover_scan_counts_test_created_and_bypass_prefixes(string name)
    {
        Assert.True(GameClubPrefixedTestDatabase.ShouldCountAsLeftoverDatabaseName(name), name);
    }

    [Theory]
    [InlineData("gameclub_test_b6aabbccddeeff")]
    [InlineData("gameclub_test_custom_tpl")]
    public void leftover_scan_excludes_module_init_original_even_when_not_ci_label(string originalTemplate)
    {
        // QA-133-B3: installer B-6 / custom local templates captured at module init must not count.
        Assert.False(
            GameClubPrefixedTestDatabase.IsCiOrLocalTemplateDatabaseName(originalTemplate),
            originalTemplate);
        Assert.False(
            GameClubPrefixedTestDatabase.ShouldCountAsLeftoverDatabaseName(
                originalTemplate,
                originalTemplateDatabaseName: originalTemplate),
            originalTemplate);
    }

    [Fact]
    public void leftover_scan_counts_b6_and_minted_when_not_module_init_original()
    {
        const string moduleInitOriginal = "gameclub_test_b6aabbccddeeff";
        // Different b6* name and a normal minted 12-hex are still leftovers.
        Assert.True(GameClubPrefixedTestDatabase.ShouldCountAsLeftoverDatabaseName(
            "gameclub_test_b6ffffffffffff",
            originalTemplateDatabaseName: moduleInitOriginal));
        Assert.True(GameClubPrefixedTestDatabase.ShouldCountAsLeftoverDatabaseName(
            "gameclub_test_deadbeef001a",
            originalTemplateDatabaseName: moduleInitOriginal));
    }

    [Fact]
    public void leftover_scan_never_excludes_via_mutated_runtime_gameclub_test_database_env()
    {
        // ADJ-3: mutated runtime env naming a leaked DB must not cause exclusion.
        var prior = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        const string leaked = "gameclub_test_cafebabecafe";
        const string moduleInitOriginal = "gameclub_test_1_1_linux";
        try
        {
            Environment.SetEnvironmentVariable(
                "GAMECLUB_TEST_DATABASE",
                "Host=localhost;Port=55432;Database=" + leaked + ";Username=u;Password=p");
            Assert.True(
                GameClubPrefixedTestDatabase.ShouldCountAsLeftoverDatabaseName(
                    leaked,
                    originalTemplateDatabaseName: moduleInitOriginal),
                "runtime env Database must not exclude a test-created leftover");
        }
        finally
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", prior);
        }
    }

    [Fact]
    public void unset_template_leftover_check_fails_loud_in_ci_or_release_naming_variable()
    {
        var prior = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        var priorCi = Environment.GetEnvironmentVariable("CI");
        try
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", null);
            Environment.SetEnvironmentVariable("CI", "true");
            using var output = new StringWriter();
            var ex = Assert.Throws<InvalidOperationException>(
                () => GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(
                    output,
                    failLoudOverride: true,
                    throwOnLeftover: true));
            Assert.Contains("GAMECLUB_TEST_DATABASE", ex.Message, StringComparison.Ordinal);
            Assert.Contains("note=no_template", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", prior);
            Environment.SetEnvironmentVariable("CI", priorCi);
        }
    }

    [Fact]
    public void unset_template_leftover_check_list_only_when_not_fail_loud()
    {
        var prior = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        try
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", null);
            using var output = new StringWriter();
            GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(
                output,
                failLoudOverride: false,
                throwOnLeftover: true);
            Assert.Contains("note=no_template", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", prior);
        }
    }

    [Fact]
    public void precleanup_marker_written_with_assembly_name_for_clean_scan()
    {
        GameClubPrefixedTestDatabase.RecordPrecleanupLeftoverCheck(
            Console.Out,
            failLoudOverride: false,
            throwOnLeftover: false);

        Assert.True(File.Exists(GameClubPrefixedTestDatabase.PrecleanupMarkerPath), PrecleanupMarkerPathHint());
        var line = File.ReadAllText(GameClubPrefixedTestDatabase.PrecleanupMarkerPath).Trim().Split('\n')[0].Trim();
        Assert.StartsWith("LEFTOVER_GAMECLUB_TEST_DATABASES", line, StringComparison.Ordinal);
        Assert.Contains("assembly=" + GameClubPrefixedTestDatabase.GetAssemblyDisplayName(), line, StringComparison.Ordinal);
    }

    [Fact]
    public void precleanup_scan_error_writes_note_scan_error_marker()
    {
        var prior = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        try
        {
            // Closed port (not CI 55432) → ListLeftover throws → note=scan_error.
            Environment.SetEnvironmentVariable(
                "GAMECLUB_TEST_DATABASE",
                "Host=127.0.0.1;Port=59999;Database=gameclub_test_1_1_linux;Username=postgres;Password=postgres;Timeout=1");
            if (File.Exists(GameClubPrefixedTestDatabase.PrecleanupMarkerPath))
            {
                File.Delete(GameClubPrefixedTestDatabase.PrecleanupMarkerPath);
            }

            using var output = new StringWriter();
            var ex = Assert.ThrowsAny<Exception>(() =>
                GameClubPrefixedTestDatabase.RecordPrecleanupLeftoverCheck(
                    output,
                    failLoudOverride: false,
                    throwOnLeftover: false));
            Assert.False(ex is InvalidOperationException && ex.Message.Contains("GAMECLUB_TEST_DATABASE is required", StringComparison.Ordinal));

            Assert.True(File.Exists(GameClubPrefixedTestDatabase.PrecleanupMarkerPath), PrecleanupMarkerPathHint());
            var line = File.ReadAllText(GameClubPrefixedTestDatabase.PrecleanupMarkerPath).Trim().Split('\n')[0].Trim();
            Assert.Contains("note=scan_error", line, StringComparison.Ordinal);
            Assert.Contains("count=0", line, StringComparison.Ordinal);
            Assert.Contains("note=scan_error", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", prior);
        }
    }

    private static string PrecleanupMarkerPathHint()
        => "expected " + GameClubPrefixedTestDatabase.PrecleanupMarkerPath;
}
