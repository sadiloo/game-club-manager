# AC-M mutants r3

| Mutant | Kills | RED log |
|--------|-------|---------|
| M-a noop mutating cmdlet | `drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean` | r2 `mutant-ma-red.log` |
| M-b length check removed | `drift_off_pass_command_too_long_when_single_step_exceeds_limit` | r2 `mutant-mb-red.log` |
| SilentlyContinue on repair | `drift_repair_mutating_cmdlets_use_error_action_stop_not_silently_continue` | r2 |
| Capture group SilentlyContinue | `drift_capture_script_handles_object_not_found_and_uses_stop_on_group_query` | `handoff/k1-impl-r3/logs/mutant-capture-silentlycontinue-red.log` |
| B9 display-first PlanRepair | `drift_repair_plans_update_not_add_when_stable_name_kept_but_display_renamed` | `mutant-b9-display-first-red.log` |
| drift_repair_ok missing on repair step | `drift_off_pass_fails_repair_when_drift_repair_ok_marker_missing_from_repair_output` | (test is live kill) |

## drift_repair_ok per-step marker

Per-chunk `drift_repair_ok` is **not** sufficient for pass success (r2 verify re-capture). It remains required so `InternetFirewallDriftOffPassInterpreter` detects failed repair steps before verify; mutant above proves removal fails closed without reaching verify.