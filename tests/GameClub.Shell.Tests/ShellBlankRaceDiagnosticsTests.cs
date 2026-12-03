using System;
using System.IO;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellBlankRaceDiagnosticsTests
{
    [Fact]
    public void shell_blank_race_diagnostics_is_off_when_env_unset()
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-shell-blank-unit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        var priorRoot = Environment.GetEnvironmentVariable("CHECKPOINT_SHELL_DATA");
        var priorRace = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
        try
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", root);
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", null);
            Assert.False(ShellBlankRaceDiagnostics.IsEnabledForTests);
            ShellBlankRaceDiagnostics.LogPresentOffline("present-offline-enter", "stopped", "about:blank", false);
            ShellBlankRaceDiagnostics.LogNavigationStarting(1, "about:blank", false);
            var logPath = Path.Combine(root, "logs", $"shell-{DateTime.Now:yyyyMMdd}.log");
            Assert.False(File.Exists(logPath));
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

    [Fact]
    public void shell_blank_race_diagnostics_writes_when_env_one()
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-shell-blank-unit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        var priorRoot = Environment.GetEnvironmentVariable("CHECKPOINT_SHELL_DATA");
        var priorRace = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
        try
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", root);
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", "1");
            Assert.True(ShellBlankRaceDiagnostics.IsEnabledForTests);
            ShellBlankRaceDiagnostics.LogPresentOffline("present-offline-enter", "panel-unavailable", "about:blank", false);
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