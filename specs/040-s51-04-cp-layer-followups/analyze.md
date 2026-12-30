# /speckit.analyze — S51-04 cp-layer follow-ups (`specs/040-s51-04-cp-layer-followups`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `cf9edcf678e9a5de29f6b06abe5fe9cc0195c7d3227640cca1c5d52e947b94f6`  
**Clarify lock:** **0 open clarify questions**; **OC-1..OC-4** locked (spec § Clarifications)  
**Base:** `fd5a4f9705f6a0edd296e94ef7f2d7ada6cb5ee2`  
**Verdict:** **PASS** (Stage 1). Stage 2 returned **PLAN GO WITH ADJUSTMENTS (ADJ-1..ADJ-4)** — binding for Stage 3.

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-10**, Items **1–7**, pre-locked **OC-1..OC-4**, app mutants **A-F4-*/A-ABORT-MAP/A-INERT-*/A-DROP-GUARD/A-CONFIRM-NOCB-FALSE**, and test-kill intents **T-*** map cleanly to FRs, design sections, and task IDs. Classification (**FULL gate / `speed-1`**) is respected: Stage 3 fence is **only** F4 try/catch/finally + dead-helper delete in `operator/app.js`, `setPageInert` + `runWithBusy` in `operator/cp-layer.js`, additive edits to the three allow-listed test files, and this specs dir — with **`0` `index.html` / CSS/copy**, **`0` Lane 1 (`*RoundingSettings*`, `S51_09_*`)**, **`0` other selftests / `.github/**` / `package*.json` / `specs/010-*` / `specs/039-*`**. Paths verified under `wwwroot/operator/` (not bare `wwwroot/`). Ground-truth line numbers verified at `fd5a4f97`. Close-window wording correctly uses **`awaitDrop`/`pendingDrop` ≤ 500 ms`** (OC-4), not 180 ms. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Exact whitespace of F4 success-refresh placement (after hide vs before) not byte-locked | **Accepted** — behaviour locked: success path once; catch once; no finally refresh |
| A2 | LOW | AC-1 may strengthen existing `grids > gridsBefore` rather than only adding a new block | **Accepted** — plan requires exact `=== 1` (T-COUNT); may tighten or add parallel asserts without deleting existing meaning |
| A3 | LOW | A-DROP-GUARD / A-CONFIRM-NOCB-FALSE target code outside editable hunks | **Accepted** — criteria intents; product already correct; tests kill scratch mutants; fence forbids editing those functions |
| A4 | LOW | Chromium AC-2/AC-4 need Windows/CI; Linux Stage 3 proves jsdom first | **Accepted** — criteria §6; exact-SHA CI 5/5 is the gate |
| A5 | LOW | Scratch CI script rule noted while `.github/**` forbidden | **Accepted** — plan documents rule if fence ever expanded; Stage 3 uses local node + PR CI |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 F4 exactly one grid GET + rebuild | US1 + FR-001/002 | §1 + TDD | T1.1–T1.2, T2.1–T2.3 |
| AC-2 RTL title vs close | US6 + FR-003 | §6 | T3.2 |
| AC-3 cpConfirm no onConfirm | US4 + FR-004 | §5 | T3.1 |
| AC-4 during-drop handoff ≤500 ms | US5 + FR-005 + OC-4 | §7 | T3.3 |
| AC-5 AbortError map + delete abortController | US2 + FR-006 + OC-2 | §3 | T2.6–T2.8 |
| AC-6 dead ss14 helpers gone | US7 + FR-007 | §4 | T2.9 |
| AC-7 setPageInert no body/root | US3 + FR-008 + OC-3 | §2 | T1.3, T2.4–T2.5 |
| AC-8 non-weakening / suite green | US8 + FR-009 | Forbidden + phases | T4.1–T4.6 |
| AC-9 TDD RED-first / no new globals | FR-010 | TDD section | Phase 1 → 2 |
| AC-10 fence / Lane 1 overlap 0 | FR-011 | Structure | T001, T003, C1 |
| A-F4-* / A-ABORT / A-INERT / A-DROP / A-CONFIRM | Locked mutants + FR-012 | Concrete mutants | V1–V9 |
| T-RTL/COUNT/DROP/NOCB/ABORT/BODY | Locked QA mutants | QA table | V10 |
| OC-1..OC-4 | Clarifications | Clarifications applied | T002 |
| 0 open clarify | Clarifications | Clarifications applied | T002 |
| FULL / speed-1 + CI 5/5 | Classification + FR-013 | Gate + phases | C4 |
| UI copy/layout = 0 | Product/UX | Forbidden | T6.2, C2 |
| RED→GREEN AC-1/AC-7 on base | SC-001/SC-003 | TDD section | Phase 1 → Phase 2 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| OC-1 keep catch; success-only refresh | Clarifications + Goal | §1 | T2.1 |
| OC-2 keep `:652`; delete `:621–623` | Clarifications | §3 | T2.6 |
| OC-3 remove body fallback + `var app` | Clarifications | §2 | T2.4 |
| OC-4 window ≤500 ms awaitDrop | Clarifications + FR-005 | §7 | T3.3 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| UI = zero new copy | Product/UX | Summary + forbidden | T6.2 |
| Classification FULL / speed-1 | Classification + Gate | Summary + Gate | Phase 5 / C4 |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| Edits outside F4 try/catch/finally + `:4054–4082` in `app.js` | **Forbidden** |
| Edits outside `setPageInert` + `runWithBusy` in `cp-layer.js` | **Forbidden** |
| `index.html` / CSS / copy / layout | **Forbidden** |
| `enqueueOrRun` / `cpConfirm` / `awaitDrop` / `buildHeader` product edits | **Forbidden** (tests only) |
| `*RoundingSettings*` / `S51_09_*` (Lane 1 / Issue #94) | **Forbidden** — overlap 0 |
| Other selftest `.mjs` / other E2E / wrappers | **Forbidden** |
| `.github/**` / `package*.json` / `specs/010-*` / `specs/039-*` | **Forbidden** |
| Skip / weakened asserts / committed mutants | **Forbidden** |
| Implementing product/test code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defects = Items 1–7; OC-1..OC-4 locked | Yes |
| Paths = `wwwroot/operator/app.js` + `cp-layer.js` | Yes |
| F4 `:1640–1666`; catch `:1653`; finally `:1665` | Yes |
| Dead helpers `:4054–4082` | Yes |
| `setPageInert` `:286–305`; body fallback `:292–294`; unused `var app` `:288` | Yes |
| `runWithBusy` `:610–656`; abortController `:621–623`; AbortError `:652` | Yes |
| `awaitDrop` 500 ms; `enqueueOrRun` `active \|\| pendingDrop` | Yes |
| AC-1..AC-10 + A-* + T-* mapped | Yes |
| TDD RED AC-1/AC-7 before GREEN product | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **42** (T000–T003, T1.1–T1.5, T2.1–T2.9, T3.1–T3.4, T4.1–T4.6, V1–V10, C1–C5, T6.1–T6.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 exact grid GET count + rebuild | Yes — T1.1–T1.2, T2.1–T2.3 |
| AC-2 RTL title/close | Yes — T3.2 |
| AC-3 no-onConfirm resolve paths | Yes — T3.1 |
| AC-4 during-drop ≤500 ms | Yes — T3.3 |
| AC-5 AbortError + abortController gone | Yes — T2.6–T2.8 |
| AC-6 ss14 helpers gone | Yes — T2.9 |
| AC-7 no body/root inert | Yes — T1.3, T2.4–T2.5 |
| AC-8 non-weakening | Yes — T4.1–T4.6 |
| AC-9 RED→GREEN | Yes — Phase 1 → 2 |
| AC-10 fence / Lane 1 | Yes — T001, T003, C1 |
| A-* kills | Yes — V1–V9 |
| T-* kills | Yes — V10 |
| Fence + CI 5/5 | Yes — C1–C4 |
| Clarify = 0 + OC-1..OC-4 | Yes — T002 |

## Ground-truth spot checks (base `fd5a4f97`)

| Claim in docs | Verified at base? |
|---------------|-------------------|
| Product under `wwwroot/operator/` (`app.js`, `cp-layer.js`) | Yes |
| F4 try/catch/finally `:1640–1666`; catch refresh `:1653`; finally `:1665` | Yes |
| `F4_TARGET_ERROR_CODES` `:196–203` | Yes |
| Dead helpers `:4054–4082` (0 callers in src/tests) | Yes |
| `setPageInert` `:286–305`; unused `var app` `:288`; body fallback `:292–294` | Yes |
| `#cpLayerRoot` created under `body` `:231–235` | Yes |
| `awaitDrop` 500 ms `:432–437`; `pendingDrop`; `enqueueOrRun` `:562–568` | Yes |
| `runWithBusy` abortController `:621–623`; AbortError `:652`; TIMEOUT_MSG `:6` | Yes |
| `cpConfirm` no-onConfirm → `closeActive("success")` `:759–760` | Yes |
| E2E queue handoff `:195–216` (active only); RTL `:260–307` (no title/close X yet) | Yes |
| Flows session-error uses `grids > gridsBefore` only (`:302–305`) | Yes |
| Cp-layer selftest fixture includes `#app` (`:32–36`) | Yes |
| Criteria sha256 matches store file | Yes — `cf9edcf678e9a5de29f6b06abe5fe9cc0195c7d3227640cca1c5d52e947b94f6` |

## Final verdict

**PASS** — Stage 1 Spec Kit complete for `040-s51-04-cp-layer-followups`. Specs are consistent with locked criteria (incl. **OC-1..OC-4**) and the `fd5a4f97` codebase. **0 open clarify questions.** Ready for parent implement approval only. **Do not implement. Do not open a PR in Stage 1.**
