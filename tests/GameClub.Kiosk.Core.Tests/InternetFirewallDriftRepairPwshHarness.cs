using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Core.Tests;

internal static class InternetFirewallDriftRepairPwshHarness
{
    internal static string BuildEmptyHarness()
        => @"
$ErrorActionPreference = 'Stop'
$script:rules = @{}
$script:throwOnNew = $false
$script:failRemove = ''
function New-NetFirewallRule {
  param($Name, $DisplayName, $Group, $Direction, $Action, $Program, $Protocol, $LocalPort, $RemotePort, $RemoteAddress, $ErrorAction)
  if ($script:throwOnNew) { throw 'new failed' }
  $script:rules[[string]$Name] = [pscustomobject]@{ Name=[string]$Name; DisplayName=[string]$DisplayName; Program=[string]$Program; Protocol=[string]$Protocol; LocalPort=[string]$LocalPort; RemotePort=[string]$RemotePort; RemoteAddress=[string]$RemoteAddress; Direction=[string]$Direction; Action=[string]$Action; Enabled=$true; Profile='Any'; Group=[string]$Group }
  return $script:rules[[string]$Name]
}
function Remove-NetFirewallRule { param($Name, $ErrorAction) if ($script:failRemove -eq $Name) { throw 'remove blocked' }; $null = $script:rules.Remove([string]$Name) }
function Set-NetFirewallRule {
  param($Name, $NewDisplayName, $Direction, $Action, $Enabled, $Profile, $ErrorAction)
  if (-not $script:rules.ContainsKey($Name)) { throw ""missing $Name"" }
  $r = $script:rules[$Name]
  $script:rules[$Name] = [pscustomobject]@{ Name=$r.Name; DisplayName=$NewDisplayName; Program=$r.Program; Protocol=$r.Protocol; LocalPort=$r.LocalPort; RemotePort=$r.RemotePort; RemoteAddress=$r.RemoteAddress; Direction=$Direction; Action=$Action; Enabled=$true; Profile=$Profile; Group=$r.Group }
}
function Set-NetFirewallApplicationFilter { param($AssociatedNetFirewallRule, $Program) $AssociatedNetFirewallRule | Out-Null; if ($Program -eq 'Any') { $script:rules[$AssociatedNetFirewallRule.Name].Program = '' } else { $script:rules[$AssociatedNetFirewallRule.Name].Program = $Program } }
function Set-NetFirewallPortFilter { param($AssociatedNetFirewallRule, $Protocol, $LocalPort, $RemotePort)
  $name = $AssociatedNetFirewallRule.Name
  $r = $script:rules[$name]
  $script:rules[$name] = [pscustomobject]@{ Name=$r.Name; DisplayName=$r.DisplayName; Program=$r.Program; Protocol=$Protocol; LocalPort=$LocalPort; RemotePort=$RemotePort; RemoteAddress=$r.RemoteAddress; Direction=$r.Direction; Action=$r.Action; Enabled=$r.Enabled; Profile=$r.Profile; Group=$r.Group }
}
function Set-NetFirewallAddressFilter { param($AssociatedNetFirewallRule, $RemoteAddress)
  $name = $AssociatedNetFirewallRule.Name
  $r = $script:rules[$name]
  $ra = if ($RemoteAddress -is [System.Array]) { ($RemoteAddress -join ',') } else { [string]$RemoteAddress }
  $script:rules[$name] = [pscustomobject]@{ Name=$r.Name; DisplayName=$r.DisplayName; Program=$r.Program; Protocol=$r.Protocol; LocalPort=$r.LocalPort; RemotePort=$r.RemotePort; RemoteAddress=$ra; Direction=$r.Direction; Action=$r.Action; Enabled=$r.Enabled; Profile=$r.Profile; Group=$r.Group }
}
function Get-NetFirewallRule { param($Name, $ErrorAction) if ($script:rules.ContainsKey($Name)) { return $script:rules[$Name] } throw 'missing' }
function Set-NetFirewallProfile { param($Name, $Enabled, $DefaultOutboundAction, $AllowLocalFirewallRules, $ErrorAction) }
function Write-RuleState {
  Write-Output ('RULE_COUNT=' + $script:rules.Count)
  foreach ($k in $script:rules.Keys) { Write-Output ('NAME=' + $k) }
}
";

    internal static string BuildStatefulPrefix(
        IReadOnlyDictionary<string, InternetFirewallOffRuleSnapshot> seed,
        bool throwOnNew,
        string? failRemoveName = null)
    {
        var sb = new StringBuilder(BuildEmptyHarness());
        sb.AppendLine($"$script:throwOnNew = ${throwOnNew.ToString().ToLowerInvariant()}");
        sb.AppendLine($"$script:failRemove = '{failRemoveName ?? ""}'");
        foreach (var pair in seed)
        {
            var r = pair.Value;
            sb.AppendLine(
                $"$script:rules['{pair.Key}'] = [pscustomobject]@{{ Name='{r.Name}'; DisplayName='{r.DisplayName.Replace("'", "''")}'; Program='{r.Program ?? ""}'; Protocol='{r.Protocol}'; LocalPort='{r.LocalPort ?? ""}'; RemotePort='{r.RemotePort ?? ""}'; RemoteAddress='{r.RemoteAddress}'; Direction='{r.Direction}'; Action='{r.Action}'; Enabled=${(r.Enabled ? "true" : "false")}; Profile='{r.Profile}'; Group='{r.Group.Replace("'", "''")}' }}");
        }

        sb.AppendLine(
            """
            function Write-RuleState {
              Write-Output ('RULE_COUNT=' + $script:rules.Count)
              foreach ($k in $script:rules.Keys) { Write-Output ('NAME=' + $k) }
              foreach ($k in $script:rules.Keys) {
                if ($script:rules[$k].RemoteAddress -eq 'Any') { Write-Output 'WIDENED=1' }
              }
            }
            """);
        return sb.ToString();
    }

}
