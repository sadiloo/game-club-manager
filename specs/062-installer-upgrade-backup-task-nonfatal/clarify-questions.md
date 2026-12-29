# /speckit.clarify — 062-installer-upgrade-backup-task-nonfatal (plan r6)

**Feature dir**: `specs/062-installer-upgrade-backup-task-nonfatal`  
**Spec**: `spec.md` § Clarifications — **T4** locked by بن (2026-12-28); **T1** / **T2** pending owner confirmation (not blocking plan).  
**Round**: plan r6 (`REPORT-r5.md` NO-GO → **BL-R5-1** fixed). Split-TEMP/OTS **UNPROVEN**; disk-full **confirmed**; profile-ACL diagnostic in `spec.md`.

**0 open clarify questions**. **Third implementation lane** (if any): pending owner with **T1**, **T2**, Persian copy, and **APPROVED: implement**. **STOP before implement**.

---

## BUSINESS

### Locked (بن)

| ID | Ruling |
| --- | --- |
| **T4** | Re-registration **only** on the next **installer** run (or manual elevated `Register-CheckpointDailyBackup.ps1`). **No** server-start hook. When upgrade registration fails after retries, `upgrade.log` MUST include an explicit operator-facing warning that the daily backup task was not registered and Setup must be run again. |

### Pending owner confirmation (plan r5 uses as recorded; implement gate may wait)

| ID | Provisional ruling |
| --- | --- |
| **T1** | Fresh `backup` phase: registration failure remains **fatal** (exit **exactly 139**), including when `server.json` already exists during that phase (**C5** / **M-12**). |
| **T2** | Upgrade `upgrade-start`: registration failure after retries is **non-fatal** (exit **0**); `Start-Service CheckpointServer` still runs; must not `/Delete` a working task (**FR-001** / **M-3′**). |

### Operator visibility (technical minimum locked; UI copy pending)

| ID | Ruling |
| --- | --- |
| **T3** | No new Inno dialogs. `backup-task-missing.flag` + `upgrade.log`. INI not relied on for persistence. |

---

## PERSIAN UI COPY

| Item | Status |
| --- | --- |
| `backup-task-missing.flag` body | **Pending owner approval** |
| `upgrade.log` operator warning (upgrade register fail) | **Locked** — `بکاپ روزانه ثبت نشد؛ نصاب را دوباره اجرا کنید` (**FR-007**); no other new Persian |
| `PackageRemoval*` / existing flags | Untouched |

---

## TECHNICAL

**Plan r6** closes **BL-R5-1**, re-grounds OTS hypothesis, expands **FR-012** / **FR-017** / **FR-018**, adds **C21**–**C23**; **C1**–**C20** / **M-1**–**M-32** rows unchanged except listed r5→r6 edits.

---

## Stop condition

**0 open clarify questions.** Plan r6 updates `spec.md` / `plan.md` / `tasks.md`. **STOP before implement.**
