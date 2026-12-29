# Tasks: 065-change-my-password (r4 + 064-r2 addendum)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)
**Branch**: `cursor/panel-change-my-password`
**Rule**: TDD RED→GREEN. **0** implement until `APPROVED: implement specs/065-change-my-password`.
**Clarify**: **0 open**. **REPORT-r3** blockers addressed in plan r4.

---

## Phase 0 — Gate

- [ ] T000 Explicit implement approval before product code
- [ ] T001 Allow-list: no `#app` grid / `#navMenu` / `#appHeader` (064 r3); no «بیشتر» (061); no kiosk*
- [ ] T002 Binding hashes: CHANGE `630c776e…`, nav-shell **`277d972e…0e`**, REPORT-r3 `d600740a…`; note 064 REPORT-r2 addendum
- [ ] T003 Pipeline **064 r3** (dynamic footer band + scroll) → **065** with T-UI-8/10/11 + T106 re-baseline
- [ ] T004 Migration queue: coordinate with **ps5-online** + **R3** — one migration PR at a time
- [ ] T005 `GAMECLUB_TEST_DATABASE` = fresh **`gameclub_test_*`** for local/CI/mutants (F-10)

---

## Phase 1 — RED tests (API)

- [ ] T010 T-API-1..6, T-API-10 (base RED)
- [ ] T011 T-API-3 Operator **403** + `forbidden` + hash/sessions unchanged (F-3)
- [ ] T012 T-API-7 multi-session in-process
- [ ] T013 **T-API-11** host recycle same DB (BL-1)
- [ ] T014 **T-API-8** rate limit (a)–(d), unique users; **Retry-After** (BL-2)
- [ ] T015 T-API-9 Manager self-PATCH; **T-API-9b** Owner POST + self-PATCH (F-3)
- [ ] T016 **T-API-12** legacy 4-part + post-change epoch (BL-4)
- [ ] T017 T-API-13 CSRF (F-6)
- [ ] T018 T-API-14 concurrency **409** (F-7)
- [ ] T019 T-API-15 audit / no PIN (F-5); T-API-16 IP dimension (F-4)
- [ ] T020 Record RED on base `8817b74f`

---

## Phase 2 — RED tests (UI + 064 merge)

- [ ] T040 T-UI-1..3, T-UI-5..7, T-UI-6 mobile gap (F-13)
- [ ] T041 **T-UI-8** on **064 r3-merged** tree: all items + **last** items at 1280×960/720, 1024×768 + **forced overflow** (BL-3 / 064 AC-5)
- [ ] T041b **T-UI-10** scroll ≥800px: header, footer, card, first nav unchanged (064 scroll test)
- [ ] T041c **T-UI-11** ≤1023: footer hidden, header visible, card not in `aria-hidden`
- [ ] T042 **T-UI-9** dialog/toast code points (F-12)
- [ ] T043 Re-baseline **064 T106** for taller footer + moved `#logoutBtn` (F-2)
- [ ] T044 Doc R5-T-* stubs for `specs/061`

---

## Phase 3 — GREEN backend

- [ ] T050 Migration `065ChangeMyPassword` + **AppDbContextModelSnapshot.cs** (F-8)
- [ ] T051 `OperatorChangePasswordService` + 5-part/legacy parse (BL-4)
- [ ] T052 Shared `LoginAttemptTracker`; lock-before-verify (M-RL-2)
- [ ] T053 PATCH self guard (Manager + Owner)
- [ ] T054 CSRF checks; OpenAPI drift 145/142
- [ ] T055 No PIN in logs (assert in tests)

---

## Phase 4 — GREEN UI

- [ ] T060 `renderNavSidebarUserCard` + footer 48px / card 216×48
- [ ] T061 `cp-layer.js` + `openChangeMyPasswordDialog`
- [ ] T062 Export `canShowChangeMyPasswordEntry`; keep `#logoutBtn` wired (F-11)
- [ ] T063 No `#changeMyPasswordMobileBtn` in 065

---

## Phase 5 — Mutants + full run

- [ ] T070 M-01..M-07, M-08..M-10, M-RL-1/2, M-CSRF, M-409, M-AUDIT, M-LEGACY, M-GEO-1/2/3 (plan.md)
- [ ] T071 Behavioural killers only (no silent M-06/M-07 skip — F-1)
- [ ] T072 `scripts/agent/test.sh all`
- [ ] T073 Diff fence; UTF-8 **LF every file**
