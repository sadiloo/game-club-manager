# Feature Specification: Non-fatal daily-backup task registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Feature Branch**: `cursor/installer-upgrade-backup-task-nonfatal` (git); SpecKit dir `specs/062-installer-upgrade-backup-task-nonfatal`

**Created**: 2026-12-28 | **Plan r3**: 2026-12-28 (r2 review `REPORT-r2.md` sha256 `4a2b56ee695bff5b191badcce19dd93182ff9a40326beb1cb7ddd20e67f5a0c2`)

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
| **Confirmed (owner, 2026-12-28)** | System drive **C:** had **~1.96 GB free (~2%)**. `%TEMP%` and the Windows Task Scheduler store are on **C:**. **Disk-full on C: is the confirmed cause class** for the failed `/Create`, not a stale or conflicting existing task |
| Legacy risk | Logs under `C:\ProgramData\Checkpoint\logs` share the same full-disk failure mode as TEMP — motivates **BL-R2-1** (non-throwing warn writes, upgrade exit **0**) and **BL-R2-2** (non-throwing preflight) |

---

## Goal

On `main` `8817b74f`, failed `CheckpointDailyBackup` registration in `upgrade-start` aborts the upgrade (exit **144**) even when the pre-upgrade dump succeeded and the server can run.

After Stage 3:

1. **Upgrade** `upgrade-start`: `/Create /XML /F` retries (no `/Delete`); schtasks + free-space logging on **PS 5.1**; register failure → exit **0**, warnings via **BL-R2-1** / **BL-R2-2** (**T2** pending owner).
2. **Fresh** `backup`: fatal **exactly 139** by **phase** (**T1** pending owner).
3. Tests **C1**–**C15**, mutants **M-1**–**M-26**; gate **`windows-2022 installer`** on implementation SHA.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Feature dir | **PASS** — `specs/062-installer-upgrade-backup-task-nonfatal` |
| Stage 2 blockers | **BL-1**..**BL-5** closed in r2; **BL-R2-1** / **BL-R2-2** addressed in r3 |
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
| **FR-007** | Warn path: (a) preflight line, (b) `CHECKPOINT_DAILY_BACKUP_TASK_NOT_REGISTERED` line in `upgrade.log`, (c) `backup-task-missing.flag`, (d) optional warning INI — each via **FR-014** on upgrade (`Stop` unchanged on exit). Clear flag/INI on success (**M-18**, **M-20**). |
| **FR-014** | (**BL-R2-1**) Every warning / flag / register-log / preflight `upgrade.log` write in try/catch via **`Write-CheckpointInstallDiagnosticSafe`**. On failure: stdout `CHECKPOINT_DAILY_BACKUP_WARN_WRITE_FAILED file=<leaf> error=<msg>`. **Exit unchanged:** upgrade warn path stays **0** (continue remaining writes + `Start-Service`). Fresh **`backup`** phase stays **exactly 139** when registration fails, even if a log write also fails (**M-24**). |
| **FR-015** | **`upgrade-start` downtime line** (`server-postinstall.ps1` ~218): on upgrade, wrap `Add-Content`/`Add-CheckpointUtf8NoBomLine` in **FR-014** (non-fatal). Fresh install may keep throw behaviour. |
| **FR-008** | `backup` phase: fatal **139** unchanged on register failure after retries. |
| **FR-009** | `Register-CheckpointDailyBackup.ps1`: `-LogsDir` from postinstall (`Join-Path $layout.DataRoot logs`); when run manually, resolve via `-InstallDir` and/or `Get-CheckpointInstallLayout -ToolsRoot $PSScriptRoot` (**follow-up** BL-5 companion). |
| **FR-010** | Add `UpgradeDailyBackupTaskNonfatal.Tests.ps1` to `ci-installer.ps1` `$staticTests` + proof line (**BL-3**). |
| **FR-011** | Encoding: BOM+LF on touched Persian-capable `.ps1`/`.psm1`; new logs/flags UTF-8 no BOM; LF end all files. No invented Persian. |
| **FR-012** | (**BL-R2-2**) Preflight on **`upgrade-start`**: **each** TEMP / system / data-root free-MB measurement in **its own try/catch**. On error: `freeTempMB=unknown` (and `freeSystemMB=` / `freeDataMB=` likewise). **Never** throw; **never** skip registration; **exit unchanged** (upgrade **0** even when all measurements fail). Preflight line via **FR-014**. Tests: **C11**/**C13** per `plan.md` (no release test env vars). |
| **FR-013** | Temp XML write in try/catch; failure = failed attempt, `tempXmlWriteFailed=1` logged via **FR-014**. **C12**: test sets child `$env:TEMP` to read-only or invalid path (harness only), not product env hooks. |

---

## Success criteria

| ID | Criterion |
| --- | --- |
| **SC-001** | **C1**–**C15** GREEN on Windows PS 5.1 CI at implementation SHA. |
| **SC-002** | RED on base documented in `tasks.md` for **C1**–**C3**, **C11**, **C12**, **C13**–**C15** (where applicable). **C4**–**C6**, **C8**: GREEN on base; mutant RED (**M-2**, **M-14**). |
| **SC-003** | Mutants **M-1**–**M-26** in `plan.md`. |
| **SC-004** | `check-branch-final-newlines.sh 8817b74f` → OK before push. |

---

## User scenarios (tests **C1**–**C15**)

See `plan.md` §Test design. **C13**–**C15** close **BL-R2-2** / **BL-R2-1**. Manual wrapper: **M-26**.

---

## Out of scope

- Server-side re-registration on service start (**T4**)
- Proving incident root cause (logging only)
- Wine harness code change (expected leg behaviour documented in `plan.md` follow-ups)
