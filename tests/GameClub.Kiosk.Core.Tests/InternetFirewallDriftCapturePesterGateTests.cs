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
    public void ci_pc_internet_firewall_filter_excludes_mutant_red_tests()
    {
        static IEnumerable<string> CategoryTraits(Type type)
            => type.GetCustomAttributesData()
                .Where(a => a.AttributeType.Name == "TraitAttribute" && a.ConstructorArguments.Count >= 2)
                .Where(a => (string?)a.ConstructorArguments[0].Value == "Category")
                .Select(a => (string?)a.ConstructorArguments[1].Value ?? "");

        var assembly = typeof(InternetFirewallDriftBoxMutantRedLogTests).Assembly;
        foreach (var type in assembly.GetTypes())
        {
            var categories = CategoryTraits(type).ToList();
            if (!categories.Contains("MutantRed"))
            {
                continue;
            }

            Assert.DoesNotContain("PcInternetFirewall", categories);
            var testCount = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Count(m => m.GetCustomAttributes<FactAttribute>().Any() || m.GetCustomAttributes<TheoryAttribute>().Any());
            Assert.True(testCount > 0, type.FullName);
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
