using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftCapturePesterGateTests(ITestOutputHelper output)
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
        var marker =
            $"drift_pester_gate total={result.ExecutedCount} skipped={result.SkippedCount} exit={result.ExitCode}";
        output.WriteLine(marker);
        Console.Error.WriteLine(marker);
    }

    [Fact]
    public void ci_yml_filters_list_tests_exclude_mutant_red_logs()
    {
        Console.WriteLine("K1R13_CI_UBUNTU_NOT_EXCLUDED_BODY_START");
        output.WriteLine("K1R13_CI_UBUNTU_NOT_EXCLUDED_BODY_START");
        var ubuntuNet10 = CiYamlMutantRedGuard.UbuntuTestNet10Filter;
        var ubuntuPc = CiYamlMutantRedGuard.UbuntuPcInternetOffFilter;
        var windows = CiYamlMutantRedGuard.WindowsSolutionExcludingIntegrationFilter;
        Console.WriteLine("K1R13_CI_UBUNTU_NOT_EXCLUDED_BEFORE_ASSERTS");
        output.WriteLine("K1R13_CI_UBUNTU_NOT_EXCLUDED_BEFORE_ASSERTS");
        Assert.True(
            ubuntuNet10.Contains("Category!=MutantRed", StringComparison.Ordinal),
            "K1R13_CI_UBUNTU_NOT_EXCLUDED ubuntu test net10 filter must exclude MutantRed: " + ubuntuNet10);
        Assert.Contains("Category!=MutantRed", ubuntuPc, StringComparison.Ordinal);
        Assert.Contains("Category!=MutantRed", windows, StringComparison.Ordinal);

        foreach (var filter in CiYamlMutantRedGuard.AllCoreSelectingFilters)
        {
            var listed = CiYamlMutantRedGuard.ListTestsForFilter(filter);
            Assert.NotEmpty(listed);
            Assert.DoesNotContain(
                listed,
                t => t.Contains(nameof(InternetFirewallDriftBoxMutantRedLogTests), StringComparison.Ordinal)
                    || t.Contains(".red_", StringComparison.Ordinal));
        }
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
