using System;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class DriftCaptureProcessDrainTests
{
    [Fact]
    public void drift_pwsh_host_drains_large_stderr_without_hang()
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var script = "1..8000 | ForEach-Object { Write-Error \"line $_\" -ErrorAction Continue }; Write-Output 'done'";
        var run = DriftCapturePesterHost.RunEncoded(ps, script);
        Assert.Equal(0, run.ExitCode);
        Assert.Contains("done", run.Stdout, StringComparison.Ordinal);
        Assert.True(run.Stderr.Length > 1000);
    }
}
