using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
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
function Set-NetFirewallApplicationFilter {
  param($AssociatedNetFirewallRule, $Program)
  if ($null -eq $AssociatedNetFirewallRule) { throw ""Cannot validate argument on parameter 'AssociatedNetFirewallRule'. The argument is null."" }
  if ($Program -eq 'Any') { $script:rules[$AssociatedNetFirewallRule.Name].Program = '' } else { $script:rules[$AssociatedNetFirewallRule.Name].Program = $Program }
}
function Set-NetFirewallPortFilter {
  param($AssociatedNetFirewallRule, $Protocol, $LocalPort, $RemotePort)
  if ($null -eq $AssociatedNetFirewallRule) { throw ""Cannot validate argument on parameter 'AssociatedNetFirewallRule'. The argument is null."" }
  $name = $AssociatedNetFirewallRule.Name
  $r = $script:rules[$name]
  $script:rules[$name] = [pscustomobject]@{ Name=$r.Name; DisplayName=$r.DisplayName; Program=$r.Program; Protocol=$Protocol; LocalPort=$LocalPort; RemotePort=$RemotePort; RemoteAddress=$r.RemoteAddress; Direction=$r.Direction; Action=$r.Action; Enabled=$r.Enabled; Profile=$r.Profile; Group=$r.Group }
}
function Set-NetFirewallAddressFilter {
  param($AssociatedNetFirewallRule, $RemoteAddress)
  if ($null -eq $AssociatedNetFirewallRule) { throw ""Cannot validate argument on parameter 'AssociatedNetFirewallRule'. The argument is null."" }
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

    /// <summary>
    /// File-backed harness for multi-process repair steps. Rejects null -AssociatedNetFirewallRule
    /// the same way Windows NetSecurity cmdlets do.
    /// </summary>
    internal static string BuildFileBackedHarness(string statePath)
    {
        var escaped = statePath.Replace("'", "''");
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine($"$script:statePath = '{escaped}'");
        sb.AppendLine(@"
$script:rules = @{}
function Save-GcmState {
  $arr = @()
  foreach ($k in $script:rules.Keys) {
    $r = $script:rules[$k]
    $arr += [pscustomobject]@{
      Name=[string]$r.Name; DisplayName=[string]$r.DisplayName; Direction=[string]$r.Direction; Action=[string]$r.Action
      Enabled=[bool]$r.Enabled; Profile=[string]$r.Profile; Program=$(if ($null -eq $r.Program) { $null } else { [string]$r.Program })
      Protocol=[string]$r.Protocol; LocalPort=$(if ($null -eq $r.LocalPort) { $null } else { [string]$r.LocalPort })
      RemotePort=$(if ($null -eq $r.RemotePort) { $null } else { [string]$r.RemotePort })
      RemoteAddress=[string]$r.RemoteAddress; Group=[string]$r.Group
    }
  }
  ($arr | ConvertTo-Json -Depth 5 -Compress) | Set-Content -LiteralPath $script:statePath -Encoding utf8
}
function Load-GcmState {
  $script:rules = @{}
  if (-not (Test-Path -LiteralPath $script:statePath)) { return }
  $raw = Get-Content -Raw -LiteralPath $script:statePath
  if ([string]::IsNullOrWhiteSpace($raw)) { return }
  $arr = $raw | ConvertFrom-Json
  if ($null -eq $arr) { return }
  if ($arr -isnot [System.Array]) { $arr = @($arr) }
  foreach ($r in $arr) {
    $script:rules[[string]$r.Name] = [pscustomobject]@{
      Name=[string]$r.Name; DisplayName=[string]$r.DisplayName; Program=$r.Program; Protocol=[string]$r.Protocol
      LocalPort=$r.LocalPort; RemotePort=$r.RemotePort; RemoteAddress=[string]$r.RemoteAddress
      Direction=[string]$r.Direction; Action=[string]$r.Action; Enabled=[bool]$r.Enabled
      Profile=[string]$r.Profile; Group=[string]$r.Group
    }
  }
}
Load-GcmState
function New-NetFirewallRule {
  param($Name, $DisplayName, $Group, $Direction, $Action, $Program, $Protocol, $LocalPort, $RemotePort, $RemoteAddress, $ErrorAction)
  $script:rules[[string]$Name] = [pscustomobject]@{ Name=[string]$Name; DisplayName=[string]$DisplayName; Program=$Program; Protocol=$Protocol; LocalPort=$LocalPort; RemotePort=$RemotePort; RemoteAddress=$(if ($RemoteAddress -is [System.Array]) { ($RemoteAddress -join ',') } else { [string]$RemoteAddress }); Direction=$Direction; Action=$Action; Enabled=$true; Profile='Any'; Group=[string]$Group }
  Save-GcmState
  return $script:rules[[string]$Name]
}
function Remove-NetFirewallRule { param($Name, $ErrorAction) $null = $script:rules.Remove([string]$Name); Save-GcmState }
function Set-NetFirewallRule {
  param($Name, $NewDisplayName, $Direction, $Action, $Enabled, $Profile, $ErrorAction)
  if (-not $script:rules.ContainsKey($Name)) { throw ""missing $Name"" }
  $r = $script:rules[$Name]
  $en = if ($null -ne $Enabled) { [bool]::Parse([string]$Enabled) } else { $r.Enabled }
  $script:rules[$Name] = [pscustomobject]@{ Name=$r.Name; DisplayName=$(if ($NewDisplayName) { $NewDisplayName } else { $r.DisplayName }); Program=$r.Program; Protocol=$r.Protocol; LocalPort=$r.LocalPort; RemotePort=$r.RemotePort; RemoteAddress=$r.RemoteAddress; Direction=$(if ($Direction) { $Direction } else { $r.Direction }); Action=$(if ($Action) { $Action } else { $r.Action }); Enabled=$en; Profile=$(if ($Profile) { $Profile } else { $r.Profile }); Group=$r.Group }
  Save-GcmState
}
function Set-NetFirewallApplicationFilter {
  param($AssociatedNetFirewallRule, $Program)
  if ($null -eq $AssociatedNetFirewallRule) { throw ""Cannot validate argument on parameter 'AssociatedNetFirewallRule'. The argument is null."" }
  $name = $AssociatedNetFirewallRule.Name
  $r = $script:rules[$name]
  $prog = if ($Program -eq 'Any') { $null } else { $Program }
  $script:rules[$name] = [pscustomobject]@{ Name=$r.Name; DisplayName=$r.DisplayName; Program=$prog; Protocol=$r.Protocol; LocalPort=$r.LocalPort; RemotePort=$r.RemotePort; RemoteAddress=$r.RemoteAddress; Direction=$r.Direction; Action=$r.Action; Enabled=$r.Enabled; Profile=$r.Profile; Group=$r.Group }
  Save-GcmState
}
function Set-NetFirewallPortFilter {
  param($AssociatedNetFirewallRule, $Protocol, $LocalPort, $RemotePort)
  if ($null -eq $AssociatedNetFirewallRule) { throw ""Cannot validate argument on parameter 'AssociatedNetFirewallRule'. The argument is null."" }
  $name = $AssociatedNetFirewallRule.Name
  $r = $script:rules[$name]
  $script:rules[$name] = [pscustomobject]@{ Name=$r.Name; DisplayName=$r.DisplayName; Program=$r.Program; Protocol=$Protocol; LocalPort=$LocalPort; RemotePort=$RemotePort; RemoteAddress=$r.RemoteAddress; Direction=$r.Direction; Action=$r.Action; Enabled=$r.Enabled; Profile=$r.Profile; Group=$r.Group }
  Save-GcmState
}
function Set-NetFirewallAddressFilter {
  param($AssociatedNetFirewallRule, $RemoteAddress)
  if ($null -eq $AssociatedNetFirewallRule) { throw ""Cannot validate argument on parameter 'AssociatedNetFirewallRule'. The argument is null."" }
  $name = $AssociatedNetFirewallRule.Name
  $r = $script:rules[$name]
  $ra = if ($RemoteAddress -is [System.Array]) { ($RemoteAddress -join ',') } else { [string]$RemoteAddress }
  $script:rules[$name] = [pscustomobject]@{ Name=$r.Name; DisplayName=$r.DisplayName; Program=$r.Program; Protocol=$r.Protocol; LocalPort=$r.LocalPort; RemotePort=$r.RemotePort; RemoteAddress=$ra; Direction=$r.Direction; Action=$r.Action; Enabled=$r.Enabled; Profile=$r.Profile; Group=$r.Group }
  Save-GcmState
}
function Get-NetFirewallRule { param($Name, $ErrorAction) if ($script:rules.ContainsKey($Name)) { return $script:rules[$Name] } throw 'missing' }
function Set-NetFirewallProfile { param($Name, $Enabled, $DefaultOutboundAction, $AllowLocalFirewallRules, $ErrorAction) }
");
        return sb.ToString();
    }

    internal static void WriteStateFile(string path, IReadOnlyList<InternetFirewallOffRuleSnapshot> rules)
    {
        var arr = rules.Select(r => new Dictionary<string, object?>
        {
            ["Name"] = r.Name,
            ["DisplayName"] = r.DisplayName,
            ["Direction"] = r.Direction,
            ["Action"] = r.Action,
            ["Enabled"] = r.Enabled,
            ["Profile"] = r.Profile,
            ["Program"] = r.Program,
            ["Protocol"] = r.Protocol,
            ["LocalPort"] = r.LocalPort,
            ["RemotePort"] = r.RemotePort,
            ["RemoteAddress"] = r.RemoteAddress,
            ["Group"] = r.Group,
        }).ToList();
        File.WriteAllText(path, JsonSerializer.Serialize(arr));
    }

    internal static IReadOnlyList<InternetFirewallOffRuleSnapshot> ReadStateFile(string path)
    {
        var raw = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(raw);
        var list = new List<InternetFirewallOffRuleSnapshot>();
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            string? GetStr(string name)
                => el.TryGetProperty(name, out var p) && p.ValueKind != JsonValueKind.Null ? p.GetString() : null;
            bool GetBool(string name)
                => el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;

            list.Add(new InternetFirewallOffRuleSnapshot(
                Name: GetStr("Name") ?? "",
                DisplayName: GetStr("DisplayName") ?? "",
                Direction: GetStr("Direction") ?? "Outbound",
                Action: GetStr("Action") ?? "Allow",
                Enabled: GetBool("Enabled"),
                Profile: GetStr("Profile") ?? "Any",
                Program: GetStr("Program"),
                Protocol: GetStr("Protocol") ?? "Any",
                LocalPort: GetStr("LocalPort"),
                RemotePort: GetStr("RemotePort"),
                RemoteAddress: GetStr("RemoteAddress") ?? "Any",
                Group: GetStr("Group") ?? ""));
        }

        return list;
    }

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
