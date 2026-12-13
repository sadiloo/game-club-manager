# S51-K1 follow-ups (r18)

| ID | Item |
|----|------|
| out-of-scope | BOM strip on net48; empty stdin -> exit 1; bounded stdin write; single Base64 encode; rename UseFileRunnerForHarnessSteps. |

---

# S51-K1 follow-ups (r13)

| ID | Item |
|----|------|
| F-10 | Ben ruling 2026-12-13: legacy apply rules with GUID names and correct content stay a noop; do not rename/migrate to gcm.* names. |
| K-RACE | Unchanged: K1 merges into main only after K-RACE is in main (see r10). |
| F-2 | Hundred-programs Windows CI failure root cause UNPROVEN (trx not readable here); WaitForExit flush + assert diagnostics added; PENDING CI. |
| out-of-scope | WrapScript duplication (runner vs budget); program-path normalisation churn; k1-box-mutants hard-coded box paths; ci.yml total=5 regex anchoring (`-notmatch` matches total=50); unchecked chmod; exit-code constant 37; stale logs/newline-strip-fail.log. Per-step op cap: not added this round (needs Ben). |

---

# S51-K1 follow-ups (r10)

## Merge dependency — K-RACE shuffle signature

| ID | Item |
|----|------|
| K-RACE | Gate shuffle **seed 202** (and historically seed 101) can red with `KioskRuntimeInternetApplyTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap` (`Expected 2` / `Actual 3`, timing). **K1 must not merge until the K-RACE fix is on `main`.** After that: require **20/20** seeded shuffles incl. **202**, plus load repeats of **101** and **202** with zero reds before K1 merge. |

---

# S51-K1 follow-ups (r5b)

## Known items (r5b)

| ID | Item |
|----|------|
| CI | Add explicit `ci.yml` step: assert `pwsh` on PATH (or `CHECKPOINT_PWSH`) and Pester gate `ExecutedCount > 0` on Linux + Windows jobs (not done in r5b). |

---

# S51-K1 follow-ups (r5)

## Known items (r5)

| ID | Item |
|----|------|
| N8 | Unchanged — runner `ElapsedMs=0` on `apply_failed:drift_step_runner` (`drift_off_pass_runner_failure_sets_elapsed_ms_zero`). |
| Pwsh | Drift pwsh tests require `pwsh` on PATH or `CHECKPOINT_PWSH`; Pester gate never passes vacuously when pwsh is absent (r5b). |

---

# S51-K1 follow-ups (r4)

## Known items (r4)

| ID | Item |
|----|------|
| N8 | `TryInvoke` sets `InternetFirewallDriftPassResult.ElapsedMs=0` on `apply_failed:drift_step_runner` (observed in `drift_off_pass_runner_failure_sets_elapsed_ms_zero`). |
| Docs | Stale names removed from `plan.md` / `design-note.md` (r4); historical r1 names listed below for archaeology only. |

### Stale test names (historical — do not use in new gates)

| Old | Current |
|-----|---------|
| `drift_pass_skips_repair_while_on_under_firewall_gate` | `drift_watchdog_dispatch_skips_pass_when_on_without_powershell` |
| `drift_off_pass_reports_failure_when_readback_missing_marker` | `drift_off_pass_reports_failure_when_verify_capture_errors` |
| `drift_generated_fragments_set_error_action_stop` (capture SilentlyContinue AC-M) | `drift_capture_script_catch_does_not_fail_open_on_all_exceptions` + filter Stop contracts |

---

# S51-K1 follow-ups (r3)

## Display-name / stable name (B9 — fixed r3)

`PlanRepair` now matches desired rules by **stable `Name` first**; a renamed `DisplayName` on an existing stable row yields **Update** (`Set-NetFirewallRule`), not `New-NetFirewallRule -Name <stable>`. Test: `drift_repair_plans_update_not_add_when_stable_name_kept_but_display_renamed`.

## Malformed capture JSON

`TryParseCaptureJson` fail-closed → `apply_failed:drift_capture_parse` / `apply_failed:drift_verify_parse`. Negative cases: `drift_off_pass_reports_failure_when_verify_capture_errors`, `drift_repair_parses_empty_rules_json_as_full_drift_and_plans_adds`.

## Encoder duplication

Single `InternetPowerShellEncodedCommandBudget` for drift measure/split; Guard runner reuses it.
