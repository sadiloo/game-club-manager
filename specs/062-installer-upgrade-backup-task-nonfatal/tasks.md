# Tasks: 062 installer upgrade backup-task nonfatal

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Plan r5** | **STOP before implement** | **No `APPROVED: implement`**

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
- [ ] T011 **C1**–**C20** per `plan.md` (**C16**: `backup-settings.json` absent at start)
- [ ] T012 **M-26** direct `Register-CheckpointDailyBackup.ps1`; **C18** acceptance leg + ledger
- [ ] T015 RED log filled below

**Checkpoint:** r4 RED cases; **C17**/**C18** RED on base before **FR-017**.

---

## Phase 2 — GREEN

- [ ] T030 Helper + **FR-012**–**FR-018** + **FR-017** `{app}\tools\tmp` + **W1**–**W9**
- [ ] T031 Warning + flag; ignore failed flag delete on success
- [ ] T032 Register wrapper + C13 hook in stripped region only
- [ ] T033 `server-postinstall.ps1` + **C20** failure-record best-effort **144**
- [ ] T034 **C1**–**C20** GREEN; **C18** on acceptance job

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
| **C17** | **144** | XML in user `$env:TEMP` / unreadable elevated TEMP |
| **C18** | **144** | Same at acceptance depth |
| **C19** | **144** | No `CHECKPOINT_SCHTASKS_*` on stdout |
| **C20** | varies | **144** when INI write blocked after start throw |

**Mutant RED:** **M-2**+C5; **M-14**+C8.

---

## r5 mapping

| Item | Tasks |
| --- | --- |
| **N1** | T030 **FR-017**, TEMP inventory |
| **N2** | **C17**, **C18** |
| **N3** | **FR-018**, **C19** |
| r4 follow-ups 1–5 | C16 sidecar absent; flag delete; **C20**; clarify T1/T2; **M-26** killer text |
| **F-6** / **F-7** | open in `plan.md` |
