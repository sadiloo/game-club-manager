# /speckit.analyze — Station tile awaiting-bill strip (`specs/052-station-tile-awaiting-bill`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; **Q1=B Q2=A Q3=C Q4=B Q5=A Q6=A Q7=A Q8=A** (2026-12-22 18:33 Tehran)  
**Base:** `b39e40ce3a81ffae540abd689343bddbec568fa1`  
**Verdict:** **PASS** — Stage 2 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match Issue **#24**, locked `@Ui/Ux` strip/`cpPick`/Persian copy, and clarify rulings Q1–Q8. Remaining waiting bills are additive `awaitingBills` on existing `GET /api/operator/grid` tiles. `PickTileSession` stays unchanged. Unresolved `ManualSettle` stays off the strip. Stage 2 fence is **`specs/052-station-tile-awaiting-bill/**` only**. Planned Stage 3 fence is `OperatorGridService` + `app.js` + `index.html` + new Server.Tests. **OFF** `openapi.json`, route-drift tests, controllers, `cp-layer.js`, migrations, `PackageRemoval*`. **Zero** invented Persian. **Zero** source-regex proofs. **M1..M25** have named behavioural killers. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | `cpPick` live option is `prompt`; locked copy table says “body” | **Accepted** — plan passes locked sentence as `prompt`; live `renderPickContent` accepts `prompt` or `body` |
| A2 | LOW | jsdom may not apply `@media (max-width: 767px)` min-height | **Accepted** — T1.21 prefers `getComputedStyle` at both widths; plan allows a real-browser check only if jsdom cannot compute it |
| A3 | LOW | `BillOpen` + `Open` is blocked by `StartAsync` | **Accepted** — tasks DB-seed that sibling; live Issue path uses ManualSettle → start → resolve |
| A4 | LOW | Grid route is absent from current `openapi.json` | **Accepted** — lane stays OFF that file; additive JSON needs no new route |

**CRITICAL / HIGH / MEDIUM:** none.

## Clarify coverage

| ID | Spec | Plan | Tasks |
|----|------|------|-------|
| Q1=B `AwaitingPayment`+`BillOpen`; ManualSettle out | FR-003, edge, clarifications | SelectAwaitingBills + worked table | T1.1, T1.3, T1.4, M3–M5 |
| Q2=A remaining only | FR-003, FR-007, US1/US2 | exclude primary id; UI count=`length` | T1.5, M2 |
| Q3=C strip iff remaining non-empty | US3, FR-005 | same remaining rule for Paused | T1.10 |
| Q4=B `StartedAtUtc` + fallback chain | FR-010 | payload clocks + UI fallback | T1.16, T1.18, M6, M19, M20 |
| Q5=A stored `CollectibleToman` | FR-002 | DTO field | T1.7, M8, M9 |
| Q6=A `SessionId` asc | FR-003 | `ThenBy(Id)` | T1.6, M7 |
| Q7=A 1-based `{i}` | FR-010, locked copy | UI fallback | T1.18, M20 |
| Q8=A `#error` + `refreshGrid` | FR-012, SC-007 | try/catch | T1.20, M21, M22 |

## Criteria coverage

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| FR-001 additive grid, no new route, PickTileSession unchanged | FR-001 | Backend design | T1.2, P2.1–P2.3, M1, M10 |
| FR-002 DTO shape | FR-002 | Exact JSON | T1.1, T1.7 |
| FR-003 remaining set + order | FR-003 | SelectAwaitingBills | T1.3–T1.6 |
| FR-004 primary tile + body click | US1/US3 | Frontend § | T1.2, T1.14 |
| FR-005 chip chrome / touch | FR-005 | CSS | T1.12, T1.21, M23 |
| FR-006 stopPropagation | FR-006 | click/keydown | T1.13, T1.19, M13 |
| FR-007 hide when 0 | US1.3 | length check | T1.11 |
| FR-008 count 1 direct bill | US1.1 | openBillScreen | T1.13 |
| FR-009 count ≥2 cpPick | US2 | cpPick rows | T1.15–T1.17 |
| FR-010 row title/amount | locked copy | format helpers | T1.16, T1.18 |
| FR-011 verbatim Persian + FSI/PDI | locked copy | wrapFsi | T1.12, T1.15, M17, M18 |
| FR-012 Q8 | FR-012 | catch + refresh | T1.20 |
| FR-013 fence | fence lists | allow/forbid tables | T001, T004, T4.5 |
| SC-001..SC-007 | Success criteria | verification plan | Phase 1–4 |
| FULL gate / TDD / mutants / warnaserror | Classification | verification plan | Phase 1 RED, T4.1–T4.4 |

## Mutant coverage (M1..M25)

| MI | Killer task(s) |
|----|----------------|
| M1 omit field | T1.1 |
| M2 include primary | T1.5 |
| M3 include ManualSettle | T1.3 |
| M4 drop BillOpen | T1.4 |
| M5 drop AwaitingPayment | T1.1 |
| M6 newest first | T1.5 |
| M7 skip SessionId tie-break | T1.6 |
| M8 unrounded amount | T1.7 |
| M9 recompute collectible | T1.7 |
| M10 change primary pick | T1.1 / T1.2 |
| M11 primary amount overwritten | T1.2 |
| M12 no chip | T1.12 |
| M13 click bubbles | T1.13 |
| M14 skip cpPick | T1.15 |
| M15 cpPick newest first | T1.16 |
| M16 Latin amount | T1.16 |
| M17 omit FSI/PDI | T1.12 |
| M18 wrong strip label | T1.12 |
| M19 prefer FrozenAtUtc | T1.16 |
| M20 0-based `{i}` | T1.18 |
| M21 skip refreshGrid | T1.20 |
| M22 invented error copy | T1.20 |
| M23 chip size | T1.21 |
| M24 idle omits field | T1.8 |
| M25 list bill without PendingBill | T1.9 |

## Locked copy cross-check

Plan and tasks quote only the spec locked table (`صورتحساب در انتظار پرداخت`, plural `⁨{n}⁩ صورتحساب در انتظار پرداخت`, aria strings, `cpPick` title/body/row/fallback/trailing/`انصراف`). Q8 forbids new failure copy. No other Persian sentences appear as product requirements.

## Lane fence cross-check

| Path | Stage 2 | Planned Stage 3 |
| --- | --- | --- |
| `specs/052-station-tile-awaiting-bill/**` | write | write |
| `OperatorBillService.cs` grid service | no | yes |
| `wwwroot/operator/app.js`, `index.html` | no | yes |
| new Server.Tests | no | yes |
| `openapi.json` | OFF | OFF |
| `OpenApiOperatorRoutesDriftTests.cs` | OFF | OFF |
| `OperatorControllers.cs` | OFF | OFF |
| `cp-layer.js` | OFF | OFF |
| migrations / `PackageRemoval*` | OFF | OFF |

## Verdict

**PASS.** Zero contradictions across spec / plan / tasks / locked copy / fence. Stage 2 artifacts are ready for `review` plan review. Do **not** implement. Do **not** open a PR.
