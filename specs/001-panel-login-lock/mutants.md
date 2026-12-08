# Panel login lock — Mutant Kill Report (r6b, AB relaunch)

Runner: `python3 specs/001-panel-login-lock/run_mutants_r6b.py --log-dir <dir>` (repo-root-portable, no hard-coded `/agent` paths).

Baseline GREEN (shipped topic tests):
`Passed!  - Failed:     0, Passed:   143, Skipped:     0, Total:   143, Duration: 1 m 46 s - GameClub.Server.Tests.dll (net10.0)`

## Results (16/16 KILLED by shipped tests)

| ID | Mutation | Killing shipped test(s) | RED summary | GREEN |
|----|----------|-------------------------|-------------|-------|
| K2 | Hash only when >64 chars (`OperatorLoginUsername.cs`) | `short_username_tracking_key_is_sha256_hex_of_raw_name`, `sixty_four_hex_username_equal_to_another_tracking_key_does_not_collide` | `Failed: 2, Passed: 36, Total: 38` | 143/143 |
| E2 | Client-IP eviction may evict active lock (`LoginAttemptTracker.cs`) | `client_ip_cap_full_of_active_locks_returns_not_tracked_capacity_full_and_keeps_oldest_lock`, `client_ip_eviction_preserves_oldest_active_lock_and_evicts_oldest_non_locked_entry` | `Failed: 2, Passed: 36, Total: 38` | 143/143 |
| E3 | Capacity full -> `VerifyReservation.MayVerify` (`LoginAttemptTracker.cs`) | `capacity_full_active_locks_real_operator_good_pin_returns_401` | `Failed: 1, Passed: 1, Total: 2` | 143/143 |
| M11a | Capacity-full path no dummy hash (`OperatorAuthService.cs`) | `capacity_full_unknown_user_verifies_exactly_one_dummy_hash` | `Failed: 1, Passed: 0, Total: 1` | 143/143 |
| E5 | Username finder evicts held gates (`LoginAttemptTracker.cs`) | `username_eviction_never_evicts_entry_whose_gate_is_held` | `Failed: 1, Passed: 0, Total: 1` | 143/143 |
| D4 | Re-expressed after R1: unknown-username lock writes `user.login_locked` audit row (`OperatorAuthService.cs`) | `unknown_username_locked_writes_no_user_login_audit_row` | `Failed: 1, Passed: 0, Total: 1` | 143/143 |
| R1 | Admin svc role check drops Owner (`PanelLoginLockAdminService.cs`) | `role_matrix_get_ip_lock_settings`, `role_matrix_list_locked_client_ips`, `role_matrix_unlock_client_ip`, `unlock_client_ip_audit_carries_actor_and_clears_only_target_ip` | `Failed: 4, Passed: 31, Total: 35` | 143/143 |
| R2 | Admin svc role check drops Manager (`PanelLoginLockAdminService.cs`) | `role_matrix_get_ip_lock_settings`, `role_matrix_list_locked_client_ips`, `role_matrix_unlock_client_ip`, `unlock_invalid_client_ip_returns_400_with_no_audit` | `Failed: 6, Passed: 29, Total: 35` | 143/143 |
| R3 | Admin svc role check allows Operator (`PanelLoginLockAdminService.cs`) | `role_matrix_get_ip_lock_settings`, `role_matrix_list_locked_client_ips`, `role_matrix_unlock_client_ip` | `Failed: 3, Passed: 32, Total: 35` | 143/143 |
| R4 | Settings svc PUT role check drops Owner (`PanelLoginIpLockSettingsService.cs`) | `role_matrix_put_ip_lock_settings`, `ip_lock_settings_audit_records_previous_current_and_actor`, `out_of_range_ip_lock_settings_rejected_without_side_effects` | `Failed: 9, Passed: 26, Total: 35` | 143/143 |
| R5 | Settings svc PUT role check drops Manager (`PanelLoginIpLockSettingsService.cs`) | `boundary_ip_lock_settings_accepted`, `configured_ip_failure_window_resets_count`, `configured_ip_lock_minutes_drive_retry_after_and_expiry`, `persisted_ip_lock_settings_apply_after_restart_via_bootstrap` | `Failed: 6, Passed: 29, Total: 35` | 143/143 |
| R6 | Settings svc PUT role check allows Operator (`PanelLoginIpLockSettingsService.cs`) | `role_matrix_put_ip_lock_settings` | `Failed: 1, Passed: 34, Total: 35` | 143/143 |
| B2r | Revert R2 client-IP post-eviction capacity check (`LoginAttemptTracker.cs`) | `client_ip_cap_full_of_active_locks_returns_not_tracked_capacity_full_and_keeps_oldest_lock` | `Failed: 1, Passed: 0, Total: 1` | 143/143 |
| O5a | Revert R5 settings PUT memory-apply before save (`PanelLoginIpLockSettingsService.cs`) | `ip_lock_settings_put_save_failure_leaves_db_policy_and_audit_unchanged` | `Failed: 1, Passed: 2, Total: 3` | 143/143 |
| O5b | Revert R5 unlock clear before audit save (`PanelLoginLockAdminService.cs`) | `unlock_client_ip_audit_failure_leaves_lock_and_audit_unchanged` | `Failed: 1, Passed: 2, Total: 3` | 143/143 |
| T2 | Replace BQ2 429 Persian message (`PanelLoginLockPolicy.cs`) | `account_lock_and_ip_lock_return_identical_persian_429_message_and_no_lock_type_or_count`, `both_account_and_ip_locks_active_429_uses_larger_remaining_time`, `lock_429_message_rounds_up_remaining_minutes_with_persian_digits` | `Failed: 3, Passed: 0, Total: 3` | 143/143 |

Notes:
- D4 was re-expressed after R1 removed the unknown-username `user.login_locked` branch: re-injecting that branch causes `unknown_username_locked_writes_no_user_login_audit_row` to fail (KILLED).
- T2 was re-expressed on `PanelLoginLockPolicy.FormatLockMessage` after R8 replaced `InterimLockMessage` with BQ2's unified Persian message.
