# Feature Specification: Kiosk admin passwords (counter app, slice A)

**Feature dir**: `specs/001-kiosk-admin-password-ui`  
**Branch (implementation)**: `cursor/kioskpw-tray-staging` (work branch; Spec Kit feature name `001-kiosk-admin-password-ui`)  
**Created**: 2026-12-03  
**Status**: Draft — gates 1–2 approved (2026-12-03); gate 3 awaiting tasks approval  
**Base commit**: `8c188639a340530af7aeb06aa47bce0a35dc2eed` (`main`)

**Input**: Add tray item «رمزهای کیوسک…» and a native WPF dialog in `GameClub.Shell` so a logged-in Manager or Owner can set or change kiosk manager and kiosk operator passwords via `GET` / `PUT /api/operator/kiosk-credentials`, including server-side old-password enforcement on `PUT` in this same PR (item 4).

## Changelog

| Date | Source | Change |
|------|--------|--------|
| 2026-12-03 | Gate 1 draft | Initial spec at sha256 `0699c227…` (182 lines). |
| 2026-12-03 03:51 | بن gate 1 approval | Status and references updated. |
| 2026-12-03 03:50 Asia/Tehran | Owner صادق | Promoted `kioskpw.old.password`, `kioskpw.err.oldEmpty`, `kioskpw.err.oldWrong` to **نهایی** (Ui/Ux pin `spec-mvp-shell-tray.v2.7.1.md`, sha256 `d21a9f732afff4d6229280f4f13b7006599b1c2a1b8613c8daeb04c5bec305fd`). |
| 2026-12-03 | Ruling 10 / Q1 closed | Tray visible label **«رمزهای کیوسک…»** (with ellipsis); key id `tray.menu.kioskpw`. |
| 2026-12-03 04:19 | بن gate 2 bindings | FR-004 label vs error keys; server 400 messages exact; Ui/Ux pin path-only v2.7.1; stale tray spec noted. |
| 2026-12-03 04:55 | بن `/speckit.clarify` rulings | §Clarifications encoded; FR/US/AC/edge-case wording aligned (Q1–Q5). |
| 2026-12-03 15:43 | Owner صادق | S-1 (Q6): temporary lockout after repeated wrong **current** password on change — replaces PO-Q2 log-only rule. |
| 2026-12-03 15:44 | Owner صادق | New password MUST differ from stored current hash (Q7); first-time create unchanged. |

## Clarifications

*(Answers binding; each **بن ruling 2026-12-03 04:55 Tehran**.)*

### Q1 — Step-2 `PUT` 204 field reset scope

**بن ruling 2026-12-03 04:55 Tehran**: v2.7.1 **§6.3** defines reset (not silent). Follow it verbatim — **per successful role section only**, not both sections.

**Quote** (`spec-mvp-shell-tray.v2.7.1.md` §6.3, PUT response table row **204**, repo-relative pin under References):

> فیلدهای بخش خالی می‌شوند و رمز از حافظه پاک می‌شود. Badge به «ساخته شده» و دکمه به «عوض کردن رمز» عوض می‌شوند. خط نتیجه … این خط تا تایپ دوباره در همان بخش می‌ماند. دیالوگ بسته نمی‌شود.

Other section fields, badges, and buttons stay as before until that section’s own `PUT` succeeds or a fresh `GET` refresh at step-2 entry. **No** full step-2 wipe on one 204.

### Q2 — Server stopped vs transient network on step 2

**بن ruling 2026-12-03 04:55 Tehran**: **Option B** (keys only — no new Persian).

- Counter knows server **stopped** mid-dialog (tray/server state no longer `running`): show **`kioskpw.err.offline`**; keep fields.
- **Transient** network/HTTP failure while server was thought running: show **`kioskpw.err.generic`**; keep fields.

### Q3 — Owner `PUT` wire format

**بن ruling 2026-12-03 04:55 Tehran**: **Option B**. Owner with an existing role row: **omit** `oldPassword` from JSON; discard anything typed in a hidden old field before send.

### Q4 — Mixed first-time / set per section

**بن ruling 2026-12-03 04:55 Tehran**: Old-password field visibility is **per role section independently** — e.g. Manager caller with `managerSet=true` and `operatorSet=false`: old field **shown** in manager section, **hidden** in operator section; validation and `PUT` mapper run per section.

### Q5 — AC-6 scope diff base

**بن ruling 2026-12-03 04:55 Tehran**: **Option C**. Scope guard = **squashed handoff commit’s parent** MUST equal `8c188639a340530af7aeb06aa47bce0a35dc2eed`; tree diff vs **that parent** (not an arbitrary merge-base).

### Q6 — S-1 temporary lock after wrong old password (replaces PO-Q2)

**Owner ruling 2026-12-03 15:43 (Asia/Tehran), verbatim**: «۱) آره، بعد از چند بار اشتباه موقتاً قفل شود»

Wrong **oldPassword** attempts on an **existing** credential row (per normalized role key, not per caller) count toward a short in-memory lock (**5** failures / **15** minutes, same constant shape as panel-login lock). While locked, `PUT` returns **429** with Persian message «به‌خاطر ۵ رمز فعلی اشتباه، تا ۱۵ دقیقه تغییر این رمز کیوسک قفل است.» Failed-attempt audit unchanged. Successful change resets the counter. Owner bypass unchanged (no old-password path). Bounded map with eviction at cap.

### Q7 — New password must differ from current

**Owner ruling 2026-12-03 15:44 (Asia/Tehran), verbatim**: «۱) نه، رمز جدید باید با رمز فعلی فرق کند»

When a row exists, server rejects `newPassword` that verifies against the stored hash with **400** `kiosk_new_password_same_as_current` and message «رمز جدید باید با رمز فعلی فرق داشته باشد.» Compare via hash verify only. First-time create (no row) is unaffected. Check order: after optional old-password verify (Manager), before cross-role must-differ; omitted old still **400** `kiosk_old_password_required`.

## Product traceability

This slice implements MVP installer/product rules documented in `docs/specs/step-mvp-b-installer-brief-final.md` (N-6, N-14, OQ-5, S-5, OQ-15) and QA catalog scenarios INS-07, KIO-17 (server/protocol), and ACL-18 (counter-app half). **Authoritative task facts, binding rulings, test names, and allowed paths** live in the pinned coordinator brief (agent store). This spec does not restate those product rules; it binds implementation to them.

**Design (slice A only)**: Ui/Ux copy **only** from agent store `input/kioskpw/spec-mvp-shell-tray.v2.7.1.md` (see References), section 6, table 4.3 item 6, and bound `kioskpw.*` keys plus `tray.menu.kioskpw` and `common.close`. **Do not** read strings from stale `spec-mvp-shell-tray.md` (sha256 `8a01bb6f…`). **Precedence**: on wording/layout, Ui/Ux wins; on behaviour, the brief wins (conflicts must be reported).

**Slice B (out of scope here)**: manager panel section after PR51; design source `spec-mvp-panel-kiosk-passwords.md` v2.1.

## Goal

Give Manager or Owner users a counter-app UI to create and change kiosk manager and kiosk operator passwords on the server. Passwords change only on the server; kiosks receive salted hashes on the next connect/heartbeat (`credentialsVersion`, OQ-5). No kiosk, panel, or billing production changes except the two allowed server files for old-password handling.

## Out of scope (non-goals)

- Manager panel (`wwwroot/operator/**`), slice B, and any edit to `spec-mvp-panel-kiosk-passwords.md`.
- Kiosk runtime behaviour (`GameClub.Kiosk/**`, `GameClub.Kiosk.Core/**` production), `verify-admin-password`, hashing scheme, migrations, installer, Guard, firewall, TLS, money/billing/lease.
- Panel login lock topic `panel-login-lock` (N-10): no hook into `KioskSetupLockTracker`; kiosk **old-password** lock (Q6) is separate in `KioskCredentialOldPasswordLockTracker` (not panel login).
- Changes to files listed in `pr51-changed-files-vs-main.txt` (including `MainWindow.xaml.cs`).
- Any server production file other than `KioskInstallerControllers.cs` (optional `OldPassword` on `PutCredentialRequest`, pass-through only), `Kiosk/KioskCredentialService.cs`, and `Kiosk/KioskCredentialOldPasswordLockTracker.cs` (Q6 lock + credential change rules).
- New Persian user-facing copy: **forbidden** except bound keys in Ui/Ux v2.7.1 (including the three old-password keys, now **نهایی**).
- **OI-B4 (sourced owner ruling, 2026-12-03 03:38 Asia/Tehran)**: In slice B, a Manager may change kiosk passwords from the manager panel without the current password (separate panel route or panel-context flag per بن). **Slice A must not** add any panel route, flag, `wwwroot` change, or tray-only bypass. Slice A keeps the old-password check, Owner bypass, and first-time skip exactly as the brief defines.
- QA catalog edits (`/workspace/qa/**`); KIO-17 oracle update for N1 is a QA follow-up.

## Allowed implementation paths

| Area | Paths |
|------|--------|
| Counter app | `src/GameClub.Shell/KioskPasswords/**` (new), `Shell/ShellTrayHost.cs`, `GameClub.Shell.csproj` (includes only) |
| Server | `KioskInstallerControllers.cs`, `Kiosk/KioskCredentialService.cs`, `Kiosk/KioskCredentialOldPasswordLockTracker.cs` |
| Tests | `tests/GameClub.Shell.Tests/**`, `tests/GameClub.Server.Tests/KioskPasswordUiContractTests.cs` (new), `tests/GameClub.Kiosk.Core.Tests/KioskPasswordRotationVerifierTests.cs` (new), `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellKioskPasswordsDialogTests.cs` (new file only) |
| Docs | This feature dir only until implement token |

## User scenarios and testing

### User Story 1 — Open dialog from tray (Priority: P1)

A Manager or Owner with the counter app running and the local server **running** opens the tray menu, chooses **«رمزهای کیوسک…»** (`tray.menu.kioskpw`, with ellipsis per ruling 10), after «توقف سرور», and gets a single dialog instance (or the existing window is brought to front).

**Independent test**: Shell.Tests tray/state logic + Windows integration tests for enablement and single instance (CI only).

**Acceptance scenarios**:

1. **Given** server state `running`, **When** the user opens the tray item, **Then** the WPF dialog opens with title key `kioskpw.window.title`.
2. **Given** server not `running`, **When** the tray menu is shown, **Then** the item is visible but disabled.
3. **Given** the dialog is already open, **When** the user clicks the tray item again, **Then** the same window is activated (no second instance).

---

### User Story 2 — Manager login gate (Priority: P1)

Step 1 uses `POST /api/operator/auth/login` with an in-memory cookie discarded on close. Operator role is refused client-side; Manager and Owner proceed after `GET /api/operator/kiosk-credentials`.

**Independent test**: `kioskpw_login_mapper_*` and ACL-18 server tests.

**Acceptance scenarios**:

1. **Given** valid Manager credentials, **When** login succeeds, **Then** step 2 is shown.
2. **Given** valid Owner credentials, **When** login succeeds, **Then** step 2 is shown.
3. **Given** valid Operator credentials, **When** login returns 200 with role Operator, **Then** `kioskpw.err.role` is shown, cookie discarded, step 2 not created.
4. **Given** expired session, **When** `PUT` returns 401, **Then** user returns to step 1 and secrets are cleared.

---

### User Story 3 — Set or change passwords (Priority: P1)

Step 2 shows manager and operator sections per Ui/Ux 6.3: status badges from `GET`, new/repeat fields, optional old-password field per rules below, and `PUT` with JSON body including `oldPassword` when required.

**Independent test**: INS-07, item 4 `oldpw_*` server tests, Shell.Tests validator/mappers/state machine.

**Acceptance scenarios**:

1. **Given** Manager and existing manager credential, **When** changing manager password, **Then** old field is shown and correct old password is required on client and server.
2. **Given** Owner, **When** changing either role, **Then** old field is hidden and server ignores old password.
3. **Given** first-time (role not set), **When** Manager creates password, **Then** old field is hidden and `PUT` with only `newPassword` succeeds.
4. **Given** successful `PUT` (204) for one section, **When** the mapper applies Ui/Ux §6.3 row 204, **Then** only that section’s password fields clear and its badge/button update; the other section is unchanged; success caption uses bound copy; step-2 body text remains verbatim `kioskpw.body`.

---

### User Story 4 — Old password policy (Priority: P1, server + UI)

Same-role old password is required for Manager when a row exists; cross-role old fails; wrong/missing old returns 400 with codes `kiosk_old_password_wrong` / `kiosk_old_password_required`, audit `kiosk.credential_old_password_failed` only; after five wrong olds per role, **429** `kiosk_old_password_locked`; successful change resets counter; new password must differ from current stored hash (400 `kiosk_new_password_same_as_current`); hash and `credentialsVersion` unchanged on refusal; no setup lock interaction.

**Independent test**: AC-7 and AC-8 test names in acceptance table below.

---

### Edge cases

- Step 2 unreachable: server **stopped** mid-dialog → **`kioskpw.err.offline`**, fields retained. **Transient** network/HTTP failure while server believed running → **`kioskpw.err.generic`**, fields retained. Step 1 uses the same key split where applicable (`kioskpw.err.offline` / `kioskpw.err.generic`).
- 400 `kiosk_passwords_must_differ`, `invalid_password`, `invalid_role`, 403 forbidden: mapped per brief R5.
- 429 login locked: show server Persian message or `kioskpw.err.locked` fallback (no limiter added in this PR).
- Persian digits in new password: rejected client-side (`kioskpw.err.charset`); shared net48/net10 code must not use net10-only APIs (e.g. `char.IsAsciiLetterOrDigit`).
- Loopback only: `http://127.0.0.1:5000`; no clipboard/logging/persistence of secrets.

## Functional requirements

- **FR-001 (R1)**: Tray menu MUST include item with visible label **«رمزهای کیوسک…»** (ellipsis included) using key id `tray.menu.kioskpw`, placed after «توقف سرور» and its separator; enabled only when server state is `running`; click opens or foregrounds the single dialog instance.
- **FR-002 (R2)**: Step 1 MUST use dialog-owned `HttpClient` with in-memory cookie only; Operator login refused with `kioskpw.err.role`; Manager/Owner proceed after successful `GET /api/operator/kiosk-credentials`.
- **FR-003 (R3)**: Step 2 MUST implement Ui/Ux section 6.3: badges (`kioskpw.state.set` / `.notSet`); old-password field **per section** (visibility table + Q4); new/repeat with eye toggle; create/change buttons calling `PUT` with `{ newPassword, oldPassword? }` — **omit** `oldPassword` for Owner and first-time rows (Q3); on **204**, clear fields and update badge/button **only for that section** per §6.3 row 204 (Q1); body text MUST be verbatim `kioskpw.body`.
- **FR-004 (R4)**: Client validation MUST mirror server rules: when old field shown, `kioskpw.err.oldEmpty` before `kioskpw.err.newEmpty`; ≥6 chars; `[A-Za-z0-9]` only; repeat match. **Field label** (not an error key): `kioskpw.old.password`. **Old-password error keys**: `kioskpw.err.oldEmpty`, `kioskpw.err.oldWrong`, plus existing `kioskpw.err.*` for new/repeat/format rules.
- **FR-005 (R5)**: Response handling per Ui/Ux 6.3 and brief §2.3: **204** per-section field clear and badge/button (Q1); old-password 400 under old field with focus/clear; other 400 under new; 401 → step 1; 403 role; **stopped** → `kioskpw.err.offline`; **transient** failure → `kioskpw.err.generic` (Q2); fields retained on Q2 errors.
- **FR-006 (R6)**: Secrets MUST NOT be logged, persisted, or clipboard-copied; cookie and fields cleared on close, 401, or success as specified; loopback base URL only.
- **FR-007 (R7)**: MUST NOT change production code outside allowed paths; controller remains pass-through (Rule 2b); business logic for old password lives in `KioskCredentialService.SetCredentialAsync`.
- **FR-008 (R8)**: NO new Persian copy; all user-facing strings from bound `kioskpw.*`, `tray.menu.kioskpw`, `common.close` per Ui/Ux v2.7.1.

### Old-password visibility (FR-003/004 detail)

| Caller | Role row exists | Old field |
|--------|-----------------|-----------|
| Owner | any | Hidden; server bypasses old check |
| Manager | no (first-time) | Hidden; `PUT` without `oldPassword` |
| Manager | yes (per section `*Set`) | Shown in that section only; label `kioskpw.old.password`; required client + server for that section’s change |

### Server old-password (FR-007 detail)

- Optional JSON `oldPassword` on `PutCredentialRequest`.
- `SetCredentialAsync` order: auth → format → role → create-race paths → load row → (Manager + row exists) lock check → required old → verify old → new≠current (hash) → cross-role must-differ → upsert + `kiosk.credential_set`.
- Errors: `kiosk_old_password_required`, `kiosk_old_password_wrong` (400); `kiosk_old_password_locked` (429); `kiosk_new_password_same_as_current` (400, «رمز جدید باید با رمز فعلی فرق داشته باشد.»). Old-password 400 messages MUST match v2.7.1 `kioskpw.err.oldEmpty` / `kioskpw.err.oldWrong`.
- Failed attempt: `kiosk.credential_old_password_failed` with `{ role }` only; no `kiosk.credential_set` on refusal.

## Success criteria (acceptance)

Binary checks; methods are automated test names unless noted.

| ID | Criterion | Verification (test names) |
|----|-----------|---------------------------|
| AC-1 | INS-07 server | `ins07_manager_real_login_status_false_then_put_manager_and_operator_status_true`, `ins07_stored_value_is_hash_not_plaintext_and_audit_has_actor_role_no_secret`, `ins07_owner_real_login_can_put`, `ins07_same_password_for_both_roles_rejected_400_must_differ_and_hash_unchanged`, `ins07_format_rejections_return_400_invalid_password`, `ins07_invalid_role_returns_400_invalid_role` |
| AC-2 | INS-07 counter app | `kioskpw_validator_*`, `kioskpw_put_mapper_*` (incl. 204 per-section + offline/generic split), `kioskpw_dialog_state_machine_saving_disables_only_that_section_fields`, `kioskpw_step2_body_says_next_connect` |
| AC-3 | KIO-17 server | `kio17_put_new_password_bumps_credentials_version_in_station_config_and_heartbeat_ack`, `kio17_verify_admin_password_accepts_new_refuses_old_over_real_endpoint`, `kio17_verifier_accepts_new_refuses_old_with_hash_made_by_real_password_hasher` |
| AC-4 | ACL-18 | `acl18_operator_real_login_get_and_put_both_roles_403_and_nothing_changes`, `acl18_anonymous_get_and_put_401`, `kioskpw_login_mapper_operator_role_200_is_refused_no_password_step`, `kioskpw_login_mapper_manager_and_owner_200_go_to_step2`, `kioskpw_login_mapper_401_invalid_login_generic_message_and_clears_password`, `kioskpw_login_mapper_429_login_locked_shows_server_message_or_fallback`, `kioskpw_login_mapper_server_stopped_shows_offline`, `kioskpw_login_mapper_transient_failure_shows_generic`, `kioskpw_dialog_discards_cookie_and_secrets_on_close` |
| AC-5 | Windows WPF (CI only) | `kioskpw_tray_item_present_disabled_when_stopped_enabled_when_running`, `kioskpw_second_click_brings_same_window_front_single_instance`, `kioskpw_dialog_operator_login_shows_role_error_and_no_password_fields` |
| AC-6 | Scope guard | Squashed handoff commit **parent** == `8c188639…`; `git diff --name-only` tree vs that parent against allowed list + `pr51-changed-files-vs-main.txt`; no existing test edited/skipped |
| AC-7 | Item 4 server | `oldpw_manager_change_requires_manager_old_and_succeeds_when_correct`, `oldpw_operator_change_requires_operator_old_and_succeeds_when_correct`, `oldpw_manager_old_does_not_satisfy_operator_change`, `oldpw_wrong_old_returns_400_kiosk_old_password_wrong_hash_version_unchanged_audit_failed_row`, `oldpw_empty_or_missing_old_when_set_returns_400_kiosk_old_password_required`, `oldpw_owner_can_change_without_old_and_ignores_wrong_or_empty_old`, `oldpw_manager_cannot_bypass`, `oldpw_first_time_without_old_succeeds`, `oldpw_wrong_old_does_not_touch_setup_lock_or_login`, `oldpw_server_400_messages_exact_match_kioskpw_err_oldEmpty_and_oldWrong_v271` |
| AC-8 | Item 4 UI | `kioskpw_validator_oldEmpty_before_newEmpty_when_old_field_shown`, `kioskpw_validator_skips_oldEmpty_when_first_time_or_owner`, `kioskpw_put_mapper_400_old_wrong_shows_server_persian_or_oldWrong_under_old_clears_old_keeps_new_repeat_keeps_focus`, `kioskpw_put_mapper_400_old_required_shows_server_persian_or_oldEmpty`, `kioskpw_dialog_hides_old_field_when_unset_or_caller_is_owner`, `kioskpw_dialog_shows_old_field_for_manager_when_set`, `kioskpw_dialog_old_field_per_section_when_mixed_set_state`, `kioskpw_put_sends_old_password_for_manager_change_omits_and_discards_for_owner_and_first_time`, `kioskpw_put_mapper_204_other_section_unchanged_after_one_section_success` |
| AC-M | Mutants | Brief section 8 mutant table — each fix has a killing test |

## Test policy

- TDD (Rule 2a): red test recorded before implementation per task; evidence in `red-green-log.md` at handoff.
- DB: `GAMECLUB_TEST_DATABASE=Host=localhost;Port=55432;Database=gameclub_test_<unique>;Username=gameclub;Password=gameclub` only; drop created DBs.
- Full `GameClub.Server.Tests` Release and Debug; `PackageRemoval*` 59/59; Billing, Kiosk.Core, Shell suite totals per plan baselines plus declared deltas.
- Windows integration tests: compile locally, **NOT RUN** on Linux; CI runs them.
- `pwsh` required on agent VM for `RestoreOldDumpOntoNewerSchemaTests`.

## Constraints and workflow

- .NET SDK 10.0.403 (`global.json`); Shell net48; Shell.Tests net10.0 compile-link pattern.
- Spec Kit gates: no implementation until token `APPROVED: implement specs/001-kiosk-admin-password-ui`.
- No PR/push until `GO push <sha>`.
- Constitution file under `.specify/memory/constitution.md` is still the default template (not project-ratified).

## Assumptions

1. **Behavioural source of truth** is the pinned r3 brief in the agent store, sha256 `9cde49351a4aea2ceae37d2926ab9d296dd3137d245bc8f83dcdf37c7bab1e29`. Brief sha256 `5807018423c7321bccf1af5414e51027d4b61ae14ca19ebbffc232db91ccd2b4` is the earlier version on which بن's rulings were recorded, not the live pin.
2. **Copy source of truth** for slice A is Ui/Ux `spec-mvp-shell-tray.v2.7.1.md`, sha256 `d21a9f732afff4d6229280f4f13b7006599b1c2a1b8613c8daeb04c5bec305fd`.
3. Plain HTTP on loopback/LAN for MVP (TLS deferred).
4. Owner test identity uses existing factory helper `owner` / `5678` after `ResetAsync`; no production seed change.
5. Offline kiosk password verification remains cache-based (OQ-5); no kiosk code change.

## Open questions

*(Empty — gate 1 items Q1–Q3 closed per coordinator, 2026-12-03 03:51 Asia/Tehran.)*

## References (read-only pins)

| Artifact | Agent store path | sha256 |
|----------|------------------|--------|
| Task brief (r3) | `/cursor/stores/bc-18d54d7a-84a3-5de8-b0fd-f98bde3a7823/input/kioskpw/kiosk-admin-password-brief.md` | `9cde49351a4aea2ceae37d2926ab9d296dd3137d245bc8f83dcdf37c7bab1e29` |
| Ui/Ux shell (**only** copy source; byte-identical to coordinator `/workspace/uiux/spec-mvp-shell-tray.md`) | `/cursor/stores/bc-18d54d7a-84a3-5de8-b0fd-f98bde3a7823/input/kioskpw/spec-mvp-shell-tray.v2.7.1.md` | `d21a9f732afff4d6229280f4f13b7006599b1c2a1b8613c8daeb04c5bec305fd` |
| Ui/Ux shell (**STALE — do not read strings**) | `input/kioskpw/spec-mvp-shell-tray.md` | `8a01bb6f9e5b15d8a8612380e26e4cc562b72a785e726466425ef9179e782321` |
| OI-B4 ruling | `ruling-OI-B4.md` | (informational; out of scope slice A) |
| PR51 forbid list | `pr51-changed-files-vs-main.txt` | per `SHA256SUMS` |