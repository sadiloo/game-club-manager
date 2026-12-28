# Implementation Plan: Non-fatal `CheckpointDailyBackup` registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Plan r4** | **Spec**: [spec.md](./spec.md)

**Input**: `REPORT-r3.md` (sha256 `dbeb7b22e1380ad72c1f6191f074fea469444323098a1bc21630c0a10bf0e644`); prior reports / disk-full evidence (confirmed **C:** ~1.96 GB / ~2% free).

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

Disk-full on **C:** confirmed. Mitigation: `/Create /XML /F` retries without `/Delete`; upgrade register failure → exit **0**; **every** data-root write during **`upgrade-start`** non-throwing (**BL-R3-2**); fresh `backup` register failure → **exactly 139**.

## Technical context

| Item | Value |
| --- | --- |
| Runtime | Windows PowerShell **5.1** (postinstall / register); tests must pass on **Windows CI** |
| Scripts | `CheckpointInstall.Common.psm1`, `Register-CheckpointDailyBackup.ps1`, `server-postinstall.ps1` |
| Tests | `installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1` (NEW) |
| CI gate | Job **`windows-2022 installer`** → `scripts/windows/ci-installer.ps1` — file **must** appear in `$staticTests` |
| Linux pwsh 7 | May run harness smoke locally; **does not** substitute for PS 5.1 stderr/`Continue` proof (**M-17**) |

---

## Architecture

### 1. Registration core (**FR-001**, **FR-002**, **FR-003**, **FR-012**, **FR-013**)

`Invoke-CheckpointRegisterDailyBackup` in `CheckpointInstall.Common.psm1`:

1. **Disk preflight** (**FR-012**, **BL-R2-2** closed): per-drive try/catch; `free*MB=unknown` on error; never throw; always register.
2. Build task XML (unchanged).
3. **Temp XML** (**FR-013**): write fail → failed attempt; log `tempXmlWriteFailed=1` via **FR-014**/**FR-016**.
4. **Retry:** max **3**, **1 s**; only `schtasks /Create /TN CheckpointDailyBackup /XML <path> /F`. **No `/Delete`**.
5. **Schtasks (**FR-002**, **BL-5**):** `Continue` around `/Create`, `/Query`, `/Change`; merge streams; `$LASTEXITCODE`. Timeout: **follow-up F-2**.
6. Final failure: `/Query` → `taskPresent=` in register log.

### 2. Safe writes (**FR-014**, **FR-015**, **FR-016**, **BL-R3-2**)

**`Write-CheckpointInstallDiagnosticSafe`** in `CheckpointInstall.Common.psm1`: try/catch; on failure `Write-Host CHECKPOINT_DAILY_BACKUP_WARN_WRITE_FAILED file=<leaf> error=<msg>`; return `$false`.

**Exit code policy (upgrade `upgrade-start`, register warn path):** decided only by registration mode + real failures (`Start-Service` throw → still **144** per **C7**). A failed diagnostic write **never** changes exit **0**. Failure INI / trace on a **real** failure path: best-effort; trap exit **144** stands even if those writes fail (document only).

**On upgrade `upgrade-start`**, route **every** data-root write below through **FR-016** (implement in Stage 3).

#### `upgrade-start` write sites (base `8817b74f` → Stage 3 must guard on upgrade)

| # | File (under data root) | Base location | Trigger |
| --- | --- | --- | --- |
| W1 | `logs\postinstall-phase-trace.log` | `server-postinstall.ps1:116` | `status=begin` before register |
| W2 | `config\backup-settings.json` | `server-postinstall.ps1:208` | `backup-daily.ps1 -MigrateFromTaskArguments … -ResolveSecondaryOnly` |
| W3 | `logs\checkpoint-daily-backup-register.log` | register helper | each `/Create` attempt |
| W4 | `logs\upgrade.log` | register helper | preflight line |
| W5 | `logs\upgrade.log` | register helper | warning line |
| W6 | `logs\backup-task-missing.flag` | warning helper | register warn |
| W7 | `logs\checkpoint-setup-failure.ini` | warning helper | optional warn INI |
| W8 | `logs\upgrade.log` | `server-postinstall.ps1:218` | `downtimeSeconds=` (**FR-015**) |
| W9 | `logs\postinstall-phase-trace.log` | `server-postinstall.ps1:109` via `Complete-CheckpointPostinstallPhase` at `:219` | `status=ok` |

**Fresh `backup` phase:** register-log writes catch so exit stays **exactly 139** when registration fails (**C15**, **M-24**). Other fresh-phase writes unchanged unless they would mask **139**.

### 3. C13 preflight-throw hook (**harness-only**)

`Strip-ReleaseInstallerPayload.ps1` strips only `#region CHECKPOINT_INTERNAL_TEST_HOOKS_BEGIN` … `END` in **`server-postinstall.ps1`** and **`kiosk-postinstall.ps1`**.

**Do not** add C13 throw logic in `CheckpointInstall.Common.psm1` / `Register-CheckpointDailyBackup.ps1` release paths.

**C13 implementation:** inside **`server-postinstall.ps1`** test-hooks region, when `CHECKPOINT_INTERNAL_TEST_HOOKS=1` and `config\.internal-test-preflight-fail` exists, pass **`-InternalTestPreflightThrow`** to `Register-CheckpointDailyBackup.ps1`. Register forwards to helper only when that switch is `$true`. Release payload after strip never passes the switch.

### 4. Postinstall wiring (**FR-005**..**FR-008**)

| `InstallPhase` | `-FailureMode` | Register fail |
| --- | --- | --- |
| `upgrade-start` | `WarnUpgrade` | Warn + exit **0** |
| `backup` | `Stop` | **139** |
| `install-all` upgrade | both | **C10** → **139** |

Mode from **`InstallPhase`**, never `$isUpgrade` alone (**M-12**).

**Warning line (English; Persian pending):** `CHECKPOINT_DAILY_BACKUP_TASK_NOT_REGISTERED action=re-run_Setup_to_register_daily_backup freeTempMB=… freeSystemMB=… freeDataMB=… taskPresent=… lastExit=… attempts=…`

**`Register-CheckpointDailyBackup.ps1`:** default `-FailureMode Stop` (**M-26**). Manual `-LogsDir` via layout (**FR-009**).

---

## Test design (`UpgradeDailyBackupTaskNonfatal.Tests.ps1`)

- Invoke **real** `server-postinstall.ps1` / registration with tools copied to temp; stub `schtasks.exe` on PATH; stub `Start-Service` / `Stop-Service`; PSDrive `C:` layout; child quoting matches `Ps51ShortTempPath.Tests.ps1`.
- Stub `schtasks` maintains **task state file**. **`/Create /F`** updates on success; **never** clear on failed create. **`/Delete` not required**.
- Env **`CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE`**: `off` | `once` | `always` (exit **-2147467259**, distinct stderr/stdout).
- **No** release `CHECKPOINT_TEST_*` env reads. **C12:** child `$env:TEMP` → read-only/missing dir. **C11:** layout with small free space in harness. **C13:** `CHECKPOINT_INTERNAL_TEST_HOOKS=1` + `config\.internal-test-preflight-fail` only.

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
| **C12** | child `$env:TEMP` read-only or missing (harness) | `tempXmlWriteFailed`; upgrade warn exit **0** |
| **C13** | preflight measure throws (hook in stripped `server-postinstall` region only) | Exit **0**; `freeTempMB=unknown`; ≥1 `/Create` (**M-25**) |
| **C14** | logs dir blocks **new** diagnostic files | Exit **0**; one `START CheckpointServer`; no `upgrade_restore=`; stdout `WARN_WRITE_FAILED` (**M-23**) |
| **C15** | `backup`, register log blocked | Exit **139**; INI `installerExitCode=139` (**M-24**) |
| **C16** | legacy upgrade: deny append to **existing** `postinstall-phase-trace.log`; deny `config\backup-settings.json` create | `always` fail register; exit **0**; one `START`; no `upgrade_restore=`; stdout `WARN_WRITE_FAILED` for **each** failed write (trace begin/ok, sidecar); (**M-27**, **M-28**) |

**M-26** (no separate C#): invoke `Register-CheckpointDailyBackup.ps1` directly with stub `always` fail — default `-FailureMode` → non-zero exit; `-FailureMode WarnUpgrade` → **0**.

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
| **M-23** | Warning-path file write throws → **144** | **C14** |
| **M-24** | Fresh backup register-log write changes exit ≠ **139** | **C15** |
| **M-25** | Preflight measure throw → **144** | **C13** |
| **M-26** | Manual register default non-fatal / `-FailureMode` ignored | **C26** |
| **M-27** | Phase-trace write throws on upgrade | **C16** |
| **M-28** | `backup-settings.json` migration write throws on upgrade | **C16** |

**C8:** GREEN on base (stub `off`); RED via **M-14** on implemented code.

---

## TDD order

1. RED: test file + `ci-installer.ps1` list; record `tasks.md` RED log.
2. GREEN: helper + all **W1**–**W9** safe on upgrade.
3. Mutants **M-1**..**M-28** locally; revert.
4. `windows-2022 installer` green on SHA.

## Stage 3 allow-list

```text
installer/tools/CheckpointInstall.Common.psm1
installer/tools/Register-CheckpointDailyBackup.ps1
installer/tools/server-postinstall.ps1
installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1                    (NEW)
scripts/windows/ci-installer.ps1                                            ($staticTests + required line)
installer/README.md                                                         (optional)
specs/062-installer-upgrade-backup-task-nonfatal/**
```

**ci-installer:** append `"UpgradeDailyBackupTaskNonfatal.Tests.ps1"`; `$staticTestRequiredLines` → `'^UpgradeDailyBackupTaskNonfatal: ok$'`.

---

## Follow-ups (non-blocking)

| # | Item |
| --- | --- |
| **F-1** | `/Change /TZ` non-zero → log only (**open**) |
| **F-2** | Align schtasks per-call timeout with FR-002; `Start-Process` + quoted `-ArgumentList` (**open**) |
| **F-3** | Wine `restore with dump` leg expectation (**open**) |
| **F-4** | Policy: block upgrade when free space below threshold |
| **F-5** | Windows acceptance: after forced `/Create` fail, `/Query` shows prior task still exists (**open**) |

---

## Blocker mapping

| Blocker | Resolution |
| --- | --- |
| **BL-1**..**BL-5**, **BL-R2-2** | Closed (see prior reviews) |
| **BL-R2-1** | **FR-014**–**FR-016**, **C14**–**C16**, **M-23**–**M-28** |
| **BL-R3-1** | Full **C1**–**C10** + **M-1**..**M-22** tables restored above |
| **BL-R3-2** | Write-site table **W1**–**W9**; **C16**; **M-27**; **M-28** |
