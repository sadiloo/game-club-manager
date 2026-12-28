# Implementation Plan: PR-R5 OD-06 mobile BottomNav + «بیشتر» sheet

**Branch**: `cursor/batch01-pr-r5-mobile-bottomnav` | **Date**: 2026-12-29 (r3) | **Spec**: [spec.md](./spec.md)

**Input**: UX handoff + clarifications + Stage 2 review `stage2/REPORT.md` sha256 `14de1bd2b41a092ff0ab45bd6861fc0cffd2b79a1b953fcff42f9227b8920048`.

**Stage**: `plan` + `tasks` (r3). **STOP before implement.** **NO PR** this push.

**Base**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

---

## Merge order (PR-R1 then PR-R5)

1. **PR-R1** (`cursor/batch01-pr-r1-voidasync`) merges first (void copy + buffet checkbox UI).
2. **PR-R5** rebases onto `main` **after** PR-R1, before implementation push.
3. **Conflict rule**: no drive-by reformat in `cp-layer.js`. PR-R1 checkbox branch ~1371–1382 is **off limits** for PR-R5 edits except reading for context.
4. **Post-rebase gate** (see `tasks.md` T004): PR-R1 void UI tests (checkbox default ON, 409 dialog) at **390** and **768** must pass in the rebased branch.

---

## Summary

Stage 3 will:

1. Fix bottom nav order/labels/ARIA (Q2/Q5/Q7); typography **11/16 Bold**; tab radius **8px** (UX §4.2/4.5).
2. Replace `navOpenMoreSheet` + **`cpCustom({ cancelOnly: true, cancelLabel: 'بستن', … })`** (BL-1): Q1 rows, Q3 theme, «خروج»; focus first row; footer **only** [«بستن»].
3. **BL-2**: `panel.id = 'cpMoreSheet'` only while more layer open; clear on close.
4. **BL-3**: `syncLayerPresentationForViewport` — 600 conversion preserves DOM + focus; **≥1024 closes more only**; focus → sidebar item or page title.
5. **Q4**: remove nav CSS hide; `setPageInert` includes `#navBottomNav`; lift inert before focus return.
6. **`PrR5Od06MobileBottomNavTests.cs`**: Phase 1 RED facts for **M1–M12 (strengthened) + M-R5-13..M-R5-33** (locked in § Behavioural mutant table).
7. Update `VariantCWave1Tests` **`W1_T13` / `W1_T16` / `W1_T30`** selectors only; keep behaviour.

---

## BL fixes (precise)

### BL-1 — `cpCustom.cancelOnly` (away from checkbox branch)

**Touch**: `cpCustom` (~1612–1706), **before** `buildFooter` call — add branch when `options.cancelOnly === true`:

- Append footer via `buildFooter(null, options.cancelLabel || "بستن", …, { cancelOnly: true })` (same pattern as `renderPickContent` ~1753).
- **Do not** render `[data-cp="primary"]`.
- Initial focus: if `options.initialFocusSelector` provided, use it; else `mountApi.body.querySelector('button')` (more sheet passes first destination row).
- PR-R1 checkbox code in form renderer ~1371–1382: **unchanged**.

**Test**: Phase 1 **T033** / killer **M-R5-21**.

### BL-2 — `cpMoreSheet` id

**Touch**: `app.js` `navOpenMoreSheet` — in `cpCustom` `onMount`: set `mountApi.panel` or direct `panel.id = "cpMoreSheet"`; in `onClose` / layer `onClosed`: `panel.removeAttribute('id')`.

**Do not** set id in `showChrome` globally.

**Test**: **T034** / **M-R5-22**.

### BL-3 — Resize / ≥1024

**Touch**: new `syncLayerPresentationForViewport` + `resize` listener bound once in `ensureDom` (~228–268).

| Event | Behaviour |
| --- | --- |
| Width crosses **600** while **more** open | Toggle `cp-mode-sheet` + handle count (1 below, 0 at/above 600). **Same** row DOM; `document.activeElement` unchanged if still connected. |
| Width **≥1024** while **more** open | `closeActive` on more layer only; bottom nav hidden by CSS; sidebar shown; focus `#navMenu .nav-item[data-nav-target="${pageId}"]` or `#appHeader h1` / `#navPageTitle`. |
| Width **≥1024** while **non-more** layer open (void form, confirm, danger) | **No auto-close.** Only run sheet↔dialog swap if applicable at 600 (void form uses cpForm — existing rules). |

Layer identity: more layer sets `layer.kind = 'more'` or `layer.isNavMoreSheet = true` from `navOpenMoreSheet`.

**Tests**: **T035** / **M-R5-14**; **T036** / **M-R5-15** (+ non-more confirm stays open).

---

## Code touch regions

### `index.html`

- `#navBottomNav` block (~451–513): Q5 bar, **font-size 11px**, line-height 16px, font-weight 700; **border-radius 8px** on `.nav-bottom-tab`; badge `#navPendingBadgeBottom` only (Q6); `forced-colors` rule for active `::before`.
- **Delete** `body.cp-layer-open #navBottomNav` (~457).
- `.cp-more-sheet-*` row styles (Q1).
- Preserve `@media (max-width: 360px) { .nav-bottom-tab { font-size: 0 } }` with tab `aria-label` / accessible names set in JS.

### `app.js` (~9419–9650 nav block)

- `navBuildBottomNav`, `navSyncBottomNav`, `navPaintBadge`, `navOpenMoreSheet` (cpCustom + cancelOnly), theme label sync, `aria-haspopup="dialog"`, `aria-controls`, `aria-expanded`.

### `cp-layer.js`

| Region | PR-R5 change |
| --- | --- |
| `ensureDom` init | `resize` → `syncLayerPresentationForViewport` |
| `setPageInert` ~286–302 | include `#navBottomNav` |
| `appendSheetHandleIfMobile` / `prependSheetHandleIfMobile` ~500–524 | idempotent single handle |
| `showChrome` / `hideChrome` / `clearPanel` ~496–565 | handle after clear; **do not** set cpMoreSheet id here |
| `closeActive` ~567–589 | inert lift before opener focus (Q4) |
| `cpCustom` ~1612–1706 | **additive `cancelOnly`** + `initialFocusSelector` / body-first focus — **not** in ~1371–1382 checkbox branch |
| `renderPickContent` ~1709+ | **No PR-R5 edits** |

---

## Test strategy

- **Red-first**: Phase 1 tasks **T010–T058** in `tasks.md` (one RED fact per locked killer where feasible; some facts cover multiple mutants).
- Playwright only for layout/focus/resize; optional jsdom **T021** is supplementary, **not** a killer.
- Screenshots: F1–F14 + **599** (F8); dir = `OPERATOR_PANEL_SCREENSHOT_DIR` or `Path.GetTempPath()/checkpoint-pr-r5-od06-screenshots`.
- **Forced-colors**: one fact with `forcedColors: 'active'` for active-tab bar (Q5).

---

## Behavioural mutant table (locked)

Inject locally; revert before commit. Killers = Phase 1 facts unless noted.

| ID | Mutant | Killer (behavioural) |
| --- | --- | --- |
| M1 | Swap pending/customers in `navBuildBottomNav` | **T011**: at 320, 390, 768, 1023, **both** roles — 5 labels `[سالن, در انتظارها, مشتریان, شیفت و صندوق, بیشتر]`; `getBoundingClientRect().left` strictly **decreasing** (سالن rightmost). |
| M2 | Label «شیفت» | **T012**: exact «شیفت و صندوق» on `[data-nav-target=shift]`, both roles. |
| M3 | Restore `body.cp-layer-open #navBottomNav { display:none }` | **T037**: at 390 **and** 768, open **more** and a **confirm/danger** layer; nav `display:flex`, rect unchanged vs pre-open; inert effective (focus/Tab cannot activate nav; click does not change `data-nav-active`). |
| M4 | Remove 3px `::before` | **T013**: active tab `getComputedStyle(btn,'::before')` → content≠none, height 3px, bg=resolved `--cp-primary`, position absolute, inset L/R ≈8px; inactive no pseudo; active tab height equals inactive. |
| M5 | `aria-current="false"` | **T014**: inactive `hasAttribute('aria-current')===false`; exactly one `aria-current=page`. |
| M6 | Badge `--cp-danger` on bottom badge | **T018** + **T058**: bottom badge matches `--cp-error-dot`/`--cp-on-primary` light+dark; sidebar `#navPendingBadge` unchanged (**M-R5-33**). |
| M7 | Manager rows for operator | **T015**: operator 390+768 row texts order `[گزارش‌ها و فاکتورها, تم…, خروج]`; no «نرخ‌ها و تنظیمات» nor «کاربران و امنیت». |
| M8 | Skip handle on 2nd open | **T038**: 390 open more → Esc → open → open; `.cp-sheet-handle` count **1** each time. |
| M9 | Theme closes sheet | **T039**: toggle theme — layer open, `data-theme` flips, label تم تیره↔تم روشن, `activeElement` theme row, handle count 1. |
| M10 | `aria-label` «ناوبری پایین» | **T016**: `aria-label === 'ناوبری اصلی'`; `#navMenu` still «بخش‌های پنل». |
| M11 | Handle at 600 / no sheet geometry | **T017** + **M-R5-13**: 599 sheet bottom≈innerHeight; 600 centred dialog, no handle. |
| M12 | `aria-current` on more when only expanded | **T040**: open more from hall — hall `aria-current=page`, more none, `aria-expanded=true`; after close `aria-expanded=false`. |
| M-R5-13 | Drawer/centered below 600 | **T041**: 390+599 `#cpMoreSheet` bottom≈innerHeight, full width, rounded top; `role=dialog`, `aria-modal=true`. |
| M-R5-14 | Resize 600 loses content/focus | **T035**: open 390, focus theme row → resize 768 → no handle, same rows, focus theme row → resize 390 → one handle, focus preserved. |
| M-R5-15 | ≥1024 closes wrong layer | **T036**: more@768→1024 layer closed, sidebar focus; confirm@768→1024 **stays open**. |
| M-R5-16 | Focus trap / dismiss | **T042**: Tab wrap, Esc/scrim/بستن/× → focus «بیشتر», nav not inert. |
| M-R5-17 | History / Back | **T043**: `goBack` closes sheet; Esc then Back no stale reopen. |
| M-R5-18 | Focus before inert lift | **T044**: spy `focus` — more button focused only after inert cleared. |
| M-R5-19 | Primary tabs in sheet | **T045**: no سالن/… rows; reports present; no wave2 module labels. |
| M-R5-20 | Manager row order | **T046**: manager 390 rows by `rect.top` order per Q1. |
| M-R5-21 | Primary تأیید / wrong focus | **T033**: footer buttons == [بستن]; open `activeElement` first destination row. |
| M-R5-22 | cpMoreSheet id leak | **T034**: after more, open confirm — panel **without** id cpMoreSheet. |
| M-R5-23 | role=tab / missing aria | **T047**: no tablist/tab roles; more `aria-haspopup=dialog`, `aria-controls=cpMoreSheet`. |
| M-R5-24 | &lt;44px / safe-area | **T048**: tabs ≥44×44; CDP safe-area bottom → nav padding matches inset. |
| M-R5-25 | 320 clipping | **T049**: 320/360 in viewport; 375+ label visible or accName = label. |
| M-R5-26 | Badge edge cases | **T050**: 0 hidden; 3 → «۳» + name pattern; &gt;99 → «۹۹+»; aria-live polite. |
| M-R5-27 | ≥1024 chrome | **T051**: 1024+1440 nav hidden with layer open; sidebar theme only; header theme hidden. |
| M-R5-28 | More active on settings/security | **T052**: `navGo('settings'|'security')` → more active chrome. |
| M-R5-29 | Pick navigates | **T053**: reports row → `data-nav-active=reports`; logout → login. |
| M-R5-30 | Reload restore | **T054**: reports + reload → more `aria-current=page`. |
| M-R5-31 | Raw hex | **T055**: computed colours match token probes (W1_T32 pattern) light+dark. |
| M-R5-32 | Theme row sync | **T056**: dark + open more → «تم روشن»; no aria-pressed; header toggle still works. |
| M-R5-33 | Sidebar badge recoloured | **T058**: 1440 sidebar badge colours unchanged from baseline snapshot. |

---

## Project structure (Stage 3 allow-list)

```text
specs/061-pr-r5-od-06-mobile-bottomnav/**
src/GameClub.Server/wwwroot/operator/index.html
src/GameClub.Server/wwwroot/operator/app.js
src/GameClub.Server/wwwroot/operator/cp-layer.js
tests/GameClub.Server.Tests/PrR5Od06MobileBottomNavTests.cs
tests/GameClub.Server.Tests/VariantCWave1Tests.cs
tests/GameClub.Server.Tests/OperatorPanelNavRedesignTests.cs
tests/GameClub.Server.Tests/OperatorPanelRedesignScreenshotTests.cs
tests/GameClub.Server.Tests/VariantCExitMatrixTests.cs
tests/GameClub.Server.Tests/VariantCWave2ExitMatrixTests.cs
tests/GameClub.Server.Tests/OperatorPanelPlaywrightHelper.cs
tests/GameClub.Server.Tests/*Void* / PR-R1 UX-019A UI tests  # gate only, no edits unless selector drift
```

**Forbidden**: server product `.cs`, migrations, installer, workflows, `PackageRemoval*.cs`.

---

## Constitution check (r3)

| Gate | Status |
| --- | --- |
| BL-1..BL-4 addressed | PASS (this revision) |
| Mutants M1–M12 + M-R5-13..33 locked | PASS |
| PR-R1 void gate at 390/768 | PASS (T004) |
| W1_T13/T16/T30 preserved | PASS (Phase 3 T060–T062) |
| No implement this push | PASS |
