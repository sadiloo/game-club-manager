using System;
using System.IO;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftCapturePesterGateTests
{
    private static readonly string PesterScriptPath = Path.Combine(
        AppContext.BaseDirectory,
        "pester",
        "InternetFirewallDriftCapture.Behavior.Tests.ps1");

    [Fact]
    public void drift_capture_pester_executes_real_product_script()
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();

        Assert.True(File.Exists(PesterScriptPath), PesterScriptPath);
        var productPath = DriftCapturePesterHost.WriteProductCaptureScript();
        var result = DriftCapturePesterHost.RunPesterFile(ps, PesterScriptPath, productPath);
        Assert.True(
            result.ExitCode == 0,
            $"Pester gate failed exit={result.ExitCode} total={result.ExecutedCount} skipped={result.SkippedCount} stdout={result.Stdout}");
        Assert.True(
            result.ExecutedCount == 5,
            $"Pester total must be 5; got total={result.ExecutedCount} skipped={result.SkippedCount}");
        Assert.True(
            result.SkippedCount == 0,
            $"Pester skipped must be 0; got total={result.ExecutedCount} skipped={result.SkippedCount}");
    }

    [Fact]
    public void drift_resolve_checkpoint_pwsh_fails_when_override_path_missing()
    {
        var ok = DriftCapturePesterHost.TryResolvePowerShell(
            "/nonexistent/checkpoint-pwsh-missing",
            out _,
            out var reason);
        Assert.False(ok);
        Assert.Contains("does not exist", reason, StringComparison.Ordinal);
    }
}