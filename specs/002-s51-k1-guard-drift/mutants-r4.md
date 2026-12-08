# r4 mutants

| Mutant | Kills | Result |
|--------|-------|--------|
| B6sneaky `-or $true` in capture catch | `drift_capture_script_catch_does_not_fail_open_on_all_exceptions` | RED on product / GREEN after revert |
| Address filter `SilentlyContinue` | `drift_capture_filter_silently_continue_mutant_fails_contract(Get-NetFirewallAddressFilter)` | in-test mutant |
| Port filter `SilentlyContinue` | same theory | product sed RED in `mutant-filter-port-red.log` |
| Application filter `SilentlyContinue` | same theory | in-test mutant |

`drift_repair_ok` per repair chunk: still required so `drift_off_pass_fails_repair_when_drift_repair_ok_marker_missing_from_repair_output` fails before verify; final `repaired` only from re-capture compare (r2).
