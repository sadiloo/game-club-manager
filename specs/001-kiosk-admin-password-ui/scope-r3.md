# scope-r3.md (QA steer checklist)

Parent commit: `26c03a5023e85e216648e740f72b949504ef37ce`. Status **DONE** unless noted.

| Item | Code | Test(s) | Status |
|------|------|---------|--------|
| F1 unreachable server, no Shell crash | `App.xaml.cs` `DispatcherUnhandledException`; `KioskPasswordDialogService` try/catch; `KioskPasswordsWindow` save/login catch; `KioskPasswordSeams.IsServerRunning` | `kioskpw_dialog_service_login_when_server_stopped_*`, `kioskpw_dialog_service_save_transient_*`; WPF `kioskpw_dialog_server_stopped_save_shows_offline` | DONE |
| F1 CTS on close | `KioskPasswordsWindow` `_closeCts` Cancel/Dispose on `OnClosed` | WPF (implicit in close path); manual N/A Linux | DONE |
| F2 error states (401, generic) | `KioskPasswordDialogService`, mappers | `kioskpw_dialog_service_put_401_*`, `kioskpw_dialog_service_login_transient_*`; WPF `kioskpw_dialog_put_401_returns_to_login` | DONE |
| F3 double-click one PUT | `KioskPasswordDialogService.SaveSectionAsync` saving guard | `kioskpw_dialog_service_parallel_save_sends_exactly_one_put`; WPF `kioskpw_dialog_double_click_save_sends_single_put` | DONE |
| F4 Caps Lock / layout | — | — | **OUT (بن)** |
| F5 server messages incl. 429 | `KioskPasswordLoginMapper` | `kioskpw_login_mapper_429_login_locked_shows_server_message_or_fallback` | DONE |
| F6 step 2 only after GET OK | `KioskPasswordDialogService.LoginAsync` | `kioskpw_dialog_service_step2_only_after_credentials_get_succeeds` | DONE |
| F7 tray separator | `ShellTrayHost` menu build | WPF `kioskpw_tray_kiosk_item_preceded_by_separator` | DONE |
| F8 single-instance / Owner / Closed | `KioskPasswordWindowHost` | WPF `kioskpw_second_click_brings_same_window_front_single_instance` | DONE (Owner on show: `ShowOrActivate(_window)`) |
| F9 Esc/Enter + eye | `KioskPasswordsWindow.xaml(.cs)` KeyDown + toggles | WPF `kioskpw_dialog_escape_closes_window`, `kioskpw_dialog_enter_on_login_submits`, `kioskpw_dialog_login_eye_toggle_reveals_password` | DONE |
| F10 conditional update | `KioskCredentialService` `ExecuteUpdateAsync` | `oldpw_parallel_manager_puts_with_same_old_only_one_succeeds` | DONE |
| F10 create race 409 | `TryInsertOnConflictDoNothingAsync` | `oldpw_parallel_first_time_manager_create_only_one_succeeds` | DONE |
| F11 dead code removed | `KioskPasswordPutRequestBuilder`, `KioskPasswordDialogState` | `kioskpw_put_builder_*`, `DisposeSecrets` | DONE |
| Max length 128 | `KioskCredentialService.MaxPasswordLength`, `KioskPasswordRules`, `KioskPasswordValidator` | `oldpw_password_length_*`, `kioskpw_validator_accepts_password_length_128_*` | DONE |
| P-7 old field after first create | `RefreshOldFieldVisibility` on 204 | `kioskpw_dialog_service_after_first_create_shows_old_field_without_relogin` | DONE |
| Focus after old_wrong | `KioskPasswordPutMapper`, `SaveSectionAsync` result | `kioskpw_put_mapper_400_old_wrong_*`, `kioskpw_dialog_service_old_wrong_focuses_old_field` | DONE |
| T1 fresh DbContext / AsNoTracking | Server contract reads via `verifyScope` | `oldpw_wrong_old_returns_400_*` (audit assert) | DONE |
| T2 WPF drive window | `ShellKioskPasswordsDialogTests` | see [WPF CI list](#wpf-ci) | DONE (401/offline/save/double-click/operator; compile on Linux) |
| T3 | Tray enable when running | `kioskpw_tray_item_present_disabled_when_stopped_enabled_when_running` | DONE |
| T4 `IsLocked(thatIp)` | — | `oldpw_wrong_old_does_not_touch_setup_lock_or_login` | DONE |
| DDD window uses tested classes | `KioskPasswordsWindow` → `KioskPasswordDialogService` | DialogService tests + WPF hooks | DONE |
| kiosk-hash-sync | — | `follow-ups.md` | DONE (follow-up only) |
| S-1 old-password lock | `KioskCredentialOldPasswordLockTracker` | `oldpw_s1_*` | **IN (r3d Q6)** |

## WPF CI (`Category=WindowsShell`)

| # | Test |
|---|------|
| 1 | `kioskpw_tray_kiosk_item_preceded_by_separator` |
| 2 | `kioskpw_tray_item_present_disabled_when_stopped_enabled_when_running` |
| 3 | `kioskpw_second_click_brings_same_window_front_single_instance` |
| 4 | `kioskpw_dialog_operator_login_shows_role_error_and_no_password_fields` |
| 5 | `kioskpw_dialog_manager_login_and_save_succeeds` |
| 6 | `kioskpw_dialog_server_stopped_save_shows_offline` |
| 7 | `kioskpw_dialog_put_401_returns_to_login` |
| 8 | `kioskpw_dialog_double_click_save_sends_single_put` |