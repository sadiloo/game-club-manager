using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace GameClub.Kiosk.Core.Guard;

/// <summary>Stable PowerShell rule <c>-Name</c> values (identity only; rule content unchanged).</summary>
public static class InternetFirewallCheckpointRuleNames
{
    internal const string Server = "gcm.CheckpointInternetOff.Server";
    internal const string Dhcp = "gcm.CheckpointInternetOff.Dhcp";

    internal static string Program(string programPath)
    {
        using var sha = SHA256.Create();
        var hashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(programPath));
        var hash = BitConverter.ToString(hashBytes).Replace("-", string.Empty);
        return "gcm.CheckpointInternetOff.Program." + hash.Substring(0, 32);
    }
}

/// <summary>PowerShell fragments for merged internet-OFF apply (shared with Guard; tested on Linux via Core.Tests).</summary>
internal static class InternetFirewallMergedOffScriptBuilder
{
    internal const string GroupName = "Checkpoint Internet Off";

    internal static string BuildApplyOffScript(
        string[] serverIps,
        int serverPort,
        string[] extraAllowPrograms,
        bool throwAfterProfilesBeforeVerify = false)
    {
        var extra = string.Join(";", extraAllowPrograms.Select(p => p.Replace("'", "''")));
        var ips = string.Join(",", serverIps.Select(ip => $"'{ip.Replace("'", "''")}'"));
        var seamThrow = throwAfterProfilesBeforeVerify
            ? "throw \"apply_failed:verification:test_seam_after_profiles\""
            : "";
        const string phaseSwInit = @"
$__gcmPhaseSw = [System.Diagnostics.Stopwatch]::StartNew()
";
        const string phaseAfterCleanup = @"
$__gcmCleanupMs = $__gcmPhaseSw.ElapsedMilliseconds
$__gcmPhaseSw.Restart()
";
        const string phaseAfterOffBody = @"
$__gcmOffMs = $__gcmPhaseSw.ElapsedMilliseconds
$__gcmPhaseSw.Restart()
";
        const string phaseAfterReadback = @"
$__gcmReadbackMs = $__gcmPhaseSw.ElapsedMilliseconds
[Console]::Error.WriteLine(""PHASES cleanup_ms=$__gcmCleanupMs off_ms=$__gcmOffMs readback_ms=$__gcmReadbackMs"")
";
        var offBody = BuildOffBody(ips, serverPort, extra, seamThrow);
        return phaseSwInit
            + BuildLocalhostCleanupScript()
            + phaseAfterCleanup
            + offBody
            + phaseAfterOffBody
            + BuildReadbackEmitScript()
            + phaseAfterReadback;
    }

    internal static string BuildOffBody(string ipsCsv, int serverPort, string extraProgramsSemicolon, string seamThrow)
        => $@"
$ErrorActionPreference = 'Stop'
$ips = @({ipsCsv})
$port = {serverPort}
$group = '{GroupName}'
try {{
  $existing = @(Get-NetFirewallRule -Group $group -ErrorAction Stop)
}} catch {{
  if ($_.CategoryInfo.Category -eq 'ObjectNotFound' -or $_.FullyQualifiedErrorId -like 'CmdletizationQuery_NotFound*') {{
    $existing = @()
  }} else {{
    throw
  }}
}}
if ($existing.Count -gt 0) {{
  $existing | Remove-NetFirewallRule -ErrorAction Stop
}}
New-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}' -DisplayName ""$group - Server"" -Group $group -Direction Outbound -Action Allow -Protocol TCP -RemoteAddress $ips -RemotePort $port | Out-Null
{InternetFirewallDhcpAllowRule.NewNetFirewallRuleInvocation}
    if ('{extraProgramsSemicolon}' -ne '') {{
  foreach ($p in '{extraProgramsSemicolon}'.Split(';')) {{
    if ($p) {{
      $progHash = [BitConverter]::ToString([System.Security.Cryptography.SHA256]::Create().ComputeHash([System.Text.Encoding]::UTF8.GetBytes($p))).Replace('-','').Substring(0,32)
      $progName = ""gcm.CheckpointInternetOff.Program.$progHash""
      New-NetFirewallRule -Name $progName -DisplayName ""$group - $p"" -Group $group -Direction Outbound -Action Allow -Program $p | Out-Null
    }}
  }}
}}
$profilesBlocked = $false
try {{
  foreach ($prof in @('Domain','Private','Public')) {{
    Set-NetFirewallProfile -Name $prof -Enabled True -DefaultOutboundAction Block -AllowLocalFirewallRules False -ErrorAction Stop
  }}
  $profilesBlocked = $true
  {seamThrow}
}} catch {{
  if ($profilesBlocked) {{
    foreach ($prof in @('Domain','Private','Public')) {{
      Set-NetFirewallProfile -Name $prof -DefaultOutboundAction NotConfigured -AllowLocalFirewallRules NotConfigured -ErrorAction SilentlyContinue
    }}
  }}
  try {{
    Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue
  }} catch {{ }}
  throw
}}
'firewall_script_ok'
";

    internal static string BuildResetScriptBody()
        => $@"
$ErrorActionPreference = 'Stop'
$group = '{GroupName}'
Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction Stop
foreach ($prof in @('Domain','Private','Public')) {{
  Set-NetFirewallProfile -Name $prof -DefaultOutboundAction NotConfigured -AllowLocalFirewallRules NotConfigured -ErrorAction Stop
}}
'firewall_script_ok'
";

    internal static string BuildLocalhostCleanupScript()
        => $@"
$ErrorActionPreference = 'SilentlyContinue'
$group = '{GroupName}'
Remove-NetFirewallRule -PolicyStore localhost -Group $group -ErrorAction SilentlyContinue
foreach ($prof in @('Domain','Private','Public')) {{
  $p = Get-NetFirewallProfile -PolicyStore localhost -Name $prof -ErrorAction SilentlyContinue
  if ($p -and $p.DefaultOutboundAction.ToString() -eq 'Block') {{
    Set-NetFirewallProfile -PolicyStore localhost -Name $prof -DefaultOutboundAction NotConfigured -AllowLocalFirewallRules NotConfigured -ErrorAction SilentlyContinue
  }}
}}
";

    internal static string BuildReadbackEmitScript()
        => $@"
$group = '{GroupName}'
$activeOut = @()
$localOut = @()
foreach ($prof in @('Domain','Private','Public')) {{
  $a = Get-NetFirewallProfile -Name $prof -ErrorAction SilentlyContinue
  $activeOut += if ($a) {{ $a.DefaultOutboundAction.ToString() }} else {{ 'missing' }}
  $l = Get-NetFirewallProfile -PolicyStore localhost -Name $prof -ErrorAction SilentlyContinue
  $localOut += if ($l) {{ $l.DefaultOutboundAction.ToString() }} else {{ 'missing' }}
}}
$activeRules = @(Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue)
$localRules = @(Get-NetFirewallRule -PolicyStore localhost -Group $group -ErrorAction SilentlyContinue)
@{{ activeOut = $activeOut; localOut = $localOut; activeRuleCount = $activeRules.Count; localRuleCount = $localRules.Count }} | ConvertTo-Json -Compress
";

    internal static string BuildDriftCaptureRulesScript()
        => $@"
$ErrorActionPreference = 'Stop'
$group = '{GroupName}'
$rules = @(Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue)
$out = foreach ($r in $rules) {{
  $addr = Get-NetFirewallAddressFilter -AssociatedNetFirewallRule $r -ErrorAction SilentlyContinue
  $port = Get-NetFirewallPortFilter -AssociatedNetFirewallRule $r -ErrorAction SilentlyContinue
  $app = Get-NetFirewallApplicationFilter -AssociatedNetFirewallRule $r -ErrorAction SilentlyContinue
  @{{
    Name = $r.Name
    DisplayName = $r.DisplayName
    Direction = [string]$r.Direction
    Action = [string]$r.Action
    Enabled = (($r.Enabled -eq $true) -or ($r.Enabled -eq 1) -or ([string]$r.Enabled -ieq 'True'))
    Profile = [string]$r.Profile
    Program = if ($app -and $app.Program) {{ [string]$app.Program }} else {{ $null }}
    Protocol = if ($port) {{ [string]$port.Protocol }} else {{ '' }}
    LocalPort = if ($port) {{ [string]$port.LocalPort }} else {{ $null }}
    RemotePort = if ($port) {{ [string]$port.RemotePort }} else {{ $null }}
    RemoteAddress = if ($addr) {{
      $ra = $addr.RemoteAddress
      if ($null -eq $ra) {{ '' }}
      elseif ($ra -is [System.Array]) {{ ($ra | ForEach-Object {{ [string]$_ }}) -join ',' }}
      else {{ [string]$ra -replace '\s+', ',' }}
    }} else {{ '' }}
    Group = [string]$r.Group
  }}
}}
@{{ rules = @($out) }} | ConvertTo-Json -Compress -Depth 5
";

    internal static string BuildDriftRepairScriptBody(
        bool profilesNeedBlock,
        IReadOnlyList<InternetFirewallDriftRepairOp> ops)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine($"$group = '{GroupName}'");
        if (profilesNeedBlock)
        {
            sb.AppendLine("foreach ($prof in @('Domain','Private','Public')) {");
            sb.AppendLine("  Set-NetFirewallProfile -Name $prof -Enabled True -DefaultOutboundAction Block -AllowLocalFirewallRules False -ErrorAction Stop");
            sb.AppendLine("}");
        }

        foreach (var op in ops)
        {
            if (op.Kind == InternetFirewallDriftRepairOpKind.Remove)
            {
                var name = op.Rule.Name.Replace("'", "''");
                sb.AppendLine($"Remove-NetFirewallRule -Name '{name}' -ErrorAction Stop");
                continue;
            }

            if (op.Kind == InternetFirewallDriftRepairOpKind.Update
                && !string.IsNullOrWhiteSpace(op.LegacyRuleNameToRemove)
                && string.Equals(op.LegacyRuleNameToRemove, op.Rule.Name, StringComparison.Ordinal))
            {
                AppendInPlaceRuleUpdate(sb, op.Rule);
                continue;
            }

            if (op.Kind == InternetFirewallDriftRepairOpKind.Update
                && !string.IsNullOrWhiteSpace(op.LegacyRuleNameToRemove)
                && !string.Equals(op.LegacyRuleNameToRemove, op.Rule.Name, StringComparison.Ordinal))
            {
                sb.AppendLine(BuildNewRuleLine(op.Rule));
                var legacy = op.LegacyRuleNameToRemove!.Replace("'", "''");
                sb.AppendLine($"Remove-NetFirewallRule -Name '{legacy}' -ErrorAction Stop");
                continue;
            }

            sb.AppendLine(BuildNewRuleLine(op.Rule));
        }

        sb.AppendLine("'drift_repair_ok'");
        return sb.ToString();
    }

    private static string BuildNewRuleLine(InternetFirewallOffRuleSnapshot rule)
    {
        var display = rule.DisplayName.Replace("\"", "`\"");
        var group = rule.Group.Replace("'", "''");
        var remoteAddr = rule.RemoteAddress.Replace("'", "''");
        var stableName = rule.Name.Replace("'", "''");
        if (!string.IsNullOrWhiteSpace(rule.Program))
        {
            var program = rule.Program!.Replace("'", "''");
            return $"New-NetFirewallRule -Name '{stableName}' -DisplayName \"{display}\" -Group '{group}' -Direction Outbound -Action Allow -Program '{program}' | Out-Null";
        }

        if (string.Equals(rule.Protocol, "UDP", StringComparison.OrdinalIgnoreCase))
        {
            var localPort = rule.LocalPort ?? "68";
            var remotePort = rule.RemotePort ?? "67";
            return $"New-NetFirewallRule -Name '{stableName}' -DisplayName \"{display}\" -Group '{group}' -Direction Outbound -Action Allow -Protocol UDP -LocalPort {localPort} -RemotePort {remotePort} | Out-Null";
        }

        return $"New-NetFirewallRule -Name '{stableName}' -DisplayName \"{display}\" -Group '{group}' -Direction Outbound -Action Allow -Protocol TCP -RemoteAddress {remoteAddr} -RemotePort {rule.RemotePort} | Out-Null";
    }

    private static void AppendInPlaceRuleUpdate(StringBuilder sb, InternetFirewallOffRuleSnapshot rule)
    {
        var stableName = rule.Name.Replace("'", "''");
        var display = rule.DisplayName.Replace("\"", "`\"");
        var enabled = rule.Enabled ? "True" : "False";
        var profile = string.IsNullOrWhiteSpace(rule.Profile) ? "Any" : rule.Profile.Replace("'", "''");
        sb.AppendLine(
            $"Set-NetFirewallRule -Name '{stableName}' -DisplayName \"{display}\" -Direction Outbound -Action Allow -Enabled {enabled} -Profile {profile} -ErrorAction Stop");
        if (!string.IsNullOrWhiteSpace(rule.Program))
        {
            var program = rule.Program!.Replace("'", "''");
            sb.AppendLine(
                $"$__gcmRule = Get-NetFirewallRule -Name '{stableName}' -ErrorAction Stop");
            sb.AppendLine(
                $"Set-NetFirewallApplicationFilter -AssociatedNetFirewallRule $__gcmRule -Program '{program}' -ErrorAction Stop");
            return;
        }

        if (string.Equals(rule.Protocol, "UDP", StringComparison.OrdinalIgnoreCase))
        {
            var localPort = rule.LocalPort ?? "68";
            var remotePort = rule.RemotePort ?? "67";
            sb.AppendLine($"$__gcmRule = Get-NetFirewallRule -Name '{stableName}' -ErrorAction Stop");
            sb.AppendLine(
                $"Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol UDP -LocalPort {localPort} -RemotePort {remotePort} -ErrorAction Stop");
            return;
        }

        var remoteAddr = rule.RemoteAddress.Replace("'", "''");
        var remotePortTcp = rule.RemotePort ?? "5225";
        sb.AppendLine($"$__gcmRule = Get-NetFirewallRule -Name '{stableName}' -ErrorAction Stop");
        sb.AppendLine(
            $"Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol TCP -RemotePort {remotePortTcp} -ErrorAction Stop");
        sb.AppendLine(
            $"Set-NetFirewallAddressFilter -AssociatedNetFirewallRule $__gcmRule -RemoteAddress {remoteAddr} -ErrorAction Stop");
    }

    internal static string BuildDriftOffPassSyncScript(IReadOnlyList<InternetFirewallOffRuleSnapshot> desired)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine($"$group = '{GroupName}'");
        sb.AppendLine("$__passSw = [System.Diagnostics.Stopwatch]::StartNew()");
        sb.AppendLine(BuildLocalhostCleanupScript());
        sb.AppendLine("$__localhostCleanup = 'ok'");
        sb.AppendLine("$__profilesNeedBlock = $false");
        sb.AppendLine("foreach ($prof in @('Domain','Private','Public')) {");
        sb.AppendLine("  $a = Get-NetFirewallProfile -Name $prof -ErrorAction SilentlyContinue");
        sb.AppendLine("  if ($a -and $a.DefaultOutboundAction.ToString() -ne 'Block') { $__profilesNeedBlock = $true }");
        sb.AppendLine("  $l = Get-NetFirewallProfile -PolicyStore localhost -Name $prof -ErrorAction SilentlyContinue");
        sb.AppendLine("  if ($l -and $l.DefaultOutboundAction.ToString() -eq 'Block') { $__profilesNeedBlock = $true }");
        sb.AppendLine("}");

        foreach (var d in desired)
        {
            var stable = d.Name.Replace("'", "''");
            sb.AppendLine($"$__r = Get-NetFirewallRule -Name '{stable}' -ErrorAction SilentlyContinue");
            sb.AppendLine("if (-not $__r) {");
            sb.AppendLine(BuildNewRuleLine(d));
            sb.AppendLine("}");
            sb.AppendLine("else {");
            var inner = new StringBuilder();
            AppendInPlaceRuleUpdate(inner, d);
            sb.Append(inner);
            sb.AppendLine("}");
        }

        var stableCsv = string.Join(",", desired.Select(d => $"'{d.Name.Replace("'", "''")}'"));
        sb.AppendLine($"$__stable = @({stableCsv})");
        sb.AppendLine("foreach ($__rule in @(Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue)) {");
        sb.AppendLine("  if ($__stable -contains $__rule.Name) { continue }");
        sb.AppendLine("  Remove-NetFirewallRule -Name $__rule.Name -ErrorAction Stop");
        sb.AppendLine("}");

        sb.AppendLine("if ($__profilesNeedBlock) {");
        sb.AppendLine("  foreach ($prof in @('Domain','Private','Public')) {");
        sb.AppendLine("    Set-NetFirewallProfile -Name $prof -Enabled True -DefaultOutboundAction Block -AllowLocalFirewallRules False -ErrorAction Stop");
        sb.AppendLine("  }");
        sb.AppendLine("}");

        sb.AppendLine("$__passSw.Stop()");
        sb.AppendLine("[Console]::Out.WriteLine('DRIFT_PASS_ELAPSED_MS=' + $__passSw.ElapsedMilliseconds)");
        sb.AppendLine("[Console]::Out.WriteLine('LOCALHOST_CLEANUP=' + $__localhostCleanup)");
        sb.AppendLine("'drift_repair_ok'");
        return sb.ToString();
    }

    internal static string BuildDriftOffPassScriptFromOps(
        IReadOnlyList<InternetFirewallDriftRepairOp> repairOps,
        bool profilesNeedBlock)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine($"$group = '{GroupName}'");
        sb.AppendLine("$__passSw = [System.Diagnostics.Stopwatch]::StartNew()");
        sb.AppendLine(BuildLocalhostCleanupScript());
        sb.AppendLine("$__localhostCleanup = 'ok'");
        sb.Append(BuildDriftRepairScriptBody(profilesNeedBlock, repairOps));
        sb.AppendLine("$__passSw.Stop()");
        sb.AppendLine("[Console]::Out.WriteLine('DRIFT_PASS_ELAPSED_MS=' + $__passSw.ElapsedMilliseconds)");
        sb.AppendLine("[Console]::Out.WriteLine('LOCALHOST_CLEANUP=' + $__localhostCleanup)");
        return sb.ToString();
    }
}