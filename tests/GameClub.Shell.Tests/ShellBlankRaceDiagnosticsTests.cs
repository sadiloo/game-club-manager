using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellBlankRaceDiagnosticsTests
{
    [Fact]
    public void shell_blank_race_diagnostics_static_members_match_allow_list()
    {
        // Allow-list: any extra static member fails without naming a removed hook.
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "Enabled",
            "CreateDefault",
            "LogNavigationStarting",
            "LogNavigationCompleted",
            "LogPresentOffline",
            "LogPanelNavTimeout",
        };

        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var names = typeof(ShellBlankRaceDiagnostics)
            .GetMembers(flags)
            .Where(m => m.MemberType is MemberTypes.Method or MemberTypes.Property)
            .Select(m => m.Name)
            .Where(n => !n.StartsWith("get_", StringComparison.Ordinal)
                && !n.StartsWith("set_", StringComparison.Ordinal)
                && !n.StartsWith("<", StringComparison.Ordinal)
                && n != ".cctor")
            .Distinct(StringComparer.Ordinal)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        foreach (var name in names)
        {
            Assert.True(allowed.Contains(name), $"unexpected static member: {name}");
        }

        foreach (var name in allowed)
        {
            Assert.Contains(name, names);
        }
    }

    [Fact]
    public void shell_blank_race_diagnostics_exposes_create_default_factory()
    {
        var method = typeof(ShellBlankRaceDiagnostics).GetMethod(
            "CreateDefault",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(method);
    }

    [Fact]
    public void shell_blank_race_diagnostics_default_is_built_through_create_default()
    {
        // Enforce production Default field initializer calls CreateDefault (kills G-M6b).
        // No test-only production member: assert on source of the production type.
        var relative = Path.Combine("src", "GameClub.Shell", "Shell", "ShellBlankRaceDiagnostics.cs");
        string? path = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                path = candidate;
                break;
            }
        }

        Assert.True(path is not null, $"missing production source {relative}");
        var text = File.ReadAllText(path!);
        Assert.Contains(
            "private static readonly ShellBlankRaceTrace Default = CreateDefault();",
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "private static readonly ShellBlankRaceTrace Default = new(",
            text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void shell_blank_race_diagnostics_provides_single_path_trace_type()
    {
        var traceType = typeof(ShellBlankRaceDiagnostics).Assembly.GetType(
            "GameClub.Shell.Shell.ShellBlankRaceTrace");
        Assert.NotNull(traceType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("1 ")]
    public void shell_blank_race_diagnostics_rejects_non_one_env_values(string? raw)
    {
        // Base 82cc31e IsEnabledCore (file:line 64-65) accepts only exact ordinal "1".
        var lines = new List<string>();
        var trace = new ShellBlankRaceTrace(_ => raw, lines.Add);
        Assert.False(trace.Enabled);
    }

    [Fact]
    public void shell_blank_race_diagnostics_caches_enabled_state_at_construction()
    {
        var bag = new Dictionary<string, string?>(StringComparer.Ordinal);
        bag["GCM_SHELL_BLANK_RACE"] = null;
        var off = new ShellBlankRaceTrace(k => bag.TryGetValue(k, out var v) ? v : null, _ => { });
        Assert.False(off.Enabled);
        bag["GCM_SHELL_BLANK_RACE"] = "1";
        Assert.False(off.Enabled);

        bag["GCM_SHELL_BLANK_RACE"] = "1";
        var on = new ShellBlankRaceTrace(k => bag.TryGetValue(k, out var v) ? v : null, _ => { });
        Assert.True(on.Enabled);
        bag["GCM_SHELL_BLANK_RACE"] = null;
        Assert.True(on.Enabled);
    }

    [Fact]
    public void shell_blank_race_diagnostics_log_methods_are_noop_when_disabled()
    {
        var lines = new List<string>();
        var trace = new ShellBlankRaceTrace(_ => null, lines.Add);
        Assert.False(trace.Enabled);

        trace.LogNavigationStarting(1, "https://example.test/x?q=1", false);
        trace.LogNavigationCompleted(1, true, "", 200, "https://example.test/a", "https://example.test/b", false, null);
        trace.LogPresentOffline("present-offline-enter", "panel-unavailable", "about:blank", false);
        trace.LogPanelNavTimeout(1, 1.5, false, false, "https://example.test/c");

        Assert.Empty(lines);
    }

    [Fact]
    public void shell_blank_race_diagnostics_logs_trace_when_env_is_one()
    {
        var lines = new List<string>();
        var trace = new ShellBlankRaceTrace(_ => "1", lines.Add);
        Assert.True(trace.Enabled);

        trace.LogNavigationStarting(9, "https://cafe.example/panel?token=secret", true);
        trace.LogNavigationCompleted(
            9,
            false,
            "abort",
            0,
            "https://cafe.example/start?x=1",
            "data:text/html,offline",
            true,
            "panel-unavailable");
        trace.LogPresentOffline("present-offline-enter", "panel-unavailable", "about:blank", false);
        trace.LogPanelNavTimeout(9, 2.0, true, true, "https://cafe.example/timeout?y=2");

        Assert.Equal(4, lines.Count);
        Assert.All(lines, line => Assert.Contains("SHELL-BLANK-RACE", line, StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("phase=nav-starting", StringComparison.Ordinal)
            && l.Contains("uri=https://cafe.example/panel", StringComparison.Ordinal)
            && !l.Contains("token=secret", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("phase=nav-completed", StringComparison.Ordinal)
            && l.Contains("startUri=https://cafe.example/start", StringComparison.Ordinal)
            && l.Contains("currentUri=scheme=data", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("phase=present-offline-enter", StringComparison.Ordinal)
            && l.Contains("currentUri=about:blank", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("phase=panel-nav-timeout", StringComparison.Ordinal)
            && l.Contains("currentUri=https://cafe.example/timeout", StringComparison.Ordinal)
            && !l.Contains("y=2", StringComparison.Ordinal));
    }
}

[CollectionDefinition("shell_blank_race_env", DisableParallelization = true)]
public sealed class ShellBlankRaceEnvCollection;

/// <summary>
/// Only allowed process-env mutation for shell-blank diagnostics (Q1 B / R-A6).
/// </summary>
[Collection("shell_blank_race_env")]
public sealed class ShellBlankRaceDiagnosticsEnvTests
{
    [Fact]
    public void shell_blank_race_diagnostics_default_is_off_when_env_unset()
    {
        var priorRace = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
        try
        {
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", null);
            // Production construction path after clear (not the process-static Default cache).
            var trace = ShellBlankRaceDiagnostics.CreateDefault();
            Assert.False(trace.Enabled);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", priorRace);
        }
    }

    [Fact]
    public void shell_blank_race_diagnostics_create_default_writes_through_shell_file_log()
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-shell-blank-default-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        var priorRoot = Environment.GetEnvironmentVariable("CHECKPOINT_SHELL_DATA");
        var priorRace = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
        try
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", root);
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", "1");
            var trace = ShellBlankRaceDiagnostics.CreateDefault();
            Assert.True(trace.Enabled);
            trace.LogPresentOffline("present-offline-enter", "panel-unavailable", "about:blank", false);
            var logPath = Path.Combine(root, "logs", $"shell-{DateTime.Now:yyyyMMdd}.log");
            Assert.True(File.Exists(logPath));
            var text = File.ReadAllText(logPath);
            Assert.Contains("SHELL-BLANK-RACE", text, StringComparison.Ordinal);
            Assert.Contains("phase=present-offline-enter", text, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", priorRoot);
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", priorRace);
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch
            {
            }
        }
    }
}
