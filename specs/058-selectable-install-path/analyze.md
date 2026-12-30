# /speckit.analyze — Selectable install path (`specs/058-selectable-install-path`)

**Date:** 2026-12-24  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; BQ-1..BQ-10; updated BQ-10 (`t2256s8177`); Q1=B; Q2=B; Q3=A; Q4=A; T1..T6  
**Base:** `7c3d1e3742d0eeda2d8d2a8e7e75e0425e58b142`  
**Stage 0 sha256:** `e9c459686ae91517a6021b1063217d56f515558c0dcfc20f6c4c1da7270cbee2`  
**UI/UX sha256:** v1.2 `48fcbf806bc1ddd6367b42b2a1628ee8815a3273a1133725d9f961502b5ba385`  
**Verdict:** **PASS** — Stage 1 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match the Stage 1 brief, locked BQ-1..BQ-10, updated BQ-10, locked Q1..Q4, UI/UX v1.2 copy and criteria 1..21, AC-1..AC-20, MI-1..MI-25, the 105 Stage 0 sites (kiosk excluded), and all five critical traps. Live `7c3d1e37` still hides `wpSelectDir`, still splits Program Files / ProgramData, and still deletes `{app}` on uninstall. Stage 3 will make the server install root selectable, put binaries and data under that root on fresh install, keep legacy upgrade data in ProgramData, keep uninstall data by default with an optional two-step / `/PURGEDATA` purge, and prove the change with behavioural Server/Shell/panel tests and Windows installer acceptance.

Stage 1 fence is **`specs/058-selectable-install-path/**` only**. Planned Stage 3 allow-list includes installer, server, Shell, panel, tests, Windows acceptance scripts, and `docs/install/server-install.fa.md`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Stage 0 AC-1 named Dir page title «تعیین مسیر نصب برنامه» | **Accepted** — UI/UX v1.2 overrides `WizardSelectDir` to «محل نصب» |
| A2 | LOW | Stage 0 AC-12 said keep data “unless BQ-10 decides otherwise”; original BQ-10 said ALWAYS preserve | **Accepted** — updated BQ-10 + v1.2 §4ب: default keep, optional purge |
| A3 | LOW | UI/UX criterion 7 still says “۱۳ حالت” after rows 7ب and 9ب were added | **Accepted** — FR-004 uses the v1.2 table order including 7ب and 9ب |
| A4 | LOW | Today `{app}` **is** the Server folder (`DestDir: "{app}"`) | **Accepted** — BQ-2 moves binaries to `{app}\Server` |
| A5 | LOW | B4 / harness hardcode Program Files + ProgramData | **Accepted** — default becomes `C:\Checkpoint`; harness resolves `InstallLocation` |
| A6 | LOW | `SetupCli` ignores `CHECKPOINT_SERVER_CONFIG` today | **Accepted** — T013/T032 make SetupCli use the same resolver |
| A7 | LOW | windows-2022 may lack `D:` and a spare non-NTFS volume | **Accepted** — custom path uses `C:\Checkpoint Custom Path & Test (x86)`; non-NTFS silent reject runs when a volume can be created, otherwise the interactive row 7б copy is still implemented and the skip is logged |
| A8 | LOW | Interactive Yes+Yes purge is hard to drive in silent CI | **Accepted** — `/PURGEDATA` proves the purge delete set; silent default proves keep-data; dialogs use `SuppressibleMsgBox` default `IDNO` |
| A9 | LOW | Q2=B means a cafe that uninstalls a legacy build and reinstalls starts empty while ProgramData remains on disk | **Accepted** — locked Q2=B; leftover ProgramData is intentional and untouched |
| A10 | LOW | Criterion 11 v1.0 lock note is withdrawn | **Accepted** — Q1=B; spec forbids showing the withdrawn note |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 interactive default install | US1 FR-001 FR-002 SC-001 | §3 §9 B057 | T060 T082 |
| AC-2 custom dir layout | US1 FR-003 SC-001 | §1 §9 | T060 T085 T087 |
| AC-3 silent `/DIR=` | US1 FR-003 | §9 | T085 |
| AC-4 service binPath / `-D` | US5 FR-011 | §1 §7 | T085 |
| AC-5 daily task | US5 FR-011 | §7 §9 | T043 T088 |
| AC-6 restore.ps1 | US5 FR-011 | §9 | T043 T088 |
| AC-7 runtime + panel + Shell | US5 FR-011 FR-012 | §2 §6 | T010 T014 T017 T018 T030–T038 |
| AC-8 upgrade PIN / sessions | US3 FR-011 | §3 | T013 T065 |
| AC-9 custom upgrade in place | US3 FR-001 | §3 §9 | T063 T086 |
| AC-10 legacy upgrade keeps ProgramData | US3 FR-007 BQ-3 | §1 §2 | T011 T064 T093 |
| AC-11 upgrade `/DIR=` refused | US3 FR-006 BQ-4 | §3 T1 | T063 T086 |
| AC-12 default uninstall keeps data | US4 FR-008 FR-027 | §5 | T070 T084 T089 |
| AC-13 same-dir reinstall reuses pgdata | US4 FR-009 Q1 | §2 §9 | T064 T084 |
| AC-14 failed upgrade recovery path | FR-011 MI-22 | §3 | T047 T068 |
| AC-15 OS-built ACL | US5 FR-010 | §4 | T042 T091 T112 |
| AC-16 quoting | US5 FR-018 | §7 | T045 T046 T085 |
| AC-17 invalid / non-NTFS / junction | US2 FR-004 FR-025 FR-026 | §3 | T062 T092 |
| AC-18 non-ASCII refused | FR-005 BQ-5 | §3 | T062 |
| AC-19 existing legs green | US6 FR-020 | §9 | T081 T082 |
| AC-20 Ready shows chosen root | FR-014 MI-25 | §3 | T066 T087 |
| BQ-1 default path | Clarifications FR-002 | T applied | T060 |
| BQ-2 layout | FR-003 | §1 | T060 T061 |
| BQ-3 legacy upgrade | FR-007 | §1 §2 | T093 |
| BQ-4 upgrade lock | FR-001 FR-006 | §3 | T063 |
| BQ-5 non-Latin | FR-005 | §3 | T062 |
| BQ-6 kiosk out of scope | FR-021 | forbidden list | T001 T123 |
| BQ-7 validation order | FR-004 | §3 | T062 |
| BQ-8 primaryBackupDir | FR-012 | §6 | T014 T034 T035 |
| BQ-9 new-path reinstall | FR-009 Q1 | §2 | T085 T087 |
| BQ-10 updated purge | FR-008 FR-027 | §5 | T070 T089 T090 |
| Q1=B editable reinstall page | FR-023 | §3 | T062 T087 |
| Q2=B legacy leftover ignored | FR-024 FR-028 | §2 | T064 T094 |
| Q3=A row 7б | FR-025 | §3 | T062 T092 |
| Q4=A row 9б | FR-026 | §3 | T062 T092 |
| UI/UX 1..21 | spec table | §3 §5 §6 §9 | T060 T062 T066 T067 T038 T072 T070 T082 T089 T090 |
| MI-1..MI-25 | spec mutants | §10 | T110 |
| Trap 1 uninstall | spec traps | §5 §11 | T070 T089 T090 T111 |
| Trap 2 ACL | spec traps | §4 §11 | T042 T091 T112 |
| Trap 3 upgrade vs reinstall | spec traps | §2 §3 §11 | T063 T064 T086 T093 T094 T113 |
| Trap 4 quoting | spec traps | §7 §11 | T045 T046 T085 T114 |
| Trap 5 CI / B057 | spec traps | §9 §11 | T082 T095–T098 T115 |
| T1..T6 | clarify TECHNICAL | Clarifications applied | T030 T060 T062 T063 |
| Encoding `.iss` / `.ps1` | FR-022 | §8 | T004 T048 T074 T122 |
| 105 Stage 0 sites | spec inventory | allow-list | T030–T047 T060–T073 T080–T100 |
| No EF migration | Assumptions | Technical context | T124 |

## Ground-truth symbol verification (`7c3d1e37`)

| Symbol / claim | Verified |
|----------------|----------|
| `DisableDirPage=yes` `CheckpointServer.iss:31` | Yes |
| `DefaultDirName={pf}\Checkpoint\Server` `:30` | Yes |
| Server payload `DestDir: "{app}"` `:60` | Yes |
| PostgreSQL `{pf}\Checkpoint\PostgreSQL` `:61` | Yes |
| `[Dirs]` ProgramData `:69–73` | Yes |
| `[UninstallDelete] {app}` `:95` | Yes |
| First-install detect ProgramData `ServerWizard.inc.iss:105` | Yes |
| pgdata evaluate `:157–197` exit 130 | Yes |
| Exit codes 128–144; 145–149 unused; kiosk 150 | Yes |
| Ready memo hardcoded `:1173–1174` | Yes |
| Welcome `:1100` / `:1110–1111` | Yes |
| `server-postinstall.ps1:8,19–23` hardcoded roots | Yes |
| Unquoted icacls `CheckpointInstall.Common.psm1:309` | Yes |
| Task XML `Register-CheckpointDailyBackup.ps1:9,35` | Yes |
| PATH fallback `CheckpointDbConfig.ps1:49–54` | Yes |
| `WindowsServiceHosting.cs:9–15` | Yes |
| `SetupCli.cs:97` | Yes |
| `BackupSettingsService` primary constant + drive `C` | Yes |
| GET backup returns two fields `OperatorBackupSettingsController.cs:16` | Yes |
| `app.js:7295` hardcoded body | Yes |
| `ShellPaths.cs:13–16` | Yes |
| B057 walk `:125–132` | Yes |
| Leg pin `df33ca162841dd545422d97e56350aa4a0482d58207b2bba22e84d09e6347b3c` | Yes |
| Install guide «مسیرها ثابت‌اند» | Yes |
| `.iss` UTF-8 no BOM + LF | Yes |

## Stage 1 file list (this push)

- `specs/058-selectable-install-path/spec.md`
- `specs/058-selectable-install-path/clarify-questions.md`
- `specs/058-selectable-install-path/plan.md`
- `specs/058-selectable-install-path/tasks.md`
- `specs/058-selectable-install-path/analyze.md`

## Constitution / fence

- Stage 1 writes specs only.
- No `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**` edits.
- No PR.
- No implement.

**PASS.** Stage 1 complete. **STOP before implement.** Do not write `APPROVED: implement specs/058-selectable-install-path`. No PR.
