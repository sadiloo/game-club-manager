# M1–M18 Windows integration mutant evidence

Runner: `scripts/windows/shell-autostart-nonfatal-mutant-suite.ps1` (temp-mutate, `dotnet test` on `GameClub.Shell.Windows.IntegrationTests`, restore sources). Each row: mutant applied → filtered test **must fail** (non-zero exit) on mutant, pass on revert.

| ID | Mutation (summary) | Killer test (`FullyQualifiedName~` filter) | Expected failure signal |
| --- | --- | --- | --- |
| M1 | `MainWindow`: `EnsureDefaultOn()` instead of `TryEnsureDefaultOn()` on load | `shell_load_continues_when_autostart_set_value_unauthorized` | Load/test teardown fault; `WebViewReadyForTests` false or unhandled registry fault |
| M3 | `TryEnsureDefaultOn` catch logs then rethrows | `shell_load_continues_when_autostart_set_value_unauthorized` | Load does not reach `WebViewReadyForTests` |
| M4 | `OnLoadedAsync` returns before `EnsureWebViewAsync` after autostart call | `shell_load_continues_when_autostart_set_value_unauthorized` | `WebViewReadyForTests` false |
| M6 | `MainWindow` calls `EnsureDefaultOn` (all `TryEnsureDefaultOn` replaced) | `shell_load_continues_when_autostart_set_value_unauthorized` | Same as M1 |
| M9 | Tray ctor uses `IsEnabled` not `TryGetEnabledState` | `shell_load_continues_when_autostart_get_run_value_unauthorized` | Unhandled throw / no `WebViewReadyForTests` |
| M10 | `TryGetEnabledState` logs then rethrows | `shell_autostart_real_registry_deny_read_unchecks_and_loads` | Dispatcher/test harness fault or missing survival assertions |
| M11 | `WindowPlacementStore.Save` unguarded write | `shell_window_placement_save_failed_logs_on_close` | Missing `window-placement-save-failed` in seam log |
| M12 | Toggle failure: no balloon call | `shell_autostart_toggle_enable_failure_case_a` | `BalloonShownForTests` capture null |
| M13 | Balloon `ToolTipIcon.Info` | `shell_autostart_toggle_enable_failure_case_a` | `EqualQ3` icon assert |
| M14 | Q3 line2 hamza altered | `shell_autostart_toggle_enable_failure_case_a` | `AssertLine2Hamza` / text assert |
| M15 | Toggle failure: skip checkbox re-read | `shell_autostart_toggle_disable_failure_case_b` | Checked state wrong after failed disable |
| M16 | Toggle failure: always uncheck | `shell_autostart_toggle_disable_failure_case_b` | Checkbox unchecked though registry still enabled |
| M18 | Re-read failure: keep clicked checkbox | `shell_autostart_toggle_enable_fail_reread_fail_case_c` | Checked true after failed enable+reread |

**Already killed on Linux unit path (Stage 3):** M2, M5, M7, M8, M17 via `scripts/agent/shell-autostart-nonfatal-mutant-linux.sh`.

**M9–M10 also killed by:** `shell_autostart_real_registry_deny_read_unchecks_and_loads` (M9/M10 plan table).
