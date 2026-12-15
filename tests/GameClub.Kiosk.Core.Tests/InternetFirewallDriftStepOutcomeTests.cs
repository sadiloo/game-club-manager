using System;
using GameClub.Kiosk.Core.Guard;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftStepOutcomeTests
{
    private readonly ITestOutputHelper _output;

    public InternetFirewallDriftStepOutcomeTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData("apply_failed:powershell_timeout", true)]
    [InlineData("apply_failed:powershell_cancelled", true)]
    [InlineData("apply_failed:powershell_error:boom", true)]
    [InlineData("drift_repair_ok", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void is_runner_failure_table(string? stdout, bool expected)
    {
        Console.WriteLine("K1R13_B5_RUNNER_BODY_START");
        _output.WriteLine("K1R13_B5_RUNNER_BODY_START");
        Console.WriteLine("K1R13_B5_RUNNER_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_B5_RUNNER_BEFORE_ASSERTS");
        Assert.True(
            InternetFirewallDriftStepOutcome.IsRunnerFailure(stdout) == expected,
            "K1R13_B5_RUNNER stdout=" + stdout + " expected=" + expected);
    }

    [Fact]
    public void drift_pass_returns_step_runner_failed_when_runner_returns_failure_token()
    {
        Console.WriteLine("K1R13_B5_PASS_BODY_START");
        _output.WriteLine("K1R13_B5_PASS_BODY_START");
        var runner = new FailureTokenRunner();
        Console.WriteLine("K1R13_B5_PASS_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_B5_PASS_BEFORE_ASSERTS");
        var result = InternetFirewallOffDriftPass.Run(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            ["203.0.113.10"],
            5225,
            [],
            30_000,
            runner);
        Assert.True(
            result.Kind == InternetFirewallDriftPassResultKind.Failed
            && result.Outcome == "apply_failed:drift_step_runner",
            "K1R13_B5_PASS expected drift_step_runner got " + result.Kind + "/" + result.Outcome);
    }

    private sealed class FailureTokenRunner : IInternetFirewallDriftScriptRunner
    {
        public bool ValidateStepFitsCommandLine(string script) => true;

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            stdout = "apply_failed:powershell_timeout";
            stderr = "";
            return false;
        }
    }
}
