# Implementation Plan: Kiosk admin passwords (counter app, slice A)

**Branch**: `cursor/kioskpw-tray-staging` | **Date**: 2026-12-03 | **Spec**: [spec.md](./spec.md)  
**Base commit**: `8c188639a340530af7aeb06aa47bce0a35dc2eed`  
**Brief pin (r3)**: sha256 `9cde49351a4aea2ceae37d2926ab9d296dd3137d245bc8f83dcdf37c7bab1e29`  
**Ui/Ux pin (only copy source)**: `/cursor/stores/bc-18d54d7a-84a3-5de8-b0fd-f98bde3a7823/input/kioskpw/spec-mvp-shell-tray.v2.7.1.md` sha256 `d21a9f732afff4d6229280f4f13b7006599b1c2a1b8613c8daeb04c5bec305fd` (byte-identical to coordinator `/workspace/uiux/spec-mvp-shell-tray.md`). **STALE:** `spec-mvp-shell-tray.md` sha256 `8a01bb6f9e5b15d8a8612380e26e4cc562b72a785e726466425ef9179e782321` — never read strings.

## Summary

Deliver slice A of kiosk credential management: a shell tray entry **«رمزهای کیوسک…»** opening a single-instance WPF dialog (Manager/Owner only) that calls existing operator auth and `kiosk-credentials` APIs, plus **server item 4** — optional `oldPassword` on `PUT` with checks in `KioskCredentialService.SetCredentialAsync` (Owner bypass, first-time skip, failed audit only). Pure dialog logic is compile-linked into `GameClub.Shell.Tests` on Linux; WPF/tray behaviour is Windows CI only.

Technical approach: TDD per brief §8 (red-first, `red-green-log.md` at handoff); Rule 2b for server (controller pass-through only); shared net48-compatible validation/mappers/state machine under `src/GameClub.Shell/KioskPasswords/`; `System.Text.Json` on loopback `http://127.0.0.1:5000`.

## Technical Context

| Item | Value |
|------|--------|
| **Languages** | C# — Shell net48 (WPF/WinForms), Server/Kiosk.Core/Shell.Tests net10.0 |
| **SDK** | .NET 10.0.403 (`global.json`) |
| **Dependencies** | Existing: ASP.NET Core, EF Core, WPF, `System.Text.Json` 8.0.5 in Shell — **no new NuGet** |
| **Storage** | PostgreSQL via `GAMECLUB_TEST_DATABASE` (tests); server stores `KioskCredentials.PasswordHash` |
| **Testing** | xUnit, `scripts/agent/test.sh`, WebApplicationFactory, Shell file compile-link pattern |
| **Platforms** | Linux: build + logic tests; Windows CI: WPF integration tests (NOT RUN locally) |
| **Constraints** | Allowed paths only; no sleeps in tests; port **55432** only; `pwsh` for dump-restore tests |

## Environment (P3 — completed on this agent VM)

| Component | Setup |
|-----------|--------|
| **.NET SDK** | 10.0.403 via `.cursor/install.sh` |
| **PowerShell** | 7.7.0 (`pwsh`) for `RestoreOldDumpOntoNewerSchemaTests` |
| **PostgreSQL** | Local instance `PGDATA=/tmp/pg55432_data`, **port 55432**, user `gameclub` / password `gameclub` |
| **Connection string** | Always set full string including `Database=`, e.g. `Host=localhost;Port=55432;Database=gameclub_test_<unique>;Username=gameclub;Password=gameclub` |

All baseline runs used unique database names under `gameclub_test_kioskpw_*` on this VM at code tree `8c188639` (only `specs/` differs on branch).

## Measured baselines (base `8c188639`, net10.0)

Measured **2026-12-03** on this agent. Targets after implementation = **measured base + declared delta**; **Release and Debug must match** for Server.Tests.

| Suite | Configuration | Measured passed | Failed | Notes |
|-------|---------------|-----------------|--------|-------|
| `GameClub.Server.Tests` | Release | **692** | 0 | Full suite |
| `GameClub.Server.Tests` | Debug | **692** | 0 | Full suite |
| `PackageRemoval*` (within Server.Tests) | Release | **59** | 0 | Filter `FullyQualifiedName~PackageRemoval` |
| `PackageRemoval*` | Debug | **59** | 0 | Same filter |
| `GameClub.Billing.Tests` | Release | **222** | 0 | |
| `GameClub.Kiosk.Core.Tests` | Release | **228** | 0 | |
| `GameClub.Shell.Tests` | Release | **105** | 0 | |

**List-tests (unexpanded Theory rows)** on same base: Server 692, PackageRemoval 59, Billing 222, Kiosk.Core 228, Shell 105 — consistent with run totals above.

### Declared deltas (measured post-implement — بن ruling 2026-12-03 06:14 Tehran)

| Suite | Base measured | Declared delta (executed rows) | Target (Release == Debug where run) |
|-------|---------------|-------------------------------|-------------------------------------|
| Server.Tests | 692 | **+27** (`KioskPasswordUiContractTests.cs`: 20 methods, +7 Theory expansions) | **719** / **719** |
| Kiosk.Core.Tests | 228 | **+1** | **229** |
| Shell.Tests | 105 | **+32** (24 `[Fact]` + 1 `[Theory]` × **8** `InlineData`) | **137** / **137** |

### Declared deltas — r3 review (بن 2026-12-03, on parent `26c03a5`)

| Suite | r2 target | r3 delta (executed rows) | r3 target |
|-------|-----------|--------------------------|-----------|
| Server.Tests | **719** | **+14** (r3 + r3b + r3d docs/lock/new-same/advisory) | **733** / **733** |
| Shell.Tests | **137** | **+14** DialogService `[Fact]` + **+3** validator/dialog (length + r3b/c) | **154** / **154** |

**F10 / first-time race (r3):** Parallel first-time credential create uses the same service path as concurrent change (`SetCredentialAsync` insert + unique-role conflict / conditional update). Losers return **409** `kiosk_credential_conflict` (never **500**), covered by `oldpw_parallel_first_time_manager_create_only_one_succeeds` (RED logged on `26c03a5`).

**Max length (r3):** `KioskCredentialService.MaxPasswordLength` / `KioskPasswordRules.MaxLength` = **128**; client and server; 129 → `invalid_password` with Persian length message / client `ErrTooLong` (not charset).

**In r3d:** S-1 old-password lock (Q6), new≠current (Q7), advisory lock id, docs/evidence. **Still out:** Caps Lock (P-4), P-8 `kiosk-hash-sync` → [follow-ups.md](./follow-ups.md).

**Windows CI:** **8** `[Fact]` in `ShellKioskPasswordsDialogTests.cs` (`Category=WindowsShell`); list in [scope-r3.md](./scope-r3.md#wpf-ci).
| Billing.Tests | 222 | **+0** | **222** |
| PackageRemoval* | 59 | **+0** | **59/59** |

**Why +27 not +20 on Server:** brief §8 lists **20 test methods**; `dotnet test` counts each `[Theory]` `InlineData` as its own row. This slice adds **+7** expanded rows (`ins07_format_rejections` ×7, `oldpw_empty_or_missing` ×2) → **692 + 27 = 719**. No padding rows.

#### Server.Tests reconciliation (+27 executed rows)

| # | Test method | Rows | Why needed (not padding) |
|---|-------------|-----:|---------------------------|
| 1 | `ins07_manager_real_login_status_false_then_put_manager_and_operator_status_true` | 1 | INS-07 polarity: first-time PUT without old |
| 2 | `ins07_stored_value_is_hash_not_plaintext_and_audit_has_actor_role_no_secret` | 1 | hash + audit, no secret leak |
| 3 | `ins07_owner_real_login_can_put` | 1 | Owner first-time PUT (Q3) |
| 4 | `ins07_same_password_for_both_roles_rejected_400_must_differ_and_hash_unchanged` | 1 | OQ-15 must-differ |
| 5 | `ins07_format_rejections_return_400_invalid_password` | **7** | brief fixed matrix: `ab`, 5-char, space, hyphen, Persian digits, `pässword1`, empty — each distinct invalid_password path |
| 6 | `ins07_invalid_role_returns_400_invalid_role` | 1 | invalid_role code |
| 7 | `kio17_put_new_password_bumps_credentials_version_in_station_config_and_heartbeat_ack` | 1 | credentialsVersion + heartbeat |
| 8 | `kio17_verify_admin_password_accepts_new_refuses_old_over_real_endpoint` | 1 | real verify-admin-password N1 |
| 9 | `oldpw_manager_change_requires_manager_old_and_succeeds_when_correct` | 1 | same-role old success |
| 10 | `oldpw_operator_change_requires_operator_old_and_succeeds_when_correct` | 1 | operator old success |
| 11 | `oldpw_manager_old_does_not_satisfy_operator_change` | 1 | cross-role old refused |
| 12 | `oldpw_wrong_old_returns_400_kiosk_old_password_wrong_hash_version_unchanged_audit_failed_row` | 1 | wrong old + failed audit |
| 13 | `oldpw_empty_or_missing_old_when_set_returns_400_kiosk_old_password_required` | **2** | omitted vs empty `oldPassword` (both 400 required) |
| 14 | `oldpw_owner_can_change_without_old_and_ignores_wrong_or_empty_old` | 1 | Owner bypass |
| 15 | `oldpw_manager_cannot_bypass` | 1 | Manager not treated as Owner |
| 16 | `oldpw_first_time_without_old_succeeds` | 1 | first-time skip |
| 17 | `oldpw_wrong_old_does_not_touch_setup_lock_or_login` | 1 | no setup lock on PUT old failure |
| 18 | `oldpw_server_400_messages_exact_match_kioskpw_err_oldEmpty_and_oldWrong_v271` | 1 | exact Persian 400 messages (H1) |
| 19 | `acl18_operator_real_login_get_and_put_both_roles_403_and_nothing_changes` | 1 | ACL-18 operator |
| 20 | `acl18_anonymous_get_and_put_401` | 1 | ACL-18 anonymous |
| | **Total** | **27** | |

**Shell.Tests delta detail (32 executed rows):**

| Kind | Test name | Expanded count |
|------|-----------|----------------|
| Theory | `kioskpw_validator_new_password_and_repeat_rules` | **8** InlineData: (1) empty new → `err.newEmpty`; (2) `abcde` → `err.tooShort`; (3) `abcde!` → `err.charset`; (4) `abc def` → `err.charset`; (5) `۱۲۳۴۵۶` → `err.charset`; (6) empty repeat → `err.repeatEmpty`; (7) mismatch → `err.mismatch`; (8) `Abc123`/`Abc123` → valid |
| Fact | `kioskpw_put_mapper_204_clears_fields_sets_badge_created_and_button_change` | 1 |
| Fact | `kioskpw_put_mapper_204_other_section_unchanged_after_one_section_success` | 1 | Q1 per-section 204 |
| Fact | `kioskpw_put_mapper_400_must_differ_shows_server_message_under_new_field` | 1 |
| Fact | `kioskpw_put_mapper_401_returns_to_login_step_and_clears_fields` | 1 |
| Fact | `kioskpw_put_mapper_403_shows_role_message` | 1 |
| Fact | `kioskpw_put_mapper_server_stopped_shows_offline_keeps_fields` | 1 | Q2 |
| Fact | `kioskpw_put_mapper_transient_http_failure_shows_generic_keeps_fields` | 1 | Q2 |
| Fact | `kioskpw_put_mapper_400_old_wrong_shows_server_persian_or_oldWrong_under_old_clears_old_keeps_new_repeat_keeps_focus` | 1 |
| Fact | `kioskpw_put_mapper_400_old_required_shows_server_persian_or_oldEmpty` | 1 |
| Fact | `kioskpw_dialog_state_machine_saving_disables_only_that_section_fields` | 1 |
| Fact | `kioskpw_step2_body_says_next_connect` | 1 |
| Fact | `kioskpw_validator_oldEmpty_before_newEmpty_when_old_field_shown` | 1 |
| Fact | `kioskpw_validator_skips_oldEmpty_when_first_time_or_owner` | 1 |
| Fact | `kioskpw_dialog_hides_old_field_when_unset_or_caller_is_owner` | 1 |
| Fact | `kioskpw_dialog_shows_old_field_for_manager_when_set` | 1 |
| Fact | `kioskpw_dialog_old_field_per_section_when_mixed_set_state` | 1 | Q4 mixed `*Set` |
| Fact | `kioskpw_put_sends_old_password_for_manager_change_omits_and_discards_for_owner_and_first_time` | 1 | Q3 |
| Fact | `kioskpw_login_mapper_operator_role_200_is_refused_no_password_step` | 1 |
| Fact | `kioskpw_login_mapper_manager_and_owner_200_go_to_step2` | 1 |
| Fact | `kioskpw_login_mapper_401_invalid_login_generic_message_and_clears_password` | 1 |
| Fact | `kioskpw_login_mapper_429_login_locked_shows_server_message_or_fallback` | 1 |
| Fact | `kioskpw_login_mapper_server_stopped_shows_offline` | 1 | Q2 |
| Fact | `kioskpw_login_mapper_transient_failure_shows_generic` | 1 | Q2 |
| Fact | `kioskpw_dialog_discards_cookie_and_secrets_on_close` | 1 |
| **Total new Shell rows** | | **32** → target **137** |

#### Shell.Tests reconciliation (+32 executed rows)

| # | Test method | Rows | Why needed (not padding) |
|---|-------------|-----:|---------------------------|
| 1 | `kioskpw_validator_new_password_and_repeat_rules` | **8** | brief §8 fixed charset/length/repeat matrix (incl. Persian digits row) |
| 2–25 | Each `[Fact]` in table above (`kioskpw_put_*`, `kioskpw_dialog_*`, `kioskpw_login_*`, `kioskpw_validator_*`, `kioskpw_step2_*`, `kioskpw_put_sends_*`) | **24** | one row per AC-2/AC-4/AC-8 method; clarify Q1–Q4 names included |
| | **Total** | **32** | **105 + 32 = 137** |

### Allowed paths — test harness exception (بن 2026-12-03 06:14)

| Path | Reason |
|------|--------|
| `tests/GameClub.Server.Tests/GameClubWebApplicationFactory.cs` | **One-line** `S3TestHelpers` truncate: add `kiosk_credentials` so `ResetAsync` clears credential rows between contract tests (INS-07 first-time GET false; no edit to `KioskCredentialsApiTests.cs`) |

All other `tests/**` changes: new topic files or `csproj` compile-link lines only (see handoff `git diff --stat`).

Windows merge bar (separate project, not in Shell.Tests total): **3** × `[Fact]` in `ShellKioskPasswordsDialogTests.cs`, executed in CI job **`windows-shell`** (`.github/workflows/ci.yml`), step **`windows shell integration`** → `scripts/windows/ci-shell.ps1` (`Category=WindowsShell`). Local: compile only.

## Constitution Check

**Waiver**: `.specify/memory/constitution.md` is the unratified Spec Kit template; AGENTS.md + KERNEL-SK + Checkpoint template v2.2 supersede it for all gate checks (بن, 2026-12-03).

`.specify/memory/constitution.md` is still the generic template (not project-ratified). **Gates applied from KERNEL-SK / task prompt instead:**

| Principle | Plan compliance |
|-----------|-----------------|
| Test-first (Rule 2a) | Each implementation task starts with failing test + log entry |
| DDD (Rule 2b) | Old-password logic only in `KioskCredentialService`; controller pass-through |
| Scope | Allowed paths only; AC-6 diff guard |
| Security | No secret logging; loopback HTTP; in-memory cookie |

**Post-design re-check (before implement token)**: No constitution violations requiring Complexity Tracking.

## Project Structure

### Documentation (this feature)

```text
specs/001-kiosk-admin-password-ui/
├── spec.md          # Gate 1 approved (updated post gate-1 fixes)
├── plan.md          # This file (gate 2)
├── tasks.md         # Gate 3 (P5–P6)
├── red-green-log.md # At handoff (not yet)
└── (optional Phase-1 artifacts deferred — contracts are existing HTTP API)
```

### Source layout (to be created at implement token)

```text
src/GameClub.Shell/
├── KioskPasswords/
│   ├── KioskPasswordStrings.cs      # key → verbatim Persian from v2.7.1 table
│   ├── KioskPasswordValidator.cs
│   ├── KioskPasswordLoginMapper.cs
│   ├── KioskPasswordPutMapper.cs
│   ├── KioskPasswordDialogState.cs
│   ├── KioskPasswordApiClient.cs    # loopback HttpClient + cookie handler
│   ├── KioskPasswordsWindow.xaml(.cs)
│   └── …                            # as needed for Ui/Ux §6
├── Shell/ShellTrayHost.cs           # tray item + open/bring-to-front

src/GameClub.Server/
├── Controllers/KioskInstallerControllers.cs   # OldPassword on DTO
└── Kiosk/KioskCredentialService.cs          # old-password branch; server-local verbatim literals for the two 400 messages (no Shell reference)

tests/
├── GameClub.Server.Tests/KioskPasswordUiContractTests.cs
├── GameClub.Kiosk.Core.Tests/KioskPasswordRotationVerifierTests.cs
├── GameClub.Shell.Tests/KioskPasswords/*.cs (link compile)
└── GameClub.Shell.Windows.IntegrationTests/Wpf/ShellKioskPasswordsDialogTests.cs
```

**Structure decision**: Single feature module under `KioskPasswords/` with testable pure types; WPF view thin; server change minimal (two files).

## Implementation Phases (for tasks.md)

Phases are ordered for dependencies and TDD. Each phase ends with targeted `test.sh` runs; full gate at handoff.

### Phase A — Server item 4 (Rule 2b, can parallelize tests before Shell)

1. Add `KioskPasswordUiContractTests.cs` red tests: `oldpw_*` (9) then implementation in `KioskCredentialService` + DTO.
2. Extend same file: `ins07_*` (6), `kio17_*` (2), `acl18_*` (2) — red then green.
3. Verify existing `KioskCredentialsApiTests` / `KioskSetupVerifyLockTests` unchanged and green.

### Phase B — Shell pure logic (Linux-runnable)

1. `KioskPasswordStrings` from v2.7.1 keys (no invented Persian).
2. Validator + login/Put mappers + state machine tests (`kioskpw_*`) red → green.
3. `KioskPasswordRotationVerifierTests` (Kiosk.Core) red → green.
4. Compile-link new sources in `GameClub.Shell.Tests.csproj`.

### Phase C — Shell WPF + tray (Windows CI for runtime)

1. `ShellTrayHost` tray item (enabled when server running).
2. `KioskPasswordsWindow` Ui/Ux §6 (step 1 / step 2, old field visibility).
3. Single-instance / bring-to-front behaviour.
4. Add `ShellKioskPasswordsDialogTests.cs` (NOT RUN locally).

### Phase D — Verification and handoff

1. Build net48 Shell + net10.0 tests with `-warnaserror` (0 warnings).
2. Full Server Release + Debug (target **719/719**), PackageRemoval 59/59, Billing 222, Kiosk.Core 229, Shell **137/137** Release and Debug.
3. Mutant table (brief §8) filled with killing test per row.
4. `red-green-log.md`, single squashed commit, handoff patch to agent store (no push until `GO push`).

## Key design decisions

| Decision | Rationale |
|----------|-----------|
| Tray label with «…» | Ruling 10 / Q1 closed — visible «رمزهای کیوسک…», key `tray.menu.kioskpw` |
| Old-password copy نهایی | Owner 03:50 + Ui/Ux v2.7.1 — Shell via `KioskPasswordStrings`; server via **private static nested literals** in `KioskCredentialService.cs` («رمز فعلی را وارد کنید.» / «رمز فعلی اشتباه است.»); `oldpw_server_400_messages_exact_match_…` guards drift |
| Copy pin | Only agent store `spec-mvp-shell-tray.v2.7.1.md`; stale `spec-mvp-shell-tray.md` never used |
| Operator 200 refused in UI | Brief §2.1 #4 — no server change for role; client maps `kioskpw.err.role` |
| Owner bypass in service | `OperatorContext.Role` from DB, not cookie claims |
| No `KioskSetupLockTracker` on PUT old failures | Brief §2.3 + N-10 out of scope |
| OI-B4 | Recorded out of scope; slice B panel bypass deferred |

## Risk and side effects

| Risk | Mitigation |
|------|------------|
| Slice B panel PUT without oldPassword (OI-B4) | No slice A workaround; documented for slice B prompt |
| Singleton `KioskSetupLockTracker` in KIO-17 test | Use `SimulatedRemoteIpAddress` / single wrong attempt (brief §4.1) |
| net48/net10 shared validator | Explicit char-range checks; no `IsAsciiLetterOrDigit` |
| PR51 file overlap | Squashed handoff parent `8c188639` tree diff vs allowed list + `pr51-changed-files-vs-main.txt` (AC-6 Q5) |

## Complexity Tracking

No constitution exceptions. Server surface area intentionally limited to two files.

## Gate 2 exit criteria

- [x] Baselines measured and recorded (this file).
- [x] Environment Postgres 55432 + `gameclub` user ready.
- [x] Plan phases map to spec FR/AC and brief §8 test names.
- [x] **tasks.md** (gate 3 draft) — written; awaiting approval.
- [ ] Implement token — **not issued**.

## Open questions

*(Empty — inherit closed spec questions.)*