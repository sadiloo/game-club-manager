# /speckit.analyze — Guard restart tamper seam (`specs/045-guard-restart-tamper-seam`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, `follow-ups.md`, criteria sha256 `67cb2220c11453d8629810b8b4ad4ac549e7731ab4ecbd8d95719a05c3f3b697`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications; **OC-1..OC-6** verbatim; **OC-2 = A** from AC-1)  
**Base:** `ce9e46f6f63f338188e2023117d8f8f323252737`  
**Verdict:** **PASS** — Stage 2 complete; Stage 3 **IMPLEMENT** under **ADJ-1..ADJ-5**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks are consistent with criteria **AC-1..AC-9**, locked **OC-1..OC-6**, and the DEV-28 primary artifact finding (PowerShell exit 1 at tamper `:192`). Classification (**`t1566` lean**, **`0 src/**`**) is respected: Stage 3 fence matches the brief allow-list (Guard Windows integration test + new Guard helpers + this specs dir), with **0** Lane 1 / PR #135 overlap, **0** UI copy, **0** workflow/script edits. AC-1 hard-stop checks passed (failure in `:186-193`; no Guard product defect). **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open business ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Exact new helper file name left to Stage 3 | **Resolved** — `FirewallReconcileCompetingBarrier` + `GuardInternetPowerShellChildren` (**OC-4**) |
| A2 | LOW | Exact competing firewall mutation that forces exit ≠ 0 left to implement | **Resolved (ADJ-2)** — Block + Off-group remove/re-add; engaged after verify; 3× RED on Windows |
| A3 | LOW | PDB attributes MoveNext to line 193 while source places `Run` at `:192` | **Accepted** — exception text locks **OC-2 = A**; Sanity assert never reached; documented in spec/plan |
| A4 | — | ADJ-1 root cause + ADJ-3 GREEN child-PS wait | **Recorded / implemented** in spec/plan/test |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 diagnose DEV-28 first | Clarifications + Preflight | AC-1 table | T004 |
| AC-2 deterministic RED | US1 + FR-002/003 | Phase A | T1.1–T1.3 |
| AC-3 behavioural RED (real firewall) | US1 + FR-003 | Phase A | T1.3 |
| AC-4 GREEN event sync / no weaken | US2 + FR-004 | Phase B | T2.1–T2.2 |
| AC-5 intent preserved | US2 + FR-005 | Phase B | T2.3 |
| AC-6 no product change | US3 + FR-006 | Structure | T3.2 |
| AC-7 siblings / cleanup | Edge + FR-006 | Phase B/C | T2.4, T3.1 |
| AC-8 CI proof | Gate + FR-007 | Phase C | T3.4 |
| AC-9 scope fence | Scope + FR-008 | Structure | T001, T3.3, T3.5 |
| OC-1 = A test-only | Clarifications | Clarifications applied | T002, T3.2 |
| OC-2 = A exit ≠ 0 | Clarifications + AC-1 | AC-1 + Summary | T004, T1.3 |
| OC-3 = A handshake | Clarifications | Structure + Phase A | T1.1–T1.2 |
| OC-4 = A no r2 reuse | Clarifications | Forbidden | T1.1 note, fence |
| OC-5 = 3 RED | Clarifications | Phase A | T1.3 |
| OC-6 = A leave delays | Clarifications + follow-ups | Clarifications applied | T2.5, T4.2 |
| Clarify = 0 | Clarifications | Clarifications applied | T002 |
| STOP before implement / NO PR | Status | Summary | Status + Phase 0 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| OC-1..OC-6 verbatim | Clarifications | Clarifications applied table | Phases 1–3 |
| OC-2 resolved A from AC-1 | Verbatim exception + watchdog | AC-1 primary evidence | T004 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Zero UI copy/design | Classification | Constraints | Fence note |
| Lean `t1566` / `0 src/**` | Classification | Summary + Complexity | T3.2 |
| AC-1 hard stops cleared | Clarifications | Risks | T004 |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| `src/**` under lean | **Blocked** — OC-1 = A; T3.2 STOP if violated |
| `.github/workflows/**` / `scripts/**` / `.cursor/rules/**` | **Forbidden** in fence |
| `specs/044-scratch-ci-hardening/**` / PR #135 overlap | **Forbidden** — 0 shared paths |
| Other test projects | **Forbidden** |
| Revive r2 gate / tolerateNonZeroExit | **Forbidden** — OC-4 |
| Expand into `:182`/`:250` | **Forbidden** — OC-6 / follow-ups.md |
| Commit `/tmp/dev28-artifact` | **Forbidden** — T3.5 |

## Consistency checks

| Check | Result |
|-------|--------|
| OC-1..OC-6 text | Yes (verbatim in spec; applied in plan/tasks) |
| File fence allow-list | Yes (identical across spec/plan/tasks) |
| AC-1 exception text identical in spec + plan | Yes |
| OC-2 = A everywhere (not left as C) | Yes |
| follow-ups covers OC-6 only as leave | Yes |
| No implement approval language | Yes — explicit STOP; T000 unchecked |
| No APPROVED implement marker | Yes |

## Analyze verdict

**PASS.** Ready for Stage 3 only after explicit implement approval. Do **not** write `APPROVED: implement 045-guard-restart-tamper-seam` in this Stage 2 push.
