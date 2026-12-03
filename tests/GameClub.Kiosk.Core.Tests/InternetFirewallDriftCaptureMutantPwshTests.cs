using System;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftCaptureMutantPwshTests
{
    private static string RequirePwsh()
        => DriftCapturePesterHost.ResolvePowerShell()
            ?? throw new InvalidOperationException("pwsh required");

    [Fact]
    public void drift_b6sneaky_mutant_completes_on_access_denied_while_product_throws()
    {
        var ps = RequirePwsh();
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var mutant = DriftCaptureScriptMutators.ApplyB6Sneaky(product);
        var prep = @"
function Get-NetFirewallRule { throw [System.UnauthorizedAccessException]::new('denied') }
function Get-NetFirewallProfile { param($Name) [pscustomobject]@{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'} }
";
        var prod = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        var mut = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, mutant, prep);
        Assert.True(prod.ExitCode != 0);
        Assert.Equal(0, mut.ExitCode);
    }

    [Fact]
    public void drift_group_silently_continue_mutant_completes_while_product_throws()
    {
        var ps = RequirePwsh();
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var mutant = DriftCaptureScriptMutators.ApplyGroupSilentlyContinue(product);
        var prep = @"
function Get-NetFirewallRule {
  $throw = $true
  if ($MyInvocation.Line -match 'SilentlyContinue') { $throw = $false }
  if ($throw) { throw [System.UnauthorizedAccessException]::new('denied') }
  return @()
}
function Get-NetFirewallProfile { param($Name) [pscustomobject]@{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'} }
";
        var prod = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        var mut = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, mutant, prep);
        Assert.True(prod.ExitCode != 0);
        Assert.Equal(0, mut.ExitCode);
    }

    [Theory]
    [InlineData("Get-NetFirewallAddressFilter")]
    [InlineData("Get-NetFirewallPortFilter")]
    [InlineData("Get-NetFirewallApplicationFilter")]
    public void drift_filter_silently_continue_mutant_completes_while_product_throws(string filter)
    {
        var ps = RequirePwsh();
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var mutant = DriftCaptureScriptMutators.ApplyFilterSilentlyContinue(product, filter);
        var prep = $@"
function Get-NetFirewallRule {{ [pscustomobject]@{{ Name='r'; DisplayName='d'; Direction='Outbound'; Action='Allow'; Enabled=$true; Profile='Any'; Group='Checkpoint Internet Off' }} }}
function Get-NetFirewallProfile {{ param($Name) [pscustomobject]@{{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'}} }}
function Get-NetFirewallAddressFilter {{ [pscustomobject]@{{ RemoteAddress='203.0.113.10' }} }}
function Get-NetFirewallPortFilter {{ [pscustomobject]@{{ Protocol='TCP'; LocalPort=$null; RemotePort='5225' }} }}
function Get-NetFirewallApplicationFilter {{ [pscustomobject]@{{ Program=$null }} }}
function {filter} {{
  $throw = $true
  if ($MyInvocation.Line -match 'SilentlyContinue') {{ $throw = $false }}
  if ($throw) {{ throw [System.UnauthorizedAccessException]::new('filter fail') }}
  return $null
}}
";
        var prod = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        var mut = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, mutant, prep);
        Assert.True(prod.ExitCode != 0);
        Assert.Equal(0, mut.ExitCode);
    }
}