# /speckit.clarify — 062-installer-upgrade-backup-task-nonfatal (plan r4)

**Feature dir**: `specs/062-installer-upgrade-backup-task-nonfatal`  
**Spec**: `spec.md` § Clarifications — **T4** locked by بن (2026-12-28); **T1** / **T2** pending owner confirmation (not blocking plan).  
**Round**: plan r4 (`REPORT-r3.md`). Disk-full **confirmed**: **C:** **~1.96 GB free (~2%)**. See `spec.md` Background / evidence.

**0 open clarify questions**. **STOP before implement**. **No `APPROVED: implement` token.**

---

## BUSINESS

### Locked (بن)

| ID | Ruling |
| --- | --- |
| **T4** | Re-registration **only** on the next **installer** run (or manual elevated `Register-CheckpointDailyBackup.ps1`). **No** server-start hook. When upgrade registration fails after retries, `upgrade.log` MUST include an explicit operator-facing warning that the daily backup task was not registered and Setup must be run again. |

### Pending owner confirmation (plan r4 uses as recorded; implement gate may wait)

| ID | Provisional ruling |
| --- | --- |
| **T1** | Fresh `backup` phase: registration failure remains **fatal** (**exactly 139**). |
| **T2** | Upgrade `upgrade-start`: registration failure after retries is **non-fatal** (exit **0**); `Start-Service CheckpointServer` still runs. |

### Operator visibility (technical minimum locked; UI copy pending)

| ID | Ruling |
| --- | --- |
| **T3** | No new Inno dialogs. `backup-task-missing.flag` + `upgrade.log` (English until Persian approved). INI not relied on for persistence. |

---

## PERSIAN UI COPY

| Item | Status |
| --- | --- |
| `backup-task-missing.flag` body | **Pending owner approval** |
| `upgrade.log` operator warning line | **Pending owner approval** |
| `PackageRemoval*` / existing flags | Untouched |

---

## TECHNICAL

**BL-R2-2** closed. **BL-R3-1** / **BL-R3-2** in `plan.md` r4. Develop-owned: **FR-014**–**FR-016**, full **C1**–**C16** / **M-1**–**M-28** tables.

---

## Stop condition

**0 open clarify questions.** Plan r4 updates `spec.md` / `plan.md` / `tasks.md`. **STOP before implement.**
