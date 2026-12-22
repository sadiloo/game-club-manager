# /speckit.analyze — SB #71 follow-ups (`specs/043-sb-71-followups`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, `follow-ups.md`, `mutants.md`, criteria sha256 `67445724a4b094f6f84a11756a9aa8a87736fe29fcd9604463a9887536480c70`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications; **OC-1..OC-10** verbatim)  
**Base:** `3c52436136203f9127cdee5d2ecbdd189579d2e8`  
**Verdict:** **PASS** — Stage 2 complete; Stage 3 **IMPLEMENT** under **ADJ-1..ADJ-9** (locked F14-M1/M2/M3/M5a/M5b); **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks are consistent with criteria **AC-1..AC-14**, locked **OC-1..OC-10**, RED intents **R-1..R-7**, and proposed F14 mutants **F14-M1/M2/M3/M5**. Classification (**FULL gate**) is respected: Stage 3 fence matches the brief allow-list (Shell MainWindow + ShellSeams + close-abort tests/scripts + race-checks workflow/guard + this specs dir), with **0** Lane 1 overlap, **0** UI copy, **0** `scratch-ci.yml` / `ci.yml` edits. F-a/F-b dropped; #84/#82 separate. Proposed F14 mutant table is ready for review lock before Stage 3. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Exact F14 test file (`PlanA` vs new `*Recreate*Tests.cs`) left to Stage 3 | **Accepted** — both on allow-list; AC-8 observables fixed |
| A2 | LOW | F14-M3 only conditional if M1/M2 mask | **Accepted** — criteria MI-3; mutants.md marks conditional; review lock checklist |
| A3 | LOW | Whether F14 mutant ids append into existing `$requiredKilled` vs parallel required set | **Accepted** — must feed the **same** decision function; review checklist item 5 |
| A4 | LOW | SelfTest enum exact strings (`EndOfTableSurvivor` etc.) are plan/task proposals | **Accepted** — behaviour matrix fixed (exit 1/0/0); names may be adjusted once at implement |
| A5 | LOW | Stability-loop inclusion of F14 test is “if Fact joins close-abort set” | **Accepted** — FULL gate recommends yes; tasks T3.8 |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 N2 load-failing precondition | US2 + FR-005 | §2 | T2.7–T2.8 |
| AC-2 N4 three readers | US3 + FR-007 | §4 | T2.2–T2.3 |
| AC-3 F-r25-2 panel probes | US2 + FR-006 | §3 | T2.4–T2.5 |
| AC-4 F-r25-2 start at Close | US2 + FR-006 | §3 | T2.5 |
| AC-5 no false red | US2 | §3 | T2.6, T6.* |
| AC-6 F-r25-3 decision self-test | US4 + FR-009 | §6 | T2.10–T2.13 |
| AC-7 PreflightOnly exit 0 | US4 + FR-010 | §7 | T2.9 |
| AC-8 F14 close re-checks | US1 + FR-001/002/004 | §1 | T3.1–T3.7 |
| AC-9 F14 no regression | US1 + FR-003 | §1 | T3.2, T3.6, F14-M5 |
| AC-10 F16 paths + guard | US5 + FR-011 | §8 | T4.1–T4.2 |
| AC-11 N5 ConfigureAwait | US6 + FR-008 | §5 | T2.1 |
| AC-12 N1/N3 paperwork | US6 + FR-012 | §9 | T5.1; follow-ups.md |
| AC-13 regression suite | FR-014 | Verification | T6.1–T6.3 |
| AC-14 fence | Scope + FR-013 | Structure | T001, T6.4 |
| OC-1 keep F14 in #85 FULL | Clarifications | Summary | Phase 3 |
| OC-2 (a) close-checks only | Clarifications | §1 | T3.5 |
| OC-3 F-a/F-b dropped | Clarifications + Dropped | §9 | T5.1 |
| OC-4 paths only no push | Clarifications | §8 | T4.1 |
| OC-5 three readers | Clarifications | §4 | T2.2–T2.3 |
| OC-6 r21 keep | Clarifications | §6 + follow-ups | T2.11, T5.1 |
| OC-7 remove ConfigureAwait | Clarifications | §5 | T2.1 |
| OC-8 script exit 0 | Clarifications | §7 | T2.9 |
| OC-9 ubuntu static self-test | Clarifications | §6 | T2.12 |
| OC-10 deterministic seams | Clarifications | §1 | T3.3–T3.5 |
| R-1..R-7 | Success + US | RED demos | Phase 1 + per-item |
| Scratch-workflow | Assumptions | Scratch-workflow hard rule | T1.5 |
| Clarify = 0 | Clarifications | Clarifications applied | T002 |
| STOP before implement / NO PR | Status | Summary | Status + Phase 0 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| OC-1..OC-10 verbatim | Clarifications | Clarifications applied table | Phases 2–4 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Zero UI copy/design | Classification + OC-2(a) | Constraints | T3.5 note |
| FULL gate | Classification | Summary + Complexity | Phase 3 + T6 |
| F-a/F-b dropped | Dropped table | §9 | T5.1 |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| Stage 2 edits outside `specs/043-sb-71-followups/**` | **Forbidden** this run |
| PR #132 / `src/GameClub.Server/**` / `S51_03_*` / `specs/009-*` / `specs/041-*` | **Forbidden** |
| `installer/**` / Kiosk / `#84` / `#82` code | **Forbidden** |
| `.github/workflows/ci.yml` / `scratch-ci.yml` | **Forbidden** (OC-8) |
| Push-to-main on race-checks | **Forbidden** (OC-4) |
| UI placeholder / copy / layout | **Forbidden** (OC-2(a)) |
| Skip / retry / sleep / weaken asserts | **Forbidden** |
| Timing-dependent browser kill for F14 | **Forbidden** (OC-10) |
| Implementing src/tests/scripts in Stage 2 | **None** — specs only |
| Open / close / merge PR | **Forbidden** this brief |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Base SHA `3c524361` | Yes |
| Criteria hash | Yes |
| OC-1..OC-10 text | Yes (verbatim in spec; applied in plan/tasks) |
| File fence allow-list | Yes (identical across spec/plan/tasks) |
| F14 seams + close-checks only | Yes |
| F-r25-3 three cases on real decision | Yes |
| PreflightOnly `exit 0` | Yes |
| F16 globs + no push | Yes |
| N4 three readers | Yes |
| N5 five ConfigureAwait sites | Yes |
| N3 r21 + follow-ups | Yes |
| F14 mutants proposed for review lock | Yes (`mutants.md`) |
| Scratch-workflow | Yes — plan § + T1.5 |
| Analyze before implement | Yes — this file; no implement tasks executed |

## Ground-truth pin audit (sample)

| Pin | Spec/plan cite | Verified on `3c524361` |
| --- | --- | --- |
| Recreate entry `_closed` only | **1562–1565** | Yes |
| CreateAsync / Ensure / Wire | **1610–1620** | Yes |
| NavigatePanelAsync load-failing | **1947** | Yes |
| r25 MarkClosed / Navigate / needles | **1687–1702** | Yes |
| Readers vacuity | **1812–1834** | Yes |
| ConfigureAwait sites | **1400/1406/1411/1417/1423** | Yes |
| Holding seam panel uncounted | **2009–2010** | Yes |
| PreflightOnly return | **504–507** | Yes |
| End-of-table / allowed-eq | **803–816**, **856–861** | Yes |
| Race-checks paths pull_request only | **3–24** | Yes |
| Paths guard required | **18–27** | Yes |
| AfterEnsureCoreWebView2Async pattern | ShellSeams **293** | Yes |
| Existing recreate test | PlanA **761** | Yes |

## Mutant / RED readiness

| Item | Status |
|------|--------|
| F14-M1/M2/M5 proposed with kill observables | Ready for review lock |
| F14-M3 conditional | Documented |
| MI-4 excluded (OC-2(a)) | Consistent |
| R-1..R-7 mapped to tasks | Yes |
| End-of-table self-test uses **real** decision function | Required in plan §6 / T2.10 |

## Final gate

| Check | Result |
|-------|--------|
| Specify complete | **PASS** |
| Clarify (0 open) | **PASS** — no `clarify-questions.md` |
| Plan + tasks + analyze | **PASS** |
| Implement | **NOT STARTED** (correct — STOP) |
| PR | **NONE** (correct) |
| Stage 2 tree fence | Must be only `specs/043-sb-71-followups/**` at push |

**Analyze verdict: PASS — ready for human Stage 2 review / mutant table lock, then Stage 3 implement GO.**
