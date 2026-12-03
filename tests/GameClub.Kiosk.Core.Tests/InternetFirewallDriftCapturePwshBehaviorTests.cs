using System;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftCapturePwshBehaviorTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    private static void RequirePwsh(out string psExe)
    {
        psExe = DriftCapturePesterHost.ResolvePowerShell()
            ?? throw new InvalidOperationException("pwsh required for drift capture pwsh behavior tests");
    }

    [Fact]
    public void drift_off_pass_fails_when_product_capture_script_throws_non_object_not_found()
    {
        RequirePwsh(out var ps);
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var prep = @"
function Get-NetFirewallRule { throw [System.UnauthorizedAccessException]::new('denied') }
function Get-NetFirewallProfile { param($Name) [pscustomobject]@{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'} }
";
        var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        Assert.True(run.ExitCode != 0 || run.Stdout.Contains("CAPTURE_FAILED:", StringComparison.Ordinal), run.Stdout + run.Stderr);

        var runner = new PwshProductCaptureRunner(ps, prepMocks: prep);
        var pass = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, pass.Kind);
        Assert.NotEqual("noop", pass.Outcome);
        Assert.NotEqual("repaired", pass.Outcome);
    }

    [Theory]
    [InlineData("Get-NetFirewallAddressFilter", "addr denied")]
    [InlineData("Get-NetFirewallPortFilter", "port denied")]
    [InlineData("Get-NetFirewallApplicationFilter", "app denied")]
    public void drift_off_pass_fails_when_product_capture_filter_throws(string filterName, string message)
    {
        RequirePwsh(out var ps);
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var prep = $@"
function Get-NetFirewallRule {{
  [pscustomobject]@{{ Name='r'; DisplayName='d'; Direction='Outbound'; Action='Allow'; Enabled=$true; Profile='Any'; Group='Checkpoint Internet Off' }}
}}
function Get-NetFirewallProfile {{ param($Name) [pscustomobject]@{{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'}} }}
function Get-NetFirewallAddressFilter {{ [pscustomobject]@{{ RemoteAddress='203.0.113.10' }} }}
function Get-NetFirewallPortFilter {{ [pscustomobject]@{{ Protocol='TCP'; LocalPort=$null; RemotePort='5225' }} }}
function Get-NetFirewallApplicationFilter {{ [pscustomobject]@{{ Program=$null }} }}
function {filterName} {{ throw [System.UnauthorizedAccessException]::new('{message}') }}
";
        var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        Assert.True(run.ExitCode != 0 || run.Stdout.Contains("CAPTURE_FAILED:", StringComparison.Ordinal));

        var runner = new PwshProductCaptureRunner(ps, prepMocks: prep);
        var pass = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, pass.Kind);
    }

    [Fact]
    public void drift_swallow_address_mutant_completes_while_product_script_throws()
    {
        RequirePwsh(out var ps);
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var mutant = DriftCaptureScriptMutators.ApplyFilterSwallowAddress(product);
        var prep = @"
function Get-NetFirewallRule { [pscustomobject]@{ Name='r'; DisplayName='d'; Direction='Outbound'; Action='Allow'; Enabled=$true; Profile='Any'; Group='Checkpoint Internet Off' } }
function Get-NetFirewallProfile { param($Name) [pscustomobject]@{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'} }
function Get-NetFirewallPortFilter { [pscustomobject]@{ Protocol='TCP'; LocalPort=$null; RemotePort='5225' } }
function Get-NetFirewallApplicationFilter { [pscustomobject]@{ Program=$null } }
function Get-NetFirewallAddressFilter { throw [System.UnauthorizedAccessException]::new('addr') }
";
        var prodRun = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        var mutRun = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, mutant, prep);
        Assert.True(prodRun.ExitCode != 0);
        Assert.Equal(0, mutRun.ExitCode);
    }

    [Theory]
    [InlineData("port")]
    [InlineData("app")]
    public void drift_swallow_filter_mutant_completes_while_product_script_throws(string which)
    {
        RequirePwsh(out var ps);
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var mutant = which switch
        {
            "port" => DriftCaptureScriptMutators.ApplyFilterSwallowPort(product),
            "app" => DriftCaptureScriptMutators.ApplyFilterSwallowApp(product),
            _ => throw new ArgumentOutOfRangeException(nameof(which)),
        };
        var prep = which switch
        {
            "port" => @"
function Get-NetFirewallRule { [pscustomobject]@{ Name='r'; DisplayName='d'; Direction='Outbound'; Action='Allow'; Enabled=$true; Profile='Any'; Group='Checkpoint Internet Off' } }
function Get-NetFirewallProfile { param($Name) [pscustomobject]@{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'} }
function Get-NetFirewallAddressFilter { [pscustomobject]@{ RemoteAddress='203.0.113.10' } }
function Get-NetFirewallPortFilter { throw [System.UnauthorizedAccessException]::new('port') }
function Get-NetFirewallApplicationFilter { [pscustomobject]@{ Program=$null } }
",
            "app" => @"
function Get-NetFirewallRule { [pscustomobject]@{ Name='r'; DisplayName='d'; Direction='Outbound'; Action='Allow'; Enabled=$true; Profile='Any'; Group='Checkpoint Internet Off' } }
function Get-NetFirewallProfile { param($Name) [pscustomobject]@{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'} }
function Get-NetFirewallAddressFilter { [pscustomobject]@{ RemoteAddress='203.0.113.10' } }
function Get-NetFirewallPortFilter { [pscustomobject]@{ Protocol='TCP'; LocalPort=$null; RemotePort='5225' } }
function Get-NetFirewallApplicationFilter { throw [System.UnauthorizedAccessException]::new('app') }
",
            _ => throw new ArgumentOutOfRangeException(nameof(which)),
        };
        var prodRun = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        var mutRun = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, mutant, prep);
        Assert.True(prodRun.ExitCode != 0);
        Assert.Equal(0, mutRun.ExitCode);
    }

    private sealed class PwshProductCaptureRunner : IInternetFirewallDriftScriptRunner
    {
        private readonly string _ps;
        private readonly string _prepMocks;

        internal PwshProductCaptureRunner(string ps, string prepMocks)
        {
            _ps = ps;
            _prepMocks = prepMocks;
        }

        public bool ValidateStepFitsCommandLine(string script) => true;

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            stdout = "";
            stderr = "";
            if (stepName != "drift_capture")
            {
                return true;
            }

            var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
            var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(_ps, product, _prepMocks);
            stdout = run.Stdout;
            stderr = run.Stderr;
            return run.ExitCode == 0;
        }
    }
}