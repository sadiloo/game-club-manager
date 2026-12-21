# /speckit.analyze — S51-07 panel level-ladder follow-ups (`specs/036-s51-07-panel-level-ladder-followups`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `7d893aa03646bd756bff6d6180a5adb38d89adf7d7f25f52afed1fd20f2f3f5e`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications)  
**Base:** `4f6551b738189da90df22888d92ca4ebf52aa8a1`  
**Verdict:** **PASS** (Stage 1). Stage 3 implement binds **ADJ-1..ADJ-4** from `stage2-REPORT.md`.

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-12**, follow-ups **FU-1..FU-4**, app mutants **A-01..A-07**, and QA mutants **QA-M2/M3/M4** map cleanly to FRs, design sections, and task IDs. Classification (**FULL gate / `speed-1`**) is respected: Stage 3 fence is **only** `lastHours()` body in `app.js:2808-2813` + new blocks/helpers in `s51-07-member-settings-flows-selftest.mjs` + this specs dir, with **`0` `cp-layer.js` / `index.html` / other `src/**`**, **`0` `S51_08_*`** (Lane 2 / PR #126), zero UI copy/class/aria changes. Plan encodes the critical **`cpParseInt` unwrap** (`p.ok` / `p.value`) so implementers cannot repeat the object-as-number trap. Ground-truth line numbers verified at `4f6551b7`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Exact `lastHours()` whitespace / one-liner vs multi-line form not byte-locked | **Accepted** — behaviour locked (fast path + unwrap + fallback 0); plan shows reference body |
| A2 | LOW | AC-3 disabled-primary arrange (force `disabled` vs load-error chrome) not uniquely pinned | **Accepted** — behavioural: `primary.disabled === true` + Ctrl+Enter → 0 PUTs; either arrange OK |
| A3 | LOW | A-03 equivalent; A-03b locked (ADJ-2) | **Accepted** — Stage 2 ADJ-2 |
| A6 | LOW | A-06 equivalent; A-06b may be equivalent after `readDomIntoRows` | **Accepted** — Stage 2 ADJ-3 + Stage 3 empirical EQUIVALENT doc |
| A7 | LOW | QA-M2d may be jsdom no-op on disabled `.click()` | **Accepted** — Stage 2 note; Stage 3 must kill or document |
| A4 | LOW | Mutant needles intent-locked; Stage 2 may pin hunks | **Accepted** — criteria §5 |
| A5 | LOW | FU-1..FU-3 product paths already on main; Stage 3 adds tests (not RED product) | **Accepted** — criteria: coverage + QA kills; only FU-4 is product RED→GREEN |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Ctrl+Enter → 1 PUT | US2 + FR-003 | §2 AC-1 | T3.2 |
| AC-2 Cmd+Enter → 1 PUT | US2 + FR-004 | §2 AC-2 | T3.3 |
| AC-3 plain Enter 0 PUT + disabled Ctrl+Enter 0 PUT | US2 + FR-005 | §2 AC-3 | T3.4 |
| AC-4 mobile cards / ordinals / no table | US3 + FR-006 | §3 AC-4 | T4.1 |
| AC-5 mobile save + add-level | US3 + FR-007 | §3 AC-5 | T4.2 |
| AC-6 per-cell clear (3 asserts) | US4 + FR-008 | §4 AC-6 | T5.1 |
| AC-7 locality vs clearCellErrors | US4 + FR-009 | §4 AC-7 | T5.2 |
| AC-8 Persian `"۱۰"` → `"11"` | US1 + FR-001 | §5 + TDD | T1.1, T2.3 |
| AC-9 Arabic-Indic + whitespace | US1 | §5 | T1.2, T2.3 |
| AC-10 ASCII / numeric / `"0"` non-regression | US1 | §5 | T1.4, T2.4 |
| AC-11 invalid → prefill `"1"` | US1 | §5 | T2.5 |
| AC-12 preserve existing asserts + banner | US5 + FR-010 | §5 / forbidden | T6.1–T6.5 |
| A-01..A-07 app mutants | Locked mutants + FR-012 | Concrete mutants table | V1–V7 |
| QA-M2/M3/M4 | Locked QA mutants | QA table | V8–V10 |
| Fence lastHours + selftest + specs | Scope + FR-011 | Structure | T001, T003, C1 |
| Zero UI copy/class/aria | Product/UX + non-weakening | Forbidden | T8.2, C2 |
| `cpParseInt` unwrap (not raw object) | Goal + FR-001 + edge | §1 target body | T2.1 |
| 0 open clarify | Clarifications | Clarifications applied | T002 |
| FULL / speed-1 + CI 5/5 | Classification + FR-013 | Gate + phases | C4 |
| Lane 2 S51_08 overlap 0 | Scope fence | Structure | T001, T003, C1 |
| RED→GREEN AC-8/9 on base | SC-001 | TDD section | Phase 1 → Phase 2 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| UI = zero new copy | Product/UX | Summary + forbidden | T8.2 |
| FU-4 unwrap rule | Goal + FR-001 + edges | §1 | T2.1 |
| Classification FULL / speed-1 | Classification + Gate | Summary + Gate | Phase 7 / C4 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| Edits outside `lastHours()` body in `app.js` | **Forbidden** |
| `cp-layer.js` / `index.html` | **Forbidden** |
| Other `src/**` / `*.cs` | **Forbidden** |
| `tests/GameClub.Server.Tests/S51_08_*` (Lane 2 / PR #126) | **Forbidden** — overlap 0 |
| Other selftest `.mjs` / xUnit wrappers (incl. changing S51_07 wrapper) | **Forbidden** — wrapper unchanged |
| `installer/**` / `scripts/**` / `.github/**` / `package*.json` | **Forbidden** |
| UI copy / class / aria / layout | **Forbidden** |
| Skip / regex/source-text tests / weakened asserts | **Forbidden** |
| Committed scratch mutants | **Forbidden** |
| Implementing product/test code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = FU-4 `Number(h)` + missing AC kills for FU-1..FU-3 | Yes |
| `lastHours()` `:2808-2813`; bug line `:2811` | Yes |
| `cpParseInt` `:102-116` returns object — unwrap required | Yes |
| Add-level `:3068` unchanged; guarded by A-05 | Yes |
| Ctrl/Cmd `:2876-2882`; cards `:3032-3059`; per-cell input `:2866-2872` | Yes |
| Selftest path + M-31 `:436-460` + plain Enter `:557-567` | Yes |
| AC-1..AC-12 + A-01..A-07 + QA-M2/M3/M4 mapped | Yes |
| TDD RED AC-8/9 before GREEN product | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **42** (T000–T003, T1.1–T1.4, T2.1–T2.5, T3.1–T3.4, T4.1–T4.2, T5.1–T5.2, T6.1–T6.5, V1–V10, C1–C4, T8.1–T8.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 Ctrl+Enter PUT | Yes — T3.2 |
| AC-2 Cmd+Enter PUT | Yes — T3.3 |
| AC-3 negatives | Yes — T3.4 |
| AC-4 mobile cards | Yes — T4.1 |
| AC-5 mobile save/add | Yes — T4.2 |
| AC-6 error clear (3 asserts) | Yes — T5.1 |
| AC-7 locality | Yes — T5.2 |
| AC-8/9 RED→GREEN Persian/Indic | Yes — T1.1–T1.2, T2.1–T2.3 |
| AC-10 non-regression | Yes — T1.4, T2.4 |
| AC-11 fallback | Yes — T2.5 |
| AC-12 preservation | Yes — T6.1–T6.5 |
| A-01..A-07 kills | Yes — V1–V7 |
| QA-M2/M3/M4 kills | Yes — V8–V10 |
| Fence + CI 5/5 | Yes — C1–C4 |
| Clarify = 0 | Yes — T002 |

## Ground-truth spot checks (base `4f6551b7`)

| Claim in docs | Verified at base? |
|---------------|-------------------|
| `lastHours()` `:2808-2813` uses `Number(h)` at `:2811` | Yes |
| `cpParseInt` `:102-116` returns `{ok,value\|reason}` | Yes |
| `cpParseInt` exported near `:1708` | Yes |
| Ctrl/Cmd+Enter `:2876-2882`; plain Enter `:2883-2887` | Yes |
| Per-cell input clear `:2866-2872` | Yes |
| `clearCellErrors` `:2836-2841` | Yes |
| Wide/mobile branch `:3032-3059`; add `:3068` | Yes |
| Card ordinal `سطح ${toFaDigits(i+1)}` in `buildRow` | Yes |
| Submit `cpParseInt(...).ok` hours `:3116` / pct `:3140` | Yes |
| Selftest `matchMedia` `opts.wide` `:62-68`; M-31 `:436-460`; Enter `:557-567` | Yes |
| Selftest 655 lines; ends with `s51-07-member-settings-flows-selftest: ok` | Yes |
| Criteria sha256 matches store file | Yes — `7d893aa03646bd756bff6d6180a5adb38d89adf7d7f25f52afed1fd20f2f3f5e` |

## Final verdict

**PASS** — Stage 1 Spec Kit complete for `036-s51-07-panel-level-ladder-followups`. Specs are consistent with locked criteria and the `4f6551b7` codebase. **0 open clarify questions.** Ready for parent implement approval only. **Do not implement. Do not open a PR in Stage 1.**
