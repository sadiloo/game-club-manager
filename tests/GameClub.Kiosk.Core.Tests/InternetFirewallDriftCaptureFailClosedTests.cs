using System;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftCaptureFailClosedTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    [Fact]
    public void drift_off_pass_runner_failure_sets_elapsed_ms_zero()
    {
        var runner = new FailClosedCaptureRunner(failRun: true);
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_step_runner", result.Outcome);
        Assert.Equal(0, result.ElapsedMs);
    }
}

internal sealed class FailClosedCaptureRunner : IInternetFirewallDriftScriptRunner
{
    private readonly bool _failRun;

    internal FailClosedCaptureRunner(bool failRun = false) => _failRun = failRun;

    public bool ValidateStepFitsCommandLine(string script) => true;

    public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
    {
        stdout = "";
        stderr = "";
        if (_failRun && stepName == "drift_capture")
        {
            return false;
        }

        return true;
    }
}
