using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class IntegrationRunPowerShellSourceGuardTests
{
    [Fact]
    public void integration_run_powershell_helper_has_no_parameterless_wait_for_exit()
    {
        var path = FindHelperSourcePath();
        var text = File.ReadAllText(path);
        Assert.DoesNotMatch(
            new Regex(@"\bproc\.WaitForExit\(\s*\)", RegexOptions.Multiline),
            text);
        Assert.Contains("CI_INTEGRATION_PWSH_DRAIN_TIMEOUT", text, StringComparison.Ordinal);
        Assert.Contains("ReadToEnd()", text, StringComparison.Ordinal);
        Assert.Contains("Task.WaitAll(new Task[] { stdoutDone.Task, stderrDone.Task }, remainingMs)", text, StringComparison.Ordinal);
    }

    private static string FindHelperSourcePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        const string relative =
            "tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsIntegrationRunPowerShell.cs";
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}
