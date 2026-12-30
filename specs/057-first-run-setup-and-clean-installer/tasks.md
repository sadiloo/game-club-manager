# Tasks: First-run setup and clean installer (`057-first-run-setup-and-clean-installer`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/first-run-setup-and-clean-installer`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD RED→GREEN. DDD in `FirstRunSetupService` and `BackupSettingsService`. BQ-1..BQ-6, Q1=C, Q2=C, T1..T10. Zero regex/source-text mutant killers. Zero invented Persian. One migration `057FirstRunSetupAndCleanInstaller`.

**Encoding (mandatory)**:

- `.iss` files: **UTF-8 without BOM + LF**
- Any `.ps1` / `.psm1` file containing Persian text: **UTF-8 with BOM**

**Files (Stage 3 allow-list)**: see `plan.md` Stage 3 allow-list, including `docs/install/server-install.fa.md`.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/057-first-run-setup-and-clean-installer` before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and Q1=C / Q2=C / T1..T10 still hold
- [ ] T003 [P] Confirm base ancestry `e59b7d4c` or rebase onto latest `main` before Stage 3 product edits
- [ ] T004 [P] Confirm encoding rule is in the Stage 3 checklist: `.iss` UTF-8 without BOM + LF; Persian `.ps1`/`.psm1` UTF-8 with BOM

**Checkpoint**: Implement unlocked. No product code until T000.

---

## Phase 1 — RED tests first

> Write these tests FIRST. They MUST FAIL on base `e59b7d4c` (no setup routes, seed still throws, wizard still has account pages).

- [ ] T010 Create 0-user host helper: isolated `gameclub_test_*` DB, migrate, truncate `operator_users`, start without default-user seed (`tests/GameClub.Server.Tests/FirstRunSetupTests.cs`)
- [ ] T011 [P] [US1] Installed-mode seed with empty / null `InitialUsers` succeeds and leaves 0 users; default PINs are not created (AC-1, AC-3, M-1) — update `DatabaseSeedInitialUsersValidationTests.cs` expectations and add the new fact
- [ ] T012 [P] [US3] Anonymous `GET /api/operator/setup/status` on 0-user host returns 200 and exactly `{ needsSetup, canSetupHere }` (AC-3, M-10, M-11)
- [ ] T013 [P] [US2] Loopback `POST /api/operator/setup` with 1 Manager + 1 Operator creates hashed users; both can log in; status `needsSetup` becomes false (AC-5, M-12)
- [ ] T014 [US2] Validation matrix: missing Manager, missing Operator, bad username, `Boss`/`boss` duplicate, PIN `1234`, confirm mismatch, 10 extras → 400 and 0 users (AC-6, M-4, M-5, M-6, M-7, M-8, M-9)
- [ ] T015 [US3] After one user exists, loopback POST setup → 409 and count unchanged (AC-7, M-2)
- [ ] T016 [US3] Concurrent loopback POST setup → exactly one 200, others 409, only winner rows (AC-8, M-3)
- [ ] T017 [US3] Non-loopback status → `canSetupHere=false`; non-loopback POST → 403 and 0 users (BQ-6)
- [ ] T018 [US3] Non-loopback POST with `Host: localhost` → 403 and 0 users (M-19)
- [ ] T019 [US3] Non-loopback POST with `X-Forwarded-For: 127.0.0.1` → 403 and 0 users (M-19)
- [ ] T020 [P] [US5] Manager/Owner GET/PUT backup settings succeed; Operator GET/PUT/check → 403 and stored path unchanged (AC-11, M-13)
- [ ] T021 [US5] Empty save allowed; relative/malformed path → 400; missing folder → 400; same-drive returns warning and still saves (AC-11)
- [ ] T022 [P] [US2] jsdom: `needsSetup && canSetupHere` shows `#firstRunSetup` and hides `#login`; success path does not call login, shows BQ-1 banner, prefills first Manager username, focuses `#pin` (AC-4, AC-5, BQ-1, M-16) — `tests/GameClub.Server.Tests/Scripts/first-run-setup-selftest.mjs`
- [ ] T023 [US3] jsdom: `needsSetup && !canSetupHere` hides the form and shows the exact BQ-6 sentence (BQ-6)
- [ ] T024 [US5] jsdom: empty warning and same-drive warning appear; saved path survives reload (AC-13, M-14) — `tests/GameClub.Server.Tests/Scripts/backup-settings-selftest.mjs`
- [ ] T025 Run T011–T013 and T017 on base (or with routes absent) and record RED
- [ ] T026 Ban `Skip=`, source-regex mutant killers, and naked sleep synchronizers in the new tests

**Checkpoint**: New tests exist and are RED on base. No product GREEN yet.

---

## Phase 2 — Foundational server GREEN

- [ ] T030 Change `DatabaseSeed.EnsureAsync` so installed empty `InitialUsers` leaves 0 users and does not throw (`src/GameClub.Server/Services/DomainServices.cs`) (FR-004, M-1)
- [ ] T031 Add `FirstRunSetupService` with validation, hash, advisory lock `884_2003`, and transactional insert (`src/GameClub.Server/Setup/FirstRunSetupService.cs`) (FR-008..FR-012, T2, T3)
- [ ] T032 Add thin `OperatorSetupController` for GET status and POST setup (`src/GameClub.Server/Controllers/OperatorSetupController.cs`)
- [ ] T033 Exempt exact `/api/operator/setup/status` and `/api/operator/setup` in `OperatorMiddleware.cs` and `ApiMiddleware.cs` (T4, M-11)
- [ ] T034 Register `FirstRunSetupService` in `ServerApplication.cs`
- [ ] T035 Add catalog messages for new setup codes using locked UI spec / BQ-6 Persian (`BillingExceptionUserMessages.cs`)
- [ ] T036 Document setup routes in `openapi.json` with `"security": []` and extend `OpenApiOperatorRoutesDriftTests` empty-security exception (T8)

**Checkpoint**: T011–T019 GREEN.

---

## Phase 3 — User Story 5 backup settings

- [ ] T040 Add `BranchBackupSettingsEntity` and DbSet/mapping (`ShiftEntities.cs`, `AppDbContext.cs`)
- [ ] T041 Add the single migration `057FirstRunSetupAndCleanInstaller` plus Designer/snapshot
- [ ] T042 Implement `BackupSettingsService` validation, role check, sidecar write, and flag sync (`BackupSettingsService.cs`) (FR-015..FR-017, T5)
- [ ] T043 Add thin `OperatorBackupSettingsController` GET / check / PUT (`OperatorBackupSettingsController.cs`)
- [ ] T044 Register `BackupSettingsService` in `ServerApplication.cs`
- [ ] T045 Document backup routes in `openapi.json` with `OperatorSession`
- [ ] T046 Change `backup-daily.ps1` to read the sidecar when `-SecondaryBackupDir` is omitted; empty resolved secondary writes the missing flag; preserve UTF-8 BOM (FR-017, M-15, T9)
- [ ] T047 Add Windows behavioural test `installer/tests/BackupDailySettings.Tests.ps1`: sidecar path, run backup-daily with no secondary argument, dump copied; clear sidecar, missing flag written (AC-12, M-15)
- [ ] T048 Panel `#backupSecondarySection` after `#usersAdminSection`, Manager/Owner only, UI spec §2 copy (`index.html`, `app.js`) (AC-13, BQ-4)

**Checkpoint**: T020–T021, T024, T047 GREEN.

---

## Phase 4 — User Story 2 / 3 panel

- [ ] T050 Add `#firstRunSetup` markup and first-run boot in `index.html` / `app.js` using UI spec §1 copy, omitting `setup.securityNote` (AC-4, FR-013, FR-014)
- [ ] T051 Implement extra-card checkbox/count 1..9, hidden cards not submitted, client validation, BQ-1 success, 409 race banner (BQ-1, BQ-3)
- [ ] T052 jsdom T022–T024 GREEN

**Checkpoint**: Panel setup and settings selftests GREEN.

---

## Phase 5 — Installer, copy, encoding

- [ ] T060 Remove first-install and upgrade account/backup page creation; keep default-PIN pages; stop interactive `SaveAccountsJson` (`ServerWizard.inc.iss`) (FR-001, FR-005, BQ-2, BQ-5, M-17)
- [ ] T061 Set first-install welcome body to the Q1 locked sentence (`ServerWizard.inc.iss:1100`) (FR-021)
- [ ] T062 Keep `GetAccountsFile` / `-AccountsFile` wiring (`ServerPostinstallRun.iss`)
- [ ] T063 Accounts phase: missing file writes `server.json` without `InitialUsers` and does not require 3 accounts; present `/ACCOUNTS=` keeps today’s 3-account + exit 132 path (`server-postinstall.ps1`, UTF-8 BOM) (FR-002, FR-003, M-18, T6)
- [ ] T064 Empty secondary still writes `backup-secondary-missing.flag` and registers the task without `-SecondaryBackupDir`
- [ ] T065 Replace `docs/install/server-install.fa.md` line 39 with the Q2 locked paragraph (FR-021)
- [ ] T066 Update `installer/README.md` empty-`InitialUsers` sentence so it matches 0-user setup mode (English only)
- [ ] T067 Update `installer/tests/ServerWizardStatic.Tests.ps1` so it no longer requires removed backup-page strings as the product proof; keep default-PIN and exit-code asserts
- [ ] T068 Verify `.iss` UTF-8 no BOM + LF and Persian `.ps1` UTF-8 with BOM (FR-020, T9)

**Checkpoint**: Installer sources match BQ-2/BQ-5/Q1/Q2. Encoding check PASS.

---

## Phase 6 — Windows acceptance legs (T10)

- [ ] T070 Add `Invoke-B057-InteractiveCleanInstall.ps1`: UI Automation Next → Install, no `/ACCOUNTS=`, assert forbidden captions absent, Q1 welcome visible, exit 0, no runtime error, 0 users (AC-1, M-17)
- [ ] T071 Add `Invoke-B057-SilentZeroUserSetup.ps1`: `/VERYSILENT` without `/ACCOUNTS=`, status two fields, loopback setup, login (AC-3, AC-5, M-18)
- [ ] T072 Insert Reset + B057 legs into `$script:AcceptanceLegTable` before `B1`; keep B1 `/ACCOUNTS=`, `R8f-InvalidAccounts` exit 132, and `B13` default-PIN upgrade (`scripts/windows/ci-installer-acceptance.ps1`)
- [ ] T073 Recompute and pin `$script:AcceptanceLegNamesSha256`
- [ ] T074 Add the new scripts to `Test-CiInstallerAcceptanceLedger.ps1` `$markers`
- [ ] T075 Confirm unused-script gate still passes (every `Invoke-*.ps1` is in the table)

**Checkpoint**: Leg table, pin, and ledger markers agree. Existing `/ACCOUNTS=` legs unchanged in intent.

---

## Phase 7 — Mutants, build, full run

- [ ] T080 Stage 3 mutant demos M-1..M-19: temporary local edits, prove the mapped behavioural tests RED, revert fully; do not commit mutant diffs
- [ ] T081 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj`
- [ ] T082 Targeted: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~FirstRunSetupTests|FullyQualifiedName~BackupSettingsTests|FullyQualifiedName~FirstRunSetupJsTests|FullyQualifiedName~BackupSettingsJsTests|FullyQualifiedName~DatabaseSeedInitialUsersValidationTests|FullyQualifiedName~OpenApiOperatorRoutesDriftTests"`
- [ ] T083 Full run once: `scripts/agent/test.sh all`
- [ ] T084 Confirm committed diff stays inside the Stage 3 allow-list; LF-only; zero `Skip=`; encoding rule held
- [ ] T085 Windows `windows-2022 installer` acceptance green on the implementation SHA (AC-14)

**Checkpoint**: Stage 3 done only after T000, T083, and T085 PASS. Stage 1 stops here with tasks unchecked.

---

## Dependencies

- Phase 0 blocks all Stage 3 work
- Phase 1 RED tests before Phase 2–6 GREEN
- Phase 2 unblocks setup HTTP GREEN
- Phase 3 depends on Phase 2 DI/OpenAPI pattern
- Phase 4 depends on Phase 2 routes
- Phase 5 can proceed after Phase 2 seed change
- Phase 6 depends on Phase 5 installer behaviour
- Phase 7 depends on Phases 2–6

## AC / mutant map

| ID | Tasks |
| --- | --- |
| AC-1 | T011 T060 T061 T070 |
| AC-2 | T063 T072 |
| AC-3 | T011 T012 T063 T071 |
| AC-4 | T022 T050 |
| AC-5 | T013 T022 T051 T071 |
| AC-6 | T014 T031 |
| AC-7 | T015 |
| AC-8 | T016 |
| AC-9 | T060 T072 |
| AC-10 | T072 (B4 kept-pg) |
| AC-11 | T020 T021 T042 |
| AC-12 | T046 T047 |
| AC-13 | T024 T048 |
| AC-14 | T068 T083 T085 |
| BQ-6 | T017 T018 T019 T023 |
| M-1..M-19 | T011–T024, T047, T070, T071, T080 |
