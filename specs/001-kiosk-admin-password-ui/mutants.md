# AC-M mutants (slice A, r3 handoff)

Recorded on agent VM against **r3 squashed head** `4563f96` (parent `26c03a5`). Each row: inject → **RED** (filtered killing test, behavioral) → revert → **GREEN**. Logs and injector diffs: `handoff/kioskpw-a-r3/mutant-logs/` and aggregated `handoff/kioskpw-a-r3/logs/mutants-run.log`. Full run ended with `done` on head `0816580`; re-run with fixed M01/F1/F2/F3/S3 injectors after `4563f96` is the authoritative script.

## Server (`KioskCredentialService`)

| ID | Mutation | Killing test | QA survivor |
|----|----------|--------------|-------------|
| M01 | Skip empty-old gate | `oldpw_empty_or_missing_old_when_set_*` | — |
| M02 | Skip wrong-old check | `oldpw_wrong_old_returns_400_*` | — |
| M03 | No failed audit | `oldpw_wrong_old_returns_400_*` | — |
| M04 | Owner needs old | `oldpw_owner_can_change_without_old_*` | — |
| M05 | Skip format validation | `ins07_format_rejections_*` | — |
| M05b | Skip max length 128 | `oldpw_password_length_129_*` | — |
| M10 | Drift `OldPasswordMessages.Wrong` | `oldpw_server_400_messages_exact_match_*` | X10 |
| F10-update | Skip `rows == 0` branch | `oldpw_parallel_manager_puts_*` | X10 |
| F10-create | Create race → 500 not 409 | `oldpw_parallel_first_time_*` | create race |

## Shell mappers / service

| ID | Mutation | Killing test | QA survivor |
|----|----------|--------------|-------------|
| M06 | 401 `ClearAllFields = false` | `kioskpw_put_mapper_401_*` | — |
| M07 | 403 uses generic not role | `kioskpw_put_mapper_403_*` | — |
| M08 | Put offline ↔ generic swap | `kioskpw_put_mapper_server_stopped_*`, `kioskpw_put_mapper_transient_*`, `save_transient_*` | X4 |
| M09 | Login offline ↔ generic swap | `kioskpw_login_mapper_*_stopped_*`, `*_transient_*`, `login_when_server_stopped_*` | X1 |
| S1 | Ignore Persian server text | `kioskpw_put_mapper_old_wrong_falls_back_*`, `old_wrong_focuses_*` | S1 |
| S2 | 429 ignores server message | `kioskpw_login_mapper_429_*` | S2 |
| S3 | Skip GET failure gate (F6) | `kioskpw_dialog_service_step2_only_after_credentials_get_succeeds` | S3 |
| S8 | Old wrong no `FocusOldField` | `kioskpw_put_mapper_400_old_wrong_*`, `old_wrong_focuses_*` | S8 |
| F3 | No parallel save guard | `kioskpw_dialog_service_parallel_save_sends_exactly_one_put` | X8, F3 |
| F1-offline | Login `catch when (stopped)` disabled | `kioskpw_dialog_service_login_when_server_stopped_*` | X1, F1 |
| F2-offline | Save `catch when (stopped)` disabled | `kioskpw_dialog_service_save_transient_failure_*` | F2 |

## Window / WPF (killed via DialogService + WPF hooks — not separate inject on `.xaml.cs` on Linux)

| QA | Coverage |
|----|----------|
| X5 | F5 / 429 — **S2** |
| X11 | F11 dead-code — **NOT DONE** (no inject; see `scope-r3.md`) |
| F2 | 401 / generic — **M06–M09**, DialogService + WPF `kioskpw_dialog_put_401_*` |
| F7 | Tray separator — WPF `kioskpw_tray_kiosk_item_preceded_by_separator` |
| F8 | Single instance — WPF `kioskpw_second_click_*` |