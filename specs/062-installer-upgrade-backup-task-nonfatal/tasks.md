# Tasks: 062 installer upgrade backup-task nonfatal

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Plan r4** | **STOP before implement** | **No `APPROVED: implement`**

**T1** / **T2** / Persian copy: pending owner.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit **`APPROVED: implement specs/062-installer-upgrade-backup-task-nonfatal`** before Stage 3 code
- [ ] T001 Allow-list / forbidden list
- [ ] T002 **0 open clarify questions**; T1/T2/Persian pending owner where marked
- [ ] T003 Rebase `main` if needed
- [ ] T004 Encoding per **FR-011**

**Checkpoint**: No `installer/**` edits until T000.

---

## Phase 1 — RED

- [ ] T010 Harness + `ci-installer.ps1` `$staticTests` + `UpgradeDailyBackupTaskNonfatal: ok`
- [ ] T011 **C1**–**C16** per `plan.md` (C13 hook via stripped `server-postinstall` region only)
- [ ] T012 **M-26**: direct `Register-CheckpointDailyBackup.ps1` (+ keep `Ps51ShortTempPath` default-fail check)
- [ ] T015 RED log filled below

**Checkpoint:** C1,C2,C3,C11–C16 RED on base; C4,C5,C6,C8 GREEN on base.

---

## Phase 2 — GREEN

- [ ] T030 Helper + **FR-012**–**FR-014**, **FR-016** (**W1**–**W9**)
- [ ] T031 Warning + flag (**FR-007**)
- [ ] T032 Register wrapper + **FR-009**; C13 switch from postinstall hooks only
- [ ] T033 `server-postinstall.ps1` upgrade modes + **FR-015** + safe trace/migration (**BL-R3-2**)
- [ ] T034 **C1**–**C16** GREEN on Windows CI

---

## Phase 3

- [ ] T040 Mutants **M-1**..**M-28** local revert
- [ ] T041 `check-branch-final-newlines.sh 8817b74f` → OK
- [ ] T042 **`windows-2022 installer`** green on SHA
- [ ] T043 Allow-list diff

---

## RED log (base `8817b74f`)

| Case | Base | Notes |
| --- | --- | --- |
| **C1** | **144** | Register throw → trap |
| **C2** | **144** | No warn path |
| **C3** | **144** | No register log file |
| **C4** | **139** pass | |
| **C5** | **139** pass | |
| **C6** | **139** pass | |
| **C7** | **144** pass today; **144** after GREEN when start throws |
| **C8** | **GREEN** | Stub `off` success path; RED via **M-14** only |
| **C9** | N/A until GREEN | |
| **C10** | **144** base | After GREEN → **139** |
| **C11** | **144** | No preflight line |
| **C12** | **144** | TEMP throw uncaught |
| **C13** | **144** | Uncaught preflight error |
| **C14** | **144** | Log write throw → trap |
| **C15** | **139** or generic | Must be **139** after GREEN |
| **C16** | **144** | Trace/sidecar write throw before register completes |

**Mutant RED:** **M-2**+C5; **M-14**+C8.

---

## r4 mapping

| Item | Tasks |
| --- | --- |
| BL-R3-1 | `plan.md` full C/M tables |
| BL-R3-2 | T033, C16, M-27, M-28 |
| C13 strip | T032/T033 hooks region only |
