# /speckit.analyze — S51-05 wallet-flows selftest follow-ups (`specs/038-s51-05-wallet-flows-selftest-followups`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `02dac7282b13f03ef1a23239a73815e837e917f739561ea6c1598c8b907d8102`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications)  
**Base:** `c03b216cd51ecc4b6892b68ce124fc8ef701a4f5`  
**Verdict:** **PASS** — Stage 1 complete and consistent; **STOP before implement**; **NO PR**

## Executive summary

Spec ↔ plan ↔ tasks are consistent with criteria **AC-1..AC-7**, required **RED-1/RED-2** demos, and mutant intents **QA-M-03, QA-M-03b, QA-M-03c, QA-M-03d, M-16, M-16b**. Classification (**TEST-ONLY (`t1566` / `speed-1`)**) is respected: Stage 3 fence is exactly `tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs` + in-layer Back edits in `S51_05_WalletFormsHistoryE2eTests.cs` + this specs dir, with **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`** (on PR), **`0 package*.json`**, **0** Lane 1 PR #127 / `s51-07-*`, **0** `wallet-flows-selftest.mjs`. Line pins on base match read-only inspection (selftest F3 submit `:501-552` / `:544` zeros; `__pushes` `:95-98`; M-16 jsdom kills `:508`/`:522`; product POST `:804-805`; `onBack` `:1621-1622`; Chromium in-layer Back `:218-238`). FU-2 **INCLUDED** as deterministic (counters before Back; read after existing pick-row wait; no sleep). **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Exact pick-row GUID for FU-1 new case not mandated beyond “picked group URL” | **Accepted** — plan recommends نقد / GUID1 / index 2; AC-2 requires exact URL for whichever row is picked |
| A2 | LOW | New-case description string not locked (only “trimmed”) | **Accepted** — test data only; plan example `"اصلاح مبلغ"`; toast needle remains product `"اصلاح ثبت شد."` |
| A3 | LOW | Counter property names `__cpPop` / `__cpPush` are criteria examples | **Accepted** — plan/tasks use those names; equivalents OK if both counts asserted === 0 |
| A4 | LOW | Default `scratch-ci.yml` excludes `GameClub.Server.Tests` | **Accepted** — plan documents scratch-only workflow + separate script file + `yaml.safe_load`; not on PR fence |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 distinct non-zero F3 POST per-field | US1 + FR-001 | §1 | T3.1, T3.2, T3.5, T3.6, V1 |
| AC-2 URL / keys / intNum / toast | US1 + FR-002 | §1 | T3.3, T3.9, V4 |
| AC-3 real UI path | US1 + FR-003 | §1 | T3.1 |
| AC-4 zero-case byte-identical + additive | US1 + FR-004 | §1 | T3.4, C2 |
| AC-5 FU-2 popstate/pushState counts | US2 + FR-005 | §2 | T4.1, T4.2, T4.5, V5, V8 |
| AC-6 non-weakening / no sleep | US2 + FR-006 | §2 / Risks | T3.4, T4.3, T4.4, C2 |
| AC-7 unmodified product + fence + CI | US3 + FR-007 | §5 | T5.1–T5.3, C1 |
| RED-1 QA-M-03 local | FR-008 + RED demos | §3 RED-1 | T1.*, T3.5–T3.6, V7 |
| RED-2 M-16 scratch CI | FR-008 + RED demos | §3 RED-2 | T2.*, T4.5, V8 |
| QA-M-03b / QA-M-03c / QA-M-03d | Locked mutants | §4 | T3.7–T3.9, V2–V4 |
| M-16 / M-16b | Locked mutants | §4 | T4.5–T4.7, V5–V6 |
| Path correction (no wallet-flows-selftest.mjs) | Scope + FR-009 | Structure | T001, C1 |
| Fence 0 src / Lane 1 / forbidden tactics | Scope + FR-009 | Structure + Risks | T001, T003, C1, C2, C4 |
| Clarify = 0 | Clarifications | Clarifications applied | T002 |
| STOP-AND-ESCALATE if product disagrees | Non-weakening + US3 | §6 | T3.10, T4.8 |
| t1566 TEST-ONLY / speed-1 | Classification + Gate | Summary + Gate | T6.1, Phases 1–5 |
| Scratch workflow script + yaml.safe_load | RED-2 note | §3 RED-2 | T2.2 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| No PO / Persian UI decisions | Clarifications rationale | Summary | T000 gate only |
| Classification TEST-ONLY | Goal + Scope | Summary | T6.1 |
| FU-2 INCLUDE (deterministic) | Preflight + US2 | Summary + §2 | Phase 4 / T4.4 drop-only-if-sleep |
| Escalate if new assert fails on product | Edge / Non-weakening | Risks | T3.10, T4.8 |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| `src/**` committed under TEST-ONLY (incl. `app.js` / `cp-layer.js`) | **Forbidden** — escalate only; no lane patch |
| Lane 1 PR #127 / `s51-07-*` | **Forbidden** — overlap 0 |
| Creating `wallet-flows-selftest.mjs` | **Forbidden** — criteria §0 |
| `installer/**` / `scripts/**` / `.github/**` / `package*.json` on PR | **Forbidden** (scratch-only temporary workflow OK off-PR) |
| Other test files / methods / projects | **Forbidden** — only in-layer Back method for C# |
| Skip / sleep / WaitForTimeout / retries / weaken asserts | **Forbidden** |
| Committed scratch mutants | **Forbidden** — C4 delete before PR |
| Implementing test/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = F3 symmetric-zero QA-M-03 survivor + Chromium length-only M-16 survivor | Yes |
| Selftest pins `:501-552` / `:544` / `:508` / `:522` / `__pushes` `:95-98` | Yes |
| Product pins `app.js:741` / `:778-779` / `:788` / `:804-805`; `cp-layer.js:422-426` / `:450` / `:459` / `:475-478` / `:1607` / `:1614` / `:1621-1622` | Yes |
| Chromium pin `:218-238`; counters before Back; read after pick-row wait | Yes |
| AC-1..AC-7 + RED-1/RED-2 + all listed mutants mapped to tasks | Yes |
| t1566 + jsdom set + exact-SHA 5/5 CI | Yes |
| Expected Stage 3 diff = two allow-listed tests + specs only | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **52** (T000–T003, T1.1–T1.3, T2.1–T2.4, T3.1–T3.10, T4.1–T4.8, T5.1–T5.3, V1–V8, C1–C4, T6.1–T6.3) |

## Required proof checklist (criteria AC / RED / mutants / gate)

| Proof | Planned? |
|-------|----------|
| AC-1 distinct non-zero per-field | Yes — T3.2 / T3.5 / T3.6 |
| AC-2 URL/keys/intNum/toast | Yes — T3.3 |
| AC-3 real UI path | Yes — T3.1 |
| AC-4 zero-case preserved | Yes — T3.4 / C2 |
| AC-5 FU-2 counters | Yes — T4.1 / T4.2 / T4.5 |
| AC-6 non-weakening | Yes — T4.3 / T4.4 / C2 |
| AC-7 unmodified product + CI + fence | Yes — T5.1–T5.3 / C1 |
| RED-1 QA-M-03 survivor then kill | Yes — T1.* / T3.5–T3.6 / V7 |
| RED-2 M-16 scratch survivor then kill | Yes — T2.* / T4.5 / V8 |
| QA-M-03b/c/d / M-16b kills | Yes — T3.7–T3.9 / T4.6 / V2–V6 |
| Fence clean + scratch deleted | Yes — C1 / C4 |
| Escalate path | Yes — T3.10 / T4.8 |

## Cross-check vs criteria.md (verbatim AC / fence)

| criteria.md item | Spec Kit coverage |
|------------------|-------------------|
| §0 Path correction `s51-05-wallet-flows-selftest.mjs` | Spec Scope + Plan Structure + Tasks Rule + C1 |
| §1 Verified facts / line pins | Spec Preflight ground truth + Plan design |
| §2 FU-2 INCLUDE deterministic | Spec Preflight + US2 + Plan §2 + Tasks Phase 4 |
| §3 File fence | Spec Scope + Plan Structure + Tasks Rule + C1 |
| §4 Behavioural AC-1..AC-7 | Spec FRs + Plan design + Tasks phases 3–5 |
| §5 RED-1 / RED-2 | Spec FR-008 + Plan §3 + Tasks Phase 1–2 / T3.5 / T4.5 |
| §6 Pre-plan mutant intents | Spec Locked mutants + Plan §4 + Tasks V1–V6 |
| §7 Verification npm ci / CI / no local Postgres | Spec Success + Plan §5 + Tasks Phase 5 |
| Issue #101 / QA FU-1/FU-2 sources | Spec Input + Preflight ground truth |
| t1566 / speed-1 / 0 src / no UiUx sign-off | Classification + Gate throughout |

## Analyze verdict

**PASS** — Stage 1 Spec Kit artifacts are complete, internally consistent, and aligned with locked criteria. **0 open clarify questions. 0 CRITICAL/HIGH findings.**  

**STOP before implement.** Do not edit `src/**` or `tests/**` in this stage. Do not open a PR. Next command for a later agent after human approval:  

`APPROVED: implement specs/038-s51-05-wallet-flows-selftest-followups`
)
