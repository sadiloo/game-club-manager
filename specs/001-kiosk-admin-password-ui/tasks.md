# Tasks: Kiosk admin passwords (counter app, slice A)

**Feature dir**: `specs/001-kiosk-admin-password-ui`  
**Input**: [spec.md](./spec.md), [plan.md](./plan.md)  
**Rules**: Rule 2a — red test first per task, log in `red-green-log.md`; Rule 2b — old-password logic **only** in `KioskCredentialService.SetCredentialAsync`; controller pass-through only.  
**Copy**: Strings **only** from `/cursor/stores/bc-18d54d7a-84a3-5de8-b0fd-f98bde3a7823/input/kioskpw/spec-mvp-shell-tray.v2.7.1.md` (sha256 `d21a9f732afff4d6229280f4f13b7006599b1c2a1b8613c8daeb04c5bec305fd`).

## Rule 2a logging (gate 3 binding — بن 2026-12-03 04:31)

- Log every red→green cycle in [`red-green-log.md`](./red-green-log.md).
- A test that is **green on base** `8c188639` → log as **CHARACTERIZATION** with command + log path (never as fake RED).
- Before **T030**, Shell baseline is characterized: Release **105** and Debug **105** (see `red-green-log.md`).
- These **must** show RED (after test exists) before GREEN — verify **not green on base** first (logged as `BASE_ABSENT` in `red-green-log.md`):
  - `oldpw_empty_or_missing_old_when_set_returns_400_kiosk_old_password_required`
  - `oldpw_wrong_old_returns_400_kiosk_old_password_wrong`
  - `oldpw_manager_cannot_bypass`
  - `oldpw_server_400_messages_exact_match_kioskpw_err_oldEmpty_and_oldWrong_v271`
  - `kio17_put_new_password_bumps_credentials_version_in_station_config_and_heartbeat_ack`
  - All **30** new `GameClub.Shell.Tests` rows (`kioskpw_*` / inventory Theory rows).
- If any of the above **passes on base**, **STOP** and report (do not proceed).

**Analyze**: see [`analysis.md`](./analysis.md) (`/speckit.analyze` report).

## Test inventory (gate-2 binding)

### `GameClub.Server.Tests` (+20 → **712** Release == **712** Debug)

All in `tests/GameClub.Server.Tests/KioskPasswordUiContractTests.cs` unless noted.

| # | Test name |
|---|-----------|
| 1–6 | `ins07_*` (six tests per brief §8) |
| 7–8 | `kio17_*` (two tests) |
| 9–17 | `oldpw_*` (nine tests per brief §8) |
| 18 | `oldpw_server_400_messages_exact_match_kioskpw_err_oldEmpty_and_oldWrong_v271` — asserts `message` equals v2.7.1 strings for both codes; mutant: alter either server string |
| 19–20 | `acl18_*` (two tests) |

### `GameClub.Shell.Tests` (+30 → **135** Release == **135** Debug)

| Rows | Test |
|------|------|
| 8 | `[Theory]` `kioskpw_validator_new_password_and_repeat_rules` — 8× `InlineData` (listed in `plan.md`) |
| 1 each × 22 | Facts: all `kioskpw_put_mapper_*`, `kioskpw_dialog_*`, `kioskpw_login_mapper_*`, `kioskpw_validator_oldEmpty_*`, `kioskpw_step2_*`, `kioskpw_put_sends_*` per `plan.md` table (clarify Q1–Q4 names included) |

### `GameClub.Kiosk.Core.Tests` (+1 → **229**)

| Test |
|------|
| `kio17_verifier_accepts_new_refuses_old_with_hash_made_by_real_password_hasher` |

### Windows merge bar (compile local; **must EXECUTE and PASS** on pushed SHA)

| Job | Workflow | Step | Filter |
|-----|----------|------|--------|
| **`windows-shell`** | `.github/workflows/ci.yml` | `windows shell integration` | `scripts/windows/ci-shell.ps1` → `dotnet test …Shell.Windows.IntegrationTests… --filter "Category=WindowsShell"` |

| Test name | File |
|-----------|------|
| `kioskpw_tray_item_present_disabled_when_stopped_enabled_when_running` | `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellKioskPasswordsDialogTests.cs` |
| `kioskpw_second_click_brings_same_window_front_single_instance` | same |
| `kioskpw_dialog_operator_login_shows_role_error_and_no_password_fields` | same |

Each class/method MUST carry `[Trait("Category", "WindowsShell")]` like existing Wpf tests.

---

## Phase 0 — Prerequisites (no product code)

- [ ] **T001** Confirm PostgreSQL on `localhost:55432`, `GAMECLUB_TEST_DATABASE` always includes `Database=`; SDK 10.0.403 and `pwsh` present (see `plan.md` §Environment).
- [ ] **T002** Add `KioskPasswordStrings` (or equivalent) reading verbatim text from v2.7.1 table only; wire Shell.Tests compile-link entries in `GameClub.Shell.Tests.csproj` (stubs if needed before tests).

---

## Phase 1 — Server item 4 + contracts (US4, AC-7, AC-1, AC-3, AC-4)

**DDD**: All old-password checks in `src/GameClub.Server/Kiosk/KioskCredentialService.cs`.  
**DTO only**: `OldPassword` on `PutCredentialRequest` in `KioskInstallerControllers.cs`.

### T010 — Exact HTTP 400 messages (red → green)

- [ ] **T010a** RED: `oldpw_server_400_messages_exact_match_kioskpw_err_oldEmpty_and_oldWrong_v271` in `KioskPasswordUiContractTests.cs`; run Server.Tests filtered; record in `red-green-log.md`.
- [ ] **T010b** GREEN: In `SetCredentialAsync` only: set 400 `message` for `kiosk_old_password_required` / `kiosk_old_password_wrong` via **server-local verbatim literals** (e.g. `private static` nested class in `KioskCredentialService.cs`): «رمز فعلی را وارد کنید.» and «رمز فعلی اشتباه است.» (v2.7.1 `kioskpw.err.oldEmpty` / `kioskpw.err.oldWrong`). **Do not** use `KioskPasswordStrings` on the server (Shell-only). Drift guarded by T010a test.

### T011 — Core old-password behaviour (red → green per test)

For each row, **red run + green run** before next test:

- [ ] **T011a** `oldpw_first_time_without_old_succeeds` (+ service skip when no row).
- [ ] **T011b** `oldpw_manager_change_requires_manager_old_and_succeeds_when_correct`.
- [ ] **T011c** `oldpw_operator_change_requires_operator_old_and_succeeds_when_correct`.
- [ ] **T011d** `oldpw_manager_old_does_not_satisfy_operator_change`.
- [ ] **T011e** `oldpw_wrong_old_returns_400_kiosk_old_password_wrong_hash_version_unchanged_audit_failed_row` + audit `kiosk.credential_old_password_failed`.
- [ ] **T011f** `oldpw_empty_or_missing_old_when_set_returns_400_kiosk_old_password_required`.
- [ ] **T011g** `oldpw_owner_can_change_without_old_and_ignores_wrong_or_empty_old` (real Owner login).
- [ ] **T011h** `oldpw_manager_cannot_bypass`.
- [ ] **T011i** `oldpw_wrong_old_does_not_touch_setup_lock_or_login`.

### T012 — INS-07 server (red → green)

- [ ] **T012a**–**f** Red then green: all six `ins07_*` tests (unchanged existing `KioskCredentialsApiTests` stay green).

### T013 — KIO-17 server (red → green)

- [ ] **T013a** `kio17_put_new_password_bumps_credentials_version_in_station_config_and_heartbeat_ack`.
- [ ] **T013b** `kio17_verify_admin_password_accepts_new_refuses_old_over_real_endpoint` (IP lock seam).

### T014 — ACL-18 server (red → green)

- [ ] **T014a** `acl18_operator_real_login_get_and_put_both_roles_403_and_nothing_changes`.
- [ ] **T014b** `acl18_anonymous_get_and_put_401`.

**Checkpoint**: Server.Tests filter on new file green; full Server 712/712 Release+Debug; PackageRemoval 59/59.

---

## Phase 2 — Kiosk.Core (US3, AC-3)

- [ ] **T020** RED + GREEN: Only `tests/GameClub.Kiosk.Core.Tests/KioskPasswordRotationVerifierTests.cs` — `kio17_verifier_accepts_new_refuses_old_with_hash_made_by_real_password_hasher`. **No** edits to `src/GameClub.Kiosk/**` or `src/GameClub.Kiosk.Core/**` production code; helpers stay in the test file if needed.

---

## Phase 3 — Shell pure logic (US2, US3, US4, AC-2, AC-8, AC-4)

Sources under `src/GameClub.Shell/KioskPasswords/` (net48-safe).

**Precondition (binding b)**: Shell.Tests Release/Debug baselines **105/105** logged in `red-green-log.md` before any T030 RED.

### T030 — Validator (red → green)

- [ ] **T030a** RED: `[Theory] kioskpw_validator_new_password_and_repeat_rules` (8 InlineData).
- [ ] **T030b** RED: `kioskpw_validator_oldEmpty_before_newEmpty_when_old_field_shown`, `kioskpw_validator_skips_oldEmpty_when_first_time_or_owner`.
- [ ] **T030c** GREEN: `KioskPasswordValidator` — label `kioskpw.old.password` vs errors `kioskpw.err.oldEmpty` / `kioskpw.err.oldWrong`; no `char.IsAsciiLetterOrDigit`.

### T031 — Mappers + state (red → green)

- [ ] **T031a** RED: all `kioskpw_login_mapper_*` (6 facts incl. offline vs generic).
- [ ] **T031b** RED: `kioskpw_put_mapper_*` (9 facts incl. 204 per-section + offline/generic).
- [ ] **T031c** RED: `kioskpw_dialog_state_machine_saving_disables_only_that_section_fields`, `kioskpw_step2_body_says_next_connect`, `kioskpw_dialog_discards_cookie_and_secrets_on_close`.
- [ ] **T031d** RED: AC-8 facts (`kioskpw_dialog_hides_old_field_*`, `kioskpw_dialog_shows_old_field_*`, `kioskpw_dialog_old_field_per_section_when_mixed_set_state`, `kioskpw_put_sends_old_password_*` per Q3).
- [ ] **T031e** GREEN: `KioskPasswordLoginMapper`, `KioskPasswordPutMapper`, `KioskPasswordDialogState` (+ API client).

**Checkpoint**: Shell.Tests **135/135** Release and Debug.

---

## Phase 4 — WPF + tray (US1, AC-5)

- [ ] **T040** RED (compile): `ShellKioskPasswordsDialogTests.cs` — 3 tests, `[Trait("Category","WindowsShell")]`.
- [ ] **T041** GREEN: `ShellTrayHost.cs` — «رمزهای کیوسک…» after stop item; enable only when running; single instance.
- [ ] **T042** GREEN: `KioskPasswordsWindow.xaml(.cs)` per Ui/Ux §6; old field visibility; eye toggles; loopback client.

**Local**: build net48 Shell + integration project; report tests **NOT RUN**.  
**Merge bar**: CI job **`windows-shell`** must execute and pass all three test names on push SHA.

---

## Phase 5 — Handoff (no push until `GO push`)

- [ ] **T049** Regression — existing credential tests unchanged: `git diff 8c188639a340530af7aeb06aa47bce0a35dc2eed -- tests/GameClub.Server.Tests/KioskCredentialsApiTests.cs tests/GameClub.Server.Tests/KioskSetupVerifyLockTests.cs` must be **empty** (no output). Then run Server.Tests **Release and Debug** with filter `FullyQualifiedName~KioskCredentialsApiTests|FullyQualifiedName~KioskSetupVerifyLockTests`, all green; log command + summary in `red-green-log.md`.
- [ ] **T050** Full gates: Server 712/712, PackageRemoval 59, Billing 222, Kiosk.Core 229, Shell 135/135; build `-warnaserror` net48 Shell + net10 tests.
- [ ] **T051** Mutant table (brief §8) — fill killing test column; include server message mutant for T010.
- [ ] **T052** AC-6 (Q5): squashed handoff commit **parent** == `8c188639a340530af7aeb06aa47bce0a35dc2eed`; `git diff --name-only` tree vs **that parent** vs allowed list + `pr51-changed-files-vs-main.txt`.
- [ ] **T053** `red-green-log.md` complete; squashed commit; handoff patch to agent store (no push).

### T054 — Windows CI handoff checklist (coordinator / merge bar)

Verify on **exact pushed commit SHA** in GitHub Actions:

1. Job **`windows-shell`** (`ci.yml`) completed successfully.
2. Step **`windows shell integration`** ran `dotnet test` on `GameClub.Shell.Windows.IntegrationTests` with `Category=WindowsShell` (not excluded).
3. TRX / log shows **Passed** for:
   - `kioskpw_tray_item_present_disabled_when_stopped_enabled_when_running`
   - `kioskpw_second_click_brings_same_window_front_single_instance`
   - `kioskpw_dialog_operator_login_shows_role_error_and_no_password_fields`
4. Tests were **not** skipped, filtered out, or `[Fact(Skip=…)]`.

---

## Dependencies

```text
T001 → all test tasks
T002 → T030–T031 (strings)
T010–T014 (server) can start after T001; blocks WPF PUT paths
T020 parallel with T030 after T013b (uses hasher pattern)
T030–T031 before T040–T042 (logic before UI)
T049 before T050 (existing server credential tests)
T050 after all phases
```

---

**Gate 3 artifacts**: [`analysis.md`](./analysis.md) (P6 `/speckit.analyze`), [`red-green-log.md`](./red-green-log.md).

**Next after gate 3 approval + implement token**: T010a RED → see analysis CRITICAL/HIGH items first.

---

## r3 reconciliation (parent `26c03a5`, measured 2026-12-03)

### Server.Tests

| | Count |
|---|--:|
| r2 measured Release (handoff r2) | **719** |
| **r3e target** | **735** |

**Added** (`KioskPasswordUiContractTests.cs` unless noted — no removals/renames):

1. `oldpw_parallel_manager_puts_with_same_old_only_one_succeeds` (+1)
2. `oldpw_parallel_first_time_manager_create_only_one_succeeds` (+1)
3. `oldpw_password_length_128_accepted` (+1)
4. `oldpw_password_length_129_rejected_invalid_password` (+1)
5. `oldpw_wrong_old_precedes_must_differ_when_new_matches_other_role_password` (+1, r3b)
6. `oldpw_owner_change_manager_does_not_write_failed_audit` (+1, r3b)
7. `kiosk_credential_advisory_lock_id_is_stable_per_role` (+1, r3d, `KioskCredentialOldPasswordLockTrackerTests.cs`)
8. `oldpw_s1_*` (+5, r3d S-1)
9. `oldpw_new_same_as_current_rejected_400_before_first_time_set_unchanged` (+1, r3d Q7)
10. `old_password_lock_map_evicts_at_256_without_dropping_active_lock` (+1, r3d/r3e)
11. `oldpw_s1_still_locked_at_14_minutes_unlocks_at_15_without_sleep` (replaces coarse unlock test, r3e)
12. `oldpw_owner_new_same_as_current_returns_400_without_requiring_old_password` (+1, r3e Q7)
13. `oldpw_s1_owner_put_succeeds_while_manager_credential_locked` (+1, r3e S-1)

**719 + 16 = 735** (theory rows unchanged).

### Shell.Tests

| | Count |
|---|--:|
| r2 measured Release | **137** |
| **r3 target** | **154** |

**Added**:

| File | Tests added | Rows |
|------|-------------|-----:|
| `KioskPasswordDialogServiceTests.cs` (new) | 14 × `[Fact]` (listed below) | **14** |
| `KioskPasswordsTests.cs` | `kioskpw_validator_accepts_password_length_128_rejects_129_with_too_long_error` | **1** |
| r3b dialog/contract rows | (see `KioskPasswordDialogServiceTests` / `KioskPasswordsTests` deltas) | **+2** |

**137 + 14 + 1 + 2 = 154** measured Release/Debug (R==D). **No removals.**

DialogService `[Fact]` names: `kioskpw_login_validator_empty_username_shows_username_empty_before_http`, `kioskpw_login_validator_empty_password_shows_password_empty`, `kioskpw_dialog_service_operator_login_discards_cookie_and_stays_on_step1`, `kioskpw_dialog_service_step2_only_after_credentials_get_succeeds`, `kioskpw_dialog_service_put_401_relogin_recreates_client_and_clears_state`, `kioskpw_put_mapper_401_sets_relogin_on_dialog_state`, `kioskpw_put_mapper_old_wrong_falls_back_when_server_message_is_english_only`, `kioskpw_dialog_service_after_first_create_shows_old_field_without_relogin`, `kioskpw_dialog_service_login_when_server_stopped_shows_offline_without_throw`, `kioskpw_dialog_service_login_transient_failure_sets_generic_error_without_throw`, `kioskpw_dialog_service_save_transient_failure_sets_generic_under_section_without_throw`, `kioskpw_dialog_service_old_wrong_focuses_old_field`, `kioskpw_dialog_service_parallel_save_sends_exactly_one_put`, `kioskpw_dialog_service_saving_guard_ignores_second_parallel_save`.

### Windows integration

**8** `[Fact]` in `ShellKioskPasswordsDialogTests.cs` (was 3 at r2): +5 WPF tests for F7, save, offline, 401, double-click PUT.