# Feature Specification: Non-fatal daily-backup task registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Feature Branch**: `cursor/installer-upgrade-backup-task-nonfatal` (git); SpecKit dir `specs/062-installer-upgrade-backup-task-nonfatal`

**Created**: 2026-12-28 | **Plan r2**: 2026-12-28 (Stage 2 + disk-full addendum)

**Status**: Spec Kit **`specify` + `clarify` + `plan` + `tasks`**. **0 open clarify questions**; **T1** / **T2** pending owner confirmation. **STOP before implement**. **NO PR**. **NO `APPROVED: implement`**. **NO product code this push**.

**Input**: Stage 1 brief + incident logs (`schtasks /Create` for `CheckpointDailyBackup` failed in `upgrade-start` with `0x80004005` / exit **144**); Stage 2 review `REPORT.md`.

**Base commit (branch root)**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`).

**Classification (planned Stage 3)**: installer PowerShell + Pester + `scripts/windows/ci-installer.ps1` list update. TDD RED→GREEN on **Windows PowerShell 5.1** CI. No C# / EF / Inno changes expected.

**Scope fence (this push)**: `specs/062-installer-upgrade-backup-task-nonfatal/**` only.

---

## Goal

On `main` `8817b74f`, failed `CheckpointDailyBackup` registration in `upgrade-start` aborts the upgrade (exit **144**) even when the pre-upgrade dump succeeded and the server can run. Schtasks stdout/stderr are discarded (`Register-CheckpointDailyBackup.ps1` line 50), so logs record the exit code but not the scheduler error text.

**Incident facts:** unified layout on `F:\Checkpoint`; daily backup succeeded on **2026-12-28** and two prior upgrades re-registered the task; failure on **2026-12-29** `upgrade-start` after successful `upgrade-backup`. Task registered from **XML** as **SYSTEM** (no `/TR`).

**Owner evidence (leading hypothesis):** system drive **C:** was full; `%TEMP%` and the Windows Task Scheduler store are on **C:**. Existing `CheckpointDailyBackup` stayed **Ready** (last run **2026-12-28**, result **0**). `0x80004005` on `/Create` is **most likely disk-full**, not a stale task. Plan logs free space before register and does **not** `/Delete` the task on failure.

After Stage 3:

1. **Upgrade** `upgrade-start`: bounded retry of `/Create /XML … /F` **without** deleting the existing task; full schtasks capture on **Windows PS 5.1**; if registration still fails → exit **0**, start server, persistent warning artifacts (**T2** provisional).
2. **Fresh** `backup` phase: still **fatal** **139** when chosen by **phase**, not `$isUpgrade` (**T1** provisional).
3. Tests **C1**–**C12** + mutants per `plan.md` (**M-1**–**M-22**), gated on job **`windows-2022 installer`** at the implementation SHA.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Feature dir | **PASS** — `specs/062-installer-upgrade-backup-task-nonfatal` |
| Stage 2 blockers | Addressed in plan r2 (**BL-1**..**BL-5**) |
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
| **FR-002** | Every `schtasks` invocation (`/Create`, `/Query`, `/Change`) uses saved/restored `$ErrorActionPreference = "Continue"`, merges native stdout+stderr to strings, reads `$LASTEXITCODE` immediately after (**BL-5**). Per-call **timeout** **T11** (same helper). |
| **FR-003** | Append each attempt to `{logsDir}\checkpoint-daily-backup-register.log` with `attempt=`, `exit=`, combined output; log must not contain `Password=`. After final failure, `/Query /TN CheckpointDailyBackup` and log `taskPresent=true` or `taskPresent=false`. |
| **FR-004** | On success: `/Change /TZ "Iran Standard Time"`; **log** non-zero `/Change` exit (**follow-up**); remove temp XML; host line unchanged. |
| **FR-005** | **Fatal vs warn** chosen only from **`InstallPhase`** passed into registration (`upgrade-start` → warn; `backup` → fatal). **Never** from `$isUpgrade` alone (**M-12**). |
| **FR-006** | `upgrade-start` warn path: no throw; `Start-Service`; exit **0**; no `Exit-CheckpointPostinstallFailure` / no `upgrade_restore=` for register failure (**M-11**). |
| **FR-007** | Warn path writes: (a) `upgrade.log` line per **T12** English + `taskPresent=`; (b) `logs\backup-task-missing.flag` (UTF-8 no BOM, English until Persian approved); (c) optional warning INI (`severity=warning`, `installerExitCode=0`). Clear **flag** (and INI if present) on first successful registration (**M-18**, **M-20**). |
| **FR-008** | `backup` phase: fatal **139** unchanged on register failure after retries. |
| **FR-009** | `Register-CheckpointDailyBackup.ps1`: `-LogsDir` from postinstall (`Join-Path $layout.DataRoot logs`); when run manually, resolve via `-InstallDir` and/or `Get-CheckpointInstallLayout -ToolsRoot $PSScriptRoot` (**follow-up** BL-5 companion). |
| **FR-010** | Add `UpgradeDailyBackupTaskNonfatal.Tests.ps1` to `ci-installer.ps1` `$staticTests` + proof line (**BL-3**). |
| **FR-011** | Encoding: BOM+LF on touched Persian-capable `.ps1`/`.psm1`; new logs/flags UTF-8 no BOM; LF end all files. No invented Persian. |
| **FR-012** | Before registration on **`upgrade-start`**, measure free MB on TEMP drive, system drive, and data-root drive (if different). Append `checkpointDailyBackup=preflight freeTempMB= freeSystemMB= freeDataMB=` to `upgrade.log`. On register failure (warn path), repeat those fields on the `CHECKPOINT_DAILY_BACKUP_TASK_NOT_REGISTERED` line. Injectable for tests (**C11**). |
| **FR-013** | Temp task XML: safe write/remove. If XML write fails (e.g. TEMP full), treat as registration failure for that attempt, log `tempXmlWriteFailed=1`, apply warn/fatal by phase; on upgrade **non-fatal** after retries (**C12**). |

---

## Success criteria

| ID | Criterion |
| --- | --- |
| **SC-001** | **C1**–**C12** GREEN on Windows PS 5.1 via `windows-2022 installer` at implementation SHA. |
| **SC-002** | **C1**–**C3**, **C11**, **C12**: RED on base in `tasks.md`. **C4**–**C6**: GREEN on base; **M-2** RED on mutant. **C7**–**C10**: documented in RED log. |
| **SC-003** | Mutants **M-1**–**M-22** in `plan.md` — behavioural killers (real scripts + stub). |
| **SC-004** | `check-branch-final-newlines.sh 8817b74f` → OK before push. |

---

## User scenarios (tests **C1**–**C12**)

See `plan.md` §Test design. **C11** low free-space stub → logged, upgrade non-fatal. **C12** TEMP XML write fail → logged, upgrade non-fatal.

---

## Out of scope

- Server-side re-registration on service start (**T4**)
- Proving incident root cause (logging only)
- Wine harness code change (expected leg behaviour documented in `plan.md` follow-ups)
