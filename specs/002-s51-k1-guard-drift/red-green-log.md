# S51-K1 red-green log

## r1 (parent `3c0af8d`)

See `handoff/k1-impl/` — 26 drift tests, M-a/M-b mutants.

## r2 fix round (parent `3c0af8d`, one commit)

| Blocker | RED (cmd / excerpt) | GREEN |
|---------|---------------------|-------|
| B1 verify re-capture | `--filter FullyQualifiedName~verify_fails` — 5 new tests fail before `InternetFirewallDriftVerify` + pass wiring | 41/41 `InternetFirewallDrift` |
| B1b split repair | `--filter splits_into_multiple` — chunker missing | pass 35/100 multi-step |
| B2 log tokens | `--filter drift_pass_log_tokens` | Core maps all kinds |
| B3 dispatch | `--filter drift_watchdog_dispatch` | ON skip, OFF runs capture only |
| B4 Windows | CI ONLY (net48) | 3 new facts in persistence suite |
| B5 SilentlyContinue kill | `drift_repair_mutating_cmdlets` + mutant log | mutant RED in store |

### r2 counts (Linux)

```
scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/...  → 269 passed
--filter FullyQualifiedName~InternetFirewallDrift         → 41 passed
scripts/agent/test.sh tests/GameClub.Billing.Tests/...     → 222 passed
scripts/agent/test.sh tests/GameClub.Shell.Tests/...     → 105 passed
dotnet test Server.Tests --list-tests                      → 694 listed (baseline 692)
```

### AC-M (r2 mutant logs under `handoff/k1-impl-r2/logs/`)

| ID | Kills | RED log |
|----|-------|---------|
| M-a | `drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean` | `mutant-ma-red.log` |
| M-b | `drift_off_pass_command_too_long_when_single_step_exceeds_limit` | `mutant-mb-red.log` |
| SilentlyContinue repair | `drift_repair_mutating_cmdlets_use_error_action_stop_not_silently_continue` | `mutant-silentlycontinue-red.log` |
| GREEN revert | 3 tests | `mutant-green-after-revert.log` |

### B1 RED sample (pre-impl)

`drift_off_pass_verify_does_not_treat_drift_repair_ok_marker_as_success` expected `Failed` got `Repaired` on parent `3c0af8d`.