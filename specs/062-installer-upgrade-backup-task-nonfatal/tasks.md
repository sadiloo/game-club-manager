# Tasks: Non-fatal daily-backup task registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/installer-upgrade-backup-task-nonfatal`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD RED→GREEN. Installer PowerShell only. **T1**..**T9**. Zero invented Persian. No PR until implement approval.

**Encoding (mandatory)**:

- Touched `.ps1` / `.psm1` that already have Persian: preserve **UTF-8 with BOM + LF**
- New log files: **UTF-8 no BOM + LF**

**Files (Stage 3 allow-list)**: see `plan.md`.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/062-installer-upgrade-backup-task-nonfatal` before Stage 3 code
- [ ] T001 [P] Re-read allow-list / forbidden list; tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and **T1**..**T4** unchanged
- [ ] T003 [P] Rebase onto latest `main` if needed before product edits
- [ ] T004 [P] Encoding checklist from **FR-008**

**Checkpoint**: No `installer/**` edits until T000.

---

## Phase 1 — RED tests first

> Add tests on base `8817b74f` (or immediately after branching for implement). Each must **FAIL** before GREEN work.

- [ ] T010 Create `installer/tests/UpgradeDailyBackupTaskNonfatal.Tests.ps1` with temp-root harness (tools copy, `C:` PSDrive, stub `Start-Service` / `Stop-Service`, stub `schtasks` with **T8** env)
- [ ] T011 **[C1]** `CREATE_FAIL_MODE=once`, `-InstallMode upgrade`, `-InstallPhase upgrade-start`, pre-upgrade dump marker + file → expect exit **0**, no warning INI, service started  
  - **RED on `8817b74f`**: exit **144** (register throw)
- [ ] T012 **[C2]** `CREATE_FAIL_MODE=always`, same upgrade harness → expect exit **0**, `severity=warning`, `installerExitCode=0`, `upgrade.log` contains `checkpointDailyBackup=register_failed`, service started  
  - **RED on `8817b74f`**: exit **144**, no warning schema
- [ ] T013 **[C3]** failing stub writes stderr `ERROR: 0x80004005` → expect text in `checkpoint-daily-backup-register.log`  
  - **RED on `8817b74f`**: log file absent
- [ ] T014 **[C4]** `CREATE_FAIL_MODE=always`, `-InstallPhase backup` (fresh path) → expect exit **139**, failure INI without `severity=warning`  
  - **GREEN on `8817b74f`** (documents fatal fresh install); add comment in test that **M-2** keeps it fatal
- [ ] T015 Record RED output snippets in this file (exit codes + one-line reason) after first run
- [ ] T016 Ban source-regex proofs; assert only process exit, file contents, service log, INI keys

**Checkpoint**: **C1**–**C3** RED on base; **C4** passes on base.

---

## Phase 2 — GREEN registration helper

- [ ] T020 Implement `Invoke-CheckpointRegisterDailyBackup` in `CheckpointInstall.Common.psm1` (**FR-001**, **T5**, **T7**)
- [ ] T021 Implement `Write-CheckpointDailyBackupRegisterWarning` + export list update (**FR-005**, **T6**)
- [ ] T022 Refactor `Register-CheckpointDailyBackup.ps1` to call helper; add `-FailureMode`, `-LogsDir` (**FR-002**)
- [ ] T023 Wire `server-postinstall.ps1`: `upgrade-start` → `WarnUpgrade`; `backup` → `Stop`; clear INI on register success in upgrade (**FR-003**, **FR-004**)
- [ ] T024 Re-run **C1**–**C4** → GREEN

**Checkpoint**: All four cases GREEN.

---

## Phase 3 — Mutants + hygiene

- [ ] T030 Local mutant **M-1**..**M-8** per `plan.md`; revert each before commit
- [ ] T031 [P] Optional: extend `Ps51ShortTempPath.Tests.ps1` stub to share **T8** mode (only if duplication is large)
- [ ] T032 [P] Optional one-line English `installer/README.md` support note for manual re-register (**T4**)

---

## Phase 4 — Pre-push (Stage 3)

- [ ] T040 `git fetch origin main` + merge/rebase if behind
- [ ] T041 `scripts/agent/check-branch-final-newlines.sh 8817b74f` (or merged base) → OK
- [ ] T042 Run installer Pester suite affected by changes; no loosened assertions
- [ ] T043 Allow-list diff review; **FR-007** / **FR-008**
- [ ] T044 Push `cursor/installer-upgrade-backup-task-nonfatal`; PR only when owner approves implement

---

## RED log (fill during T015)

| Case | Base `8817b74f` exit | Notes |
| --- | --- | --- |
| C1 | _pending_ | Expected **144** |
| C2 | _pending_ | Expected **144** |
| C3 | _pending_ | Expected missing register log |
| C4 | _pending_ | Expected **139** (pass) |
