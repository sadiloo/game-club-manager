# Tasks: Selectable install path (`058-selectable-install-path`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/selectable-install-path`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD RED→GREEN. DDD in `CheckpointLayoutResolver` and `BackupSettingsService`. BQ-1..BQ-10, updated BQ-10, Q1=B, Q2=B, Q3=A, Q4=A, T1..T6. Zero regex/source-text mutant killers. Zero invented Persian. **No EF migration.**

**Encoding (mandatory)**:

- `.iss` files: **UTF-8 without BOM + LF**
- Any `.ps1` / `.psm1` file containing Persian text: **UTF-8 with BOM + LF**

**Files (Stage 3 allow-list)**: see `plan.md` Stage 3 allow-list, including `docs/install/server-install.fa.md`.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/058-selectable-install-path` before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and Q1=B / Q2=B / Q3=A / Q4=A / updated BQ-10 / T1..T6 still hold
- [ ] T003 [P] Confirm base ancestry `7c3d1e37` or rebase onto latest `main` before Stage 3 product edits
- [ ] T004 [P] Confirm encoding rule is in the Stage 3 checklist: `.iss` UTF-8 without BOM + LF; Persian `.ps1`/`.psm1` UTF-8 with BOM + LF

**Checkpoint**: Implement unlocked. No product code until T000.

---

## Phase 1 — RED tests first

> Write these tests FIRST. They MUST FAIL on base `7c3d1e37` (ProgramData defaults, no `primaryBackupDir`, hardcoded panel path).

- [ ] T010 [P] [US5] `CheckpointLayoutResolver` unified: BaseDirectory `{root}\Server` + marker → config/logs/backups/pg under `{root}` (AC-7, MI-6) — `tests/GameClub.Server.Tests/CheckpointLayoutResolverTests.cs`
- [ ] T011 [P] [US5] Resolver legacy marker / ProgramData fallback keeps ProgramData roots (AC-10, MI-18)
- [ ] T012 [P] [US5] Env overrides `CHECKPOINT_SERVER_CONFIG` / logs still win (existing tests)
- [ ] T013 [US5] SetupCli `--check-default-pins` uses the resolver and honours `CHECKPOINT_SERVER_CONFIG` (AC-8, MI-7)
- [ ] T014 [P] [US5] GET `/api/operator/settings/backup` includes `primaryBackupDir` equal to the resolved primary; Operator still 403 (AC-7, BQ-8, MI-8) — `BackupSettingsTests.cs`
- [ ] T015 [US5] Same-drive warning follows the resolved primary drive, not letter `C` (MI-9)
- [ ] T016 [US5] `IsPrimaryOrUnder` uses the resolved primary, so secondary = `{app}\backups` is rejected (AC-7)
- [ ] T017 [P] [US5] jsdom: panel body uses GET `primaryBackupDir` with FSI/PDI; before GET, the no-path sentence; same-drive warning still uses existing `warnSame` (criterion 16) — `backup-settings-selftest.mjs`
- [ ] T018 [P] [US5] Shell resolver reads config/logs from unified root (MI-10) — Shell test project
- [ ] T019 [US5] OpenAPI backup GET/PUT/check response schema includes `primaryBackupDir`; drift test stays green
- [ ] T020 Run T010, T014, T017 on base and record RED
- [ ] T021 Ban `Skip=`, source-regex mutant killers, and naked sleep synchronizers in the new tests

**Checkpoint**: New tests exist and are RED on base. No product GREEN yet.

---

## Phase 2 — Foundational runtime GREEN (DDD)

- [ ] T030 Add `src/GameClub.Server/Hosting/CheckpointLayoutResolver.cs` with override → marker → legacy → ProgramData fallback (T3, FR-011)
- [ ] T031 Switch `WindowsServiceHosting` config/logs to the resolver (C-1, C-2, C-3, MI-6)
- [ ] T032 Switch `SetupCli` to the resolver (C-4, MI-7)
- [ ] T033 Switch `ServerStatusService` backups path to the resolver (C-5)
- [ ] T034 Update `BackupSettingsService` primary/sidecar/flag/same-drive/`IsPrimaryOrUnder`; add `PrimaryBackupDir` to the DTO (C-6..C-9, FR-012, MI-8, MI-9)
- [ ] T035 Return `primaryBackupDir` from GET/check/PUT in `OperatorBackupSettingsController` (thin controller)
- [ ] T036 Document `primaryBackupDir` in `openapi.json`
- [ ] T037 Add Shell `CheckpointLayoutResolver` and switch `ShellPaths` (C-11, C-12, MI-10)
- [ ] T038 Panel `BACKUP_COPY.body` dynamic path + loading sentence without path (`app.js`) (C-10, FR-016)

**Checkpoint**: T010–T019 GREEN.

---

## Phase 3 — PowerShell layout, quoting, ACL

- [ ] T040 Add `Get-CheckpointInstallLayout` to `CheckpointInstall.Common.psm1`; quote `icacls` path (T-16, MI-14)
- [ ] T041 Point `server-postinstall.ps1` roots at the layout helper; pass `-InstallDir` or derive from `$PSScriptRoot`; write `install-layout.json` (T-1..T-13, I-7)
- [ ] T042 Create data dirs under the resolved data root and apply recursive ACL hardening (trap 2, FR-010, MI-12, MI-13)
- [ ] T043 `Initialize-CheckpointPostgres.ps1`, `restore.ps1`, `backup-daily.ps1`, `Read-ServerJsonConnection.ps1`, `Test-CheckpointPgDataCluster.ps1`, `Get-InstallerOpenSessionCount.ps1`, `Get-ServerLanIPv4Addresses.ps1`, `Apply-DefaultPinReplacements.ps1` resolve live roots (T-14, T-18, T-20, T-22..T-26, MI-5)
- [ ] T044 `CheckpointDbConfig.ps1` uses resolved PgRoot and does **not** fall back to PATH (T-21, MI-20)
- [ ] T045 XML-escape scheduled-task arguments (T-19, MI-15)
- [ ] T046 Replace `-Path` with `-LiteralPath` on install-tree lookups, including WebView2 `_thirdparty` (T-9, MI-16)
- [ ] T047 Failure ini / recovery log / Common.psm1 log helpers follow the resolved logs root (T-3, T-17, MI-22)
- [ ] T048 Preserve UTF-8 BOM on every edited Persian `.ps1`/`.psm1`

**Checkpoint**: Tools resolve custom roots; quoting and ACL helpers exist. Product installer layout may still be RED until Phase 4.

---

## Phase 4 — Installer wizard, layout, upgrade, uninstall

- [ ] T060 [US1] `CheckpointServer.iss`: `DefaultDirName=C:\Checkpoint`, `DisableDirPage=no`, `AppendDefaultDirName=no`, `UsePreviousAppDir=yes`, `DirExistsWarning=no`, UNC/network/root denied, `[Messages]` copy, `[Files]` dest `{app}\Server` / `{app}\PostgreSQL` / `{app}\tools` / `{app}\docs` / `{app}\_thirdparty`, `[Dirs]` under `{app}` (I-1..I-4, FR-001..FR-003, BQ-1, BQ-2)
- [ ] T061 [US1] Icons / `[Run]` / finish scripts point at `{app}\Server` and `{app}\docs` / `{app}\tools`
- [ ] T062 [US2] Normalize + validate rows 1,2,3,4,5,6,7,7б,8,9,9б,10,11,12,13; LTR DirEdit; FSI/PDI; exit 145 silent (FR-004, FR-005, FR-019, FR-025, FR-026, Q3, Q4, MI-23, MI-24)
- [ ] T063 [US3] Skip `wpSelectDir` on upgrade; reject different `/DIR=` with BQ-4 sentence and exit 146 (I-16, FR-006, MI-17)
- [ ] T064 [US3] First-install / pgdata detect: installed upgrade uses previous layout; fresh install looks only at `{chosen}\pgdata`; leftover ProgramData ignored (I-9, I-10, Q2=B, MI-18, MI-19, FR-028)
- [ ] T065 [US3] Upgrade probes `--check-default-pins` and open-session script use the installed Server dir, not `{pf}` (I-13, I-14, MI-21)
- [ ] T066 [US1] Ready memo uses UI/UX §4 real paths; legacy upgrade shows real program + ProgramData (I-15, FR-014, MI-25)
- [ ] T067 Welcome copy unchanged (FR-015)
- [ ] T068 Failure ini, preupgrade marker, recovery command, backup-secondary flag follow data root (I-11)
- [ ] T069 Same-drive wizard helper, if still present, compares with the real primary backup drive (I-12)
- [ ] T070 [US4] Remove `[UninstallDelete] {app}`; delete only binary folders; `usPostUninstall` two-step purge + locked-file notice; silent keep unless `/PURGEDATA`; never delete secondary backup outside `{app}` (I-5, FR-008, FR-027, updated BQ-10, MI-11)
- [ ] T071 Pass resolved dirs into postinstall (`ServerPostinstallRun.iss`)
- [ ] T072 Add exit codes 145 and 146 to `installer/ci/checkpoint-setup-exit-codes.ps1`, `installer/README.md`, and `docs/install/server-install.fa.md`; replace «مسیرها ثابت‌اند» with the UI/UX §5.3 sentence; recovery commands use `<محل نصب>` (FR-017)
- [ ] T073 Update static Pester that pin ProgramData recovery text / uninstall delete / wizard strings so they no longer demand the old split layout as product proof (`RecoveryAndSkipSessionStatic.Tests.ps1`, `NoBackupDelete.Tests.ps1`, `ServerWizardStatic.Tests.ps1`, `BackupRestoreConfig.Tests.ps1`, `PostinstallPhaseExitCodes.Tests.ps1`)
- [ ] T074 Verify `.iss` UTF-8 no BOM + LF and Persian `.ps1` UTF-8 with BOM (FR-022)

**Checkpoint**: Installer sources match BQ/Q/v1.2. Encoding check PASS.

---

## Phase 5 — Windows acceptance (trap 5)

- [ ] T080 Make `Invoke-AcceptanceCommon.ps1` resolve `InstallLocation` + layout marker (H-1)
- [ ] T081 Update default-path legs B1, B2, B3-*, B4, B057-Silent, B13, R8f-*, Q5, Reset, diagnostics to the resolver; default root is now `C:\Checkpoint` (H-2..H-16, AC-19)
- [ ] T082 Update `B057-InteractiveClean`: Welcome → «محل نصب» accept default → optional «انتخاب کار» → Ready → Install (H-23, AC-1)
- [ ] T083 Point R8f-ExistingPgDataRefuse at `{default}\pgdata` (H-10, MI-19)
- [ ] T084 B4 uninstall/reinstall expects data under `C:\Checkpoint` and reuse on same-dir reinstall (H-7, AC-12, AC-13)
- [ ] T085 Add `Invoke-SP-SilentCustomDir.ps1` with `/DIR="C:\Checkpoint Custom Path & Test (x86)"` (AC-2, AC-3, AC-4, AC-16, MI-1..MI-5, MI-14..MI-16)
- [ ] T086 Add `Invoke-SP-SilentCustomDirUpgrade.ps1` (AC-9, AC-11, MI-17)
- [ ] T087 Add `Invoke-SP-InteractiveDirPage.ps1` (AC-2, AC-20, MI-25)
- [ ] T088 Add `Invoke-SP-CustomDirBackupRestore.ps1` (AC-5, AC-6, MI-20)
- [ ] T089 Add `Invoke-SP-CustomDirUninstallKeepsData.ps1` silent without `/PURGEDATA` (AC-12, MI-11, criterion 21)
- [ ] T090 Add `Invoke-SP-CustomDirUninstallPurgeData.ps1` with `/PURGEDATA`; assert secondary folder outside `{app}` remains (FR-027, criteria 20–21)
- [ ] T091 Add `Invoke-SP-CustomDirAcl.ps1`: pre-create parent `Authenticated Users:(OI)(CI)M`, install, `Get-Acl`, non-admin write/read probes (AC-15, MI-12, MI-13)
- [ ] T092 Add `Invoke-SP-RejectInvalidDir.ps1` UNC/root/relative/junction/(non-NTFS if creatable); exit 145 (AC-17, MI-23, MI-24)
- [ ] T093 Add `Invoke-SP-LegacyUpgradeKeepsProgramData.ps1` using the previous split installer artifact (AC-10, MI-18)
- [ ] T094 Add `Invoke-SP-LegacyUninstallFreshDefault.ps1` (Q2=B, MI-19)
- [ ] T095 Insert Reset + SP legs into `$script:AcceptanceLegTable`; keep kiosk legs unchanged
- [ ] T096 Recompute and pin `$script:AcceptanceLegNamesSha256`
- [ ] T097 Add new scripts to `Test-CiInstallerAcceptanceLedger.ps1` `$markers`
- [ ] T098 Confirm unused-script gate still passes
- [ ] T099 Update `accounts-silent.json` secondary fixture so it is not required to live under ProgramData primary; keep B3 semantics
- [ ] T100 Update `scripts/windows/ci-shell.ps1` config path if that job installs the server

**Checkpoint**: Leg table, pin, and ledger markers agree.

---

## Phase 6 — Mutant / trap verification (Stage 3, after GREEN)

- [ ] T110 Kill MI-1..MI-25 with the behavioural tests named in `plan.md` §10; revert any temporary mutant injection
- [ ] T111 Prove trap 1: default uninstall keeps data; `/PURGEDATA` deletes only `{app}` data; secondary backup untouched
- [ ] T112 Prove trap 2: OS-built ACL + non-admin probe
- [ ] T113 Prove trap 3: upgrade lock, legacy upgrade keep ProgramData, Q1 same/new path, Q2 leftover ProgramData ignored
- [ ] T114 Prove trap 4: spaces + `&` + `[]` install, task, ACL, backup
- [ ] T115 Prove trap 5: B057 Dir-page walk + SP legs + existing legs green

---

## Phase 7 — Final verification

- [ ] T120 Targeted `scripts/agent/test.sh` for Server and Shell tests touched
- [ ] T121 One full `scripts/agent/test.sh all`
- [ ] T122 Encoding scan of every edited `.iss` / Persian `.ps1`
- [ ] T123 Confirm no kiosk files changed
- [ ] T124 Confirm no EF migration added

---

## Dependencies

- Phase 0 blocks all Stage 3 work
- Phase 1 RED before Phase 2 GREEN
- Phase 2 resolver before backup/panel/Shell
- Phase 3 layout helper before postinstall/tools
- Phase 4 installer after tools can resolve `{app}`
- Phase 5 harness after installer default path is `C:\Checkpoint`
- Phase 6–7 last

## Traceability (short)

| ID | Tasks |
| --- | --- |
| BQ-1..BQ-2 | T060 T061 |
| BQ-3 | T011 T064 T093 |
| BQ-4 | T063 T086 |
| BQ-5 | T062 |
| BQ-6 | T001 T123 |
| BQ-7 Q3 Q4 | T062 T092 |
| BQ-8 | T014 T015 T017 T034 T038 |
| BQ-9 Q1 | T084 T085 T087 |
| BQ-10 updated | T070 T089 T090 T111 |
| Q2 | T064 T094 |
| AC-1..AC-20 | T082 T085–T094 T081 T010–T018 |
| MI-1..MI-25 | T110 |
| UI/UX 1..21 | T060 T062 T066 T067 T038 T072 T070 T082 T089 T090 |
| I/T/C/H 105 sites | T030–T047 T060–T073 T080–T100 |
| Traps 1..5 | T111–T115 |
| T1..T6 | T062 T063 T030 T060 |
