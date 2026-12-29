# Implementation Plan: Non-fatal `CheckpointDailyBackup` registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Plan r5** | **Spec**: [spec.md](./spec.md)

**Input**: `REPORT-r4.md` (sha256 `c9286c507b2f8284d5e7e6f035d554dad004c26dfae11879529a91fbf7781ca0`, **PLAN GO** on r4); UAC / split-`%TEMP%` field finding (owner, 2026-12-29).

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

Disk-full on **C:** confirmed (~1.96 GB / ~2%). **Additional hypothesis (owner):** Setup run as standard user **gamenet** with UAC elevation to admin (**SL King**); Inno log under `C:\Users\SLKING~1\AppData\Local\Temp` while postinstall `%TEMP%` may differ across stages, so `schtasks /Create /XML` may not resolve the XML path written under the launching user's TEMP (admin-direct upgrades succeeded). Fix must address **both** disk-full and split-TEMP (**N1**–**N3**).

Mitigation (unchanged from GO): no `/Delete`; `/Create /F` retry; upgrade warn exit **0**; **W1**–**W9** safe writes; disk preflight; fresh `backup` **exactly 139**.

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
7. **Schtasks visibility in Inno log (**N3**, **FR-018**):** after each `/Create` (and final `/Query`), `Write-Host` one line to stdout: `CHECKPOINT_SCHTASKS op=Create attempt=<n> exit=<code>` and `CHECKPOINT_SCHTASKS_OUTPUT attempt=<n> …` (truncated combined output). Captured by `RunServerPostinstallExec` → `ExecAndLogOutput` (`ServerPostinstallRun.iss:34`) into the Setup `/LOG=` file.

### 1b. Task XML path under `{app}\tools\tmp` (**N1**, **FR-017**)

Never write task XML to user `%TEMP%`. Stage 3 replaces base `Register-CheckpointDailyBackup.ps1:44` (`Join-Path $env:TEMP …`).

| Step | Behaviour |
| --- | --- |
| Directory | `{app}\tools\tmp` (e.g. `F:\Checkpoint\tools\tmp`); create if missing via **FR-016** on upgrade |
| XML file | `checkpoint-daily-backup-task.xml` (unique stem per attempt if needed to avoid lock) |
| ACL | `icacls`: **SYSTEM (F)**, **Administrators (F)** on `{app}\tools\tmp` and the XML file. **No broad Users write** — postinstall runs elevated; schtasks reads as SYSTEM; world-writable tmp would let non-admins tamper with task XML before registration |
| Delete | `finally` after `schtasks` returns; delete failure → **FR-014** log + `WARN_WRITE_FAILED`; **non-fatal** |
| Full `{app}` disk | Same as FR-013: XML write fails → `tempXmlWriteFailed=1`; preflight already logs `freeDataMB=` / install-drive free space; warn path on upgrade |

#### `%TEMP%` / temp-path inventory (upgrade + registration, base `8817b74f` → Stage 3 disposition)

| Location | File:line | Use | Disposition |
| --- | --- | --- | --- |
| `Register-CheckpointDailyBackup.ps1` | `:44` | `$env:TEMP\checkpoint-daily-backup-task.xml` | **Remove** — use **FR-017** `{app}\tools\tmp` |
| `Invoke-CheckpointRegisterDailyBackup` (new) | preflight | Read free space on `[System.IO.Path]::GetTempPath()` drive | **Keep** measure only (**FR-012**); no XML write |
| `server-postinstall.ps1` | `upgrade-start` block | No `$env:TEMP` / `{tmp}` | — |
| Inno `GetAccountsFile` | `ServerWizard.inc.iss` | `{tmp}\checkpoint-accounts.json` | Out of registration path; unchanged |
| Harness **C12** | test only | Child `$env:TEMP` read-only | Proves FR-013 handling if anything still wrote user TEMP; after **FR-017**, **C12** still valid via forcing **FR-017** dir read-only |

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

**Success path:** clearing `backup-task-missing.flag` / warning INI — failed delete is **ignored** (log optional); exit **0** unchanged (r4 follow-up 2).

**Real failure path (`Start-Service` throw, **C7**):** `Write-CheckpointSetupFailureRecord` / fail trace best-effort; if failure-record write throws, process still exits **144** (**C20**).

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
- **C16 harness:** start with **`config\backup-settings.json` absent** so migration write runs (**M-28**).
- **N2 / UAC simulation:** elevated child whose `$env:TEMP` points to a directory the **elevated token cannot read** (or a second profile's TEMP), while XML must live under `{app}\tools\tmp` and `/Create` succeeds.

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
| **C17** | **N2** UAC / split TEMP: postinstall child elevated with unreadable `$env:TEMP`; XML under `{app}\tools\tmp` | **RED** on base (XML in user TEMP → **144** or fail); after **FR-017**: exit **0**; stub `/Create` receives path under `{app}\tools\tmp`; (**M-29**, **M-30**, **M-31**) |
| **C18** | **N2** acceptance: `Invoke-SP-UacElevatedTempSplitUpgrade.ps1` (NEW) on `windows-2022 installer` | Same simulation as **C17** at installer-integration depth; RED-before-fix on base |
| **C19** | **N3** Inno-visible schtasks output | Captured postinstall stdout (harness records child stdout as Inno would): contains `CHECKPOINT_SCHTASKS op=Create` with `exit=-2147467259` and stderr substring from stub; (**M-32**) |
| **C20** | failure-record write fails on real **C7** path | `Start-Service` throws; blocked failure INI write; exit still **144** |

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
| **M-26** | Manual register default non-fatal / `-FailureMode` ignored | Direct wrapper check (test table note above): default → non-zero; `WarnUpgrade` → **0** |
| **M-27** | Phase-trace write throws on upgrade | **C16** |
| **M-28** | `backup-settings.json` migration write throws on upgrade | **C16** |
| **M-29** | Task XML written back to `$env:TEMP` | **C17** fails (schtasks cannot open XML / exit **144**) |
| **M-30** | XML not deleted from `{app}\tools\tmp` after register | **C17** / **C8**: file absent after success |
| **M-31** | `{app}\tools\tmp` ACL allows non-admin write | Behavioural probe: without elevation, unprivileged test user cannot replace XML before register (or icacls audit in harness) |
| **M-32** | Schtasks stderr/exit not written to stdout (Inno log) | **C19** missing `CHECKPOINT_SCHTASKS` lines |

**C8:** GREEN on base (stub `off`); RED via **M-14** on implemented code.

---

## TDD order

1. RED: test file + `ci-installer.ps1` list; record `tasks.md` RED log.
2. GREEN: helper + all **W1**–**W9** safe on upgrade.
3. Mutants **M-1**..**M-32** locally; revert.
4. `windows-2022 installer` green on SHA.

## Stage 3 allow-list

```text
installer/tools/CheckpointInstall.Common.psm1
installer/tools/Register-CheckpointDailyBackup.ps1
installer/tools/server-postinstall.ps1
installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1                    (NEW)
installer/tools/acceptance/Invoke-SP-UacElevatedTempSplitUpgrade.ps1        (NEW, **C18**)
scripts/windows/ci-installer.ps1                                            ($staticTests + acceptance leg)
scripts/windows/ci-installer-acceptance.ps1                                 (leg table + ledger, **C18**)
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
| **F-6** | `install-all` + upgrade writes after `upgrade-start` (backup flag, layout marker) not guarded — Inno does not use path (**open**) |
| **F-7** | Tracker for **F-1**, **F-2**, **F-3**, **F-5** above (**open**) |

---

## Blocker mapping

| Blocker | Resolution |
| --- | --- |
| **BL-1**..**BL-5**, **BL-R2-2** | Closed (see prior reviews) |
| **BL-R2-1** | **FR-014**–**FR-016**, **C14**–**C16**, **M-23**–**M-28** |
| **BL-R3-1** | Full **C1**–**C10** + **M-1**..**M-22** tables restored above |
| **BL-R3-2** | Write-site table **W1**–**W9**; **C16**; **M-27**; **M-28** |
