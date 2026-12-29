# Tasks: 062 installer upgrade backup-task nonfatal

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Plan r6** | **STOP before implement** | **No `APPROVED: implement`**

**T1** / **T2** / Persian copy / third lane: pending owner.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit **`APPROVED: implement specs/062-installer-upgrade-backup-task-nonfatal`** before Stage 3 code
- [ ] T001 Allow-list / forbidden list
- [ ] T002 **0 open clarify questions**; T1/T2/Persian/third lane pending owner where marked
- [ ] T003 Rebase `main` if needed
- [ ] T004 Encoding per **FR-011**

**Checkpoint**: No `installer/**` edits until T000.

---

## Phase 1 — RED

- [ ] T010 Harness + `ci-installer.ps1` `$staticTests` + `UpgradeDailyBackupTaskNonfatal: ok`
- [ ] T011 **C1**–**C23** per `plan.md` (**C16**: `backup-settings.json` absent at start)
- [ ] T012 **M-26** direct register; **C18** real Setup + ledger (skip = fail) + **M-31** probe + `/LOG=` grep
- [ ] T015 RED log filled below

**Checkpoint:** r4 RED cases; **C17**/**C18** RED on base before **FR-017**.

---

## Phase 2 — GREEN

- [ ] T030 Helper + **FR-012** probes + **FR-017** ACL/reparse + **FR-018** diagnostics + **W1**–**W9**
- [ ] T031 Warning + flag; ignore failed flag delete on success
- [ ] T032 Register wrapper + C13 hook in stripped region only
- [ ] T033 `server-postinstall.ps1` + **C20** failure-record best-effort **144**
- [ ] T034 **C1**–**C23** GREEN; **C18** acceptance + **C19** `/LOG=` grep

---

## Phase 3

- [ ] T040 Mutants **M-1**..**M-32** local revert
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
| **C17** | **144** | XML in user `$env:TEMP`; stub must fail missing `/XML` |
| **C18** | **144** | Real Setup leg RED on base |
| **C19** | **144** | No `CHECKPOINT_SCHTASKS_*` in stdout or `/LOG=` |
| **C20** | varies | **144** when INI write blocked after start throw |
| **C21** | **144** | No `CHECKPOINT_REGISTER_PROBE` for blocked `{app}\tools\tmp` |
| **C22** | **144** | No probe for blocked `%TEMP%` |
| **C23** | **144** | No `freeBytes=` on disk-full probe branch |

**Mutant RED:** **M-2**+C5; **M-14**+C8.

---

## r6 mapping

| Item | Tasks |
| --- | --- |
| **BL-R5-1** | **M-31** `Start-Process -Credential` in **C17**/**C18** |
| r5 follow-ups 1–7 | Stub missing XML; **C18** real Setup; **C19** `/LOG=`; **FR-017** ACL/reparse; UNPROVEN OTS; **M-30** fail path; **F-*** open |
| Ben diagnostic | **FR-012**/**FR-018**; **C21**–**C23** |
| Persian copy | **FR-007** locked string only |
