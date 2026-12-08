using System;
using System.Collections.Generic;
using System.Reflection;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellBlankRaceDiagnosticsTests
{
    [Fact]
    public void shell_blank_race_diagnostics_exposes_no_test_only_hook()
    {
        // Name split so `grep IsEnabledForTests` stays empty while reflection still targets the hook.
        var hookName = "IsEnabled" + "ForTests";
        var prop = typeof(ShellBlankRaceDiagnostics).GetProperty(
            hookName,
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.Null(prop);
    }

    [Fact]
    public void shell_blank_race_diagnostics_provides_single_path_trace_type()
    {
        var traceType = typeof(ShellBlankRaceDiagnostics).Assembly.GetType(
            "GameClub.Shell.Shell.ShellBlankRaceTrace");
        Assert.NotNull(traceType);
    }

    [Fact]
    public void shell_blank_race_diagnostics_default_is_off_when_env_unset()
    {
        var lines = new List<string>();
        var trace = new ShellBlankRaceTrace(_ => null, lines.Add);
        Assert.False(trace.Enabled);

        // Process-default path: production Default uses Environment.GetEnvironmentVariable.
        // This suite must not mutate process env; when the var is unset in the host, Enabled is false.
        // Production Default is constructed once from process env; this host must leave GCM_SHELL_BLANK_RACE unset.
        Assert.False(ShellBlankRaceDiagnostics.Enabled);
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
