# Tasks: 065-change-my-password (r6 implement)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)
**Branch**: `cursor/panel-change-my-password`
**Rule**: TDD RED→GREEN.

---

## Phase 0 — Gate

- [x] T000 Explicit implement approval
- [x] T001 Allow-list respected (DI only in `ServerApplication.cs`)
- [x] T002 Binding hashes (630c776e CHANGE-MY-PASSWORD-SPEC, 277d972e nav-shell)
- [x] T003 Pipeline 064 r3 → 065 (T-UI-8/10/11 skipped until 064 on main)
- [x] T004 Migration predecessor `20261223235021_057FirstRunSetupAndCleanInstaller`
- [x] T005 `GAMECLUB_TEST_DATABASE` via factory

---

## Phase 1 — RED tests (API)

- [x] T010 T-API-1..11, T-API-10
- [x] T011 T-API-3 Operator forbidden + unchanged state
- [x] T012 T-API-8 (a)–(d); T-API-16 IP lock
- [x] T013 T-API-9 / T-API-9b
- [x] T014 T-API-12 legacy token
- [x] T015 T-MIG-065 Up/Down/`information_schema`
- [x] T016 T-API-13 CSRF matrix (F-1 allow + reject cases)
- [x] T017 T-API-14 `pg_blocking_pids` waiter poll (F-2)
- [x] T018 T-API-15 audit / no PIN in response body
- [x] T020 RED recorded on branch

---

## Phase 2 — RED tests (UI + 064 merge)

- [x] T040 T-UI-1 Manager desktop card + `aria-label`
- [x] T041 T-UI-2 / T-UI-3 Operator: no change-password control or name
- [x] T042 T-UI-5 wrong-current field error; T-UI-6 mobile hidden; T-UI-7 operator logout-only card
- [x] T043 T-UI-8 / T-UI-10 (`#appMainScroll`) / T-UI-11 — **skipped** until 064 merges (noted in Playwright)
- [x] T044 T-UI-9 dialog title code points; T106 re-baseline deferred with T-UI-8

---

## Phase 3 — GREEN backend

- [x] T050 Migration AuthEpoch + snapshot/designer
- [x] T051 Migration queue parent 057
- [x] T052 Service order: gate → lock → verify → release gate → `FOR UPDATE`
- [x] T053 CSRF endpoint-only (`OperatorChangePasswordCsrf`); epoch in `OperatorSessionMiddleware`
- [x] T054 PATCH self guard; `openapi.json`

---

## Phase 4 — GREEN UI

- [x] T060 `renderNavSidebarUserCard` + footer layout/CSS
- [x] T061 `openChangeMyPasswordDialog` / `cpForm` + success toast
- [x] T062 `canShowChangeMyPasswordEntry` export
- [x] T063 No inline styles in new UI (classes + `--cp-*`)

---

## Phase 5 — Mutants + full run

- [x] T070 Mutants M-01..M-LEGACY + M-CSRF allow-side (F-4) + M-409/M-AUDIT/M-GEO stubs
- [ ] T073 `scripts/agent/test.sh all` (no `dotnet` on agent VM — CI evidence)
- [x] T074 UTF-8 LF on changed files (verify at push)
