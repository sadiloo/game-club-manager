# Implementation Plan: Non-fatal `CheckpointDailyBackup` registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Date**: 2026-12-28 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/062-installer-upgrade-backup-task-nonfatal/spec.md` (**0 open clarify questions**, **T1**..**T9**).

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

Refactor daily-backup task registration so **upgrade `upgrade-start`** survives `schtasks` failures (environmental `0x80004005`), with retries and support logging, while **fresh `backup`** remains fatal. Implementation stays in installer PowerShell and Pester; no C# unless discovered mandatory (none expected).

## Technical context

| Item | Value |
| --- | --- |
| Language | PowerShell 5.1+ (postinstall); Pester in `installer/tests` |
| Primary scripts | `Register-CheckpointDailyBackup.ps1`, `CheckpointInstall.Common.psm1`, `server-postinstall.ps1` |
| Testing | New `UpgradeDailyBackupTaskNonfatal.Tests.ps1`; optional extension to `Ps51ShortTempPath.Tests.ps1` stub only |
| CI | Ubuntu: Pester via existing installer test entrypoints; no new workflow required |
| Constraints | Stage 1 = specs only; TDD; behavioural mutant killers only; zero invented Persian |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only | PASS |
| File fence Stage 1 = `specs/062-*/**` only | PASS |
| TDD RED→GREEN | PASS |
| No PR / no implement on Stage 1 push | PASS |

---

## Architecture

### 1. Registration core (FR-001, FR-002)

Add `Invoke-CheckpointRegisterDailyBackup` in `CheckpointInstall.Common.psm1` (exported) that:

1. Builds the same task XML as today (logic may move from `Register-CheckpointDailyBackup.ps1` or the script dot-sources/calls the helper).
2. For each attempt: run `/Create /XML ... /F`, capture **merged** stdout+stderr, append one block to `checkpoint-daily-backup-register.log` with attempt number and exit code.
3. On non-zero exit: run `/Delete /TN CheckpointDailyBackup /F` (capture optional), `Start-Sleep -Seconds 1`, retry until **T5** attempts exhausted.
4. Returns `@{ Ok = $true }` or `@{ Ok = $false; ExitCode = ...; Attempts = ...; LastCombinedOutput = ... }`.

`Register-CheckpointDailyBackup.ps1` becomes a thin CLI wrapper: parameters `-BackupScriptPath`, `-SecondaryBackupDir`, `-LogsDir`, `-FailureMode` (`Stop` | `WarnUpgrade`), default `Stop`.

### 2. Postinstall wiring (FR-003, FR-004, FR-005, FR-006)

| Phase | `-FailureMode` | On register `Ok=$false` |
| --- | --- | --- |
| `backup` (fresh) | `Stop` | Throw (trap → **139**) — same as today |
| `upgrade-start` | `WarnUpgrade` | `Write-CheckpointDailyBackupRegisterWarning` (new): **T6** INI + **T7** `upgrade.log`; **do not throw**; continue to `Start-Service` |

`Write-CheckpointDailyBackupRegisterWarning` (new in Common.psm1):

- Path: existing `checkpoint-setup-failure.ini` filename (operators already know it); content includes `severity=warning`, `installerExitCode=0`, `phase=upgrade-start`, `message=` English single line with exit code (no Persian).
- Does **not** call `Exit-CheckpointPostinstallFailure`.

Successful `upgrade-start` after a prior warning should clear warning INI when register succeeds (call existing `Clear-CheckpointSetupFailureRecord` before exit **0**, or only when `Ok=$true`).

### 3. Re-registration (T4)

| Mechanism | Exists on `8817b74f`? |
| --- | --- |
| Next upgrade `upgrade-start` | Yes — calls register |
| Fresh install `backup` | Yes |
| `install-all` | Yes |
| Server service start | **No** — not added in this feature |
| Manual `Register-CheckpointDailyBackup.ps1` | Yes — document optional README note in Stage 3 |

---

## Stage 3 allow-list (planned; **not implemented this Stage 1 push**)

```text
installer/tools/CheckpointInstall.Common.psm1
installer/tools/Register-CheckpointDailyBackup.ps1
installer/tools/server-postinstall.ps1
installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1          (NEW)
installer/tests/Ps51ShortTempPath.Tests.ps1                       (stub block only, if shared stub extracted)
installer/README.md                                               (optional one English support sentence)
specs/062-installer-upgrade-backup-task-nonfatal/**
```

### Strictly forbidden in Stage 3

- `src/**`, `tests/GameClub.*`, EF migrations
- Inno `.iss` unless a minimal hook is required (plan expects **none** — PS exit **0** stays success)
- `PackageRemoval*` / Persian installer strings
- `scripts/installer-wine/**` (behaviour change is covered by Pester; wine harness update is optional follow-up)

---

## TDD order

1. **RED** — Add `UpgradeDailyBackupTaskNonfatal.Tests.ps1` with stub `schtasks` and service stubs; run on base `8817b74f`; save log snippets in `tasks.md`.
2. **GREEN** — Implement helper + wiring; tests pass on Linux pwsh.
3. **Mutant pass** — Apply each mutant locally, confirm RED, revert.
4. **Verify** — `scripts/agent/check-branch-final-newlines.sh 8817b74f`; full Pester suite for `installer/tests` (or project’s documented installer test command).

### RED demos (expected on base `8817b74f`)

| Case | Why RED today |
| --- | --- |
| **C1** `CREATE_FAIL_MODE=once` on `upgrade-start` | First fail throws → exit **144**, not **0** |
| **C2** `CREATE_FAIL_MODE=always` on `upgrade-start` | Exit **144**; `Start-Service` never reached in failure path before abort |
| **C3** Stub echoes `ERROR: 0x80004005` to stderr | No file `checkpoint-daily-backup-register.log` / no captured text in logs |
| **C4** `CREATE_FAIL_MODE=always` on `backup` | Already fails (exit **139**) — test documents **fatal** expectation; fails if someone makes fresh non-fatal |

---

## Test design (`UpgradeDailyBackupTaskNonfatal.Tests.ps1`)

- Harness pattern: reuse ideas from `scripts/installer-wine/Invoke-BoxPostinstallUpgradeRestore.ps1` (PSDrive `C:`, stub `Start-Service` logging, copy tools to temp) but self-contained in Pester.
- Place enhanced `schtasks.exe` stub on PATH before real Windows system32 (same as `Ps51ShortTempPath.Tests.ps1`):
  - Count `/Create` invocations; honor `CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE`.
  - On fail: `Write-Error` or stderr line containing `0x80004005`; `exit -2147467259`.
- Prepare upgrade-start: marker + non-empty `preupgrade-dump.current` + dump file (so restore semantics are not confused with register failure).

### Assertions (behavioural)

| Test | Assert |
| --- | --- |
| **C1** | Process exit **0**; no `severity=warning`; stub `Start-Service` log contains `CheckpointServer`; task query stub shows create succeeded on attempt 2 |
| **C2** | Exit **0**; INI contains `severity=warning` and `installerExitCode=0`; `upgrade.log` matches `checkpointDailyBackup=register_failed`; `Start-Service` called |
| **C3** | `checkpoint-daily-backup-register.log` contains stub stderr literal `0x80004005` |
| **C4** | `-InstallPhase backup` (install mode): exit **139**; INI `installerExitCode=139`; no `severity=warning` |

---

## Mutant killers (product scripts — behavioural only)

| Mutant | Killer test | Exact assert |
| --- | --- | --- |
| **M-1** | Upgrade always-fail path still throws / exit **144** | **C2** expects exit **0** — fails |
| **M-2** | Fresh `backup` uses `WarnUpgrade` | **C4** expects **139** — fails |
| **M-3** | Remove `/Delete` between retries; stub requires delete for second create success | **C1** never reaches success within 3 tries — exit **144** or warning when should succeed clean |
| **M-4** | Single attempt only (drop retry loop) | Stub `once` mode: **C1** fails (exit **144**) |
| **M-5** | Do not write `checkpoint-daily-backup-register.log` | **C3** file missing or lacks `0x80004005` |
| **M-6** | Discard stderr (revert to `$null =`) | **C3** fails |
| **M-7** | Warning path skips `Start-Service` | **C2** service log empty |
| **M-8** | Success path leaves `severity=warning` INI from prior run | **C1** after seeded warning INI: assert INI cleared on success |

Temporary mutants: local edits only; never committed.

---

## Pre-push checklist (Stage 3)

1. `git fetch origin main` and merge/rebase onto latest `main` if implementation branch drifted.
2. `scripts/agent/check-branch-final-newlines.sh 8817b74f` → **OK** (or current merged base SHA).
3. No C# touched → skip Release build; if accidentally touched, `scripts/agent/build.sh` + `-warnaserror` projects.
4. Run new tests RED-recorded, then GREEN: `pwsh -File installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1` (or repo-standard installer Pester driver).
5. Run affected installer tests: `Ps51ShortTempPath.Tests.ps1` if stub shared; `PostinstallPhaseExitCodes.Tests.ps1` unchanged expectations for **139**/**144** mapping.
6. Confirm allow-list only; no Persian invented; BOM/LF per **FR-008**.
7. Single push to `cursor/installer-upgrade-backup-task-nonfatal`; open PR only after explicit implement approval (not this task).

## Implementation order

1. RED tests + stub (**C1**–**C4**).
2. `Invoke-CheckpointRegisterDailyBackup` + logging.
3. Warning helper + postinstall wiring.
4. Thin `Register-CheckpointDailyBackup.ps1` parameters.
5. Mutant loop **M-1**..**M-8** locally.
6. Pre-push checklist.
