using System;
using System.IO;
using System.Text;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// Pure Core launch-plan tests for the InternetPowerShellRunner EncodedCommand vs -File decision.
/// </summary>
public sealed class InternetPowerShellRunnerLaunchTests
{
    [Fact]
    public void launch_chooses_encoded_command_when_script_fits_windows_budget()
    {
        var script = "Write-Output 'ok'";
        Assert.True(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script));
        Assert.Equal(
            InternetPowerShellLaunchKind.EncodedCommand,
            InternetPowerShellLaunch.ChooseKind(script));
        Assert.StartsWith(
            InternetPowerShellEncodedCommandBudget.PowerShellPrefix,
            InternetPowerShellLaunch.BuildEncodedCommandArguments(script),
            StringComparison.Ordinal);
    }

    [Fact]
    public void launch_chooses_temp_file_when_script_exceeds_windows_budget()
    {
        var script = BuildOverBudgetScript();
        Assert.False(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script));
        Assert.Equal(
            InternetPowerShellLaunchKind.TempScriptFile,
            InternetPowerShellLaunch.ChooseKind(script));
    }

    [Fact]
    public void temp_script_is_utf8_bom_wrapped_and_deleted_after_success()
    {
        string? seenPath = null;
        var result = InternetPowerShellLaunch.WithTempScriptUtf8Bom(
            "Write-Output 1",
            path =>
            {
                seenPath = path;
                Assert.True(File.Exists(path));
                var bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length >= 3);
                Assert.Equal(0xEF, bytes[0]);
                Assert.Equal(0xBB, bytes[1]);
                Assert.Equal(0xBF, bytes[2]);
                var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
                Assert.Contains("$ProgressPreference = 'SilentlyContinue'", text, StringComparison.Ordinal);
                Assert.Contains("$InformationPreference = 'SilentlyContinue'", text, StringComparison.Ordinal);
                Assert.Contains("Write-Output 1", text, StringComparison.Ordinal);
                Assert.Contains(
                    "GameClub.Kiosk.Guard",
                    path,
                    StringComparison.OrdinalIgnoreCase);
                return 42;
            });
        Assert.Equal(42, result);
        Assert.False(string.IsNullOrEmpty(seenPath));
        Assert.False(File.Exists(seenPath!));
    }

    [Fact]
    public void temp_script_is_deleted_in_finally_when_use_throws()
    {
        string? seenPath = null;
        var ex = Assert.Throws<InvalidOperationException>(() =>
            InternetPowerShellLaunch.WithTempScriptUtf8Bom<int>(
                "Write-Output 1",
                path =>
                {
                    seenPath = path;
                    Assert.True(File.Exists(path));
                    throw new InvalidOperationException("boom");
                }));
        Assert.Equal("boom", ex.Message);
        Assert.False(string.IsNullOrEmpty(seenPath));
        Assert.False(File.Exists(seenPath!));
    }

    [Fact]
    public void file_arguments_use_executionpolicy_bypass_and_quoted_path()
    {
        var args = InternetPowerShellLaunch.BuildTempFileArguments(@"C:\temp\gcm-x.ps1");
        Assert.Equal(
            "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"C:\\temp\\gcm-x.ps1\"",
            args);
    }

    private static string BuildOverBudgetScript()
    {
        var sb = new StringBuilder();
        sb.AppendLine("$x = @(");
        while (InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(sb.ToString() + ")'end'"))
        {
            sb.Append('\'').Append(new string('A', 200)).Append("',");
            if (sb.Length > 200_000)
            {
                break;
            }
        }

        sb.AppendLine(")'end'");
        Assert.False(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(sb.ToString()));
        return sb.ToString();
    }
}
