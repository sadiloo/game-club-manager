# S51-K1 red-green log (Rule 2a)

Base: `54ee024` | Implement branch: `cursor/s51-k1-guard-drift-spec-edc1`

| Task | Test(s) | RED (cmd / outcome) | GREEN (cmd / outcome) |
|------|---------|---------------------|----------------------|
| T010 | `drift_repair_*` compare/plan | `--filter FullyQualifiedName~InternetFirewallDrift` failed (no domain) | 26/26 pass |
| T013–T015 | `drift_generated_fragments_set_error_action_stop` | builder methods missing | pass |
| T016–T018 | repair path mock (`drift_off_pass_reports_failure_when_readback_missing_marker`) | orchestration missing | pass |
| T019/T091 | `internet_off_drift_restores_deleted_rule_within_harness_interval` | Windows CI only — wiring was full Apply | CI ONLY after PipeServer drift pass |
| T020–T023 | `drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean` | noop ran repair | pass |
| T030–T032 | `drift_pass_skips_repair_while_on_under_firewall_gate` | policy missing | pass |
| T040–T042 | `drift_off_pass_repairs_disabled_public_profile` | profile drift missing | pass |
| T050–T052 | `drift_generated_fragments_set_error_action_stop` | (same as T013) | pass |
| T053–T055 | `drift_off_pass_reports_failure_when_readback_missing_marker` | verify path | pass |
| T060–T064 | encoded budget + `drift_off_pass_command_too_long_when_single_step_exceeds_limit` | budget helper | pass (0/1/2/10 extras) |
| T070–T072 | `drift_off_pass_logs_elapsed_and_result_on_watchdog` | logging tokens | pass |
| T080 | docs `docs/specs/S51-k1-pc-internet-guard-drift.md` | n/a | added |

## AC-M mutants

| ID | Revert | Kills test | RED log | GREEN-after-revert |
|----|--------|------------|---------|-------------------|
| M-a | Noop path runs `New-NetFirewallRule` step after clean compare | `drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean` | `handoff/k1-impl/mutant-ma-red.log` | `handoff/k1-impl/mutant-ma-mb-green.log` |
| M-b | Remove `ValidateStepFitsCommandLine` gate in `TryInvoke` | `drift_off_pass_command_too_long_when_single_step_exceeds_limit` | `handoff/k1-impl/mutant-mb-red.log` | `handoff/k1-impl/mutant-ma-mb-green.log` |
| compare-before-repair | (not applied — covered by T010/T016) | `drift_repair_detects_deleted_dhcp_rule_and_plans_add` | design-time | green |
| on-outside-gate | (not applied — T030) | `drift_pass_skips_repair_while_on_under_firewall_gate` | design-time | green |
| SilentlyContinue | (not applied) | `drift_generated_fragments_set_error_action_stop` | design-time | green |
| success-without-verify | (not applied) | `drift_off_pass_reports_failure_when_readback_missing_marker` | design-time | green |
| K6 call-site | (not applied — reviewed PipeServer startup) | waived — no inversion found | n/a | n/a |

Commands (Linux agent):

```bash
scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter 'FullyQualifiedName~InternetFirewallDrift'
```