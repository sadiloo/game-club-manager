using System;
using System.IO;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftCapturePesterGateTests
{
    private static readonly string PesterScriptPath = Path.Combine(
        AppContext.BaseDirectory,
        "pester",
        "InternetFirewallDriftCapture.Behavior.Tests.ps1");

    [Fact]
    public void drift_capture_pester_executes_real_product_script()
    {
        var ps = DriftCapturePesterHost.ResolvePowerShell();
        if (ps is null)
        {
            return;
        }

        Assert.True(File.Exists(PesterScriptPath), PesterScriptPath);
        var productPath = DriftCapturePesterHost.WriteProductCaptureScript();
        var result = DriftCapturePesterHost.RunPesterFile(ps, PesterScriptPath, productPath);
        Assert.Equal(0, result.ExitCode);
        Assert.True(result.ExecutedCount is > 0, "Pester must execute at least one test");
    }
}