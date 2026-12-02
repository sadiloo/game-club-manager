using System;
using System.Collections.Generic;
using System.IO;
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
            return $"New-NetFirewallRule -Name '{stableName}' -DisplayName \"{display}\" -Group '{group}' -Direction Outbound -Action Allow -Program '{program}' -ErrorAction Stop | Out-Null";
        }

        if (string.Equals(rule.Protocol, "UDP", StringComparison.OrdinalIgnoreCase))
        {
            var localPort = rule.LocalPort ?? "68";
            var remotePort = rule.RemotePort ?? "67";
            return $"New-NetFirewallRule -Name '{stableName}' -DisplayName \"{display}\" -Group '{group}' -Direction Outbound -Action Allow -Protocol UDP -LocalPort {localPort} -RemotePort {remotePort} -ErrorAction Stop | Out-Null";
        }

        return $"New-NetFirewallRule -Name '{stableName}' -DisplayName \"{display}\" -Group '{group}' -Direction Outbound -Action Allow -Protocol TCP -RemoteAddress {remoteAddr} -RemotePort {rule.RemotePort} -ErrorAction Stop | Out-Null";
    }

    private static void AppendInPlaceRuleUpdate(StringBuilder sb, InternetFirewallOffRuleSnapshot rule)
    {
        var stableName = rule.Name.Replace("'", "''");
        var display = rule.DisplayName.Replace("\"", "`\"");
        var enabled = rule.Enabled ? "True" : "False";
        var profile = string.IsNullOrWhiteSpace(rule.Profile) ? "Any" : rule.Profile.Replace("'", "''");
        sb.AppendLine(
            $"Set-NetFirewallRule -Name '{stableName}' -NewDisplayName \"{display}\" -Direction Outbound -Action Allow -Enabled {enabled} -Profile {profile} -ErrorAction Stop");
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
        => BuildDriftOffPassSyncScript(desired, omitCompareFields: null);

    internal static string BuildDriftOffPassSyncScript(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        ISet<string>? omitCompareFields)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine($"$group = '{GroupName}'");
        sb.AppendLine("$__passSw = [System.Diagnostics.Stopwatch]::StartNew()");
        sb.AppendLine("$__writeCount = 0");
        AppendScopedLocalhostCleanupBlock(sb);
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine("[Console]::Error.WriteLine('LOCALHOST_CLEANUP=' + $__localhostCleanup)");
        sb.AppendLine("$__profilesNeedBlock = $false");
        sb.AppendLine("foreach ($prof in @('Domain','Private','Public')) {");
        sb.AppendLine("  $a = Get-NetFirewallProfile -Name $prof -ErrorAction SilentlyContinue");
        sb.AppendLine("  if ($a) {");
        sb.AppendLine("    if ($a.DefaultOutboundAction.ToString() -ne 'Block') { $__profilesNeedBlock = $true }");
        sb.AppendLine("    if ([string]$a.Enabled -notin @('True','1')) { $__profilesNeedBlock = $true }");
        sb.AppendLine("    if ([string]$a.AllowLocalFirewallRules -notin @('False','0')) { $__profilesNeedBlock = $true }");
        sb.AppendLine("  }");
        sb.AppendLine("  $l = Get-NetFirewallProfile -PolicyStore localhost -Name $prof -ErrorAction SilentlyContinue");
        sb.AppendLine("  if ($l -and $l.DefaultOutboundAction.ToString() -eq 'Block') { $__profilesNeedBlock = $true }");
        sb.AppendLine("}");

        var stableCsv = string.Join(",", desired.Select(d => $"'{d.Name.Replace("'", "''")}'"));
        sb.AppendLine($"$__stable = @({stableCsv})");

        InternetFirewallDriftRuleContent.AppendDriftPassScriptHelperFunctions(sb);
        var profileFnEmitted = true;
        var ruleIndex = 0;
        foreach (var d in desired)
        {
            AppendDriftRuleCompareAndRepair(sb, d, ruleIndex, omitCompareFields, ref profileFnEmitted);
            ruleIndex++;
        }
        sb.AppendLine("$__extraInGroup = $false");
        sb.AppendLine("foreach ($__scan in @(Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue)) {");
        sb.AppendLine("  if ($__stable -notcontains $__scan.Name) { $__extraInGroup = $true; break }");
        sb.AppendLine("}");
        sb.AppendLine("if ($__extraInGroup) {");
        sb.AppendLine("  foreach ($__rule in @(Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue)) {");
        sb.AppendLine("    if ($__stable -contains $__rule.Name) { continue }");
        sb.AppendLine("    try {");
        sb.AppendLine("      Remove-NetFirewallRule -Name $__rule.Name -ErrorAction Stop");
        sb.AppendLine("      $__writeCount++");
        sb.AppendLine("    } catch {");
        sb.AppendLine("      'apply_failed:' + $__rule.Name");
        sb.AppendLine("      exit 0");
        sb.AppendLine("    }");
        sb.AppendLine("  }");
        sb.AppendLine("}");

        sb.AppendLine("if ($__profilesNeedBlock) {");
        sb.AppendLine("  foreach ($prof in @('Domain','Private','Public')) {");
        sb.AppendLine("    try {");
        sb.AppendLine("      Set-NetFirewallProfile -Name $prof -Enabled True -DefaultOutboundAction Block -AllowLocalFirewallRules False -ErrorAction Stop");
        sb.AppendLine("      $__writeCount++");
        sb.AppendLine("    } catch {");
        sb.AppendLine("      'apply_failed:profile_' + $prof");
        sb.AppendLine("      exit 0");
        sb.AppendLine("    }");
        sb.AppendLine("  }");
        sb.AppendLine("}");

        sb.AppendLine("if ($__writeCount -gt 0) {");
        sb.AppendLine("  foreach ($prof in @('Domain','Private','Public')) {");
        sb.AppendLine("    $p = Get-NetFirewallProfile -Name $prof -ErrorAction SilentlyContinue");
        sb.AppendLine("    if (-not $p) { 'apply_failed:verify_profile_' + $prof; exit 0 }");
        sb.AppendLine("    if ([string]$p.Enabled -notin @('True','1')) { 'apply_failed:verify_profile_' + $prof; exit 0 }");
        sb.AppendLine("    if ([string]$p.AllowLocalFirewallRules -notin @('False','0')) { 'apply_failed:verify_profile_' + $prof; exit 0 }");
        sb.AppendLine("    if ($p.DefaultOutboundAction.ToString() -ne 'Block') { 'apply_failed:verify_profile_' + $prof; exit 0 }");
        sb.AppendLine("  }");
        ruleIndex = 0;
        foreach (var d in desired)
        {
            AppendPostWriteRuleVerify(sb, d, ruleIndex, ref profileFnEmitted);
            ruleIndex++;
        }

        sb.AppendLine("}");

        sb.AppendLine("$__passSw.Stop()");
        sb.AppendLine("[Console]::Error.WriteLine('DRIFT_PASS_ELAPSED_MS=' + $__passSw.ElapsedMilliseconds)");
        sb.AppendLine("[Console]::Error.WriteLine('DRIFT_WRITE_COUNT=' + $__writeCount)");
        sb.AppendLine("[Console]::Error.WriteLine('LOCALHOST_CLEANUP=' + $__localhostCleanup)");
        sb.AppendLine("'drift_repair_ok'");
        return sb.ToString();
    }

    private static void AppendScopedLocalhostCleanupBlock(StringBuilder sb)
    {
        sb.AppendLine("$__localhostCleanup = & {");
        sb.AppendLine("  $ErrorActionPreference = 'SilentlyContinue'");
        sb.AppendLine($"  $group = '{GroupName}'");
        sb.AppendLine("  try {");
        sb.AppendLine("    Remove-NetFirewallRule -PolicyStore localhost -Group $group -ErrorAction SilentlyContinue");
        sb.AppendLine("    foreach ($prof in @('Domain','Private','Public')) {");
        sb.AppendLine("      $p = Get-NetFirewallProfile -PolicyStore localhost -Name $prof -ErrorAction SilentlyContinue");
        sb.AppendLine("      if ($p -and $p.DefaultOutboundAction.ToString() -eq 'Block') {");
        sb.AppendLine("        Set-NetFirewallProfile -PolicyStore localhost -Name $prof -DefaultOutboundAction NotConfigured -AllowLocalFirewallRules NotConfigured -ErrorAction SilentlyContinue");
        sb.AppendLine("      }");
        sb.AppendLine("    }");
        sb.AppendLine("    return 'ok'");
        sb.AppendLine("  } catch {");
        sb.AppendLine("    return ('cleanup_failed:' + $_.Exception.Message)");
        sb.AppendLine("  }");
        sb.AppendLine("}");
    }

    private static void AppendDriftRuleCompareAndRepair(
        StringBuilder sb,
        InternetFirewallOffRuleSnapshot desired,
        int ruleIndex,
        ISet<string>? omitCompareFields,
        ref bool profileFnEmitted)
    {
        var stable = desired.Name.Replace("'", "''");
        var display = desired.DisplayName.Replace("'", "''");
        var flag = $"$__ruleNeedsRepair_{ruleIndex}";
        var groupRemoveNew = $"$__groupRemoveNew_{ruleIndex}";
        var omitted = omitCompareFields ?? new HashSet<string>(StringComparer.Ordinal);
        sb.AppendLine("$__legacy = @()");
        sb.AppendLine($"{flag} = $false");
        sb.AppendLine($"{groupRemoveNew} = $false");
        sb.AppendLine($"$__r = Get-NetFirewallRule -Name '{stable}' -ErrorAction SilentlyContinue");
        sb.AppendLine("if (-not $__r) {");
        sb.AppendLine($"  $__legacy = @(Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue | Where-Object {{ $_.DisplayName -eq '{display}' -and $_.Name -ne '{stable}' }})");
        sb.AppendLine($"  {flag} = $true");
        sb.AppendLine("}");
        sb.AppendLine("else {");
        InternetFirewallDriftRuleContent.AppendPowerShellMismatchCheck(
            sb,
            desired,
            flag,
            "$__r",
            ref profileFnEmitted,
            omitted,
            groupRemoveNew);
        sb.AppendLine("}");
        sb.AppendLine($"if ({flag}) {{");
        sb.AppendLine("  try {");
        sb.AppendLine($"    if (-not $__r) {{");
        sb.AppendLine($"      {BuildNewRuleLine(desired)}");
        sb.AppendLine($"    }} elseif ({groupRemoveNew}) {{");
        sb.AppendLine($"      Remove-NetFirewallRule -Name '{stable}' -ErrorAction Stop");
        sb.AppendLine($"      {BuildNewRuleLine(desired)}");
        sb.AppendLine("    } else {");
        var inner = new StringBuilder();
        AppendInPlaceRuleUpdate(inner, desired);
        sb.Append(inner);
        sb.AppendLine("    }");
        sb.AppendLine("    if ($__legacy -and $__legacy.Count -gt 0) {");
        sb.AppendLine("      foreach ($__leg in $__legacy) {");
        sb.AppendLine("        if ($__stable -contains $__leg.Name) { continue }");
        sb.AppendLine("        Remove-NetFirewallRule -Name $__leg.Name -ErrorAction Stop");
        sb.AppendLine("      }");
        sb.AppendLine("    }");
        sb.AppendLine("    $__writeCount++");
        sb.AppendLine("  } catch {");
        sb.AppendLine($"    'apply_failed:{stable}'");
        sb.AppendLine("    exit 0");
        sb.AppendLine("  }");
        sb.AppendLine("}");
    }

    private static void AppendPostWriteRuleVerify(
        StringBuilder sb,
        InternetFirewallOffRuleSnapshot desired,
        int ruleIndex,
        ref bool profileFnEmitted)
    {
        var stable = desired.Name.Replace("'", "''");
        var flag = $"$__verifyFail_{ruleIndex}";
        sb.AppendLine($"{flag} = $false");
        sb.AppendLine($"$__r = Get-NetFirewallRule -Name '{stable}' -ErrorAction SilentlyContinue");
        sb.AppendLine("if (-not $__r) {");
        sb.AppendLine($"  {flag} = $true");
        sb.AppendLine("}");
        sb.AppendLine("else {");
        InternetFirewallDriftRuleContent.AppendPowerShellMismatchCheck(
            sb,
            desired,
            flag,
            "$__r",
            ref profileFnEmitted);
        sb.AppendLine("}");
        sb.AppendLine($"if ({flag}) {{ 'apply_failed:verify_{stable}'; exit 0 }}");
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

/// <summary>Shared drift OFF pass PowerShell process command-line builder (Guard runner + Core.Tests).</summary>
internal static class InternetPowerShellDriftFileInvocation
{
    internal const string PowerShellExeFileName = "powershell.exe";

    internal static string BuildFileArguments(string scriptPath)
        => $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{scriptPath}\"";

    internal static string BuildDriftOffPassProcessCommandLine(string scriptDirectoryPs, string[] extraAllowPrograms)
    {
        var desired = InternetFirewallOffDesiredRules.Build(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            ["203.0.113.10"],
            5225,
            extraAllowPrograms);
        _ = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var scriptPath = Path.Combine(scriptDirectoryPs, Guid.NewGuid().ToString("N") + ".ps1");
        return PowerShellExeFileName + " " + BuildFileArguments(scriptPath);
    }

    internal static string DefaultProgramDataScriptDirectoryPs =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Checkpoint",
            "guard",
            "ps");
}

internal static class InternetPowerShellGpoExecutionPolicy
{
    internal static string? TryGetBlockedReason(string? machinePolicy, string? userPolicy, int? machineEnableScripts = null, int? userEnableScripts = null)
    {
        if (machineEnableScripts == 0 || userEnableScripts == 0)
        {
            return "execution_policy_blocked:ScriptsDisabled";
        }

        if (Blocks(machinePolicy))
        {
            return "execution_policy_blocked:" + machinePolicy;
        }

        if (Blocks(userPolicy))
        {
            return "execution_policy_blocked:" + userPolicy;
        }

        return null;
    }

    private static bool Blocks(string? policy)
        => string.Equals(policy, "AllSigned", StringComparison.OrdinalIgnoreCase)
           || string.Equals(policy, "Restricted", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Atomic script write and stale orphan sweep (Guard runner + Core.Tests on Linux).</summary>
internal static class InternetPowerShellScriptDirectoryMaintenance
{
    internal static void SweepStaleScriptFiles(string scriptDirectory, DateTime utcNow, TimeSpan minAge)
    {
        if (!Directory.Exists(scriptDirectory))
        {
            return;
        }

        var cutoff = utcNow - minAge;
        foreach (var pattern in new[] { "*.ps1", "*.tmp" })
        {
            foreach (var file in Directory.EnumerateFiles(scriptDirectory, pattern))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < cutoff)
                    {
                        File.Delete(file);
                    }
                }
                catch
                {
                    /* best effort */
                }
            }
        }
    }

    internal static (string? FinalPath, string? TempPath) WriteScriptFileAtomic(
        string scriptDirectory,
        string body,
        Action? throwBeforeMove)
    {
        Directory.CreateDirectory(scriptDirectory);
        var finalName = Path.Combine(scriptDirectory, $"{Guid.NewGuid():N}.ps1");
        var tempName = finalName + ".tmp";
        try
        {
            File.WriteAllText(tempName, body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            throwBeforeMove?.Invoke();
            File.Move(tempName, finalName);
            tempName = null;
            return (finalName, null);
        }
        finally
        {
            TryDeleteFile(tempName);
            if (tempName is not null)
            {
                TryDeleteFile(finalName);
            }
        }
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            /* best effort */
        }
    }
}