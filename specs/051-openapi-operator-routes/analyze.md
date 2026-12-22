# /speckit.analyze — OpenAPI operator routes (`specs/051-openapi-operator-routes`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, clarify answers Q1=B / Q2=B / Q3=B / Q4=A / Q5=A + Persian English/codes-only (بن, 2026-12-22 16:18 Tehran)  
**Clarify lock:** **0 open clarify questions**  
**Base:** `37b8711285af306cc7ef26b0b7e5221cf66a5b43`  
**Verdict:** **PASS** — Stage 2 complete; ready for Stage 3 implement **only after** explicit `APPROVED: implement 051-openapi-operator-routes`; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks are consistent with Issue **#16**, locked clarify rulings, and the strict lane fence. Coverage arithmetic is explicit and consistent: **live 122 = documented 119 + tombstones 3**. Stage 2 fence is **`specs/051-openapi-operator-routes/**` only**. Planned Stage 3 fence matches allow-list (`openapi.json` + `OpenApiOperatorRoutesDriftTests.cs` + specs) with **READ-ONLY** `OperatorControllers.cs` / `DomainServices.cs`, zero `wwwroot/**`, zero migrations, `PackageRemoval*` untouched, non-operator paths untouched (**Q4=A**). Bidirectional drift + JSON/`$ref` (**Q2=B**), accurate contract (**Q3=B**), cookie `OperatorSession` (**Q5=A**), tombstone omit+exclude (**Q1=B**), English/codes-only Persian policy — all mirrored across the three artifacts. TDD RED→GREEN + mutant matrix present. **Zero invented Persian.** **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Large anonymous JSON response shapes (grid/bill) may use `type: object` + English description rather than full property trees | **Accepted** — plan § OpenAPI design; request DTOs still get named schemas; success status required |
| A2 | LOW | Middleware 401 is plain text while `ApiException` 401 is JSON | **Accepted** — plan documents both shapes in English; code `auth` when JSON |
| A3 | LOW | Manager gates split across controllers vs services | **Accepted** — plan lists 31 ops from inventory+service knowledge; Stage 3 re-verifies via read-only inspection without editing those files |
| A4 | LOW | Live count soft-assert if tombstones ever removed from host | **Accepted** — plan Risks; prefer bidirectional + tombstone-absent asserts |

**CRITICAL / HIGH / MEDIUM:** none.

## Arithmetic check

| Quantity | Value | Where locked |
| --- | --- | --- |
| Live `/api/operator/*` `(method, path)` | **122** | spec inventory |
| Q1 tombstones | **3** | Q1=B paths |
| Documented / drift-expected | **119** | `122 − 3` |
| Identity | **122 = 119 + 3** | spec SC-001, plan Summary, tasks header, T1.8 |
| Anonymous ops | **1** (`POST .../auth/login`) | plan security table |
| Manager\|Owner gated (in-scope) | **31** | plan list |
| Authenticated non-manager in-scope | **87** | `119 − 1 − 31` |
| Base openapi operator ops today | **6** | preflight |

## Clarify coverage

| Ruling | Spec | Plan | Tasks |
| --- | --- | --- | --- |
| Q1=B tombstones omit + exclusion + assert absent | Clarifications + FR-001/005 + inventory | Tombstones section + drift asserts | T1.1, T1.7, P2.6, V5 |
| Q2=B bidirectional + JSON/`$ref` | FR-004..006, US2 | Drift-guard design | T1.2–T1.6, V2–V7 |
| Q3=B accurate contract | FR-008, Goal | OpenAPI design | P2.3–P2.5 |
| Q4=A non-operator untouched | FR-009, US3 | Fence + P2.7 | P2.7, T4.1 |
| Q5=A OperatorSession cookie | FR-010 | Security schemes | P2.1, P2.4 |
| Persian English/codes-only | FR-011 | Risks + schema note | P2.8 |

## Fence coverage

| Constraint | Spec | Plan | Tasks |
| --- | --- | --- | --- |
| Stage 2 = specs only | Header | Constitution | Status line |
| Stage 3 allow-list only | Header | Structure + fence table | Phase 2 allow-list |
| READ-ONLY `OperatorControllers.cs` | Forbidden | Forbidden table | T004 |
| READ-ONLY `DomainServices.cs` | Forbidden | Forbidden table | T004 |
| Zero `wwwroot/**` | Forbidden | Forbidden | T004 |
| Zero migrations | Forbidden | Forbidden | T004 |
| `PackageRemoval*` untouched | Forbidden | Forbidden | T004 |
| No implement / no PR this turn | Status | Summary | Status / T000 / T4.2 |

## Criteria / task coverage matrix

| Criterion | Spec | Plan | Tasks |
| --- | --- | --- | --- |
| Document 119 ops | FR-001, SC-001 | OpenAPI design | P2.4–P2.6, P2.9 |
| Drift RED on base | US2, FR-004 | Phase A | T1.5, T1.9, V1 |
| Missing / wrong method mutants | US2, SC-002 | MI-2/3 | V2, V3 |
| Stale-extra mutant | US2 | MI-4 | V4 |
| Tombstone documented mutant | US2 | MI-5 | V5 |
| Broken `$ref` / JSON | FR-006 | MI-6/7 | T1.2–T1.3, V6, V7 |
| warnaserror 0W/0E | SC-004 | Phase B | P2.11 |
| Full test run end | SC-004 | Phase C | V8 |

## Consistency notes

- Test file name locked: `OpenApiOperatorRoutesDriftTests.cs` (spec Stage 3 allow-list, plan, tasks).
- Drift guard intentionally does **not** machine-assert full schema field equality (Q2=B chose route/method + structure/`$ref`); accurate-contract content is an implement/review obligation under Q3=B — consistent across artifacts.
- Inventory table still lists all **122** rows including tombstones **#89–#91** for ground truth; document set excludes them — called out in spec § Route inventory.

## Open questions

**None.**

## Stage 2 stop gate

- **Do not** edit `src/GameClub.Server/openapi.json`, any `.cs` file, or any test file until `APPROVED: implement 051-openapi-operator-routes`.
- **Do not** open a PR in this Spec Kit Stage 2 turn.
