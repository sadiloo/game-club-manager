# /speckit.analyze — S51-06 bill-flows selftest follow-ups (`specs/037-s51-06-bill-flows-selftest-followups`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `fe09a5ac60dbe2d71d746f8a5a5b1f095a4fe93ff1ca030e9e92bc72a48c5b27`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications)  
**Base:** `5e771a9694acfef962ca6ad3551285b9de5ad14c`  
**Verdict:** **PASS** — Stage 1 complete and consistent; **STOP before implement**; **NO PR**

## Executive summary

Spec ↔ plan ↔ tasks are consistent with criteria **AC-1..AC-7**, required **RED-1/RED-2** demos, and mutant intents **QA-M4, QA-M4b, F1-M1..M4, F1-D1/D2**. Classification (**TEST-ONLY (`t1566` / `speed-1`)**) is respected: Stage 3 fence is exactly `tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs` + this specs dir, with **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**, **`0 package*.json`**, **0** Lane 1 PR #127 / `s51-07-*` overlap. Line pins on base match read-only inspection (selftest F6 cancel `:406-423`, F7 open2 `:479`, F8 open2 `:510`; product F6 `:2008-2009`, F7 `:2126`, F8 `:2144`; `boot` stubs `setInterval` at `:54`). **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Criteria prose once said F6 handler `:2005-2009` while null-return + success text are `:2008-2009` | **Accepted** — specs pin verified `:2008-2009` on `5e771a96`; onSubmit void POST remains `:2003-2006` |
| A2 | LOW | AC-5 allows seed **and/or** snapshot | **Accepted** — criteria explicit; plan recommends seed + snapshot for strongest kill of QA-M4b |
| A3 | LOW | Exact F8 until-msg string not mandated beyond F7’s `"F7 refreshPrepaidStatus"` | **Accepted** — plan uses `"F8 refreshPrepaidStatus"`; kept assertion labels remain `"M-38 refresh"` |
| A4 | LOW | Current harness stubs `setInterval` so interval false-green is inert until restored | **Accepted** — AC-1/AC-2 still require ordering; RED-2 / F1-M1 explicitly keep interval unable to satisfy |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 F7 ordering-aware until + keep M-35 refresh | US1 + FR-001 | §1 | T4.1, T4.5, T4.6, T4.8, V3, V5, V7 |
| AC-2 F8 ordering-aware until + keep M-38 refresh | US1 + FR-002 | §1 | T4.2, T4.5, T4.7, T4.9, V4, V6, V7 |
| AC-3 M-35/M-38 number asserts retained | US1 + FR-003 | §1 | T4.3 |
| AC-4 no sleep/settle/timeout/interval weaken | US1 + FR-004 | §1 / Risks | T4.4, C2 |
| AC-5 FU-1 cancel snapshot / not باطل شد | US2 + FR-005 | §2 | T3.1, T3.2, T3.4, T3.5, V1 |
| AC-6 preserve M-27..M-31 + all others | US2 + FR-006 | §2 | T3.3, C2 |
| AC-7 pass on unmodified app.js; exit 0 | US3 + FR-007 | §5 | T5.1–T5.4 |
| RED-1 QA-M4 | FR-008 + RED demos | §3 RED-1 | T1.*, T3.4–T3.5, V1 |
| RED-2 delayed fetch F7+F8 | FR-008 + RED demos | §3 RED-2 | T2.*, T4.5, V7 |
| QA-M4b | Locked mutants | §4 | T3.6, V2 |
| F1-M1 / F1-M2 | Locked mutants | §4 | T4.6, T4.7, V3, V4 |
| F1-M3 / F1-M4 | Locked mutants | §4 | T4.8, T4.9, V5, V6 |
| Fence 0 src / Lane 1 / forbidden tactics | Scope + FR-009 | Structure + Risks | T001, T003, C1, C2, C4 |
| Clarify = 0 | Clarifications | Clarifications applied | T002 |
| STOP-AND-ESCALATE if product disagrees | Non-weakening + US3 | §6 | T3.7, T4.10 |
| t1566 TEST-ONLY / speed-1 | Classification + Gate | Summary + Gate | T6.1, Phases 1–5 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| No PO / Persian UI decisions | Clarifications rationale | Summary | T000 gate only |
| Classification TEST-ONLY | Goal + Scope | Summary | T6.1 |
| Escalate if new assert fails on product | Edge / Non-weakening | Risks | T3.7, T4.10 |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| `src/**` committed under TEST-ONLY (incl. `app.js`) | **Forbidden** — escalate only; no lane patch |
| Lane 1 PR #127 / `s51-07-*` | **Forbidden** — overlap 0 |
| `installer/**` / `scripts/**` / `.github/**` / `package*.json` | **Forbidden** |
| Other test files / projects | **Forbidden** |
| Skip / sleep / settle bump / timeout raise / weaken asserts | **Forbidden** |
| Harness exit-code rewriting / broadened regexes | **Forbidden** |
| Committed scratch mutants | **Forbidden** — C4 delete before PR |
| Implementing test/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = F7/F8 sync GET race + F6 cancel missing invoiceDetail proof | Yes |
| Selftest pins `:406-423` / `:479` / `:510`; `until` `:21-28`; `boot` `:47`/`:54` | Yes |
| Product pins `app.js:2008-2009` / `:2126` / `:2144`; interval `:2089-2096`; `index.html:437` | Yes |
| Ordering = GET `/\/prepaid$/` index > POST duration/amount index | Yes |
| FU-1 = seed/snapshot before open; equality + not `"باطل شد."` after cancel | Yes |
| AC-1..AC-7 + RED-1/RED-2 + all listed mutants mapped to tasks | Yes |
| t1566 + 20× + 12-script set + exact-SHA 5/5 CI | Yes |
| Expected Stage 3 diff = one selftest + specs only | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **47** (T000–T003, T1.1–T1.3, T2.1–T2.4, T3.1–T3.7, T4.1–T4.10, T5.1–T5.4, V1–V7, C1–C4, T6.1–T6.3) |

## Required proof checklist (criteria AC / RED / mutants / gate)

| Proof | Planned? |
|-------|----------|
| AC-1 F7 ordering until | Yes — T4.1 / T4.5 / T4.6 / T4.8 |
| AC-2 F8 ordering until | Yes — T4.2 / T4.5 / T4.7 / T4.9 |
| AC-3 minutes/amount retained | Yes — T4.3 |
| AC-4 no timing weaken | Yes — T4.4 / C2 |
| AC-5 FU-1 snapshot | Yes — T3.1 / T3.2 / T3.4 / T3.5 |
| AC-6 existing asserts kept | Yes — T3.3 / C2 |
| AC-7 unmodified app.js + exit 0 | Yes — T5.1–T5.4 |
| RED-1 QA-M4 survivor then kill | Yes — T1.* / T3.4–T3.5 |
| RED-2 delayed F7+F8 base FAIL / PR PASS | Yes — T2.* / T4.5 |
| QA-M4b / F1-M1..M4 kills | Yes — T3.6 / T4.6–T4.9 / V* |
| Fence clean + scratch deleted | Yes — C1 / C4 |
| Escalate path | Yes — T3.7 / T4.10 |

## Cross-check vs criteria.md (verbatim AC / fence)

| criteria.md item | Spec Kit coverage |
|------------------|-------------------|
| § Strict File Fence selftest + specs/037 | Spec Scope + Plan Structure + Tasks Rule + C1 |
| § Behavioural AC-1..AC-7 | Spec FRs + Plan design + Tasks phases 3–5 |
| § Non-weakening / forbidden | Spec Non-goals + Plan Risks + Tasks Rule / C2 |
| § t1566 RED-1 / RED-2 | Spec FR-008 + Plan §3 + Tasks Phase 1–2 / T3.4 / T4.5 |
| § Pre-plan mutant intents | Spec Locked mutants + Plan §4 + Tasks V1–V7 |
| § Verification 20× / 12-script / fence / 5/5 CI | Spec Success + Plan §5 + Tasks Phase 5 |
| Issue #103 / F1 + FU-1 sources | Spec Input + Preflight ground truth |
| Lane 1 PR #127 / `s51-07-*` | Spec Scope + Plan Clarifications + Tasks T001/T003/C1 |

## Final verdict

**PASS** — Stage 1 artifacts are complete, consistent, and fence-clean. Clarify count = **0**. No `clarify-questions.md`. Do **not** implement until explicit implement approval. Do **not** open a PR from this Stage 1 push.
