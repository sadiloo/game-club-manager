# TDD log r3 (parent f2c4775)

## RED excerpts (pre-fix on f2c4775)

| ID | Command | RED excerpt | Count |
|----|---------|-------------|-------|
| B1 | `--filter verify_does_not_treat_drift_repair_ok` | (fixed r2) `Expected Failed` `Actual Repaired` | 1 fail |
| B1b | `--filter splits_into_multiple` | (fixed r2) chunker missing | N/A |
| B2 | `--filter drift_pass_log_tokens` | (fixed r2) vacuous log test | N/A |
| B3 | `--filter drift_watchdog_dispatch` | (fixed r2) policy-only | N/A |
| B6 | `--filter drift_capture_script_handles` | `Expected Stop` on group query; missing `ObjectNotFound` | 1 fail (simulated pre-r3 script) |
| B6 pass | `--filter repairs_when_capture_returns_empty` | parse fail on empty group throw | 1 fail on f2c4775 capture throw |
| B7 | Windows stale test | expected `CommandTooLong` got `Repaired` | CI behavioural |
| B9 | `--filter stable_name_kept_but_display_renamed` | `Collection: [Add ... gcm.CheckpointInternetOff.Server]` | 1 fail pre-PlanRepair fix |
| partial | `--filter later_repair_chunk_exceeds` | verify invoked incorrectly | added r3 |
| runner | `--filter runner_returns_false` | N/A new r3 | new test |

## GREEN (r3 commit)

```
--filter FullyQualifiedName~InternetFirewallDrift  → 47/47 passed
Kiosk.Core full                                    → 275/275
Billing                                            → 222/222
Shell                                              → 105/105
```

## Task waivers (T024–T044)

| Task | Status |
|------|--------|
| T024/T025 | Waived: noop covered by `drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean` (Core); second-interval integration not in 3–6 budget |
| T033/T034 | Waived: ON skip in `drift_watchdog_dispatch_*`; Windows timing needs polling/sync |
| T043/T044 | Waived: profile repair in `drift_off_pass_repairs_disabled_public_profile` (Core); Windows duplicate omitted |
