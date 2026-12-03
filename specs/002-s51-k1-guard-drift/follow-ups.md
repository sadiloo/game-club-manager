# S51-K1 follow-ups (r2 proof)

## Display-name collision (stable name, altered display name)

`PlanRepair` keys rules by stable `Name` (`InternetFirewallCheckpointRuleNames`) for update/remove; `SetsMatch` compares full rule content including `DisplayName`. A tampered display name on the stable-named row is repaired via **Update** (`Set-NetFirewallRule` / in-place path), not a second `New-NetFirewallRule` with the same stable name. Duplicate-wide-remote rules are removed by `Remove` on non-stable names. **Proof:** `drift_repair_detects_widened_remote_address_and_plans_update_before_any_remove`, duplicate scenarios, and verify re-capture compare would still fail if display name drift remained. **No follow-up code required** unless Windows CI shows a collision the model cannot express.

## Malformed capture JSON

`TryParseCaptureJson` fail-closed → `apply_failed:drift_capture_parse` / `apply_failed:drift_verify_parse`. Negative cases covered in Core: `drift_off_pass_reports_failure_when_verify_capture_errors`, `drift_repair_parses_empty_rules_json_as_full_drift_and_plans_adds`. Additional fuzz tests deferred here.

## Encoder duplication

`InternetPowerShellEncodedCommandBudget` is the single measure/encode helper for drift; Guard runner calls the same `FitsWindowsLimit`. No second encoder in drift path; consolidation of legacy apply encoding out of K1 scope.