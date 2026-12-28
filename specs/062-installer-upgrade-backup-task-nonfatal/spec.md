# Feature Specification: Non-fatal daily-backup task registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Feature Branch**: `cursor/installer-upgrade-backup-task-nonfatal` (git); SpecKit dir `specs/062-installer-upgrade-backup-task-nonfatal`

**Created**: 2026-12-28

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks`**. **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / installer code this push**.

**Input**: Stage 1 brief `plan-brief.md` (incident: `schtasks /Create` for `CheckpointDailyBackup` failed during `upgrade-start` with exit `0x80004005`, upgrade aborted with exit **144**, installer restored server from pre-upgrade dump).

**Base commit (branch root)**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, Merge PR #163).

**Classification (planned Stage 3, after implement approval)**: installer PowerShell + Pester only. TDD RED→GREEN. No C#, no EF, no Inno behaviour change unless exit **0** with warning INI requires a one-line log hook (expected **none**).

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/062-installer-upgrade-backup-task-nonfatal/**`

### Strictly forbidden in Stage 1

- Any edit under `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**`
- Opening / closing / merging a PR
- Implementation

---

## Goal

On `main` `8817b74f`, `Register-CheckpointDailyBackup.ps1` throws when `schtasks.exe /Create` returns non-zero. `server-postinstall.ps1` runs that script inside `upgrade-start` with `$ErrorActionPreference = "Stop"`, so the trap calls `Exit-CheckpointPostinstallFailure` → exit **144**, writes `checkpoint-setup-failure.ini` with `installerExitCode=144`, and runs upgrade restore cleanup (starts `CheckpointServer` from the pre-upgrade dump). The server may be healthy, but the upgrade is reported as failed because a **non-core** scheduled task could not be registered.

After this feature (Stage 3):

1. **Upgrade** `upgrade-start`: bounded delete + recreate retries on `/Create` failure; capture `schtasks` stdout/stderr to logs; if registration still fails, **continue** (start server, exit **0**), write a **warning** record + `upgrade.log` line — not exit **144**.
2. **Fresh install** `backup` phase: registration failure remains **fatal** (exit **139**).
3. Tests prove the four behaviours from the brief, each with a documented RED demo on base `8817b74f`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Feature dir | **PASS** — `specs/062-installer-upgrade-backup-task-nonfatal` (060 = PR-R1, 061 = PR-R5 on other branches) |
| Git branch | **PASS** — `cursor/installer-upgrade-backup-task-nonfatal` |
| Spec Kit | **PASS** — `.specify/` present |
| Goal already met on base? | **NO** — register failure aborts `upgrade-start` with **144** |
| Clarify | **PASS** — **0 open**; **T1**..**T4** in `clarify-questions.md` |
| Stage 1 fence | **PASS** — specs only |

### Observed `main` (`8817b74f`) ground truth (read-only)

| Claim | Location |
| --- | --- |
| Upgrade calls register | `server-postinstall.ps1` `upgrade-start` block calls `Register-CheckpointDailyBackup.ps1` then `Start-Service CheckpointServer` |
| Register throws on `/Create` fail | `Register-CheckpointDailyBackup.ps1:50-53` |
| `schtasks` output discarded | `$null = & schtasks.exe ... 2>&1` (not written to log) |
| Failure INI | `Write-CheckpointSetupFailureRecord` writes `installerExitCode`, `phase`, `message` |
| Exit **144** for `upgrade-start` | `checkpoint-setup-exit-codes.ps1` / `ServerPostinstallRun.iss` |
| No server C# task registration | No `CheckpointDailyBackup` references under `src/` |
| Fresh install register | `server-postinstall.ps1` `backup` phase calls the same script |
| `schtasks` test stub | `Ps51ShortTempPath.Tests.ps1` env `CHECKPOINT_SCHTASKS_FAIL` (exit 1, not `0x80004005`) |
| Incident log | `installerExitCode=144`, `phase=upgrade-start`, message cites exit `-2147467259` |

---

## Clarifications

### Develop-owned (Stage 1)

| ID | Ruling |
| --- | --- |
| **T1** | Fresh `backup` phase: fatal **139** if registration cannot succeed after retries. |
| **T2** | Upgrade `upgrade-start`: non-fatal after retries; process exit **0**; server start still required. |
| **T3** | No new installer UI / Persian copy. |
| **T4** | Re-register on next installer run that executes register, or manual elevated `Register-CheckpointDailyBackup.ps1`. |

### Planned Stage 3 technical constants (**T5**..**T9** in `plan.md`)

| ID | Topic |
| --- | --- |
| **T5** | Max **3** `/Create` attempts per registration call; **1 s** fixed delay between attempts (after `/Delete /TN CheckpointDailyBackup /F`). |
| **T6** | Warning INI adds `severity=warning` and keeps `phase` + `message`; `installerExitCode=0` (success exit; Inno already treats PS exit 0 as success). |
| **T7** | Log target: append UTC ISO lines to `{dataRoot}\logs\upgrade.log` on upgrade warn path; append per-attempt `schtasks` captures to `{dataRoot}\logs\checkpoint-daily-backup-register.log` (new file, UTF-8 no BOM). |
| **T8** | Test stub env `CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE` = `once` \| `always` \| `off`; failed exit code **-2147467259** (`0x80004005`). |
| **T9** | New Pester driver `installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1`. |

---

## User Scenarios & Testing

### User Story 1 — Upgrade completes when Task Scheduler glitches (Priority: P1)

**Given** a successful pre-upgrade dump and upgraded binaries on disk, **when** `schtasks /Create` fails once with `0x80004005` then succeeds, **then** upgrade finishes with exit **0**, no failure INI, `CheckpointServer` started, task registered.

**Independent test**: Pester with stubbed `schtasks` + stubbed services, `-InstallPhase upgrade-start`.

### User Story 2 — Upgrade continues with visible warning when registration never succeeds (Priority: P1)

**Given** the same upgrade context, **when** every `/Create` attempt fails with `0x80004005`, **then** exit **0**, `severity=warning` INI, warning line in `upgrade.log`, `Start-Service CheckpointServer` invoked, no exit **144**.

### User Story 3 — Support can diagnose from logs (Priority: P2)

**Given** failing `schtasks`, **when** registration runs, **then** merged stdout/stderr from `schtasks` appears in `checkpoint-daily-backup-register.log` (and warning path references exit code).

### User Story 4 — Fresh install still blocked without daily backup task (Priority: P2)

**Given** fresh install reaching `backup` phase, **when** registration always fails, **then** exit **139**, failure INI (not warning), services abort path unchanged.

---

## Functional requirements

| ID | Requirement |
| --- | --- |
| **FR-001** | `Register-CheckpointDailyBackup.ps1` (or a helper it calls) performs up to **T5** attempts: on `/Create` failure, log captured output, `schtasks /Delete /TN CheckpointDailyBackup /F` (ignore delete errors), delay, retry. |
| **FR-002** | On success, behaviour matches today (timezone change, host line, temp XML removed). |
| **FR-003** | `server-postinstall.ps1` `upgrade-start` invokes registration with a **non-fatal** mode; failure after retries must not enter `Exit-CheckpointPostinstallFailure` for register errors. |
| **FR-004** | `server-postinstall.ps1` `backup` phase invokes registration in **fatal** mode (throw → trap → exit **139**). |
| **FR-005** | Non-fatal path writes **T6** warning INI via a dedicated helper (extend `CheckpointInstall.Common.psm1`; do not overload failure helper with silent success exit **144**). |
| **FR-006** | Non-fatal path appends **T7** `upgrade.log` line: UTC timestamp, `checkpointDailyBackup=register_failed`, last exit code, attempt count. |
| **FR-007** | No changes to `PackageRemoval*` strings or Inno wizard copy. |
| **FR-008** | Encoding: touched `.ps1`/`.psm1` with existing BOM keep UTF-8 BOM + LF; new log files UTF-8 no BOM; all files end with LF. |

---

## Success criteria

| ID | Criterion |
| --- | --- |
| **SC-001** | Four Pester cases from brief (retry success, always-fail upgrade continues, stderr in log, fresh fatal) GREEN after implementation. |
| **SC-002** | Each case has a recorded RED demo command on base `8817b74f` in `tasks.md`. |
| **SC-003** | Mutant table in `plan.md` kills behavioural regressions (non-fatal on upgrade, fatal on fresh, logging, retries). |
| **SC-004** | `scripts/agent/check-branch-final-newlines.sh 8817b74f` → OK before push. |

---

## Out of scope

- Server or panel re-registration on service start
- Changing backup script semantics (`backup-daily.ps1`)
- Windows acceptance leg additions (optional follow-up; not required for this spec)
- Translating warning messages to Persian
