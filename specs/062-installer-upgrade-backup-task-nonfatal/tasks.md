# Tasks: Non-fatal daily-backup task registration on upgrade (`062-installer-upgrade-backup-task-nonfatal`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/installer-upgrade-backup-task-nonfatal`  
**Status**: Plan r2 + disk-full addendum — **STOP before implement**. **No `APPROVED: implement`.**  
**Rule**: TDD RED→GREEN on **Windows PS 5.1** CI. **T1** / **T2** / Persian copy pending owner. Zero invented Persian.

---

## Phase 0 — Gate

- [ ] T000 Explicit `APPROVED: implement specs/062-installer-upgrade-backup-task-nonfatal`
- [ ] T001 Allow-list / forbidden list
- [ ] T002 **0 open clarify questions**; T1/T2/Persian still pending owner where marked
- [ ] T003 Rebase `main` if needed
- [ ] T004 Encoding per **FR-011**

---

## Phase 1 — RED tests (Windows CI lists file before GREEN)

- [ ] T010 Add `UpgradeDailyBackupTaskNonfatal.Tests.ps1` harness (stub schtasks + task-state file, services, injectable free-space, TEMP write fault hook)
- [ ] T010b Add test file name to `scripts/windows/ci-installer.ps1` `$staticTests` + required line `UpgradeDailyBackupTaskNonfatal: ok` (otherwise CI throws “not run by ci-installer”)
- [ ] T011–T022 Implement **C1**–**C12** per `plan.md` (assertions behavioural only)
- [ ] T015 RED log below filled (no `_pending_`)

**Checkpoint:** **C1**, **C2**, **C3**, **C11**, **C12** RED on base `8817b74f`; **C4** GREEN on base; **C5**–**C10** documented.

---

## Phase 2 — GREEN

- [ ] T030 `Invoke-CheckpointRegisterDailyBackup` (**FR-001**–**FR-003**, **FR-012**, **FR-013**)
- [ ] T031 Warning helper + flag file (**FR-007**)
- [ ] T032 Register wrapper + manual `-LogsDir` / layout (**FR-009**)
- [ ] T033 `server-postinstall.ps1` phase-based modes + upgrade preflight log line (**FR-005**, **FR-006**)
- [ ] T034 All **C1**–**C12** GREEN on Windows CI

---

## Phase 3 — Mutants + pre-push

- [ ] T040 Mutants **M-1**, **M-2**, **M-3'**, **M-4**, **M-7**, **M-9**–**M-22** (local revert)
- [ ] T041 `check-branch-final-newlines.sh 8817b74f` → OK
- [ ] T042 Job **`windows-2022 installer`** green on SHA
- [ ] T043 Allow-list diff

---

## RED log (plan r2; base `8817b74fa4b80faac0e60fec2702bef6c01aef2b`)

| Case | Base exit / outcome | Why (base behaviour) |
| --- | --- | --- |
| **C1** | **144** | First `/Create` fail throws in `Register-CheckpointDailyBackup.ps1` → trap → `Exit-CheckpointPostinstallFailure` (`upgrade-start`) |
| **C2** | **144** | Same; no warn path, no flag, no `checkpointDailyBackup=register_failed` line |
| **C3** | **144** (fail before assert) | No `checkpoint-daily-backup-register.log`; schtasks output discarded |
| **C4** | **139** (pass) | `backup` phase fatal today |
| **C5** | **139** (pass) | Phase `backup` fatal even with `server.json` present |
| **C6** | **139** (pass) | `-InstallPhase backup` maps to exit **139** today |
| **C7** | **144** (pass) | `Start-Service` throw after failed register on base; after GREEN, must still be **144** when register succeeds |
| **C8** | **144** or partial | Base fails at register before success-path assertions; RED until GREEN |
| **C9** | N/A until GREEN | Marker tests apply after warn path exists |
| **C10** | **144** on base | `install-all` upgrade fails at first register throw in `upgrade-start` (not **139**) — document; after GREEN expect **139** when `upgrade-start` warns then `backup` fatal |
| **C11** | **144** | No preflight log fields; fails before warn |
| **C12** | **144** | Temp write uses `Set-Content` throw → terminating; no tempXmlWriteFailed handling |

**Mutant RED:** **M-2** applied to implemented code + **C5** → exit **0** (wrong) proves killer.

---

## Phase mapping to review blockers

| Item | Tasks |
| --- | --- |
| BL-1 / addendum §2 | T030, **M-3'**, C2 |
| BL-2 | T031, C9 |
| BL-3 | T010b, T042 |
| BL-4 | T011–T022, T040 |
| BL-5 / addendum §3 | T030, M-17, T042 |
| Addendum §1 | T030, C11 |
| Addendum §4 | T030, C12 |
