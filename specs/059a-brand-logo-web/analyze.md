# /speckit.analyze — Operator web panel official brand logo (`specs/059a-brand-logo-web`)

**Date:** 2026-12-25  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; BQ-1..BQ-8 verbatim  
**Base:** `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956`  
**Stage 0 sha256:** `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e`  
**UI/UX sha256:** `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce`  
**Verdict:** **PASS** — Stage 1 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match the Stage 1 Lane W brief, locked BQ-1..BQ-8, UI/UX brand rules that apply to the web panel, Stage 0 web traps and AC-1..AC-4 / AC-5 (web) / AC-14, and mutants MI-1..MI-5 plus first-run / inline-SVG killers. Live `e2e7f3da` still has no brand markup and no `/operator/brand/` files. Stage 3 will copy four byte-identical assets, add `<img src>` lockups and a 36px header mark, declare favicon links under `/operator/brand/`, and prove decode, size, and non-401 loads with HTTP + Playwright tests written RED first.

Stage 1 fence is **`specs/059a-brand-logo-web/**` only**. Planned Stage 3 allow-list is panel files under `src/GameClub.Server/wwwroot/operator/**` plus `tests/GameClub.Server.Tests/**`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | UI/UX §5 lists web topbar and sidebar; live panel has neither | **Accepted** — BQ-1 places the 36px mark in existing `#appHeader` next to «سالن» |
| A2 | LOW | UI/UX §3 describes theme swap and preload-both; panel has no theme | **Accepted** — BQ-2 fixed light; light files only |
| A3 | LOW | Stage 0 AC-5 is written for Kiosk theme toggle | **Accepted** — web half is “light filenames only”; Kiosk half is Lane N |
| A4 | LOW | Stage 0 Lane W fence mentioned `ApiMiddleware.cs` only if root favicon must be allowed | **Accepted** — brief forbids middleware change; icons live under `/operator/brand/` |
| A5 | LOW | `#firstRunSetup` is empty in HTML and wiped by `replaceChildren()` | **Accepted** — FR-003 / T035 insert the lockup in `setupRenderForm()` |
| A6 | LOW | `#appHeader` is `space-between` with two children | **Accepted** — plan wraps mark + «سالن» in `#appHeaderBrand` |
| A7 | LOW | Lockup CSS width is not in the UI/UX table | **Accepted** — assumption A1 / FR-012 locks 220px, height auto, aspect preserved |
| A8 | LOW | No Playwright first-run test exists today | **Accepted** — T020 adds one on a zero-user loopback host |
| A9 | LOW | `create-new-feature.sh` would write `.specify/feature.json` and a `059-` dir | **Accepted** — Stage 1 wrote only the named `059a` folder |
| A10 | LOW | Root `/favicon.ico` stays 401 | **Accepted** — FR-013 / T014 record that behaviour |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| BQ-1 placement + `<img src>` + `/operator/brand/` | FR-002 FR-003 FR-004 FR-005 | Design markup | T016 T018 T020 T032 T033 T035 |
| BQ-2 light files + favicon + small mark | FR-001 FR-006 FR-015 | Asset inventory | T010–T013 T023 T030 T031 |
| BQ-3..BQ-6 Lane N out of scope | FR-014 Out of scope | Fence | T001 T037 |
| BQ-7 Lane W only | Fence | Fence | T001 T044 |
| BQ-8 receipts skip | Out of scope | — | T001 |
| AC-1 Login lockup | US1 SC-001 | AC-1 row | T016 T017 T032 |
| AC-2 Icon-only hall | US3 SC-003 FR-017 | AC-2 row | T018 T019 T033 |
| AC-3 No failed asset requests | US4 SC-004 | AC-3 row | T010–T014 T021 |
| AC-4 Favicon | FR-006 | AC-4 row | T013 T015 T031 T055 |
| AC-5 web light only | FR-015 | AC-5 row | T023 |
| AC-14 panel regressions | SC-006 | AC-14 row | T041 T042 T045 |
| TDD red-first | FR-018 | Test design | T024 T040 T050 |
| Exact `/operator/brand/` paths | FR-001 inventory | Public URLs | T051 |
| `<img src>` non-401 | FR-007 | Serving and auth | T052 |
| `naturalWidth > 0` | FR-008 | Stage 0 coverage | T053 |
| Computed dimensions | FR-004 FR-008 FR-012 | CSS | T054 |
| Favicon `<link>` tags | FR-006 | Markup | T055 |
| Zero `ApiKeyMiddleware` changes | FR-013 | Serving and auth | T056 |
| Zero inline `<svg>` | FR-005 | Trap 9 | T057 |
| `PackageRemoval*` untouched | FR-014 | Fence | T058 |
| First-run `replaceChildren` | FR-003 Edge cases | `app.js` | T020 T035 |
| MI-1..MI-5 | Stage 0 mapping | Mutants | T016 T018 T021 T015 T023 |
| Zero invented Persian | FR-009 FR-010 SC-007 | Constitution | T046 |

Lane N AC-6..AC-13 are explicitly out of scope (BQ-3..BQ-7).

## Consistency checks

| Check | Result |
| --- | --- |
| Every FR maps to at least one task | PASS |
| Every US maps to independent tests | PASS |
| Every Stage 0 Lane W criterion named in the brief is in plan and tasks | PASS |
| BQ-1..BQ-8 verbatim in `spec.md` and `clarify-questions.md` | PASS |
| Asset sha256 values match the verified store files | PASS |
| Selectors match live `index.html` / `app.js` | PASS — `#login`, `#firstRunSetup`, `#appHeader`, `#firstRunSetupTitle`, `setupRenderForm` |
| No `[NEEDS CLARIFICATION]` | PASS |
| Stage 1 wrote no file outside `specs/059a-brand-logo-web/**` | PASS (verify at push) |
| Implement not started | PASS |

## Verdict

**PASS.** Stage 1 artifacts are consistent. **HARD STOP before implement.** Next human action is review; only `develop` may later write `APPROVED: implement specs/059a-brand-logo-web`.
