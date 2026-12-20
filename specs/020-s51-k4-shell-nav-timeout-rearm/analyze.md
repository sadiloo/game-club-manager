# /speckit.analyze — S51-K4 (`specs/020-s51-k4-shell-nav-timeout-rearm`)

**Date:** 2026-12-20  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `b24964da336eb381ebc4a31d56b14a23fbc0747880081777c401560a2a288e81`, Stage 1 brief sha256 `64a591869fead147bd7fd6c7dd6a451791f93f912340127283fab6defdad0605`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `a4fd2815b0fa832a6c7e275f7170af50dbcb5dc0`  
**Verdict:** **PASS** — ready for review mutant-lock + implement gate only (no product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **G1..G3**, **AC-1..AC-11**, and **MI-1..MI-9** are fully mapped to FRs, design sections, and RED/GREEN tasks. Architecture places decisions in a linked pure `Shell/*.cs` coordinator with injectable monotonic clock + fake scheduler, matching criteria §4. File fence is Shell + Shell.Tests only. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, business ambiguity left open, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Production monotonic adapter may be Stopwatch **or** TickCount64 | **Accepted** — plan allows either; both satisfy AC-8; Stage 3 picks one |
| A2 | LOW | Exact coordinator type name not mandated by criteria | **Accepted** — plan uses `LoopbackPanelNavTimeoutCoordinator`; rename OK if symbols stay linked under `Shell/*.cs` |
| A3 | LOW | Mutant candidates not yet review-locked | **Expected** — Stage 3 waits for review + implement approval |
| A4 | LOW | Criteria header notes no backlog text for name "S51-K4" | **Accepted** — non-business parent scope check; clarify correctly recorded 0 business questions |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| G1 lost deadline after sibling complete | Gap + US1 + FR-002 | §4 OnTrackedLoopbackCompleted / §5 math | T1.1–T1.4, P2.8 |
| G2 wall-clock deadline | Gap + US2 + FR-008 | §1 IMonotonicClock / §2 registry | T1.7–T1.9, P2.1–P2.3, P2.10 |
| G3 consumed vs survivors | Gap + US3 + FR-005 | §6 per-nav consumed | T1.5–T1.6, P2.5 |
| AC-1 Arm | FR-001 | §4 starting + §7 arm row | T1.13, P2.7 |
| AC-2 Re-arm after completion | FR-002 / US1 | §4–§5 | T1.1–T1.4, P2.8 |
| AC-3 Early-tick re-arm | FR-003 | §3 timer keep | T1.15, P2.3 |
| AC-4 Exactly-once per id | FR-004 | §4 TryConfirmDue | T1.4–T1.6 |
| AC-5 Consumed vs survivors | FR-005 | §6 | T1.5, P2.5 |
| AC-6 Orphan / late completion | FR-006 | §4 OnOrphanCompletion | T1.10, P2.9 |
| AC-7 Rapid re-navigation / defer | FR-007 | §7 defer row | T1.14, P2.10 |
| AC-8 Monotonic time | FR-008 | §1–§2 | T1.7–T1.9, P2.1–P2.3, P2.10 |
| AC-9 Steady state | FR-009 | §7 steady row | T1.12, P2.11 |
| AC-10 Close/dispose | FR-010 | §4 MarkClosed | T1.11, P2.9 |
| AC-11 No regression | FR-011 | §7 existing suites | T1.15–T1.16, P2.13 |
| MI-1 | FR-013 | §8 table | T1.1, V1 |
| MI-2 | FR-013 | §8 | T1.1–T1.2, V1 |
| MI-3 | FR-013 | §8 | T1.7–T1.9, V1 |
| MI-4 | FR-013 | §8 | T1.13, V1 |
| MI-5 | FR-013 | §8 | T1.6, V1 |
| MI-6 | FR-013 | §8 | T1.5, V1 |
| MI-7 | FR-013 | §8 | T1.10, V1 |
| MI-8 | FR-013 | §8 | T1.11, V1 |
| MI-9 | FR-013 | §8 | T1.15, V1 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| Keep 10 s / offline / backoff / orphan ignore | Goal + Assumptions | Summary | (implicit — no retune tasks) |
| No clarify-questions.md | Explicit | Explicit | N/A |

## Scope creep check

| Risk | Status |
|------|--------|
| `tests/GameClub.Shell.Windows.IntegrationTests/**` | Forbidden |
| Billing / Server / Kiosk / Guard | Forbidden |
| `.github/**` / installer / `package*.json` | Forbidden |
| PR #110 (S51-12 + S51-15) files | Forbidden |
| Retuning deadline / offline HTML / backoff | Out of scope |
| Implementing product code in Stage 1 | **None** — specs only |
| Push / PR this stage | **Forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Coordinator under `src/GameClub.Shell/Shell/*.cs` | Yes |
| MainWindow delegates only | Yes |
| Injectable monotonic clock + fake scheduler | Yes |
| Survivor re-arm = oldest remaining, 1 ms floor | Yes |
| Per-nav consumed (not global swallow) | Yes |
| `_closed` guards arm/tick/re-arm/confirm | Yes |
| Zero wall-clock deadline arithmetic | Yes |
| Zero sleeps / zero regex proofs | Yes |
| Existing timer/registry/expiry/in-flight asserts add-only | Yes |
| MI-1..MI-9 → review-locked then V1 | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **34** (T000–T002, T1.1–T1.16, P2.1–P2.15, V1–V3, T3.1–T3.3) |

## Required proof checklist (criteria §4)

| Proof | Planned? |
|-------|----------|
| Two pending → complete one → re-arm remaining → confirm at 10 s survivor age | Yes — T1.1/T1.4 |
| Clock-jump ±1 h, ±10 s no effect | Yes — T1.7/T1.8 |
| Double-tick exactly once | Yes — T1.6 |
| Orphan after timeout | Yes — T1.10 |
| Close then completion/tick no-op | Yes — T1.11 |
| Server-down bounded offline over N cycles | Yes — T1.12 |
| Existing 9.985 s case | Yes — T1.15 |
| Every MI-x concrete locked mutant RED→GREEN | Yes — §8 + V1 (post-review) |
| Windows CI on PR head (later) | Yes — SC-007 / T3.3 |

## Spec Kit stage gate

| Step | Status |
|------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open business questions**; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **STOPPED** — not started |

## Final verdict

**PASS.** Stage 1 artifacts are complete and internally consistent. Next human/review step: lock concrete MI-1..MI-9 mutants, then approve implement. No product `src/**` or `tests/**` edits in this commit.
