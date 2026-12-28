# Implementation Plan: Non-fatal `CheckpointDailyBackup` registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Plan r3** | **Spec**: [spec.md](./spec.md)

**Input**: `REPORT-r2.md` (sha256 `4a2b56ee695bff5b191badcce19dd93182ff9a40326beb1cb7ddd20e67f5a0c2`); prior `REPORT.md` / disk-full addendum.

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

**Confirmed:** owner system drive **C:** had **~1.96 GB free (~2%)**; TEMP and Task Scheduler store on **C:**; existing task **Ready** (see `spec.md` Background / evidence). Legacy logs on **C:\ProgramData\Checkpoint** share the risk. Mitigation: `/Create /F` retries without `/Delete`; upgrade warn exit **0**; **BL-R2-1** (every warn/flag/log write try/catch, exit unchanged); **BL-R2-2** (every preflight measurement try/catch, exit unchanged); fresh **`backup`** **exactly 139** on register failure.

---

## Architecture

### 1. Registration core

`Invoke-CheckpointRegisterDailyBackup` in `CheckpointInstall.Common.psm1`:

1. **Disk preflight** (**FR-012**, **BL-R2-2**): only when caller requests upgrade preflight logging. For each of TEMP root, system drive, and `LogsDir` drive: **try/catch** around `Get-PSDrive` / `[System.IO.DriveInfo]` (or equivalent). Success → `freeTempMB=<int>` etc.; failure → `freeTempMB=unknown` (same for system/data). **Never throw**; **always** proceed to registration. Emit preflight line via **FR-014**.
2. Build task XML (unchanged).
3. **Temp XML** under `%TEMP%` (**FR-013**): write in try/catch; failure → failed attempt, `tempXmlWriteFailed=1` logged via **FR-014**; `finally` best-effort remove.
4. **Retry:** max **3**, **1 s** delay; only `schtasks /Create /TN CheckpointDailyBackup /XML <path> /F`. **No `/Delete`**.
5. **Schtasks (**FR-002**, **BL-5**):** save/restore `Continue` around each native call; merge streams; read `$LASTEXITCODE`. Per-call timeout: **follow-up F-2** (not required in first GREEN unless aligned).
6. After final failure: `/Query` → `taskPresent=` in register log (append via **FR-014**).

### 2. Safe diagnostic writes (**FR-014**, **BL-R2-1**)

Add **`Write-CheckpointInstallDiagnosticSafe`** in `CheckpointInstall.Common.psm1`:

```powershell
# -OnUpgradeWarn: failures Write-Host CHECKPOINT_DAILY_BACKUP_WARN_WRITE_FAILED file=… error=… and return $false
# -FreshBackupFatal: failures still must not change exit away from 139 when register already failed
```

**Upgrade warn path** — each write independent try/catch; failure → stdout `CHECKPOINT_DAILY_BACKUP_WARN_WRITE_FAILED file=<leaf> error=<msg>`; **exit stays on success path (0)**; continue next write + `Start-Service`:

- `checkpoint-daily-backup-register.log` (all attempts)
- `upgrade.log` preflight line
- `upgrade.log` warning line
- `backup-task-missing.flag`
- optional warning INI

**Fresh `backup` phase** — register-log append failures: catch, emit `WARN_WRITE_FAILED` if useful, then still throw for register failure so exit **139** (**C15**, **M-24**). Do not let I/O throw escape as generic trap exit.

**`server-postinstall.ps1` ~218** (**FR-015**): `downtimeSeconds=` append on **upgrade** uses **FR-014** (non-fatal). Non-upgrade may keep current throw behaviour.

### 3. Warning content (**T12**; Persian pending)

`CHECKPOINT_DAILY_BACKUP_TASK_NOT_REGISTERED action=re-run_Setup_to_register_daily_backup freeTempMB=… freeSystemMB=… freeDataMB=… taskPresent=… lastExit=… attempts=…`

### 4. Postinstall wiring (**FR-005**..**FR-008**)

| Phase | Mode | Register fail |
| --- | --- | --- |
| `upgrade-start` | `WarnUpgrade` | Warn + exit **0** |
| `backup` | `Stop` | **139** |
| `install-all` upgrade | both | **C10** → **139** after fatal `backup` |

**`Register-CheckpointDailyBackup.ps1`:** default `-FailureMode Stop` (**M-26**). `-FailureMode WarnUpgrade` → exit **0** when register fails after retries.

Manual **`-LogsDir`:** from layout `DataRoot\logs` (e.g. `F:\Checkpoint\logs`); resolve via `-InstallDir` / `Get-CheckpointInstallLayout -ToolsRoot $PSScriptRoot`.

---

## Test design

**Harness rules:**

- Real `server-postinstall.ps1` / `Register-CheckpointDailyBackup.ps1`; stub `schtasks` with task-state file.
- **No** release reads of `CHECKPOINT_TEST_*` env vars. **C12:** child `$env:TEMP` → read-only or missing dir. **C11:** small/real drive layout in temp root. **C13:** only `CHECKPOINT_INTERNAL_TEST_HOOKS=1` + `config/.internal-test-preflight-fail` (or equivalent gated hook).
- Quoting: match `Ps51ShortTempPath.Tests.ps1`.

| ID | Scenario | Assert |
| --- | --- | --- |
| **C1**–**C10** | (unchanged intent) | per r2 table |
| **C8** | success paths | **GREEN on base**; mutant **M-14** RED |
| **C11** | low space visible in preflight/warning | exit **0** upgrade; numeric or low MB in log |
| **C12** | `$env:TEMP` read-only in child | `tempXmlWriteFailed`; upgrade exit **0** |
| **C13** | preflight measure throws (gated hook) | exit **0**; `freeTempMB=unknown`; ≥1 `/Create` (**M-25**) |
| **C14** | logs dir blocked for new files | exit **0**; one `START CheckpointServer`; no `upgrade_restore=`; stdout `WARN_WRITE_FAILED` (**M-23**) |
| **C15** | `backup`, register log blocked | exit **139**; INI `installerExitCode=139` (**M-24**) |
| **M-26** | direct `Register-CheckpointDailyBackup.ps1` | default + `always` fail → non-zero; `WarnUpgrade` → **0** |

Proof line: `UpgradeDailyBackupTaskNonfatal: ok`

---

## Mutants **M-1**–**M-26**

Retain **M-1**–**M-22** from r2; add:

| ID | Killer |
| --- | --- |
| **M-23** | **C14** |
| **M-24** | **C15** |
| **M-25** | **C13** |
| **M-26** | Direct wrapper default vs `WarnUpgrade` |

**C8** → **M-14** only for RED (green on base).

---

## Stage 3 allow-list

Same as r2: `CheckpointInstall.Common.psm1`, `Register-CheckpointDailyBackup.ps1`, `server-postinstall.ps1`, `UpgradeDailyBackupTaskNonfatal.Tests.ps1`, `scripts/windows/ci-installer.ps1`, optional `installer/README.md`, specs.

---

## Follow-ups (non-blocking)

| # | Item |
| --- | --- |
| **F-1** | `/Change /TZ` non-zero → log only (open) |
| **F-2** | Align schtasks per-call timeout with FR-002; `Start-Process` + quoted `-ArgumentList`; timeout = failed attempt |
| **F-3** | Wine `restore with dump` leg expectation (open) |
| **F-4** | Policy: block upgrade on low free space |
| **F-5** | Windows acceptance: after forced `/Create` fail, `/Query` shows prior task still exists |
| **F-6** | Legacy layout logs-on-C full-disk path (covered by **C14** in unit harness) |

---

## Blocker mapping

| Blocker | Resolution |
| --- | --- |
| **BL-1**..**BL-5** | Closed r2 |
| **BL-R2-1** | **FR-014**, **FR-015**, **C14**, **C15**, **M-23**, **M-24** |
| **BL-R2-2** | **FR-012** try/catch + `unknown`; **C13**, **M-25** |
