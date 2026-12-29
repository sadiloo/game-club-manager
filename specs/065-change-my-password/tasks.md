# Tasks: 065-change-my-password (r6)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)
**Branch**: `cursor/panel-change-my-password`
**Rule**: TDD RED→GREEN. **0** implement until `APPROVED: implement specs/065-change-my-password`.
**Clarify**: **0 open**. **REPORT-r5** blockers BL-R5-1..3 in plan r6.

---

## Phase 0 — Gate

- [ ] T000 Explicit implement approval before product code
- [ ] T001 Allow-list: no `ServerApplication.cs`; no global CSRF middleware; no 064 grid edits; no kiosk*
- [ ] T002 Binding hashes + REPORT-r5 `88644b1b…0d74`
- [ ] T003 Pipeline 064 r3 → 065 (T-UI-8/10/11)
- [ ] T004 Migration queue: rebase `previousMigrationId` per develop (F-R4-7 / F-R5-3)
- [ ] T005 `GAMECLUB_TEST_DATABASE` = `gameclub_test_*`

---

## Phase 1 — RED tests (API)

- [ ] T010 T-API-1..11, T-API-10
- [ ] T011 T-API-3 Operator forbidden + unchanged state
- [ ] T012 T-API-8 (a)–(d); T-API-16 IP lock
- [ ] T013 T-API-9 / T-API-9b
- [ ] T014 T-API-12 legacy token
- [ ] T015 **T-MIG-065**: fresh `gameclub_test_*`, `Migrate(previousMigrationId)`; Up legs; **Down = schema only**; optional re-Up + login (BL-R5-2, F-R5-3)
- [ ] T016 T-API-13 CSRF endpoint check (BL-R5-1, F-R5-4)
- [ ] T017 **T-API-14**: FOR UPDATE gate; 10s poll ungranted locks on `operator_users`; gate released before tx (BL-R5-3)
- [ ] T018 T-API-15 log capture
- [ ] T020 Record RED on base

---

## Phase 2 — RED tests (UI + 064 merge)

- [ ] T040–T044 per plan (T-UI-8/10/11, T106, R5 stubs)

---

## Phase 3 — GREEN backend

- [ ] T050 Migration AuthEpoch + snapshot/designer
- [ ] T051 Rebase migration parent (T004)
- [ ] T052 Service order: gate → lock → verify → **release gate** → FOR UPDATE (BL-R5-3)
- [ ] T053 CSRF in controller/service only — **no** middleware (BL-R5-1)
- [ ] T054 PATCH self guard; OpenAPI

---

## Phase 4 — GREEN UI

- [ ] T060–T063 footer/card, cp-layer, exports (F-R4-6 note)

---

## Phase 5 — Mutants + full run

- [ ] T070 All plan mutants; M-409 → T-API-14; M-CSRF → T-API-13
- [ ] T073 `scripts/agent/test.sh all`
- [ ] T074 Diff fence; UTF-8 LF
