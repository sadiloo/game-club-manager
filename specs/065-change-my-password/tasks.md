# Tasks: 065-change-my-password (r5)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)
**Branch**: `cursor/panel-change-my-password`
**Rule**: TDD RED→GREEN. **0** implement until `APPROVED: implement specs/065-change-my-password`.
**Clarify**: **0 open**. **REPORT-r4** blockers BL-R4-1..3 in plan r5.

---

## Phase 0 — Gate

- [ ] T000 Explicit implement approval before product code
- [ ] T001 Allow-list: no `#app` grid / `#navMenu` / `#appHeader` (064 r3); no «بیشتر» (061); no kiosk*
- [ ] T002 Binding hashes: CHANGE `630c776e…`, nav-shell `277d972e…0e`, REPORT-r4 `413a239f…`
- [ ] T003 Pipeline 064 r3 → 065 with T-UI-8/10/11 + T106 re-baseline
- [ ] T004 Migration queue: one at a time with ps5-online + R3; **rebase** 065 migration on develop HEAD (F-R4-7)
- [ ] T005 `GAMECLUB_TEST_DATABASE` = `gameclub_test_*`

---

## Phase 1 — RED tests (API)

- [ ] T010 T-API-1..7, T-API-10
- [ ] T011 T-API-3 forbidden + unchanged hash/sessions
- [ ] T012 **T-API-11** nested factory restart recipe (BL-R4-1); AuthEpoch==1 assert
- [ ] T013 T-API-8 (a)–(d) including corrected (d) lock semantics
- [ ] T014 T-API-9 / T-API-9b
- [ ] T015 T-API-12 + **T-MIG-065** Up/Down (BL-R4-2)
- [ ] T016 T-API-13 CSRF **403** `forbidden` (F-R4-5)
- [ ] T017 **T-API-14** FOR UPDATE gate 409 (BL-R4-3)
- [ ] T018 **T-API-15** audit + mandatory log capture (F-R4-4)
- [ ] T019 **T-API-16** mandatory IP lock (F-R4-4)
- [ ] T020 Record RED on base

---

## Phase 2 — RED tests (UI + 064 merge)

- [ ] T040 T-UI-1..7, T-UI-6
- [ ] T041 T-UI-8 last items + forced overflow
- [ ] T041b T-UI-10 scroll ≥800px; scroll container ref **064 r3** plan (F-R4-2)
- [ ] T041c T-UI-11 ≤1023 a11y
- [ ] T042 T-UI-9 code points
- [ ] T043 Re-baseline 064 T106
- [ ] T044 R5-T-* stubs

---

## Phase 3 — GREEN backend

- [ ] T050 Migration: `AuthEpoch int NOT NULL DEFAULT 0`; snapshot/designer; Down drops column
- [ ] T051 Rebase migration parent per T004 before merge
- [ ] T052 `OperatorChangePasswordService` + token parse
- [ ] T053 `OperatorCrossSitePostMiddleware` in `OperatorMiddleware.cs`
- [ ] T054 PATCH self guard; OpenAPI 145/142
- [ ] T055 Concurrency 409 path; test seam if used

---

## Phase 4 — GREEN UI

- [ ] T060 Footer/card; note F-R4-6 P-split conventions deferred
- [ ] T061 cp-layer + dialog
- [ ] T062 Exports + `#logoutBtn` rewire
- [ ] T063 No mobile row in 065

---

## Phase 5 — Mutants + full run

- [ ] T070 All plan mutants incl. **required M-GEO-3**, M-409 → T-API-14
- [ ] T073 `scripts/agent/test.sh all`
- [ ] T074 Diff fence; UTF-8 LF
