# Implementation Plan: PR-R5 OD-06 mobile BottomNav + «بیشتر» sheet

**Branch**: `cursor/batch01-pr-r5-mobile-bottomnav` | **Date**: 2026-12-29 (**r4**) | **Spec**: [spec.md](./spec.md)

**Input**: clarify answers + Stage 2 `stage2/REPORT-r3.md` sha256 `317372a6f0784ccd13d035349e62b8d05a55e64dfb832bce7a663d4a1a22e340`.

**Stage**: plan + tasks (r4). **STOP before implement.**

**Base**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

---

## Merge order (PR-R1 then PR-R5)

1. PR-R1 merges first. PR-R5 rebases after.
2. PR-R1 checkbox branch ~1371–1382: **off limits** for PR-R5.
3. **T004** / **T062**: PR-R1 void UI tests @390/768 — **do not edit PR-R1 test sources** from PR-R5.

---

## R3-1 — `cpCustom.cancelOnly` + scoped initial focus

**Touch**: `cpCustom` (~1612–1706), not ~1371–1382.

- `cancelOnly: true` → `buildFooter(..., { cancelOnly: true })`, label **بستن**, no `[data-cp="primary"]`.
- **Initial focus**:
  - If `cancelOnly === true` **or** `initialFocusSelector` is set: focus `initialFocusSelector` match, else first `button` in `mountApi.body` (more sheet).
  - **Else** (all existing callers): unchanged — `panel.querySelector('input:not([disabled]), button[data-cp="primary"]:not([disabled]), button[data-cp="cancel"]')` (~1700).
- Regression: **T023** — «جدول سطح‌ها» `cpCustom` (`app.js:3307`, `wide`, `primaryDisabled`) → same `document.activeElement` as base `8817b74f` (first focusable input in ladder body).

**More sheet**: `cpCustom({ cancelOnly: true, …, initialFocusSelector: '[data-nav-more-dest]' })` or first row button class. Killer **T033** / **M-R5-21**.

---

## R3-2 — `cpMoreSheet` id + layer flag

- `layer.kind` remains **`"custom"`** (cp-layer key handling). Set **`layer.isNavMoreSheet = true`** only for «بیشتر».
- Id: `document.querySelector('#cpLayerRoot .cp-panel').id = 'cpMoreSheet'` in `onMount`; `removeAttribute('id')` in `onClose` / `onClosed`. **No** `mountApi.panel` (not exposed).
- Killer **T034** / **M-R5-22** (full text in mutant table).

---

## R3-2 — Resize / ≥1024 close + focus (BL-3)

| Event | Behaviour |
| --- | --- |
| Cross **600** while `isNavMoreSheet` | Same DOM; preserve `activeElement` if connected; handle 1 (&lt;600) or 0 (≥600). |
| **≥1024** while `isNavMoreSheet` | Close that layer only; non-more layers (void cpForm, confirm, danger) **stay open**. |
| Focus after ≥1024 more close | In **`options.onClose`** of more `cpCustom` (runs after `layer.onClosed`, after `closeActive` `opener.focus()` in `finish`), **or** `closeActive(..., { skipOpenerFocus: true })` on resize path — then focus `#navMenu .nav-item[data-nav-target="${pageId}"]` if visible, else `#navPageTitle` / `#appHeader h1` (**must** have `tabindex="-1"`). |

**T036** / **M-R5-15**: after resize 768→1024, **wait** for history state / layer hidden (e.g. `WaitForFunctionAsync` on no `#cpMoreSheet`, not `Task.Delay`); `activeElement` === sidebar item for current page — cases **`hall`** (primary) and **`reports`** (more-page). Confirm layer @768→1024 still open (optional void/danger if cheap).

---

## Code touch regions (summary)

- `index.html`: nav CSS; `#navPageTitle` / `#appHeader h1` `tabindex="-1"` for focus fallback.
- `app.js`: nav block; `navOpenMoreSheet` sets `isNavMoreSheet` on layer object in `onMount` hook pattern.
- `cp-layer.js`: `setPageInert`, handles, `syncLayerPresentationForViewport`, `closeActive` (+ optional `skipOpenerFocus`), scoped `cpCustom` focus + `cancelOnly`; optional `closeActive` opts for resize.

---

## Behavioural mutant table (locked — r4)

Phase 1 task IDs in **tasks.md**. Inject mutants locally; revert before commit.

| ID | Mutant | Killer |
| --- | --- | --- |
| M1 | Swap pending/customers | **T011**: 320/390/768/1023, both roles; labels `[سالن, در انتظارها, مشتریان, شیفت و صندوق, بیشتر]`; tab `.left` strictly decreasing. |
| M2 | «شیفت» label | **T012**: exact «شیفت و صندوق», both roles. |
| M3 | Restore nav hide CSS | **T037**: more + confirm/danger @390/768; nav `display:flex`, rect stable; inert blocks focus/click. |
| M4 | Remove 3px bar | **T013**: `::before` content≠none, height 3px, bg `--cp-primary`, absolute, inset L/R ≈8px; inactive none; height parity. |
| M5 | `aria-current="false"` | **T014**: inactive lack attribute; exactly one `page`. |
| M6 | Badge `--cp-danger` bottom | **T018** + **T058**: bottom `--cp-error-dot`/`--cp-on-primary` L+D; sidebar badge colours vs **base** probe @1440. |
| M7 | Manager rows for operator | **T015**: operator 390+768; order [گزارش‌ها و فاکتورها, تم…, خروج]; no manager-only labels. |
| M8 | Skip handle on reopen | **T038**: 390 Esc×2 reopen; handle count **1** each open. |
| M9 | Theme closes sheet | **T039**: theme flip, label swap, focus on theme row, handle count 1. |
| M10 | Wrong nav aria-label | **T016**: `ناوبری اصلی`; `#navMenu` unchanged. |
| M11 | Handle/geometry | **T017**: 599 handle+sheet bottom; 600 no handle+centred. |
| M12 | aria-current on open more | **T040**: hall stays `page`; more `expanded` only. |
| M-R5-13 | Not bottom sheet &lt;600 | **T041**: 390+599 `#cpMoreSheet` geometry, `dialog`, `aria-modal`. |
| M-R5-14 | Resize loses focus | **T035**: 390↔768 theme row focus + handles. |
| M-R5-15 | Wrong ≥1024 close/focus | **T036**: more closes, focus **exact** sidebar item after history settled — **hall** + **reports**; confirm stays open @1024. |
| M-R5-16 | Trap/dismiss | **T042**: on open, focus **inside** sheet (first row or title). **Separate** facts or steps: Esc, scrim, footer «بستن», header × — each closes and `activeElement` === more button; nav not inert after. Tab wrap first↔last. |
| M-R5-17 | History | **T043**: `goBack` closes sheet, URL `/operator/`, `#app` visible. After **Esc** close: same URL, `#app` visible, `history.length` === pre-open. After **scrim** close: same three asserts. Then Esc + Back: sheet does not reopen; length unchanged. |
| M-R5-18 | inert before focus | **T044**: focus spy order. |
| M-R5-19 | Tabs in sheet | **T045** (+ T015). |
| M-R5-20 | Manager order | **T046**: `rect.top` order Q1; «بستن» last; no Figma note text in DOM. |
| M-R5-21 | Footer/focus | **T033**: footer text buttons == [بستن]; open focus first destination row. |
| M-R5-22 | Id lifecycle | **T034**: while open — visible `#cpMoreSheet`, `role=dialog`, more `aria-controls` resolves to that node. After close → confirm layer: **no** id. Repeat leak check after **Back** close and after **≥1024** resize close. |
| M-R5-23 | ARIA roles | **T047**. |
| M-R5-24 | 44×44 + safe-area | **T048** (CDP safe-area or skip note in test if CDP unavailable — prefer CDP in CI Chromium). |
| M-R5-25 | Clipping | **T049**: 320/360 tabs in viewport, hittable. **375, 390, 420**: label `font-size > 0`, `scrollWidth <= clientWidth` (not truncated). **≤360 only**: if `font-size:0`, `computedName` / `aria-label` === full Persian tab label. |
| M-R5-26 | Badge | **T019** / **T050**. |
| M-R5-27 | Desktop chrome | **T051**: 1023 bottom nav visible, sidebar hidden; 1024+ inverse; header theme hidden desktop. |
| M-R5-28 | settings/security active | **T052**. |
| M-R5-29 | Navigate from sheet | **T053**: click گزارش‌ها → layer **closed**, `data-nav-active=reports`, more tab active chrome, `activeElement` === destination page title (`#navPageTitle` or `#appHeader h1`). Logout → login. |
| M-R5-30 | Reload | **T054**. |
| M-R5-31 | Tokens | **T055**. |
| M-R5-32 | Theme row | **T056**. |
| M-R5-33 | Sidebar badge | **T058**: colours vs base-commit probe, not post-mutant snapshot. |
| REG | cpCustom focus regression | **T023**: ladder table dialog initial focus unchanged from base. |

---

## Phase numbering

- **Phase 1** tests: **T010–T059** (unique).
- **Phase 2** product: **T130–T139** (no collision with Phase 1).

---

## Project structure (Stage 3 allow-list)

```text
specs/061-pr-r5-od-06-mobile-bottomnav/**
src/GameClub.Server/wwwroot/operator/index.html
src/GameClub.Server/wwwroot/operator/app.js
src/GameClub.Server/wwwroot/operator/cp-layer.js
tests/GameClub.Server.Tests/PrR5Od06MobileBottomNavTests.cs
tests/GameClub.Server.Tests/VariantCWave1Tests.cs
tests/GameClub.Server.Tests/OperatorPanel*.cs / VariantC*ExitMatrix*.cs  # PR-R5 may update
# PR-R1 UX-019A / void UI test sources: RUN for T004/T062 only — PR-R5 MUST NOT edit
```

**Forbidden**: server product `.cs`, migrations, **editing PR-R1 test files**, `PackageRemoval*.cs`.

---

## Constitution check (r4)

| Gate | Status |
| --- | --- |
| R3-1..R3-3 | Addressed this revision |
| Phase 2 renumbered T130+ | PASS |
| PR-R1 tests read-only | PASS |
| T004/T062 unchanged | PASS |
| No implement this push | PASS |
