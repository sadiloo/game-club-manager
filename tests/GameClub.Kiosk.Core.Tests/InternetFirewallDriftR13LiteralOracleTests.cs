using System;
using System.IO;
using System.Linq;
using System.Text;
using GameClub.Kiosk.Core.Guard;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftR13LiteralOracleTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;
    private readonly ITestOutputHelper _output;

    public InternetFirewallDriftR13LiteralOracleTests(ITestOutputHelper output) => _output = output;

    public static TheoryData<string, string> LiteralRows => new()
    {
        { "a'b", "'a''b'" },
        { "'''", "''''''''" }, // three quotes → open + six escaped + close = 8 chars of quotes inside... 
        // hand: s = ''' ; Replace ' with '' → '''''' ; wrap → ''''''''
        { @"C:\x$(calc)\a.exe", @"'C:\x$(calc)\a.exe'" },
        { "tick`n", "'tick`n'" },
        { "a\"b'c", "'a\"b''c'" },
    };

    [Theory]
    [MemberData(nameof(LiteralRows))]
    public void single_quoted_literal_rows_are_hard_coded(string payload, string expectedQuoted)
    {
        Console.WriteLine("K1R13_M1_LITERAL_BODY_START");
        _output.WriteLine("K1R13_M1_LITERAL_BODY_START");
        // Prove expected by hand (not from engine): for a'b → 'a''b'
        var rule = new InternetFirewallOffRuleSnapshot(
            Name: "gcm.lit",
            DisplayName: payload,
            Direction: "Outbound",
            Action: "Allow",
            Enabled: true,
            Profile: "Any",
            Program: null,
            Protocol: "TCP",
            LocalPort: null,
            RemotePort: "5225",
            RemoteAddress: "203.0.113.10",
            Group: Group);
        var ops = new[] { new InternetFirewallDriftRepairOp(InternetFirewallDriftRepairOpKind.Add, rule) };
        var script = string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops));
        Console.WriteLine("K1R13_M1_LITERAL_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_M1_LITERAL_BEFORE_ASSERTS");
        Assert.True(
            script.Contains("-DisplayName " + expectedQuoted, StringComparison.Ordinal),
            "K1R13_M1_LITERAL payload=" + payload + " expected fragment -DisplayName " + expectedQuoted);
    }

    [Fact]
    public void injection_display_name_has_no_side_effect_in_pwsh()
    {
        Console.WriteLine("K1R13_M1_NO_SIDE_EFFECT_BODY_START");
        _output.WriteLine("K1R13_M1_NO_SIDE_EFFECT_BODY_START");
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var sentinel = Path.Combine(Path.GetTempPath(), "gcm-m1-sentinel-" + Guid.NewGuid().ToString("N") + ".txt");
        var payload = "x$(New-Item -ItemType File -Path '" + sentinel.Replace("'", "''") + "' -Force)$(calc)";
        var rule = new InternetFirewallOffRuleSnapshot(
            Name: "gcm.lit.inject",
            DisplayName: payload,
            Direction: "Outbound",
            Action: "Allow",
            Enabled: true,
            Profile: "Any",
            Program: null,
            Protocol: "TCP",
            LocalPort: null,
            RemotePort: "5225",
            RemoteAddress: "203.0.113.10",
            Group: Group);
        var ops = new[] { new InternetFirewallDriftRepairOp(InternetFirewallDriftRepairOpKind.Add, rule) };
        var step = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops)[0];
        var script = new StringBuilder(InternetFirewallDriftRepairPwshHarness.BuildEmptyHarness());
        script.AppendLine(step);
        script.AppendLine("Write-Output ('DISPLAY=' + $script:rules['gcm.lit.inject'].DisplayName)");
        Console.WriteLine("K1R13_M1_NO_SIDE_EFFECT_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_M1_NO_SIDE_EFFECT_BEFORE_ASSERTS");
        var run = DriftCapturePesterHost.RunEncoded(ps, script.ToString());
        Assert.Equal(0, run.ExitCode);
        Assert.True(!File.Exists(sentinel), "K1R13_M1_NO_SIDE_EFFECT sentinel must not exist");
        Assert.Contains("DISPLAY=" + payload, run.Stdout, StringComparison.Ordinal);
    }
}
