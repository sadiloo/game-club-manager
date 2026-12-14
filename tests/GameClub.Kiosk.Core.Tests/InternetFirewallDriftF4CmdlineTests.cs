using System;
using System.Linq;
using System.Text;
using GameClub.Kiosk.Core.Guard;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftF4CmdlineTests
{
    private readonly ITestOutputHelper _output;

    public InternetFirewallDriftF4CmdlineTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void drift_repair_harness_plus_step_file_runner_command_line_under_windows_limit()
    {
        Console.WriteLine("K1R13_F4_CMDLINE_TOO_LONG_BODY_START");
        _output.WriteLine("K1R13_F4_CMDLINE_TOO_LONG_BODY_START");
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        // Simulate the long Windows pwsh path length in the measure (product uses full path on CI).
        var windowsPwshPath = @"C:\Program Files\PowerShell\7\pwsh.exe";
        var desired = InternetFirewallOffDesiredRules.Build(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            ["203.0.113.10"],
            5225,
            Enumerable.Range(0, 40).Select(i => $@"C:\Vendor{i}\App{i}.exe").ToArray());
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, []).ToList();
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(true, ops);
        Assert.True(steps.Count > 1, "precondition: plan splits");
        Console.WriteLine("K1R13_F4_CMDLINE_TOO_LONG_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_F4_CMDLINE_TOO_LONG_BEFORE_ASSERTS");
        foreach (var step in steps)
        {
            var harnessPlus = InternetFirewallDriftRepairPwshHarness.BuildEmptyHarness() + "\n" + step + "\nWrite-RuleState\n";
            var len = DriftCapturePesterHost.MeasureHarnessStepCommandLineLength(windowsPwshPath, harnessPlus);
            Assert.True(
                len < 32_767,
                "K1R13_F4_CMDLINE_TOO_LONG harness+step cmdline=" + len);
        }

        _ = ps;
    }
}
