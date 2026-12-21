# /speckit.analyze — S51-08 opening-debt test follow-ups (`specs/035-s51-08-opening-debt-test-followups`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `4fdbcdc069999cc55ca68de9fc1b9a25e5d83428dc2061cd25f90f51d7cc5205`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications)  
**Base:** `dd02ccb8c32ade5fe7b4eb8d01f54c99ccae4c02`  
**Verdict:** **PASS** — ready for implement approval only (no test/product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-7** and mutant intents **Q-01, Q-02, R-01, R-02** map cleanly to FRs, design sections, and task IDs. Classification (**TEST-ONLY (`t1566`)** — product already correct; strengthen tests only) is respected: Stage 3 fence is exactly the two named Server.Tests files + this specs dir, with **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**, **`0 tests/GameClub.Kiosk.Core.Tests/**`**, **`0 specs/034-*/**`, **0** Lane 1 PR #125 overlap. Plan cites **real** symbols and lines verified at `dd02ccb8` (`OpeningBalanceMath.cs:85` Q-01 site; math tests `:121-131` missing zero-debt real cases; reporting `:79` ValueKind tautology; monthly-days shape from `IncomeMonthDayTable`). RED-A / RED-B and forbidden tactics are explicit across all three docs. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | AC-3 allows Fact **or** Theory for AC-1/AC-2 | **Accepted** — criteria explicit; plan/tasks allow either smallest additive shape |
| A2 | LOW | Exact set of “every amount field” beyond the minimum three for AC-4/AC-5 | **Accepted** — criteria minimum named; asserting additional `IncomeMonthDayTable` amount fields is strictly stronger (AC-6) |
| A3 | LOW | jDay row lookup helper style not prescribed | **Accepted** — inline in allow-listed file only; mirror ApiTests read-only |
| A4 | LOW | RED-B / R-01 scratch may need CI or review-cluster DB | **Accepted** — criteria §5/§7; tasks forbid `:55432` / in-lane Postgres |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 ResolveMoneyPlan(50_000,null,0) | US1 + FR-001 | §1 | T2.1, T2.4, T2.5, V1 |
| AC-2 ResolveMoneyPlan(-40_000,null,0) | US1 + FR-002 | §1 | T2.2, T2.4, T2.5, V1 |
| AC-3 pure calls / literals / no alter existing | US1 + FR-003 | §1 | T2.3 |
| AC-4 pre-top-up monthly-days zeros | US2 + FR-004 | §2 | T3.1, T3.2, T3.6, V3 |
| AC-5 post-close 25_000; replace tautology | US2 + FR-005 | §2 | T3.4, T3.7, V4 |
| AC-6 keep existing asserts | US2 + FR-006 | §2 | T3.3, T3.5, C2 |
| AC-7 math local + 5/5 CI both classes | US3 + FR-007 | §5 | T4.1, T4.2 |
| Q-01 | Locked mutants + FR-008 | §3 RED-A + §4 | T1.*, T2.4–T2.5, V1 |
| Q-02 | Locked mutants + FR-008 | §4 | T2.6, V2 |
| R-01 | Locked mutants + FR-008 | §3 RED-B + §4 | T3.6, V3 |
| R-02 | Locked mutants + FR-008 | §4 | T3.7, V4 |
| Fence 0 src / Lane 1 / forbidden tactics | Scope + FR-009 | Structure + Risks | T001, T003, C1, C2 |
| Clarify = 0 | Clarifications | Clarifications applied | T002 |
| STOP-AND-ESCALATE if product disagrees | Non-weakening + US3 | §6 | T2.7, T3.8 |
| t1566 TEST-ONLY | Classification + Gate | Summary + Gate | T5.1, Phase 1–2 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| PO decisions = 0 (criteria §1) | Clarifications rationale | Summary | T000 gate only |
| Classification TEST-ONLY | Goal + Scope | Summary | T5.1 |
| Escalate if new assert fails on product | Edge / Non-weakening | Risks | T2.7, T3.8 |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| `src/**` committed under TEST-ONLY | **Forbidden** — escalate only; no lane patch |
| `tests/GameClub.Kiosk.Core.Tests/**` / `specs/034-*` / Lane 1 PR #125 | **Forbidden** — overlap 0 |
| `installer/**` / `scripts/**` / `.github/**` | **Forbidden** |
| Other S51_08 test files / shared helpers | **Forbidden** |
| Skip / Delay / retries / timeout bumps / weaken asserts | **Forbidden** |
| New ValueKind tautology / conditional asserts | **Forbidden** |
| Committed scratch mutants | **Forbidden** |
| Implementing test/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = missing zero-debt real unit cases + monthly-days tautology | Yes |
| Q-01 site `OpeningBalanceMath.cs:85` (`debt > 0`) | Yes |
| Existing math `(50_000,null,null)` / `(-40_000,null,null)` at `:121-131` | Yes |
| Reporting tautology `:79`; openings WorkingDayYear null `:86-91` | Yes |
| Scenario: openings → (AC-4) → top-up 25_000 → close → (AC-5) | Yes |
| AC-1..AC-7 + Q-01/Q-02/R-01/R-02 mapped to tasks | Yes |
| t1566 + RED-A/RED-B + exact-SHA CI | Yes |
| Expected Stage 3 diff = two test files + specs only | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **34** (T000–T003, T1.1–T1.3, T2.1–T2.7, T3.1–T3.8, T4.1–T4.2, V1–V4, C1–C3, T5.1–T5.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 zero-debt +50_000 | Yes — T2.1 / T2.4 / T2.5 |
| AC-2 zero-debt -40_000 | Yes — T2.2 / T2.4 / T2.5 |
| AC-3 pure / literals / existing intact | Yes — T2.3 |
| AC-4 pre-top-up monthly-days zeros | Yes — T3.1 / T3.2 |
| AC-5 post-close 25_000; no tautology | Yes — T3.4 |
| AC-6 existing asserts kept | Yes — T3.3 / T3.5 / C2 |
| AC-7 math local + 5/5 CI both classes | Yes — T4.1 / T4.2 |
| RED-A Q-01 survivor then kill | Yes — T1.* / T2.4–T2.5 |
| RED-B reporting then kill | Yes — T3.6 |
| Q-02 / R-01 / R-02 kills | Yes — T2.6 / T3.6 / T3.7 / V* |
| Fence clean | Yes — C1 |
| Escalate path | Yes — T2.7 / T3.8 |

## Cross-check vs criteria.md (verbatim AC / fence)

| criteria.md item | Spec Kit coverage |
|------------------|-------------------|
| §2 Fence two tests + specs/035 | Spec Scope + Plan Structure + Tasks Rule + C1 |
| §3 AC-1..AC-7 | Spec FRs + Plan design + Tasks phases 2–4 |
| §4 Non-weakening / forbidden | Spec Non-goals + Plan Risks + Tasks Rule / C2 |
| §5 RED-A / RED-B | Spec FR-008 + Plan §3 + Tasks Phase 1 / T3.6 |
| §6 Mutant intents Q-01/Q-02/R-01/R-02 | Spec Locked mutants + Plan §4 + Tasks V1–V4 |
| §7 Done list | Spec Success criteria + Tasks Phase 4–5 |
| Issue #99 / PR #98 evidence | Spec Input + Preflight ground truth |

## Final verdict

**PASS** — Stage 1 artifacts are complete, consistent, and fence-clean. Clarify count = **0**. No `clarify-questions.md`. Do **not** implement until explicit implement approval. Do **not** open a PR from this Stage 1 push.
)
