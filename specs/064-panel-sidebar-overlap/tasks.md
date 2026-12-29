# Tasks: Desktop sidebar header overlaps nav (plan r2)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/panel-sidebar-overlap-fix`  
**Status**: Plan **r2** after GO — **STOP** until Stage 3 implement approval

**Rule**: **TDD** — RED tests on `8817b74f` before `index.html` green. **No** reparenting. **No** footer move. **No** selector edits in existing tests.

---

## Phase 0 — Gate

- [ ] T000 Explicit implement approval for `064-panel-sidebar-overlap`
- [ ] T001 [P] Re-read r2 locks: grid on `#app`, direct children, footer `bottom: 48px` ±1px, F-2 1024×500 out of scope
- [ ] T002 [P] Base SHA `8817b74f`; capture golden footer/logout rects at **1280×960** for AC-6
- [ ] T003 [P] Allow-list: `index.html`, `PanelSidebarOverlapE2eTests.cs`, this spec dir — **no** `app.js`

---

## Phase 1 — RED tests (before CSS fix)

**File**: `tests/GameClub.Server.Tests/PanelSidebarOverlapE2eTests.cs`

- [ ] T101 **AC-1 / AC-4**: Manager **1280×960** — 7 routes; per-item helper after `scrollIntoView` (**FAIL base** on `hall`)
- [ ] T102 **AC-2**: Operator **1280×960** — 5 routes (**FAIL base**)
- [ ] T103 **AC-3**: Manager **1280×960** — assert `h1` wrapped; **all** items pass (**FAIL base**)
- [ ] T104 **AC-4**: Manager **1280×720** and **1024×768** on `settings` (**FAIL base** where overlap/clipping)
- [ ] T105 **AC-5**: Forced overflow — scroll to `security`; full reachability (**FAIL base** if menu under footer in scenario)
- [ ] T106 **AC-6**: **1280×960** — `#navSidebarFooter` + `#logoutBtn` vs golden ±1px; logout hittable (**PASS on base**; **FAIL** if M-7)
- [ ] T107 **AC-7**: **390×844** + **1023×768** — header/mark hittable; bottom nav hall hittable (**PASS base**)
- [ ] T108 **AC-8**: **1280×960** — sidebar nav, theme, logout, `h1` not under `aria-hidden` (**PASS base**)

**Checkpoint**: Desktop geometry tests red; mobile/aria/footer-guard tests green on base.

---

## Phase 2 — GREEN (`index.html` only)

- [ ] T201 Implement **CSS grid** sidebar column per `plan.md` (≥1024px only); remove fixed `top: 96px` stack
- [ ] T202 Preserve `#navSidebarFooter` position (`bottom: 48px` or ±1px equivalent)
- [ ] T203 Keep `#appHeaderThemeToggle { display: none }` at ≥1024
- [ ] T204 **No** DOM reparenting; **no** `app.js` edits

**Checkpoint**: T101–T105, T108 green; T106 still green.

---

## Phase 3 — Mutants & regression

- [ ] T301 **M-1′..M-7** — manual mutants; each fails a named test (see `plan.md`)
- [ ] T302 `VariantCWave1Tests` (incl. `W1_T02c` `#app > #appHeader`) — no edits
- [ ] T303 `OperatorPanelNavRedesignTests`, `BrandLogoWebE2eTests`
- [ ] T304 `PackageRemoval*` unchanged green
- [ ] T305 Full Server.Tests Release net10

---

## Phase 4 — Ship

- [ ] T401 Newline / encoding on touched files vs `8817b74f`
- [ ] T402 Implement PR + spec sync if needed
