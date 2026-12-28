# /speckit.clarify — 062-installer-upgrade-backup-task-nonfatal

**Feature dir**: `specs/062-installer-upgrade-backup-task-nonfatal`  
**Spec**: `spec.md` § Clarifications — develop-owned **T1**..**T4** (no owner round required).  
**Round**: clarify complete without owner questions.  
**Lock**: 2026-12-28 per Stage 1 brief (`plan-brief.md`).

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks`. **STOP before implement.**

---

## BUSINESS

None open. The Stage 1 brief already locks **upgrade `upgrade-start` must not fail** when `CheckpointDailyBackup` registration fails after bounded retries.

Develop-owned rulings recorded in `spec.md` (not owner ballot):

| ID | Ruling |
| --- | --- |
| **T1** | **Fresh install** `backup` phase: registration failure remains **fatal** (exit **139**). An uninstaller-grade install without a daily-backup task is not “installed”; the operator reruns Setup after fixing `schtasks`/permissions. |
| **T2** | **Upgrade** `upgrade-start`: registration failure after retries is **non-fatal** (process exit **0**). `Start-Service CheckpointServer` still runs. |
| **T3** | **Operator installer UI**: no new dialogs or Persian strings. Success/failure UX stays exit-code driven. Support reads `upgrade.log` and `checkpoint-setup-failure.ini` (warning severity). |
| **T4** | **Re-registration** when upgrade warned: next successful **installer** pass that runs `Register-CheckpointDailyBackup.ps1` (`backup` on fresh install, `upgrade-start` on upgrade, or `install-all`). No server-start hook (none exists on `main` `8817b74f`). Operators may also run `{tools}\Register-CheckpointDailyBackup.ps1` elevated (documented in `installer/README.md` only if Stage 3 adds one English line). |

---

## PERSIAN UI COPY

None. No new user-visible Persian. `PackageRemoval*` and existing `backup-secondary-missing.flag` copy untouched.

---

## TECHNICAL

All open technical choices are locked in `plan.md` (**T5**..**T9**): retry count, log format, warning INI keys, stub env vars, test file name.

---

## Stop condition

**0 open clarify questions.** Stage 1 `plan` / `tasks` follow. **STOP before implement.**
