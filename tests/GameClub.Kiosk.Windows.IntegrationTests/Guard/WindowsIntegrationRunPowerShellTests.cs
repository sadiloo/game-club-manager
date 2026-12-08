#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]
[Trait("Category", "PcInternetFirewall")]
public sealed class WindowsIntegrationRunPowerShellTests
{
    [Fact(Timeout = 60_000)]
    public void run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var stdoutMarker = "GCM006_STDOUT_" + Guid.NewGuid().ToString("N");
        var stderrMarker = "GCM006_STDERR_" + Guid.NewGuid().ToString("N");
        var script =
            $"Write-Output '{stdoutMarker}'; [Console]::Error.WriteLine('{stderrMarker}'); exit 1";

        var ex = Assert.Throws<InvalidOperationException>(() =>
            WindowsIntegrationRunPowerShell.Run(script));

        Assert.Contains("PowerShell exit 1", ex.Message);
        Assert.Contains(stdoutMarker, ex.Message);
        Assert.Contains(stderrMarker, ex.Message);
    }

    [Fact(Timeout = 60_000)]
    public void run_non_zero_exit_includes_final_stderr_marker_after_many_lines()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var stdoutMarker = "GCM006_STDOUT_MANY_" + Guid.NewGuid().ToString("N");
        var firstStderrMarker = "GCM006_STDERR_FIRST_" + Guid.NewGuid().ToString("N");
        var finalStderrMarker = "GCM006_STDERR_FINAL_" + Guid.NewGuid().ToString("N");
        var script =
            $"Write-Output '{stdoutMarker}'; "
            + $"[Console]::Error.WriteLine('{firstStderrMarker}'); "
            + "for ($i = 0; $i -lt 500; $i++) { [Console]::Error.WriteLine('line_' + $i); } "
            + $"[Console]::Error.WriteLine('{finalStderrMarker}'); exit 1";

        var ex = Assert.Throws<InvalidOperationException>(() =>
            WindowsIntegrationRunPowerShell.Run(script));

        Assert.Contains(stdoutMarker, ex.Message);
        Assert.Contains(firstStderrMarker, ex.Message);
        Assert.Contains(finalStderrMarker, ex.Message);
    }
}
#endif