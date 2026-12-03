# AC-M mutants (slice A + r3d/r3e)

**r3c baseline:** agent VM **r3c** `92db884`. **r3d/r3e S-1/Q7:** head **`578ddd1`** → r3e handoff; each inject → **RED** (behavioral killing test) → revert → **GREEN**. Logs: `handoff/kioskpw-a-r3e/mutant-logs/` (S-1/Q7 rows) and `handoff/kioskpw-a-r3c/mutant-logs/` (earlier rows).

## Server (`KioskCredentialService`)

| ID | Mutation | Killing test | QA survivor |
|----|----------|--------------|-------------|
| M01 | Skip empty-old gate | `oldpw_empty_or_missing_*`, `oldpw_omitted_*` | — |
| M02 | Skip wrong-old check | `oldpw_wrong_old_returns_400_*` | X4 |
| M03 | No failed audit | `oldpw_wrong_old_returns_400_*` | X1 |
| M04 | Owner needs old | `oldpw_owner_*` | X5 |
| M05 | Skip format validation | `ins07_format_rejections_*` | — |
| M05b | Skip max length 128 | `oldpw_password_length_129_*` | — |
| M10 | Drift `OldPasswordMessages.Wrong` | `oldpw_server_400_messages_exact_match_*` | X10 |
| F10-update | Skip `rows == 0` branch | `oldpw_parallel_manager_puts_*` | X10 |
| F10-create | Create race → 500 not 409 | `oldpw_parallel_first_time_*` | create race |
| S1-no-lock | `WrongLimit` branch disabled | `oldpw_s1_fifth_wrong_old_*` | — |
| S1-off-by-one | `WrongLimit = 4` | `oldpw_s1_four_wrong_*`, `oldpw_s1_fifth_*` | — |
| S1-no-reset | Skip `RegisterSuccess` | `oldpw_s1_successful_change_resets_wrong_count` | — |
| S1-global-key | Single shared tracker key | `oldpw_s1_manager_lock_does_not_block_operator_role` | — |
| S1-lock-1min | `LockMinutes = 1` | `oldpw_s1_still_locked_at_14_minutes_unlocks_at_15_*` | — |
| S1-lock-10min | `LockMinutes = 10` | `oldpw_s1_still_locked_at_14_minutes_unlocks_at_15_*` | — |
| S1-max-9999 | `MaxEntries = 9999` (eviction disabled in practice) | `old_password_lock_map_evicts_at_256_*` | — |
| S1-evict-locked | Evict actively locked entry | `old_password_lock_map_evicts_at_256_*` | — |
| Q7-skip-same | Remove new==current guard (service) | `oldpw_new_same_as_current_*`, `oldpw_owner_new_same_*` | — |
| S1-owner-lock | `ThrowIfLocked` on Owner path | `oldpw_s1_owner_put_succeeds_while_manager_credential_locked` | — |

**Note:** `S1-max-9999` is killed only when the test uses the literal **256** cap (not `MaxEntries` in the test loop). A test that iterates `MaxEntries` times does **not** kill that mutant.

## Shell mappers / service

| ID | Mutation | Killing test | QA survivor |
|----|----------|--------------|-------------|
| M06 | 401 `ClearAllFields = false` | `kioskpw_put_mapper_401_*` | — |
| M07 | 403 uses generic not role | `kioskpw_put_mapper_403_*` | — |
| M08 | Put offline ↔ generic swap | `kioskpw_put_mapper_server_stopped_*`, `save_when_server_stopped_*`, `save_transient_*` | X4 |
| M09 | Login offline ↔ generic swap | `kioskpw_login_mapper_*_stopped_*`, `login_when_server_stopped_*` | X1 |
| S1 | Ignore Persian server text | `server_persian_old_wrong_*`, `old_wrong_falls_back_*` | S1 |
| S2 | 429 ignores server message | `kioskpw_login_mapper_429_*` | S2 |
| S3 | Skip GET failure gate (F6) | `step2_only_after_credentials_get_*` | S3 |
| S8 | Old wrong no `FocusOldField` | `kioskpw_put_mapper_400_old_wrong_*`, `old_wrong_focuses_*` | S8 |
| F3 | No parallel save guard | `parallel_save_sends_exactly_one_put` | X8, F3 |
| F1-offline | Login `catch when (stopped)` disabled | `login_when_server_stopped_*` | X1, F1 |
| F2-offline | Save `catch when (stopped)` disabled | `save_when_server_stopped_*` | F2 |

## Behavioral survivors (r3b tests)

| ID | Killing test |
|----|--------------|
| X1 | `oldpw_wrong_old_returns_400_*` (audit JSON has no password text) |
| X4 | `oldpw_wrong_old_precedes_must_differ_*` |
| X5 | `oldpw_owner_change_manager_does_not_write_failed_audit` |
| S1 | `kioskpw_dialog_service_server_persian_old_wrong_message_*` |
| F2 | `kioskpw_dialog_service_save_when_server_stopped_*` + WPF offline save |