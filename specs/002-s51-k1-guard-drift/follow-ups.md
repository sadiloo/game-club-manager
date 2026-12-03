# S51-K1 follow-ups (r3)

## Display-name / stable name (B9 — fixed r3)

`PlanRepair` now matches desired rules by **stable `Name` first**; a renamed `DisplayName` on an existing stable row yields **Update** (`Set-NetFirewallRule`), not `New-NetFirewallRule -Name <stable>`. Test: `drift_repair_plans_update_not_add_when_stable_name_kept_but_display_renamed`.

## Malformed capture JSON

`TryParseCaptureJson` fail-closed → `apply_failed:drift_capture_parse` / `apply_failed:drift_verify_parse`. Negative cases: `drift_off_pass_reports_failure_when_verify_capture_errors`, `drift_repair_parses_empty_rules_json_as_full_drift_and_plans_adds`.

## Encoder duplication

Single `InternetPowerShellEncodedCommandBudget` for drift measure/split; Guard runner reuses it.