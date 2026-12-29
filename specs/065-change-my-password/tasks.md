# Tasks: 065-change-my-password

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)
**Branch**: `cursor/panel-change-my-password`
**Rule**: TDD RED→GREEN. **0** implement until `APPROVED: implement specs/065-change-my-password`.
**Clarify**: **0 open** (Q1 locked Ben 04:37).

---

## Phase 0 — Gate

- [ ] T000 Explicit implement approval before product code
- [ ] T001 Allow-list: **no** `#navMenu`/header (064); **no** «بیشتر» sheet (061); **no** `KioskCredentialService` / `KIOSKPW_*`
- [ ] T002 Binding hashes `630c776e…`, `e5db8a64…` in spec.md
- [ ] T003 Pipeline: **064 → 065 → PR-R5 → nav-shell rebuild**

---

## Phase 1 — RED tests (API)

- [ ] T010–T018 per plan.md T-API-* (include Operator **403**, unauth **401**)
- [ ] T019 Record RED on base

---

## Phase 2 — RED tests (desktop card + mobile gap)

- [ ] T040 Manager ≥1024: `#navSidebarUser`, `#changeMyPasswordBtn` `aria-label="تغییر رمز من"` (T-UI-1)
- [ ] T041 Operator ≥1024: no `#changeMyPasswordBtn`; card + logout only (T-UI-2, T-UI-7)
- [ ] T042 Operator: no `getByRole('button', { name: 'تغییر رمز من' })` (T-UI-3)
- [ ] T043 Mobile 390px: no entry until PR-R5 (T-UI-6)
- [ ] T044 Form UX (T-UI-5)
- [ ] T045–T047 Doc R5-T-* stubs for `specs/061`

---

## Phase 3 — GREEN backend

- [ ] T050–T055 migration, `OperatorChangePasswordService`, PATCH self guard, OpenAPI (no kiosk)

---

## Phase 4 — GREEN UI

- [ ] T060 `renderNavSidebarUserCard(role)` + footer hosting per binding §۱
- [ ] T061 `cp-layer.js` change-password options; `openChangeMyPasswordDialog`
- [ ] T062 Export `canShowChangeMyPasswordEntry` for PR-R5
- [ ] T063 **Do not** implement «بیشتر» / `#changeMyPasswordMobileBtn` in 065

---

## Phase 5 — Mutants + full run

- [ ] T070 M-01..M-05, M-08, M-09, M-10 (plan.md)
- [ ] T071 Mutant: Operator `#changeMyPasswordBtn` in DOM → T-UI-2/3/4
- [ ] T072 Mutant: POST without Manager role check → T-API-3
- [ ] T073 `scripts/agent/test.sh all`
- [ ] T074 Diff fence; UTF-8 LF
