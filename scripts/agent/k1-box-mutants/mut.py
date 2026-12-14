import sys, subprocess, re, os
W='/workspace/gate-k1-r8/mut/'
L='/workspace/gate-k1-r8-logs/mutants/'
G=W+'src/GameClub.Kiosk.Core/Guard/'
T=W+'tests/GameClub.Kiosk.Core.Tests/'
D=G+'InternetFirewallDriftDomain.cs'; S=G+'InternetFirewallMergedOffScriptBuilder.cs'; P=G+'InternetFirewallOffDriftPass.cs'
PF=G+'InternetFirewallOffProfileDrift.cs'
GT=T+'InternetFirewallDriftCapturePesterGateTests.cs'; PH=T+'DriftCapturePesterHost.cs'
INV=W+'scripts/windows/Invoke-CheckpointPesterFile.ps1'
M=[
('F1_capture_drops_remoteaddress',S,'RemoteAddress = if ($addr) {{','RemoteAddress = if ($false) {{'),
('F2_capture_drops_protocol',S,"Protocol = if ($port) {{ [string]$port.Protocol }} else {{ '' }}","Protocol = ''"),
('F3_capture_drops_program',S,"Program = if ($app -and $app.Program) {{ [string]$app.Program }} else {{ 'Any' }}","Program = 'Any'"),
('F4_capture_remoteport_from_local',S,'RemotePort = if ($port) {{ [string]$port.RemotePort }}','RemotePort = if ($port) {{ [string]$port.LocalPort }}'),
('F5_capture_localport_dropped',S,'LocalPort = if ($port) {{ [string]$port.LocalPort }} else {{ $null }}','LocalPort = $null'),
('F6_capture_enabled_always_true',S,"Enabled = (($r.Enabled -eq $true) -or ($r.Enabled -eq 1) -or ([string]$r.Enabled -ieq 'True'))","Enabled = $true"),
('F7_capture_profile_always_any',S,'Profile = [string]$r.Profile',"Profile = 'Any'"),
('F8_capture_action_allow',S,'Action = [string]$r.Action',"Action = 'Allow'"),
('F9_capture_direction_outbound',S,'Direction = [string]$r.Direction',"Direction = 'Outbound'"),
('F10_capture_group_dropped',S,'Group = [string]$r.Group',"Group = 'Checkpoint Internet Off'"),
('F11_capture_profile_enabled_true',S,"Enabled = (($a.Enabled -eq $true) -or ($a.Enabled -eq 1) -or ([string]$a.Enabled -ieq 'True'))","Enabled = $true"),
('F12_capture_profile_outbound_block',S,'DefaultOutboundAction = [string]$a.DefaultOutboundAction',"DefaultOutboundAction = 'Block'"),
('F13_capture_profile_allowlocal_false',S,'AllowLocalFirewallRules = [string]$a.AllowLocalFirewallRules',"AllowLocalFirewallRules = 'False'"),
('K4_compare_ignores_program',D,'&& FieldMatch("Program", desired, actual)','&& true'),
('K5_compare_ignores_protocol',D,'&& FieldMatch("Protocol", desired, actual)','&& true'),
('K6_compare_ignores_ports',D,'&& FieldMatch("LocalPort", desired, actual)\n            && FieldMatch("RemotePort", desired, actual)','&& true'),
('K7_compare_ignores_action',D,'&& FieldMatch("Action", desired, actual)','&& true'),
('K8_compare_ignores_direction',D,'&& FieldMatch("Direction", desired, actual)','&& true'),
('K9_compare_ignores_group_field',D,'&& FieldMatch("Group", desired, actual)','&& true'),
('K11_setsmatch_allows_duplicate_display',D,'if (sameDisplay.Count != 1)','if (sameDisplay.Count < 1)'),
('K12_profiles_ignore_allowlocal',PF,'if (!string.Equals(match.AllowLocalFirewallRules, "False", StringComparison.OrdinalIgnoreCase)\n                && match.AllowLocalFirewallRules != "0")','if (System.Environment.ProcessId < 0)'),
('K15_profiles_missing_profile_ok',PF,'if (match is null)\n            {\n                return false;\n            }','if (match is null)\n            {\n                continue;\n            }'),
('R6_steps_legacy_remove_before_new',S,'''                AppendLine(BuildNewRuleLine(op.Rule));
                AppendLine(BuildRemoveRuleLine(op.LegacyRuleNameToRemove!));''','''                AppendLine(BuildRemoveRuleLine(op.LegacyRuleNameToRemove!));
                AppendLine(BuildNewRuleLine(op.Rule));'''),
('R7_steps_remove_silently_continue',S,'-ErrorAction Stop";\n    }\n\n    private static string BuildNewRuleLine','-ErrorAction SilentlyContinue";\n    }\n\n    private static string BuildNewRuleLine'),
('R9_steps_eap_not_stop',S,'''            chunk.AppendLine("$ErrorActionPreference = 'Stop'");''','''            chunk.AppendLine("$ErrorActionPreference = 'Continue'");'''),
('R13_steps_remove_ops_first',P,'var ops = new List<InternetFirewallDriftRepairOp>(InternetFirewallDriftCompare.PlanRepair(desired, actualRules));','var ops = new List<InternetFirewallDriftRepairOp>(InternetFirewallDriftCompare.PlanRepair(desired, actualRules).OrderBy(o => o.Kind == InternetFirewallDriftRepairOpKind.Remove ? 0 : 1));'),
('R14_repair_empty_is_noop',P,'''                InternetFirewallDriftPassResultKind.Failed,
                "apply_failed:drift_repair_empty",''','''                InternetFirewallDriftPassResultKind.Noop,
                "apply_failed:drift_repair_empty",'''),
('C2_profile_query_silently_continue',S,'$a = Get-NetFirewallProfile -Name $prof -ErrorAction Stop\n  @{{\n    Name = $prof','$a = Get-NetFirewallProfile -Name $prof -ErrorAction SilentlyContinue\n  @{{\n    Name = $prof'),
('C3_capture_parse_fail_is_noop',P,'''        if (!TryParseCapture(captureOut, out var actualRules, out var actualProfiles))
        {''','''        if (!TryParseCapture(captureOut, out var actualRules, out var actualProfiles))
        {
            if (System.Environment.ProcessId > 0) return new InternetFirewallDriftPassResult(InternetFirewallDriftPassResultKind.Noop, "noop", sw.ElapsedMilliseconds, stepCount);'''),
('G1_gate_exec_count_not_asserted',GT,'result.ExecutedCount == 5,','true,'),
('G2_gate_ignores_pester_exit',GT,'result.ExitCode == 0,','true,'),
('G3_invoker_never_throws',INV,'throw "Invoke-CheckpointPesterFile: FAILED (','Write-Host "Invoke-CheckpointPesterFile: FAILED ('),
('G4a_invoker_allows_skips',INV,' -or $r.PassedCount -ne $r.TotalCount -or $r.SkippedCount -gt 0) {',') {'),
('G4b_gate_skipped_not_asserted',GT,'result.SkippedCount == 0,','true,'),
('G6_gate_missing_pwsh_returns_empty_not_throw',PH,'throw new InvalidOperationException(reason);','return "";'),
('B2m_display_double_quoted',S,'var display = InternetFirewallPowerShellLiteral.SingleQuoted(rule.DisplayName);\n        var group = InternetFirewallPowerShellLiteral.SingleQuoted(rule.Group);','var display = "\\"" + rule.DisplayName.Replace("\\"", "`\\"") + "\\"";\n        var group = InternetFirewallPowerShellLiteral.SingleQuoted(rule.Group);'),
('B1m_normprogram_no_any',D,'if (string.IsNullOrEmpty(v) || string.Equals(v, "Any", StringComparison.OrdinalIgnoreCase))','if (string.IsNullOrEmpty(v))'),
('B4m_enabled_missing_defaults_true',D,'if (!TryReadRequiredBool(el, "Enabled", out var enabled))\n        {\n            return false;\n        }','TryReadRequiredBool(el, "Enabled", out var enabled);\n        if (!el.TryGetProperty("Enabled", out _)) { enabled = true; }'),
('B4m_displayname_missing_dropped',D,'if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(displayName))\n        {\n            return false;\n        }','if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(displayName))\n        {\n            rule = default!; return true;\n        }'),
('Wm_wildcard_guard_removed',G+'InternetFirewallDriftRuleName.cs',"=> !string.IsNullOrEmpty(name) && name.IndexOfAny(['*', '?', '[']) < 0;","=> !string.IsNullOrEmpty(name);"),
]
sys.path.insert(0,L)
from mut_extra import extra
M+=extra(S,D,G)
mid=sys.argv[1]
ent=[m for m in M if m[0]==mid]
if not ent: sys.exit('unknown '+mid)
_,f,old,new=ent[0]
s=open(f,encoding='utf-8').read()
if s.count(old)!=1: sys.exit('ANCHOR_COUNT %d for %s'%(s.count(old),mid))
open(f,'w',encoding='utf-8').write(s.replace(old,new,1))
print('applied',mid)
