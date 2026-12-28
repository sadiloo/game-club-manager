# Implementation Plan: Non-fatal `CheckpointDailyBackup` registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Date**: 2026-12-28 | **Plan r2 + disk-full addendum** | **Spec**: [spec.md](./spec.md)

**Input**: `spec.md`; Stage 2 `REPORT.md` (sha256 `b1fc203720c870f68630359c5ab622a2a15c76b7fe36cefd5415c9f8094e4569`); owner addendum (C: full, TEMP on C:).

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

**Leading hypothesis (owner evidence, not proven in repo logs):** system drive **C:** was full; `%TEMP%` and the Windows Task Scheduler store live on **C:**; existing `CheckpointDailyBackup` remained **Ready** (last run **2026-12-28**, result 0). `schtasks /Create /XML … /F` returning `0x80004005` is **most likely disk-full**, not a stale task. Mitigation: never `/Delete` the task on failure; retry **`/Create /F` only** ( `/F` replaces definition in place); on upgrade warn and continue; log free space + schtasks output; persistent `backup-task-missing.flag`.

## Technical context

| Item | Value |
| --- | --- |
| Runtime | Windows PowerShell **5.1** (postinstall / register); tests must pass on **Windows CI** |
| Scripts | `CheckpointInstall.Common.psm1`, `Register-CheckpointDailyBackup.ps1`, `server-postinstall.ps1` |
| Tests | `installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1` (NEW) |
| CI gate | Job **`windows-2022 installer`** → `scripts/windows/ci-installer.ps1` — file **must** appear in `$staticTests` |
| Linux pwsh 7 | May run harness smoke locally; **does not** substitute for PS 5.1 stderr/`Continue` proof (**M-17**) |

## Constitution check (plan-only push)

| Gate | Status |
| --- | --- |
| Spec-only diff | PASS |
| No implement / no APPROVED token | PASS |
| TDD order in tasks.md | PASS |

---

## Architecture

### 1. Registration core (**FR-001**, **FR-002**, **FR-003**, **FR-013**)

`Invoke-CheckpointRegisterDailyBackup` in `CheckpointInstall.Common.psm1`:

1. **Disk preflight** (**FR-012**, upgrade path only when caller sets `-LogUpgradePreflight`): resolve drives for `%TEMP%` (or `[System.IO.Path]::GetTempPath()`), `%SystemDrive%` (or `C:` root), and `LogsDir` root; record `freeTempMB=`, `freeSystemMB=`, `freeDataMB=` (omit or duplicate when same drive). Append one `upgrade.log` line **before** first registration attempt when `upgrade-start` runs.
2. Build task XML (unchanged semantics: SYSTEM, 09:00 Tehran, XML-escaped args).
3. **Temp XML** (`checkpoint-daily-backup-task.xml` under temp): write with try/catch. **Write failure** (e.g. TEMP full) → treat as registration failure for that attempt: log `tempXmlWriteFailed=1` + exception message to `checkpoint-daily-backup-register.log`; do **not** call `schtasks` without XML; count toward attempt budget. **Always** remove temp XML in `finally` (best-effort; swallow remove errors, log if remove fails).
4. **Retry loop (max 3, 1 s delay):** only `schtasks /Create /TN CheckpointDailyBackup /XML <path> /F`. **No `/Delete` ever** in this feature (**BL-1**). `/F` overwrites when scheduler accepts the create; when create fails, the prior task (if any) remains.
5. **Native capture (**BL-5**):** for each schtasks call, save `$ErrorActionPreference`, set **`Continue`**, invoke, merge streams to string (`2>&1 | ForEach-Object { if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.ToString() } else { $_ } }`), read `$LASTEXITCODE`, restore preference. Apply to `/Create`, `/Query`, `/Change`.
6. **Timeout (**T11** follow-up):** each schtasks invocation bounded (e.g. **120 s** via `Start-Process -Wait` wrapper or job timeout); on timeout log `timedOut=1` and treat as failure for that attempt.
7. After final failure: `schtasks /Query /TN CheckpointDailyBackup` → log `taskPresent=true|false` in register log; return `@{ Ok=$false; … }`.

`Register-CheckpointDailyBackup.ps1`: `-BackupScriptPath`, `-SecondaryBackupDir`, `-LogsDir`, `-InstallDir` (manual layout), `-FailureMode` (`Stop` | `WarnUpgrade`), `-InstallPhase` (for **FR-005** routing audit). Default `Stop`.

**Manual `-LogsDir`:** postinstall passes `Join-Path $layout.DataRoot 'logs'` (e.g. `F:\Checkpoint\logs`). Manual run: `-LogsDir` explicit, else `Get-CheckpointInstallLayout -ToolsRoot $PSScriptRoot -InstallDir $InstallDir` → `DataRoot\logs`.

### 2. Postinstall wiring (**FR-005**..**FR-008**)

| `InstallPhase` | `-FailureMode` | Register failure after retries |
| --- | --- | --- |
| `upgrade-start` | `WarnUpgrade` | Warn artifacts; **no throw**; `Start-Service`; exit **0** |
| `backup` | `Stop` | Throw → trap → **139** |
| `install-all` upgrade | Both blocks run | `upgrade-start` may warn; later `backup` still **Stop** (**C10**) |

Mode from **`InstallPhase`** (and explicit parameter), **never** `$isUpgrade` alone (**M-12**).

`Write-CheckpointDailyBackupRegisterWarning`:

- `upgrade.log` append (**English**, **T12**; Persian pending):

```text
<ISO8601> CHECKPOINT_DAILY_BACKUP_TASK_NOT_REGISTERED action=re-run_Setup_to_register_daily_backup freeTempMB=<n> freeSystemMB=<n> freeDataMB=<n> taskPresent=<true|false> lastExit=<code> attempts=<n>
```

- `<!-- PERSIAN_APPROVED: pending owner; do not ship Farsi until approved -->`
- `logs\backup-task-missing.flag` — English body (Persian pending); same facts as log line.
- Optional `checkpoint-setup-failure.ini`: `severity=warning`, `installerExitCode=0`, `phase=upgrade-start`.
- Clear flag + INI on successful registration (**M-18**, **M-20**).

Preflight line in `upgrade.log` (before register, `upgrade-start` only):

```text
<ISO8601> checkpointDailyBackup=preflight freeTempMB=<n> freeSystemMB=<n> freeDataMB=<n>
```

Warning line repeats free-space fields when register fails.

### 3. Re-registration (**T4**, بن)

Next installer run only (no server hook). Manual elevated `Register-CheckpointDailyBackup.ps1`.

### 4. `/Change /TZ` (**follow-up**)

Log non-zero exit; do not fail success if `/Create` succeeded.

---

## Stage 3 allow-list

```text
installer/tools/CheckpointInstall.Common.psm1
installer/tools/Register-CheckpointDailyBackup.ps1
installer/tools/server-postinstall.ps1
installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1                    (NEW)
scripts/windows/ci-installer.ps1                                            ($staticTests + required line)
installer/README.md                                                         (optional English support note)
specs/062-installer-upgrade-backup-task-nonfatal/**
```

**ci-installer.ps1:** append `"UpgradeDailyBackupTaskNonfatal.Tests.ps1"` to `$staticTests`. Add `$staticTestRequiredLines` entry, e.g. `'^UpgradeDailyBackupTaskNonfatal: ok$'` (throw-style driver like `Ps51ShortTempPath`).

**Forbidden:** `src/**`, Inno unless unavoidable, invented Persian, committing mutants.

---

## Test design (`UpgradeDailyBackupTaskNonfatal.Tests.ps1`)

- Invoke **real** `server-postinstall.ps1` / registration path with tools copied to temp; stub `schtasks.exe` on PATH; stub `Start-Service` / `Stop-Service`; PSDrive `C:` layout; child invocation quoting matches `Ps51ShortTempPath.Tests.ps1` (quoted arg string).
- Stub `schtasks` maintains **task state file** (exists / absent). **`/Create /F`** updates state on success; **never** clear state on failed create. **`/Delete` must not be required** for tests to pass.
- Env **`CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE`**: `off` | `once` | `always` (fail with exit **-2147467259**, distinct stderr/stdout lines).
- Inject free space: helper accepts scriptblock `GetFreeSpaceMegabytes` override (or env `CHECKPOINT_TEST_FREE_MB_TEMP` etc.) so **C11** can force low values without filling a disk.

| ID | Scenario | Key asserts |
| --- | --- | --- |
| **C1** | `once`, `upgrade-start` + dump | Exit **0**; no warning flag; service started; 2× `/Create` |
| **C2** | `always`, `upgrade-start` | Exit **0**; flag + warning log; `taskPresent=true` if stub had task; one `START CheckpointServer`; trace `status=ok`, no `upgrade_restore=` |
| **C3** | `always` | Register log: stderr+stdout lines, `exit=-2147467259`, `attempt=1`..`3`, no `Password=` |
| **C4** | `always`, `backup` install | Exit **139**; no `severity=warning` |
| **C5** | `always`, `backup` + **`server.json` present** | Exit **139** (**M-12**) |
| **C6** | `always`, `-InstallMode upgrade` `-InstallPhase backup` | Exit **139** |
| **C7** | register ok, `Start-Service` throws | Exit **144**; restore trace |
| **C8** | success `upgrade-start` + `backup` | `/Change /TZ`; temp XML gone; `downtimeSeconds=` in upgrade.log |
| **C9** | after C2, delete INI only | Flag + upgrade.log remain; success clears flag |
| **C10** | `install-all` upgrade, `always` | Exit **139** (fatal second `backup` register) |
| **C11** | stub low `freeTempMB`/`freeSystemMB`, `always` fail | Preflight + warning lines include low values; exit **0** on upgrade |
| **C12** | inject temp XML write failure (mock full TEMP) | Counts as register failure; logged `tempXmlWriteFailed`; upgrade warn exit **0** |

**Harness proof line:** `UpgradeDailyBackupTaskNonfatal: ok`

---

## Mutant killers (behavioural; real scripts + stub)

| ID | Mutant intent | Killer |
| --- | --- | --- |
| **M-1** | Warn path still throws / exit **144** | **C2** exit **0** |
| **M-2** | Fresh uses `WarnUpgrade` / `$isUpgrade` | **C4**, **C5** exit **139**; RED on mutant |
| **M-3'** | On `/Create` fail, call `/Delete` or clear stub task | Stub task exists at start; `always` fail; assert task state **still exists** + log `taskPresent=true` (**BL-1**, addendum §2) |
| **M-4** | Single attempt / unbounded retries | **C1** `once`; **M-9**: exactly **3** `/Create`, finish within **30 s** |
| **M-7** | Warn path skips `Start-Service` | **C2** service log |
| **M-9** | >3 `/Create` | Stub count = 3 |
| **M-10** | No final `/Query` / `taskPresent=` | **C2**, **M-3'** log |
| **M-11** | Warn triggers restore / `status=fail` | **C2** trace |
| **M-12** | Mode from `$isUpgrade` | **C5**, **C6** |
| **M-13** | Post-register `Start-Service` fail non-fatal | **C7** |
| **M-14** | Success skips `/Change`, leaves XML | **C8** |
| **M-15** | Warn exit ≠ **0** | **C2**, **C11**, **C12** exact **0** |
| **M-16** | Log drops stdout/exit/attempt | **C3** |
| **M-17** | No `Continue` around schtasks (PS 5.1 stderr terminates) | **C1**–**C3** on **Windows CI PS 5.1**; retries + register log present (**BL-5**, addendum §3) |
| **M-18** | Warning only in INI | **C9** flag survives INI delete |
| **M-19** | `install-all` double-register undefined | **C10** |
| **M-20** | Success leaves stale flag | **C9** second half |
| **M-21** | No disk preflight on upgrade | **C11** missing `checkpointDailyBackup=preflight` |
| **M-22** | TEMP write fail throws uncaught / fatal upgrade | **C12** exit **0** + log |

---

## TDD order

1. RED: add test file + ci-installer entry (test file exists → CI would fail until listed); run on base; record `tasks.md` RED log.
2. GREEN: helper + wiring.
3. Mutants locally; revert.
4. Pre-push checklist; **`windows-2022 installer`** green on SHA.

---

## Pre-push checklist (Stage 3)

1. `git fetch origin main`; rebase if needed.
2. `scripts/agent/check-branch-final-newlines.sh 8817b74fa4b80faac0e60fec2702bef6c01aef2b` → OK.
3. `windows-2022 installer` job green on commit SHA.
4. Allow-list only; **FR-011** encoding; no Persian without approval.

---

## Follow-ups (non-blocking)

| # | Item |
| --- | --- |
| F-1 | Fail or warn on `/Change /TZ` non-zero (log today) |
| F-2 | Per-call schtasks timeout tuning |
| F-3 | Wine `Invoke-BoxPostinstallUpgradeRestore.ps1` leg `restore with dump`: after change, register non-fatal → `Start-Service` throw path still exit **144** with two `START CheckpointServer` when stubbed; on Linux without schtasks, document base vs post-change |
| F-4 | Block upgrade when free space below threshold (policy; today log-only) |

---

## Blocker mapping (plan r2)

| Blocker | Resolution |
| --- | --- |
| **BL-1** | No delete; `/Create /F` only; **M-3'**; disk-full hypothesis documented |
| **BL-2** | `backup-task-missing.flag` + upgrade.log; **C9** |
| **BL-3** | `ci-installer.ps1` on allow-list + `$staticTests` |
| **BL-4** | **C1**–**C12**, mutants **M-1**–**M-22** |
| **BL-5** | `Continue` + **M-17** on Windows PS 5.1 CI |

## Addendum mapping (disk-full)

| # | Resolution |
| --- | --- |
| 1 | **FR-012**, preflight + **C11** + warning fields |
| 2 | **FR-001**, **M-3'** (/F replaces; task survives) |
| 3 | **FR-002**, **M-17** |
| 4 | **FR-013**, **C12** |
