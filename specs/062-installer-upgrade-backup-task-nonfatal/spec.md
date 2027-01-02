# Feature Specification: Non-fatal daily-backup task registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Feature Branch**: `cursor/installer-upgrade-backup-task-nonfatal` (git); SpecKit dir `specs/062-installer-upgrade-backup-task-nonfatal`

**Created**: 2026-12-28 | **Plan r6**: 2026-12-29 (`REPORT-r5.md` NO-GO closed; develop/Ben `fix-brief.md`)

**Status**: Spec Kit **`specify` + `clarify` + `plan` + `tasks`**. **0 open clarify questions**; **T1** / **T2** pending owner confirmation. **STOP before implement**. **NO PR**. **NO `APPROVED: implement`**. **NO product code this push**.

**Input**: Stage 1 brief + incident logs (`schtasks /Create` for `CheckpointDailyBackup` failed in `upgrade-start` with `0x80004005` / exit **144**); Stage 2 review `REPORT.md`.

**Base commit (branch root)**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`).

**Classification (planned Stage 3)**: installer PowerShell + Pester + `scripts/windows/ci-installer.ps1` list update. TDD RED→GREEN on **Windows PowerShell 5.1** CI. No C# / EF / Inno changes expected.

**Scope fence (this push)**: `specs/062-installer-upgrade-backup-task-nonfatal/**` only.

---

## Background / evidence

| Source | Fact |
| --- | --- |
| Incident logs | `upgrade-start` failed: `schtasks /Create` exit `0x80004005` (`-2147467259`); installer exit **144**; pre-upgrade dump and restore succeeded; unified data root **F:\Checkpoint** |
| Task state | `CheckpointDailyBackup` remained **Ready**; last run **2026-12-28**, result **0**; daily `backup.log` OK **2026-12-28** — task was working before the failed re-register |
| Registration method | Task built from **XML** as **SYSTEM**; `/Create /XML … /F`; no `/TR`; prior schtasks output discarded on base (line 50) |
| **Confirmed (owner, 2026-12-28)** | System drive **C:** had **~1.96 GB free (~2%)**. `%TEMP%` and the Windows Task Scheduler store are on **C:**. **Disk-full on C: is a confirmed cause class** |
| **Field note (owner, 2026-12-29)** | Installer launched as **gamenet**, UAC to admin **SL King**; Inno log under `C:\Users\SLKING~1\AppData\Local\Temp`. **Split-TEMP / OTS as cause of 0x80004005: UNPROVEN** (review: same token/env; XML write succeeded; failure at `schtasks /Create`). **FR-017** = hardening only |
| **Hypothesis (Ben, 2026-12-29)** | Same **SL King** profile: HKCU Run (Shell) and WebView2 write to `%LOCALAPPDATA%\Checkpoint\Shell\WebView2` also fail → suspect **broken profile ACL/ownership** and/or near-full **C:** (1.96 GB). **FR-012** probes + **FR-018** diagnostics distinguish ACL vs disk vs schtasks |
| Legacy risk | Logs under `C:\ProgramData\Checkpoint\logs` share the same full-disk failure mode as TEMP — motivates **BL-R2-1** (non-throwing warn writes, upgrade exit **0**) and **BL-R2-2** (non-throwing preflight) |

---

## Goal

On `main` `8817b74f`, failed `CheckpointDailyBackup` registration in `upgrade-start` aborts the upgrade (exit **144**) even when the pre-upgrade dump succeeded and the server can run.

After Stage 3:

1. **Upgrade** `upgrade-start`: `/Create /XML /F` retries (no `/Delete`); schtasks + free-space logging on **PS 5.1**; register failure → exit **0**; all **W1**–**W9** writes non-throwing (**FR-016**, **BL-R3-2**); preflight safe (**BL-R2-2** closed) (**T2** pending owner).
2. **Fresh** `backup`: fatal **exactly 139** by **phase** (**T1** pending owner).
3. Tests **C1**–**C23**, mutants **M-1**–**M-32**; gate **`windows-2022 installer`** on implementation SHA.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Feature dir | **PASS** — `specs/062-installer-upgrade-backup-task-nonfatal` |
| Stage 2 blockers | **BL-R2-2** closed; **BL-R3-1** / **BL-R3-2** addressed in r4 (see `plan.md`) |
| Goal on base? | **NO** |

### Ground truth (`8817b74f`)

| Claim | Evidence |
| --- | --- |
| Register throws on `/Create` fail | `Register-CheckpointDailyBackup.ps1:50-53` |
| PS 5.1-safe capture today | `$ErrorActionPreference = "Continue"` around schtasks in register script (lines 47-56) |
| `server.json` exists before `backup` on fresh install | `server-postinstall.ps1` writes config in `accounts` phase before `backup` |
| `$isUpgrade` uses `Test-Path server.json` | Would mis-classify fresh `backup` if used for fatal vs warn |
| Inno clears failure INI each run | `InitializeSetup` → `ClearSetupFailureIni` |
| `install-all` + upgrade registers twice | `upgrade-start` block then `backup` phase |
| CI enumerates all `*.Tests.ps1` | `scripts/windows/ci-installer.ps1` `$staticTests` |

---

## Clarifications

See `clarify-questions.md`. **T4** locked by بن. **T1** / **T2** / Persian pending owner confirmation. Technical constants in `plan.md`.

---

## Functional requirements

| ID | Requirement |
| --- | --- |
| **FR-001** | Up to **3** attempts: each runs `schtasks /Create /TN CheckpointDailyBackup /XML <path> /F` only — **no** `/Delete` in the retry loop. **1 s** delay between attempts. **Do not** assume a stale task; do not remove a possibly working task on environmental failure. |
| **FR-002** | Every `schtasks` invocation uses saved/restored `$ErrorActionPreference = "Continue"`, merges stdout+stderr, reads `$LASTEXITCODE` (**BL-5**). Per-call timeout: **follow-up F-2** (align with plan); if implemented via `Start-Process`, quote every path in `-ArgumentList`. |
| **FR-003** | Append each attempt to `checkpoint-daily-backup-register.log` with `attempt=`, `exit=`, combined output; no `Password=`. Final `/Query` → `taskPresent=`. **All log appends** use **FR-014** safe-write (upgrade warn: never throw; fresh `backup`: failure still **139**). |
| **FR-004** | On success: `/Change /TZ "Iran Standard Time"`; **log** non-zero `/Change` exit (**follow-up**); remove temp XML; host line unchanged. |
| **FR-005** | **Fatal vs warn** chosen only from **`InstallPhase`** passed into registration (`upgrade-start` → warn; `backup` → fatal). **Never** from `$isUpgrade` alone (**M-12**). |
| **FR-006** | `upgrade-start` warn path: no throw; `Start-Service`; exit **0**; no `Exit-CheckpointPostinstallFailure` / no `upgrade_restore=` for register failure (**M-11**). |
| **FR-007** | Warn path: (a) preflight + probe lines, (b) structured `CHECKPOINT_DAILY_BACKUP_TASK_NOT_REGISTERED` in `upgrade.log`, (c) **operator Persian** (locked string via `Get-CheckpointDailyBackupWarnPersianText`) appended to **`logs\upgrade.log`** in `Invoke-CheckpointRegisterDailyBackup` — **no Inno dialog**; (d) `backup-task-missing.flag`, (e) optional warning INI — each via **FR-014** on upgrade. Clear flag/INI on success (**M-18**, **M-20**). **T2** locked (**clarify-questions.md**). |
| **FR-014** | (**BL-R2-1**) Diagnostic writes (register log, preflight/warning `upgrade.log`, flag, optional INI) via **`Write-CheckpointInstallDiagnosticSafe`**. Failure → stdout `CHECKPOINT_DAILY_BACKUP_WARN_WRITE_FAILED file=<leaf> error=<msg>`. Upgrade warn: exit **0** unchanged. Fresh `backup`: **exactly 139** when register fails (**M-24**). |
| **FR-015** | `server-postinstall.ps1` ~218 downtime line: on upgrade use **FR-016** (non-fatal). |
| **FR-016** | (**BL-R3-2**) On upgrade **`upgrade-start`**, **every** data-root write in `plan.md` table **W1**–**W9** uses **FR-014** safe writer (including phase-trace begin/ok and migration sidecar). Exit **0** on register-warn unaffected by I/O failures. Real failures (`Start-Service` throw) still **144** even if failure INI/trace writes fail. |
| **FR-008** | `backup` phase: fatal **139** unchanged on register failure after retries. |
| **FR-009** | `Register-CheckpointDailyBackup.ps1`: `-LogsDir` from postinstall (`Join-Path $layout.DataRoot logs`); when run manually, resolve via `-InstallDir` and/or `Get-CheckpointInstallLayout -ToolsRoot $PSScriptRoot` (**follow-up** BL-5 companion). |
| **FR-010** | Add `UpgradeDailyBackupTaskNonfatal.Tests.ps1` to `ci-installer.ps1` `$staticTests` + proof line (**BL-3**). |
| **FR-011** | Encoding: `.iss` UTF-8 **no BOM**, LF; touched Persian-capable `.ps1`/`.psm1` UTF-8 **with BOM**, LF; new logs/flags UTF-8 no BOM; LF on every file. **No invented Persian** (only **FR-007** string). |
| **FR-012** | (**BL-R2-2** closed) Preflight: per-drive try/catch; `free*MB=unknown` on error; **write+delete probe** in `{app}\tools\tmp` and `%TEMP%`; log `CHECKPOINT_REGISTER_PROBE` with `exceptionType=`, `hresult=`, `targetPath=`, `freeBytes=` on failure — **non-fatal**, always register. **C21**–**C23**. **C13** hook only in stripped `server-postinstall` test-hooks region. |
| **FR-013** | Task XML write in try/catch; failure = failed attempt, `tempXmlWriteFailed=1` via **FR-014**. Path per **FR-017** (not user `%TEMP%`). **C12** harness may target read-only TEMP or `{app}\tools\tmp`. |
| **FR-017** | Write task XML only under `{app}\tools\tmp`; reject reparse/junction; create dir or `tempXmlWriteFailed`; `icacls /setowner Administrators` + `/inheritance:r` + SYSTEM/Administrators **(F)**; reset ACL if dir pre-exists; delete XML in `finally` (non-fatal). §1b inventory. |
| **FR-018** | Echo schtasks exit + combined output (`CHECKPOINT_SCHTASKS_*`) and probe/exception diagnostics (`exceptionType`, `hresult`, `targetPath`, `freeBytes`) to **stdout** → Inno `/LOG=` via `ExecAndLogOutput`. **C19** (stdout + **grep real `/LOG=`** in **C18**), **M-32**. |

---

## Success criteria

| ID | Criterion |
| --- | --- |
| **SC-001** | **C1**–**C23** GREEN on Windows PS 5.1 CI + **C18** acceptance (`/LOG=` grep). |
| **SC-002** | RED on base in `tasks.md`. **C17**/**C18** RED-before-fix on base; **C21**–**C23** RED until probes exist. |
| **SC-003** | **M-1**–**M-32** in `plan.md`; **C1**–**C16** rows unchanged from GO. |
| **SC-004** | `check-branch-final-newlines.sh 8817b74f` → OK before push. |

---

## User scenarios (tests **C1**–**C16**)

See `plan.md` §Test design. **C16** closes **BL-R3-2**. Direct wrapper: **M-26**.

---

## Out of scope

- Server-side re-registration on service start (**T4**)
- Proving incident root cause (logging only)
- Wine harness code change (expected leg behaviour documented in `plan.md` follow-ups)
