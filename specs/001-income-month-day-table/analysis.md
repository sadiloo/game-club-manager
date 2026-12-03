# Spec Kit Analyze: income-month-day-table (P6)

**Command**: `/speckit.analyze` (read-only; no CLI in repo — manual analyze per KERNEL-SK P6)  
**Artifacts**: `spec.md` `0d6ba7d2…484c` (135 lines) · `plan.md` `a352555d…845ea` (243 lines) · `tasks.md` (this commit)  
**Date**: 2026-12-03

## Executive summary

The specification, plan, and tasks are aligned on **54** new tests, target **746** Server tests, and DDD boundaries. **No CRITICAL** coverage gaps. **One HIGH** cross-artifact inconsistency on AC-9 (spec text vs plan binding). Several **MEDIUM/LOW** documentation/process items are **justified** without artifact changes at gate 3.

---

## Findings

### CRITICAL

| ID | Finding | Location | Status |
|----|---------|----------|--------|
| — | *(none)* | — | — |

### HIGH

| ID | Finding | Location | Recommendation |
|----|---------|----------|----------------|
| **H1** | **AC-9 acceptance wording conflict**: `spec.md` AC-9 row still describes trial merge with PR51 staging and «no `app.js` conflict» as part of acceptance criteria, while `plan.md` (binding gate 2) marks AC-9 **informational only** and forbids spending work on PR51 conflicts. Tasks **T081** follow plan. | `spec.md:99` vs `plan.md:139`, `tasks.md` T081 | Coordinator choice: amend **spec.md** AC-9 row at next spec edit, or add spec erratum. **Not fixed** at gate 3 (spec unchanged per gate instruction). |

### MEDIUM

| ID | Finding | Location | Disposition |
|----|---------|----------|-------------|
| **M1** | Spec Kit template expects `research.md`, `data-model.md`, `contracts/` under feature dir; plan inlines research in `plan.md` Phase 0. | `plan.md` | **Justified**: tier-M topic; research complete in plan; no ambiguity. |
| **M2** | **AC-M** (mutants m1–m12) has no dedicated task beyond test inventory and **T080** full suite. | `tasks.md` | **Justified**: brief maps each mutant to named tests in plan; killing tests are the listed RED methods; T080 confirms 746/746. |
| **M3** | FR-001 requires role check via existing `MonthlyIncomeAsync` / `EnsureReportRole` path; tasks split **T051** (domain) and **T052** (HTTP) without an explicit sub-bullet for «call monthly for role only». | `tasks.md` T051–T052 | **Justified**: T052 description names «invoke services» and plan Architecture §HTTP; implementer must follow brief R1 — add checklist in T052 during implementation if needed. |

### LOW

| ID | Finding | Location | Disposition |
|----|---------|----------|-------------|
| **L1** | `tasks.md` lists **GREEN** tasks before implement token exists. | `tasks.md` Notes | **Justified**: KERNEL workflow; GREEN executes only after `APPROVED: implement …`. |
| **L2** | `red-green-log.md` lives under feature dir; handoff prompt also references handoff store path. | `tasks.md` T001 | **Justified**: log copied or referenced in handoff bundle at squash. |

---

## Requirements coverage table

| Requirement / AC | Task IDs | Tests (plan names) | Covered |
|----------------|----------|-------------------|---------|
| **FR-001** R1 route + roles | T052, T040–T043 | T6 | Yes |
| **FR-002** R2 response shape | T020, T051, T030–T046 | T1–T8 | Yes |
| **FR-003** R3 month length / zero-fill | T010–T017, T020, T030–T033 | T1, T3 | Yes |
| **FR-004** R4 working day + totals | T020, T051, T031, T036–T039, T044–T045 | T2, T5b, T5c, T7 | Yes |
| **FR-005** R5 pending rules | T050, T035 | T5 | Yes |
| **FR-006** R6 invalid month | T043, T052 | T6 | Yes |
| **FR-007** R7 UI table | T060–T063 | T9 | Yes |
| **FR-008** R8 docs | T070 | — | Yes |
| **AC-1** | T040–T043 | T6 | Yes |
| **AC-2** | T030 | T1 | Yes |
| **AC-3** | T032–T033 | T3 | Yes |
| **AC-4** | T034 | T4 | Yes |
| **AC-5** | T031, T035 | T2, T5 | Yes |
| **AC-6** | T044–T045 | T7 | Yes |
| **AC-7** | T060–T063 | T9 | Yes |
| **AC-8** allow-list diffstat | T082 | — | Yes |
| **AC-9** merge-tree | T081 | — | Yes (informational) |
| **AC-10** docs commit | T070 | — | Yes |
| **AC-11** picked working day | T036–T037 | T5b | Yes |
| **AC-12** duplicate close | T038–T039 | T5c | Yes |
| **AC-M** mutants | T010–T046, T060 | m1–m12 mapping in plan | Yes |

---

## Test inventory vs tasks

| Plan file | Cases | Task IDs listing every method |
|-----------|-------|-------------------------------|
| `IncomeMonthDayTableProjectionTests` | 18 | T010–T017 |
| `IncomeMonthDayTableApiTests` | 35 | T030–T046 |
| `IncomeMonthDayTableUiSelftestTests` | 1 | T060 |
| **Total N** | **54** | Matches plan delta and **T080** target **746** |

---

## Constitution / rules

- `.specify/memory/constitution.md`: placeholder — no violation.
- Rule **2b** (DDD): T020/T050/T051 domain; T052 HTTP-only — **aligned**.
- Forbidden paths: no tasks touch billing/`OperatorReportingService`/forbidden list — **aligned**.

---

## Severity counts

| Severity | Count |
|----------|------:|
| CRITICAL | 0 |
| HIGH | 1 |
| MEDIUM | 3 |
| LOW | 2 |

**P6 gate**: **PASS** (zero CRITICAL; HIGH reported for coordinator, not auto-fixed).

---

## MEDIUM / LOW resolution summary

| ID | Resolution |
|----|------------|
| M1 | Justified — inline research |
| M2 | Justified — mutant ↔ test mapping in plan |
| M3 | Justified — R1 detail in brief + T052 scope |
| L1 | Justified — token-gated GREEN |
| L2 | Justified — handoff copy at squash |