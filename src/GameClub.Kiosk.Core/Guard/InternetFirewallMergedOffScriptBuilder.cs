using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GameClub.Kiosk.Core.Guard;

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
New-NetFirewallRule -DisplayName ""$group - Server"" -Group $group -Direction Outbound -Action Allow -Protocol TCP -RemoteAddress $ips -RemotePort $port | Out-Null
{InternetFirewallDhcpAllowRule.NewNetFirewallRuleInvocation}
if ('{extraProgramsSemicolon}' -ne '') {{
  foreach ($p in '{extraProgramsSemicolon}'.Split(';')) {{
    if ($p) {{ New-NetFirewallRule -DisplayName ""$group - $p"" -Group $group -Direction Outbound -Action Allow -Program $p | Out-Null }}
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
try {{
  $rules = @(Get-NetFirewallRule -Group $group -ErrorAction Stop)
}} catch {{
  if ($_.CategoryInfo.Category -eq 'ObjectNotFound' -or $_.FullyQualifiedErrorId -like 'CmdletizationQuery_NotFound*') {{
    $rules = @()
  }} else {{
    throw
  }}
}}
$out = foreach ($r in $rules) {{
  $addr = Get-NetFirewallAddressFilter -AssociatedNetFirewallRule $r -ErrorAction Stop
  $port = Get-NetFirewallPortFilter -AssociatedNetFirewallRule $r -ErrorAction Stop
  $app = Get-NetFirewallApplicationFilter -AssociatedNetFirewallRule $r -ErrorAction Stop
  @{{
    Name = $r.Name
    DisplayName = $r.DisplayName
    Direction = [string]$r.Direction
    Action = [string]$r.Action
    Enabled = (($r.Enabled -eq $true) -or ($r.Enabled -eq 1) -or ([string]$r.Enabled -ieq 'True'))
    Profile = [string]$r.Profile
    Program = if ($app -and $app.Program) {{ [string]$app.Program }} else {{ 'Any' }}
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
$profOut = foreach ($prof in @('Domain','Private','Public')) {{
  $a = Get-NetFirewallProfile -Name $prof -ErrorAction Stop
  @{{
    Name = $prof
    Enabled = (($a.Enabled -eq $true) -or ($a.Enabled -eq 1) -or ([string]$a.Enabled -ieq 'True'))
    DefaultOutboundAction = [string]$a.DefaultOutboundAction
    AllowLocalFirewallRules = [string]$a.AllowLocalFirewallRules
  }}
}}
@{{ rules = @($out); profiles = @($profOut) }} | ConvertTo-Json -Compress -Depth 5
";

    internal static IReadOnlyList<string> BuildDriftRepairScriptSteps(
        bool profilesNeedBlock,
        IReadOnlyList<InternetFirewallDriftRepairOp> ops)
    {
        if (ops.Count == 0 && !profilesNeedBlock)
        {
            return [];
        }

        var steps = new List<string>();
        var chunk = new StringBuilder();
        var profilesEmitted = false;
        var chunkHasOps = false;

        void FlushChunk()
        {
            if (chunk.Length == 0)
            {
                return;
            }

            chunk.Append("'drift_repair_ok'\n");
            steps.Add(chunk.ToString());
            chunk.Clear();
            chunkHasOps = false;
        }

        void EnsureChunkHeader()
        {
            if (chunk.Length > 0)
            {
                return;
            }

            // Explicit LF so probe and emitted text match on every OS (not Environment.NewLine).
            chunk.Append("$ErrorActionPreference = 'Stop'\n");
            chunk.Append($"$group = '{GroupName}'\n");
            if (profilesNeedBlock && !profilesEmitted)
            {
                chunk.Append("foreach ($prof in @('Domain','Private','Public')) {\n");
                chunk.Append("  Set-NetFirewallProfile -Name $prof -Enabled True -DefaultOutboundAction Block -AllowLocalFirewallRules False -ErrorAction Stop\n");
                chunk.Append("}\n");
                profilesEmitted = true;
            }
        }

        // Chunk by whole repair OP (never flush mid-op). Probe size over the full op text.
        void AppendOp(IReadOnlyList<string> opLines)
        {
            if (opLines.Count == 0)
            {
                return;
            }

            EnsureChunkHeader();
            var opBlock = string.Join("\n", opLines) + "\n";
            var probe = chunk.ToString() + opBlock + "'drift_repair_ok'\n";
            if (!InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(probe) && chunkHasOps)
            {
                FlushChunk();
                EnsureChunkHeader();
            }

            foreach (var line in opLines)
            {
                chunk.Append(line).Append('\n');
            }

            chunkHasOps = true;
        }

        foreach (var op in ops)
        {
            if (op.Kind == InternetFirewallDriftRepairOpKind.Remove)
            {
                AppendOp([BuildRemoveRuleLine(op.Rule.Name)]);
                continue;
            }

            if (op.Kind == InternetFirewallDriftRepairOpKind.Update
                && !string.IsNullOrWhiteSpace(op.LegacyRuleNameToRemove)
                && string.Equals(op.LegacyRuleNameToRemove, op.Rule.Name, StringComparison.Ordinal))
            {
                AppendOp(BuildInPlaceRuleUpdateLines(op.Rule).ToList());
                continue;
            }

            if (op.Kind == InternetFirewallDriftRepairOpKind.Update
                && !string.IsNullOrWhiteSpace(op.LegacyRuleNameToRemove)
                && !string.Equals(op.LegacyRuleNameToRemove, op.Rule.Name, StringComparison.Ordinal))
            {
                AppendOp(
                [
                    BuildNewRuleLine(op.Rule),
                    BuildRemoveRuleLine(op.LegacyRuleNameToRemove!),
                ]);
                continue;
            }

            AppendOp([BuildNewRuleLine(op.Rule)]);
        }

        if (profilesNeedBlock && !profilesEmitted && ops.Count == 0)
        {
            EnsureChunkHeader();
        }

        FlushChunk();
        return steps;
    }

    internal static IEnumerable<string> BuildInPlaceRuleUpdateLines(InternetFirewallOffRuleSnapshot rule)
    {
        var lines = new List<string>();
        var sb = new StringBuilder();
        AppendInPlaceRuleUpdate(sb, rule);
        foreach (var line in sb.ToString().Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            lines.Add(line.TrimEnd('\r'));
        }

        return lines;
    }

    private static string BuildRemoveRuleLine(string ruleName)
    {
        if (!InternetFirewallDriftRuleName.IsSafeForCmdletName(ruleName))
        {
            throw new InvalidOperationException($"Unsafe rule name for Remove-NetFirewallRule: {ruleName}");
        }

        return $"Remove-NetFirewallRule -Name {InternetFirewallPowerShellLiteral.SingleQuoted(ruleName)} -ErrorAction Stop";
    }

    private static string BuildNewRuleLine(InternetFirewallOffRuleSnapshot rule)
    {
        var stableName = InternetFirewallPowerShellLiteral.SingleQuoted(rule.Name);
        var display = InternetFirewallPowerShellLiteral.SingleQuoted(rule.DisplayName);
        var group = InternetFirewallPowerShellLiteral.SingleQuoted(rule.Group);
        if (!string.IsNullOrWhiteSpace(rule.Program))
        {
            var program = InternetFirewallPowerShellLiteral.SingleQuoted(rule.Program);
            return $"New-NetFirewallRule -Name {stableName} -DisplayName {display} -Group {group} -Direction Outbound -Action Allow -Program {program} -ErrorAction Stop | Out-Null";
        }

        if (string.Equals(rule.Protocol, "UDP", StringComparison.OrdinalIgnoreCase))
        {
            var localPort = InternetFirewallPowerShellLiteral.SingleQuoted(rule.LocalPort ?? "68");
            var remotePort = InternetFirewallPowerShellLiteral.SingleQuoted(rule.RemotePort ?? "67");
            return $"New-NetFirewallRule -Name {stableName} -DisplayName {display} -Group {group} -Direction Outbound -Action Allow -Protocol UDP -LocalPort {localPort} -RemotePort {remotePort} -ErrorAction Stop | Out-Null";
        }

        var remoteAddr = InternetFirewallPowerShellLiteral.RemoteAddressArgument(rule.RemoteAddress);
        var remotePortTcp = InternetFirewallPowerShellLiteral.SingleQuoted(rule.RemotePort ?? "5225");
        var localPortTcp = InternetFirewallPowerShellLiteral.SingleQuoted(
            string.IsNullOrWhiteSpace(rule.LocalPort) ? "Any" : rule.LocalPort);
        return $"New-NetFirewallRule -Name {stableName} -DisplayName {display} -Group {group} -Direction Outbound -Action Allow -Protocol TCP -LocalPort {localPortTcp} -RemoteAddress {remoteAddr} -RemotePort {remotePortTcp} -ErrorAction Stop | Out-Null";
    }

    private static void AppendInPlaceRuleUpdate(StringBuilder sb, InternetFirewallOffRuleSnapshot rule)
    {
        var stableName = InternetFirewallPowerShellLiteral.SingleQuoted(rule.Name);
        var display = InternetFirewallPowerShellLiteral.SingleQuoted(rule.DisplayName);
        var enabled = rule.Enabled ? "True" : "False";
        var profile = InternetFirewallPowerShellLiteral.SingleQuoted(
            string.IsNullOrWhiteSpace(rule.Profile) ? "Any" : rule.Profile);
        sb.AppendLine(
            $"Set-NetFirewallRule -Name {stableName} -NewDisplayName {display} -Direction Outbound -Action Allow -Enabled {enabled} -Profile {profile} -ErrorAction Stop");
        sb.AppendLine($"$__gcmRule = Get-NetFirewallRule -Name {stableName} -ErrorAction Stop");
        if (!string.IsNullOrWhiteSpace(rule.Program))
        {
            var program = InternetFirewallPowerShellLiteral.SingleQuoted(rule.Program);
            sb.AppendLine(
                $"Set-NetFirewallApplicationFilter -AssociatedNetFirewallRule $__gcmRule -Program {program} -ErrorAction Stop");
            sb.AppendLine(
                "Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol Any -LocalPort Any -RemotePort Any -ErrorAction Stop");
            sb.AppendLine(
                $"Set-NetFirewallAddressFilter -AssociatedNetFirewallRule $__gcmRule -RemoteAddress {InternetFirewallPowerShellLiteral.RemoteAddressArgument("Any")} -ErrorAction Stop");
            return;
        }

        sb.AppendLine(
            "Set-NetFirewallApplicationFilter -AssociatedNetFirewallRule $__gcmRule -Program Any -ErrorAction Stop");
        if (string.Equals(rule.Protocol, "UDP", StringComparison.OrdinalIgnoreCase))
        {
            var localPort = InternetFirewallPowerShellLiteral.SingleQuoted(rule.LocalPort ?? "68");
            var remotePort = InternetFirewallPowerShellLiteral.SingleQuoted(rule.RemotePort ?? "67");
            sb.AppendLine(
                $"Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol UDP -LocalPort {localPort} -RemotePort {remotePort} -ErrorAction Stop");
            sb.AppendLine(
                $"Set-NetFirewallAddressFilter -AssociatedNetFirewallRule $__gcmRule -RemoteAddress {InternetFirewallPowerShellLiteral.RemoteAddressArgument(rule.RemoteAddress)} -ErrorAction Stop");
            return;
        }

        var remotePortTcp = InternetFirewallPowerShellLiteral.SingleQuoted(rule.RemotePort ?? "5225");
        var localPortTcp = InternetFirewallPowerShellLiteral.SingleQuoted(
            string.IsNullOrWhiteSpace(rule.LocalPort) ? "Any" : rule.LocalPort);
        sb.AppendLine(
            $"Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol TCP -LocalPort {localPortTcp} -RemotePort {remotePortTcp} -ErrorAction Stop");
        sb.AppendLine(
            $"Set-NetFirewallAddressFilter -AssociatedNetFirewallRule $__gcmRule -RemoteAddress {InternetFirewallPowerShellLiteral.RemoteAddressArgument(rule.RemoteAddress)} -ErrorAction Stop");
    }
}
