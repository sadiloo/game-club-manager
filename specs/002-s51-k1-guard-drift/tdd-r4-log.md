# TDD log r4 (parent `54b4685`, test-only)

## RED excerpts (pre tests on `54b4685`)

| ID | Assertion | RED (on f2c4775 base without r4 tests) |
|----|-----------|----------------------------------------|
| B6 contract | `drift_capture_script_catch_does_not_fail_open_on_all_exceptions` | N/A (new) — B6sneaky on product: `InvalidOperationException capture catch must not fail open with -or $true` |
| B6 behavior | `drift_off_pass_fails_when_capture_returns_non_object_not_found_powershell_error` | No explicit fail-closed pass test |
| N4×3 | filter error stdout tests | No tests |
| N8 | `drift_off_pass_runner_failure_sets_elapsed_ms_zero` | No test |
| B6sneaky | product `-or $true` | 47/47 green (survivor) |

## GREEN (r4)

```
--filter FullyQualifiedName~InternetFirewallDrift  → 58/58 passed
Kiosk.Core full                                    → 286/286
Billing                                            → 222/222
Shell                                              → 105/105
Server Release/Debug + PackageRemoval 59           → CI ONLY (55432 closed on Linux agent)
Pester gate                                        → no pwsh on Linux agent (skipped cleanly)
```

## Mutants (handoff logs)

| Mutant | RED log | GREEN |
|--------|---------|-------|
| B6sneaky `-or $true` | `mutant-b6sneaky-red.log` | `mutant-b6sneaky-green.log` |
| Port filter SilentlyContinue | `mutant-filter-port-red.log` | theory contract on clean tree |
| Address/Application | in-test `ApplyFilterSilentlyContinueMutant` | same class GREEN on product |
