# Tasks: 062 installer upgrade backup-task nonfatal

**Branch**: `cursor/installer-upgrade-backup-task-nonfatal` | **Plan r3** | **STOP before implement** | **No `APPROVED: implement`**

**T1** / **T2** / Persian copy: pending owner.

---

## Phase 1 — RED

- [ ] T010 Harness + `ci-installer.ps1` `$staticTests` entry + proof line
- [ ] T011 **C1**–**C15** per `plan.md` (no product test env vars except `CHECKPOINT_INTERNAL_TEST_HOOKS` where specified)
- [ ] T012 **M-26**: invoke `Register-CheckpointDailyBackup.ps1` directly (keep `Ps51ShortTempPath` default-fail check)

**Checkpoint:** C1,C2,C3,C11,C12,C13,C14,C15 RED on base; C4,C5,C6,C8 GREEN on base.

---

## Phase 2 — GREEN

- [ ] T030 Helper + **FR-014** + **FR-012** preflight safe + **FR-013**
- [ ] T031 Warning + flag (**FR-007**)
- [ ] T032 Register wrapper + **FR-009**
- [ ] T033 `server-postinstall.ps1` phase modes + **FR-015** downtime line on upgrade
- [ ] T034 C1–C15 GREEN on Windows CI

---

## Phase 3

- [ ] T040 Mutants M-1..M-26 local revert
- [ ] T041–T043 newlines + `windows-2022 installer` + allow-list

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
| **C7** | **144** pass today; **144** required after GREEN when start throws |
| **C8** | **pass** (GREEN) | Success if register succeeds; base upgrade-start often **144** before asserts — run with stub `off` in harness for GREEN baseline; RED via **M-14** only |
| **C9** | N/A until GREEN | |
| **C10** | **144** base | After GREEN → **139** |
| **C11** | **144** | No preflight line |
| **C12** | **144** | TEMP throw uncaught |
| **C13** | **144** | Uncaught preflight measure error |
| **C14** | **144** | Log write throw → trap |
| **C15** | **139** or generic | Register log throw may distort exit; must fix to **139** |

**Mutant RED:** **M-2**+C5; **M-14**+C8.

---

## r3 mapping

| Item | Tasks |
| --- | --- |
| BL-R2-1 | T030, T031, T033, C14, C15, M-23, M-24 |
| BL-R2-2 | T030, C13, M-25 |
| Weak C11/C12 hooks | T011 (TEMP path in child only) |
| Weak C8 RED | RED log + M-14 |
| M-26 | T012 |
