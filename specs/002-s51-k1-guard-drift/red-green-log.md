# S51-K1 red-green log

## r10 fix round (parent `37e63d2cba999d5348b6759c16fe80327202f073`)

| Task | RED | GREEN |
|------|-----|-------|
| T-r10-1 | check-branch-final-newlines.sh exit 1 on 8 files | all NL + script self NL |
| T-r10-2 | GUARD1: trait-only guard | `ci_yml_filters_list_tests_exclude_mutant_red_logs` + list-tests |
| T-r10-3 | SPLIT1: marker-only split test | per-chunk NAME= + RULE_COUNT |
| T-r10-4 | P2b/P2f survive | `-LocalPort 'Any'` in-place + New TCP pins |
| T-r10-5 | PROBE1-3 no killers | hung/orphan + cache + source contract |

## r9 fix round (parent `b01c969c324f9bfe7dc0847b5b9a005731e9ff91`)

| Task | RED | GREEN |
|------|-----|-------|
| T-r9-1 | CI `$out -notmatch 'total=5'` on array (no marker in dotnet output) | `drift_pester_gate total=5` on stderr + `console;verbosity=normal`; local `PESTER_CI_GREEN` |
| T-r9-2 | r8: 14 `MutantRed`+`PcInternetFirewall` failures in CI | trait removed; `Category!=MutantRed` in ci.yml; `ci_pc_internet_firewall_filter_excludes_mutant_red_tests` |
| T-r9-3 | `F7_capture_profile_always_any` survived gate | `box_F7_capture_profile_not_any_kill` (mock Profile Domain) |
| T-r9-4 | string-only legacy order check | `InternetFirewallDriftRepairExecutionTests` pwsh harness (3 cases) |
| T-r9-5 | `Path.GetFullPath` on Linux | `InternetFirewallProgramPathTests` table |
| T-r9-6 | tautological simulator | in-place pin tests + convergence runs repair steps in pwsh before apply |
| T-r9-7 | probe timeout | `WaitForExit`+kill; shuffle 19/20 + seed101 K-RACE (`Expected 2` `Actual 3`) |
| T-r9-8 | 51/55 missing NL vs main | `scripts/agent/check-branch-final-newlines.sh 0af6267` OK |
| T-r9-9 | stale mutants.md | rewritten from r9 box table |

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
