using System;
using System.Text;
using GameClub.Kiosk.Core.Guard;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallEncodedBudgetTests
{
    private readonly ITestOutputHelper _output;

    public InternetFirewallEncodedBudgetTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void budget_measures_quoted_powershell_exe_file_name()
    {
        Console.WriteLine("K1R13_F6_QUOTED_BODY_START");
        _output.WriteLine("K1R13_F6_QUOTED_BODY_START");
        var script = "Write-Output 1";
        var measured = InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(script);
        var expected = "\"powershell.exe\"".Length
            + 1
            + InternetPowerShellEncodedCommandBudget.PowerShellPrefix.Length
            + InternetPowerShellEncodedCommandBudget.EncodeScript(script).Length;
        Console.WriteLine("K1R13_F6_QUOTED_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_F6_QUOTED_BEFORE_ASSERTS");
        Assert.True(measured == expected, "K1R13_F6_QUOTED measured=" + measured + " expected=" + expected);
    }

    [Fact]
    public void budget_fits_uses_safety_margin_at_boundary()
    {
        Console.WriteLine("K1R13_F6_MARGIN_BODY_START");
        _output.WriteLine("K1R13_F6_MARGIN_BODY_START");
        // FitsWindowsLimit is true exactly when Measure + margin < 32767.
        var margin = InternetPowerShellEncodedCommandBudget.WindowsCommandLineSafetyMarginChars;
        Assert.True(margin >= 64, "K1R13_F6_MARGIN margin must be >= 64");
        var limit = InternetPowerShellEncodedCommandBudget.WindowsMaxCommandLineChars;
        var maxFitMeasure = limit - margin - 1;
        var justFits = BuildScriptWithMeasuredLength(maxFitMeasure);
        var tooLong = BuildScriptWithMeasuredLength(maxFitMeasure + 1);
        Console.WriteLine("K1R13_F6_MARGIN_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_F6_MARGIN_BEFORE_ASSERTS");
        Assert.True(
            InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(justFits) == maxFitMeasure,
            "K1R13_F6_MARGIN justFits measure mismatch");
        Assert.True(
            InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(justFits),
            "K1R13_F6_MARGIN justFits must Fit");
        Assert.True(
            !InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(tooLong),
            "K1R13_F6_MARGIN tooLong must not Fit");
    }

    [Fact]
    public void drift_repair_chunks_use_lf_only_no_cr()
    {
        Console.WriteLine("K1R13_F6_LF_ONLY_BODY_START");
        _output.WriteLine("K1R13_F6_LF_ONLY_BODY_START");
        var desired = InternetFirewallOffDesiredRules.Build(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            ["203.0.113.10"],
            5225,
            ["C:\\Games\\a.exe", "C:\\Games\\b.exe"]);
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, []);
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(true, ops);
        Console.WriteLine("K1R13_F6_LF_ONLY_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_F6_LF_ONLY_BEFORE_ASSERTS");
        foreach (var step in steps)
        {
            Assert.True(
                !step.Contains('\r'),
                "K1R13_F6_LF_ONLY chunk must not contain carriage return");
        }
    }

    private static string BuildScriptWithMeasuredLength(int targetMeasure)
    {
        // Binary search a payload of 'A's so MeasureFullCommandLineLength == targetMeasure.
        var lo = 0;
        var hi = Math.Max(targetMeasure, 8);
        string? best = null;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            var candidate = new string('A', mid);
            var m = InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(candidate);
            if (m == targetMeasure)
            {
                return candidate;
            }

            if (m < targetMeasure)
            {
                best = candidate;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        // Fallback: grow from best
        var sb = new StringBuilder(best ?? "");
        while (InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(sb.ToString()) < targetMeasure)
        {
            sb.Append('A');
        }

        while (InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(sb.ToString()) > targetMeasure
               && sb.Length > 0)
        {
            sb.Length--;
        }

        Assert.Equal(targetMeasure, InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(sb.ToString()));
        return sb.ToString();
    }
}
