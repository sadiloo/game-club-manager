using System;
using System.IO;
using System.Reflection;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

[Collection("shell_blank_race_env")]
public sealed class ShellBlankRaceDiagnosticsTests
{
    [Fact]
    public void shell_blank_race_diagnostics_exposes_no_test_only_hook()
    {
        var prop = typeof(ShellBlankRaceDiagnostics).GetProperty(
            "IsEnabledForTests",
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
    public void shell_blank_race_diagnostics_respects_env_flag_without_call_site_evaluation()
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-shell-blank-unit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        var priorRoot = Environment.GetEnvironmentVariable("CHECKPOINT_SHELL_DATA");
        var priorRace = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
        try
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", root);
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", null);
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", string.Empty);
            Assert.False(ShellBlankRaceDiagnostics.IsEnabledForTests);
            var logPath = Path.Combine(root, "logs", $"shell-{DateTime.Now:yyyyMMdd}.log");
            Assert.False(File.Exists(logPath));

            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", "1");
            Assert.True(ShellBlankRaceDiagnostics.IsEnabledForTests);
            ShellBlankRaceDiagnostics.LogPresentOffline("present-offline-enter", "panel-unavailable", "about:blank", false);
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

[CollectionDefinition("shell_blank_race_env", DisableParallelization = true)]
public sealed class ShellBlankRaceEnvCollection;
