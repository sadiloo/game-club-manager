# /speckit.clarify — 062-installer-upgrade-backup-task-nonfatal (plan r3)

**Feature dir**: `specs/062-installer-upgrade-backup-task-nonfatal`  
**Spec**: `spec.md` § Clarifications — **T4** locked by بن (2026-12-28); **T1** / **T2** pending owner confirmation (not blocking plan r2).  
**Round**: plan r3. Disk-full **confirmed**: **C:** **~1.96 GB free (~2%)** (owner, 2026-12-28). See `spec.md` Background / evidence.

**0 open clarify questions** (no new owner ballot items). Stage 1 continues; **STOP before implement**. **No `APPROVED: implement` token.**

---

## BUSINESS

### Locked (بن)

| ID | Ruling |
| --- | --- |
| **T4** | Re-registration **only** on the next **installer** run (or manual elevated `Register-CheckpointDailyBackup.ps1`). **No** server-start hook. When upgrade registration fails after retries, `upgrade.log` MUST include an explicit operator-facing warning that the daily backup task was not registered and Setup must be run again. |

### Pending owner confirmation (plan r2 uses as recorded; implement gate may wait)

| ID | Provisional ruling |
| --- | --- |
| **T1** | Fresh `backup` phase: registration failure remains **fatal** (exit **139**), including when `server.json` already exists during that phase. |
| **T2** | Upgrade `upgrade-start`: registration failure after retries is **non-fatal** (process exit **0**); `Start-Service CheckpointServer` still runs; must not delete an existing working task (see **FR-001**). |

### Operator visibility (technical minimum locked; UI copy pending)

| ID | Ruling |
| --- | --- |
| **T3** | No new Inno wizard dialogs in Stage 3. Persistent `logs\backup-task-missing.flag` (English body until Persian approved) plus `upgrade.log` warning line (English now; **Persian slot** marked in `plan.md`). `checkpoint-setup-failure.ini` may still carry `severity=warning` + `installerExitCode=0` but is **not** relied on for persistence (`InitializeSetup` clears it every run). |

---

## PERSIAN UI COPY

| Item | Status |
| --- | --- |
| `backup-task-missing.flag` body | **Pending owner approval** — Stage 3 ships English only; do not invent Persian. |
| `upgrade.log` operator warning line | **Pending owner approval** for Persian equivalent; English line locked in `plan.md` §Architecture 2. |
| `PackageRemoval*` / existing flags | Untouched. |

---

## TECHNICAL

Develop-owned constants in `plan.md` (safe writes **FR-014**/**FR-015**, preflight **FR-012**, CI gate, PS 5.1, timeouts in **F-2** follow-up).

**Plan r3 (technical):** **BL-R2-1** safe diagnostic writes on full disk; **BL-R2-2** preflight never throws. Legacy **C:** logs dir noted in `REPORT-r2.md`.

---

## Stop condition

**0 open clarify questions.** Plan r2 updates `spec.md` / `plan.md` / `tasks.md`. **STOP before implement.**
