# Tasks: PR-R5 OD-06 mobile BottomNav + «بیشتر» sheet

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (**r8**)  
**Branch**: `cursor/batch01-pr-r5-mobile-bottomnav`  
**Status**: Plan r8 — **STOP before implement**.

**Rules**: Red-first Playwright. Behavioural killers only. Zero invented Persian. No `Skip=`. No server C#. **Do not edit PR-R1 test files.** T004/T062 unchanged.

---

## Phase 0 — Gate

- [ ] T000 `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav`
- [ ] T001 Rebase after PR-R1; checkbox branch ~1371–1382 untouched
- [ ] T002 Allow-list / forbidden (`plan.md` — includes no PR-R1 test edits)
- [ ] T003 Q1–Q7 in `spec.md`
- [ ] T004 PR-R1 void UI @390/768 after rebase (checkbox ON; 409 dialog)

**Checkpoint**: T000 + T001 + T004 before product edits.

---

## Phase 1 — RED (`PrR5Od06MobileBottomNavTests.cs`)

| Task | Killer | Fact (exact assertions — see `plan.md` table) |
| --- | --- | --- |
| T010 | — | Harness |
| T011 | M1 | RTL labels + decreasing `.left`; 320/390/768/1023; both roles |
| T012 | M2 | «شیفت و صندوق» |
| T013 | M4 | `::before` 3px bar geometry |
| T014 | M5 | `aria-current` rules |
| T015 | M7, M-R5-19 | Operator sheet rows 390+768 |
| T016 | M10 | `aria-label="ناوبری اصلی"` |
| T017 | M11, M-R5-13 | 599 vs 600 handle + geometry |
| T018 | M6 | Bottom badge tokens L+D |
| T019 | M-R5-26 | Pending name 0 / ۳ / ۹۹+ |
| T020 | M12, M-R5-28 | Reports → more active |
| T021 | — | Optional jsdom — not a killer |
| T023 | REG (R3-1) | **Ladder «جدول سطح‌ها» cpCustom** (`app.js:3307`): initial `activeElement` matches base behaviour (first ladder input, not first body button) |
| T033 | M-R5-21 | Footer **[بستن]** only; focus first destination row |
| T034 | M-R5-22 | **While open**: `#cpMoreSheet` visible, `aria-controls` resolves. **After** confirm: no id. **After Back** close + reopen confirm: no id leak. **After** ≥1024 resize close: no id leak |
| T024 | M-R5-15, R5-1 | More @768 → resize **1024** → wait history drop (**no Back**): closed; URL `/operator/…`; `#app` visible; `history.length` === pre-open; `activeElement` === sidebar for **hall** and **reports**; optional **Forward** → sheet does not reopen |
| T035 | M-R5-14 | Resize 390↔768 content + focus + handles |
| T036 | M-R5-15, R4-2 | More @768→**1024** (no Back): layer closed; wait history settled; `activeElement` === sidebar item for **hall** and for **reports**. Confirm stays open @1024 |
| T037 | M3 | Nav under more + confirm/danger |
| T038 | M8 | Handle count on reopen |
| T039 | M9 | Theme row in sheet |
| T040 | M12 | `aria-expanded` vs `aria-current` |
| T041 | M-R5-13 | Sheet attach &lt;600 |
| T042 | M-R5-16 | **Open**: focus inside sheet. **Four dismiss paths tested separately** (Esc; scrim; footer بستن; header ×): each → focus more button, nav not inert. Tab trap wrap |
| T043 | M-R5-17 | `goBack` closes. **Esc** close: URL `/operator/`, `#app` visible, `history.length` restored. **Scrim** close: same three. Esc then Back: no stale reopen |
| T044 | M-R5-18 | inert lift before focus |
| T045 | M-R5-19 | No primary tabs in sheet |
| T046 | M-R5-20 | Manager row `rect.top` order; بستن last; no Figma note |
| T047 | M-R5-23 | No role=tab; haspopup/controls |
| T048 | M-R5-24, R7-1/2 | @390×844: **pre** `padding-bottom` **0px**, nav band **64px**, tabs **48px**; `documentElement.setProperty('--cp-safe-bottom','34px')` → (a)–(d), bar **98px**, tabs still 48px; `removeProperty` → **0px**; 44×44; optional CDP (`wasn't found` log) — **no CSS text reads; no Skip** |
| T065 | M-R5-36, M-R5-37, D-6/7 | @390: nav horizontal padding **8px** (±2); gap between tabs **4px** (±2); each tab height **48px** (±2) |
| T068 | M-R5-38, D-9 | @390 more open: panel padding **16px** (±2); vertical gap between block children **8px** (±2); handle row **12px** (±2) |
| T069 | M-R5-39, D-10 | @390 **dark** more sheet: `#cpMoreSheet` (panel) computed `background-color` === token **`--cp-surface`** |
| T049 | M-R5-25 | 320/360 in viewport + hittable. **375, 390, 420**: label visible, `font-size>0`, `scrollWidth<=clientWidth`. **≤360**: accName fallback only if labels hidden |
| T050 | M-R5-26 | Badge edge (if not covered by T019) |
| T051 | M-R5-27 | 1023 vs 1024 chrome |
| T052 | M-R5-28 | settings/security → more active |
| T053 | M-R5-29 | Reports row: layer closed, `data-nav-active=reports`, more active, **focus on page title**. Logout → login |
| T054 | M-R5-30 | Reload on reports |
| T055 | M-R5-31 | Token probes |
| T056 | M-R5-32 | Theme row on open |
| T057 | — | `forcedColors: 'active'` bar |
| T058 | M-R5-33 | Sidebar badge vs base probe |
| T059 | — | Filter PrR5 — expect **RED** |

---

## Phase 2 — GREEN product (**T130–T139**)

- [ ] T130 `index.html` — **`:root --cp-safe-bottom` only**; `#navBottomNav` `padding-bottom: var(--cp-safe-bottom)`; drop `max-height: 64px` crush; pad **8** gap **4** tabs **48**; **`#appMainScroll` `calc(88px + var(--cp-safe-bottom))`**; tabindex; forced-colors; more-panel surface hook if CSS-side
- [ ] T131 `app.js` `navBuildBottomNav` / `navSyncBottomNav`
- [ ] T132 `app.js` `navOpenMoreSheet` — `cpCustom({ cancelOnly: true, isNavMoreSheet: true, … })`; `onClose(reason, meta)` sidebar/title focus **only** if `meta.desktopNavFocus`; id on `#cpLayerRoot .cp-panel`
- [ ] T133 `app.js` `navPaintBadge`
- [ ] T134 `cp-layer.js` `cpCustom` — `cancelOnly`, scoped focus (R3-1), `isNavMoreSheet` on internal layer, `onClose(reason, meta)` / `desktopNavFocus` (R4-1/R4-2)
- [ ] T135 `cp-layer.js` `setPageInert` + `#navBottomNav`
- [ ] T136 `cp-layer.js` `closeActive` — inert lift (Q4); no public `skipOpenerFocus` for more dismiss
- [ ] T137 `cp-layer.js` `syncLayerPresentationForViewport` — `desktopNavFocusAfterClose` + more-only ≥1024 (option a); clear flag when close skipped (`layer.busy` before or `active` after; `closeActive` returns void)
- [ ] T138 `cp-layer.js` handle after `clearPanel`
- [ ] T139 PrR5 filter **GREEN**

---

## Phase 3 — Regression

- [ ] T060 W1_T13 / T16 / T30 — selectors only; same behaviour
- [ ] T061 Other Wave1 if needed
- [ ] T062 **T004** again @390/768
- [ ] T063 Filter Wave1+PrR5 green
- [ ] T064 `scripts/agent/test.sh all`

---

## Phase 4 — Screenshots

- [ ] T070 Nav visual QA per 00 §8 subset (390/768 bottom nav + more sheet, light+dark) + 599; `Path.GetTempPath()` when env unset

---

## Phase 5 — Mutants

- [ ] T080 M1–M12, M-R5-13..39, REG — local inject, RED, revert
- [ ] T081 diff ⊆ allow-list

**STOP**: No implementation until `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav`.
