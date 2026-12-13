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
        var sb = new StringBuilder();
        string? justFits = null;
        while (InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(sb.ToString()))
        {
            justFits = sb.ToString();
            sb.Append('A');
            if (sb.Length > 200_000)
            {
                Assert.Fail("K1R13_F6_MARGIN could not cross Fits boundary");
            }
        }

        var tooLong = sb.ToString();
        Console.WriteLine("K1R13_F6_MARGIN_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_F6_MARGIN_BEFORE_ASSERTS");
        Assert.NotNull(justFits);
        var justMeasure = InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(justFits!);
        var tooMeasure = InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(tooLong);
        Assert.True(
            justMeasure + margin < limit,
            "K1R13_F6_MARGIN justFits measure+margin must be < limit");
        Assert.True(
            tooMeasure + margin >= limit,
            "K1R13_F6_MARGIN tooLong measure+margin must be >= limit");
        Assert.True(
            InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(justFits!),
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

}
