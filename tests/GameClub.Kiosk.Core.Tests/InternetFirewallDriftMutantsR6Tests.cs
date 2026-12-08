using System;
using System.Linq;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftMutantsR6Tests
{
  private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

  [Fact]
  public void mutant_F7_program_any_norm_killed()
  {
    var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
    var actual = desired[0] with { Program = "Any" };
    var rules = desired.Select((r, i) => i == 0 ? actual : r).ToList();
    Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, rules));
  }

  [Theory]
  [InlineData("DisplayName", "mutated")]
  [InlineData("RemoteAddress", "198.51.100.1")]
  [InlineData("RemotePort", "9999")]
  [InlineData("Protocol", "UDP")]
  public void mutant_compare_field_mismatch_detected(string field, string badValue)
  {
    var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
    var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
    var tampered = field switch
    {
      "DisplayName" => server with { DisplayName = badValue },
      "RemoteAddress" => server with { RemoteAddress = badValue },
      "RemotePort" => server with { RemotePort = badValue },
      "Protocol" => server with { Protocol = badValue },
      _ => server,
    };
    var actual = desired.Select(r => r.Name == server.Name ? tampered : r).ToList();
    Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, actual));
  }

  [Fact]
  public void mutant_C2_capture_parse_failure_is_failed_not_noop()
  {
    var runner = new FailCaptureRunner();
    var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
    Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
    Assert.NotEqual("noop", result.Outcome);
  }

  [Fact]
  public void mutant_R13_repair_steps_never_use_double_quoted_display_name()
  {
    var rule = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, [])[0];
    var ops = new[] { new InternetFirewallDriftRepairOp(InternetFirewallDriftRepairOpKind.Add, rule) };
    var script = string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops));
    Assert.DoesNotContain("-DisplayName \"", script, StringComparison.Ordinal);
  }

  private sealed class FailCaptureRunner : IInternetFirewallDriftScriptRunner
  {
    public bool ValidateStepFitsCommandLine(string script) => true;

    public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
    {
      stdout = stepName == "drift_capture" ? "{not json" : "";
      stderr = "";
      return true;
    }
  }
}
