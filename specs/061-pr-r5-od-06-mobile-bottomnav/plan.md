# Implementation Plan: PR-R5 OD-06 mobile BottomNav + «بیشتر» sheet

**Branch**: `cursor/batch01-pr-r5-mobile-bottomnav` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**: UX handoff + clarify answers in `spec.md` § Clarifications (`batch-01-pr-r1-copy-and-pr-r5-clarifications.md` sha256 `f6e4cfac151c9b70571cff5c4fe6b5abfbeede90f394a9d7597a7b3135bac010`).

**Stage**: `plan` + `tasks` only. **STOP before implement.** **NO PR** this push.

**Base**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

---

## Merge order (PR-R1 then PR-R5)

1. **PR-R1** (`cursor/batch01-pr-r1-voidasync`) merges to `main` first. That lane adds UX-019A void copy and LD-05 buffet checkbox UI; it may add **checkbox helper support** and void-specific styling in `wwwroot/operator/cp-layer.js` / `index.html` / `app.js` (void form only).
2. **PR-R5** implementation **rebases** onto `main` **after** PR-R1 merges, **before** PR-R5’s final implementation push.
3. **Conflict rule**: Do **not** reformat, rename, or move unrelated `cp-layer.js` code. Apply PR-R5 edits as **minimal hunks** in the regions listed below. If PR-R1 touched the same function, **merge intent**: keep PR-R1 void/checkbox behaviour; layer PR-R5 inert/resize/more-sheet behaviour on top.
4. PR-R5 does **not** implement PR-R1 void/copy/checkbox requirements.

---

## Summary

On base `8817b74f`, bottom nav tab order and shift label are wrong; «بیشتر» uses generic `cpPick` without theme row; opening layers hides the bottom nav via CSS; active-tab and badge tokens differ from clarified UX.

Stage 3 (after `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav`) will:

1. Rebuild `navBuildBottomNav` order/labels/ARIA per Q2/Q5/Q7.
2. Replace `navOpenMoreSheet` with a **dedicated cp-layer surface** (`id="cpMoreSheet"`, `aria-controls` target) rendering Q1 rows + Q3 theme row (not generic `cp-pick-row` styling).
3. Adjust `index.html` CSS: remove nav hide on `cp-layer-open`; 3px active indicator; bottom-nav-only badge tokens; `.cp-more-*` row styles.
4. Patch `cp-layer.js` only in listed regions: `setPageInert`, sheet handle + mode at 600px, resize container swap, `closeActive` focus lift order (Q4).
5. Add `PrR5Od06MobileBottomNavTests.cs` (red-first Playwright) and optional `pr-r5-od06-bottom-nav-selftest.mjs`; update Wave 1 tests / screenshot tests where Q2/Q5 change expectations.
6. Keep **Wave 1 + Wave 2** green via targeted assertion updates (tab order, labels, layer+nav stacking), not skipped tests.

---

## Technical context

| Item | Value |
| --- | --- |
| UI | `src/GameClub.Server/wwwroot/operator/{index.html,app.js,cp-layer.js}` |
| Tests | `tests/GameClub.Server.Tests/*` Playwright (`[Collection("server")]`), optional Node selftest |
| Host | `GameClubWebApplicationFactory`, `http://panel.test` route pattern |
| Screenshots | `OPERATOR_PANEL_SCREENSHOT_DIR` or `Path.Combine(Path.GetTempPath(), "checkpoint-pr-r5-od06-screenshots")` |
| CI | Linux `scripts/agent/test.sh all` — net10.0 |
| Forbidden | Any `src/**/*.cs` product code, migrations, kiosk, workflows |

---

## Clarifications applied (routing)

| ID | Plan consequence |
| --- | --- |
| Q1 | Custom more-sheet DOM + CSS; `#appHeaderThemeToggle` untouched; no extra separator line |
| Q2 | Tab/sheet rules for all widths &lt;1024; sheet vs dialog by 600px; resize + 1024 close |
| Q3 | Theme row visible text = accessible name; no `aria-pressed` |
| Q4 | Drop `body.cp-layer-open #navBottomNav` rule; extend inert to `#navBottomNav` |
| Q5 | 3px `::before` bar; font-weight 700 labels; `aria-expanded` on more only when open |
| Q6 | `#navPendingBadgeBottom` tokens only; pending tab accessible name pattern |
| Q7 | `aria-label="ناوبری اصلی"` on `#navBottomNav` |

---

## Code touch regions (exact — no drive-by edits)

### `index.html`

| Region | Change |
| --- | --- |
| `#navBottomNav` / `.nav-bottom-tab` / `.nav-bottom-tabs` rules (~451–513) | Q5 active bar, weight 700, badge `#navPendingBadgeBottom` only (Q6), button semantics (drop tablist presentation if present) |
| `body.cp-layer-open #navBottomNav` (~457) | **Delete** rule (Q4) |
| New block `.cp-more-sheet-*` / `#cpMoreSheet` | Q1 row chrome (dest / theme / logout) |
| `@media (max-width: 1023px)` nav block (~484–498) | Unchanged breakpoints (Q2) |

### `app.js`

| Function / symbol | Change |
| --- | --- |
| `navBuildBottomNav` | Tab array order hall→pending→customers→shift(شیفت و صندوق)→more; remove `role="tab"`; wire `aria-controls`, `id` on more btn; Q7 via static HTML or sync |
| `navSyncBottomNav` | Q5: remove `aria-current="false"`; set `aria-expanded` on more; pending tab accessible name (Q6) |
| `navOpenMoreSheet` | Replace `cpPick` with `cpCustom` (or thin wrapper): build Q1 rows, `panel.id = cpMoreSheet`, theme row Q3, logout, existing close; on row pick → `navGo` + close; theme uses `cpThemeToggle` |
| `navPaintBadge` | Q6 pattern on pending **tab button** accessible name (not only badge span) |
| `cpThemeInit` / theme label helper | Sync theme row label when sheet open (Q3); no change to `#appHeaderThemeToggle` markup |
| `NAV_MORE_PAGES` | Keep; drive «بیشتر» active state (Q5) |

**Do not** edit void invoice, billing, wave2 CRUD, or PR-R1 void regions in `app.js`.

### `cp-layer.js` (minimal hunks — avoid PR-R1 void/checkbox areas)

| Function / area | Lines (approx, base `8817b74f`) | PR-R5 change |
| --- | --- | --- |
| `setPageInert` | ~286–302 | Also set `inert` + `aria-hidden` on `#navBottomNav` when present (Q4) |
| `appendSheetHandleIfMobile` / `prependSheetHandleIfMobile` | ~500–524 | Used for all layers &lt;600; ensure exactly one handle; re-run on resize |
| `showChrome` | ~544–556 | After handle: optional `panel.id` preserved when host sets `cpMoreSheet` via cpCustom |
| `hideChrome` / `clearPanel` | ~496–498, ~558–565 | Ensure handle re-applied after clear when width &lt;600 (AC-NV3) |
| `closeActive` | ~567–589 | If opener is more-tab: `setPageInert(false)` **before** `opener.focus()` (Q4) |
| **New** `syncLayerPresentationForViewport` + `resize` listener | Near `ensureDom` init (~228–268) | Q2: toggle `cp-mode-sheet` / handle at 600; at ≥1024 close active non-desktop layer and move focus per Q2 |
| `renderPickContent` | ~1709+ | **No change** for PR-R5 more sheet (custom mount in app.js) unless shared helper extracted without moving void form code |

**PR-R1 expected overlap**: void `cpForm` checkbox helper rendering (~form field builder in cp-layer). PR-R5 must **not** modify checkbox field builder except incidental shared `setPageInert` / `showChrome` hooks.

---

## Test strategy

### Red-first order

1. Add failing facts in `PrR5Od06MobileBottomNavTests.cs` for tab order (RTL DOM order), labels, Q6 badge CSS vars, Q4 nav display flex while layer open, Q2 handle at 599 vs none at 600, operator/manager sheet rows.
2. Optional Node `pr-r5-od06-bottom-nav-selftest.mjs` for pure `navBuildBottomNav` order without Playwright (load html+app+cp-layer in jsdom).
3. Implement UI → GREEN.
4. Update `VariantCWave1Tests` only where they encoded old tab order or nav-hidden-on-layer.
5. `scripts/agent/test.sh all` must stay green.

### Screenshot frames (light + dark each)

Directory: `$OPERATOR_PANEL_SCREENSHOT_DIR` or `Path.GetTempPath()/checkpoint-pr-r5-od06-screenshots`.

Align UX §8 + clarify §4:

| # | Frame |
| --- | --- |
| F1 | 390px operator hall — bottom nav order + «شیفت و صندوق» |
| F2 | 390px manager hall — same |
| F3 | 390px pending badge count &gt; 0 |
| F4 | 390px pending badge count 0 (hidden) |
| F5 | 390px operator more sheet open + handle |
| F6 | 390px manager more sheet + manager destinations |
| F7 | 320px labels / a11y (visible or aria-label) |
| F8 | 599px boundary sheet |
| F9 | 600px boundary dialog (no handle) |
| F10 | 768px tablet bottom nav + more dialog |
| F11 | 1023px tablet |
| F12 | 1440px desktop sidebar, no bottom nav |
| F13 | Keyboard focus active tab + inside sheet |
| F14 | Reports page → «بیشتر» shows active chrome |

Implement in `PrR5Od06MobileBottomNavTests` and/or extend `OperatorPanelRedesignScreenshotTests` / `VariantCExitMatrixTests` capture helpers.

---

## Behavioural mutant table

| ID | Mutant (inject locally, revert before commit) | Killer test |
| --- | --- | --- |
| M1 | Swap `pending` and `customers` in `navBuildBottomNav` | RTL order fact |
| M2 | Shift label «شیفت» | Label assertion AC-NV14 |
| M3 | Restore `body.cp-layer-open #navBottomNav { display:none }` | Q4 layer-open nav still `display:flex` |
| M4 | Remove 3px `::before` on active tab | Computed content/height probe |
| M5 | Leave `aria-current="false"` | Attribute absent on inactive tabs |
| M6 | Badge `--cp-danger` on bottom badge | Computed `background-color` token match |
| M7 | Show settings row for operator in sheet | W1_T16-style assert |
| M8 | Skip `prependSheetHandleIfMobile` on second open | Handle count after two opens |
| M9 | Theme toggle closes sheet | Layer stays open after click |
| M10 | `aria-label` «ناوبری پایین» | Q7 assert |
| M11 | Sheet at 600px still has handle | Width 600 dialog mode |
| M12 | Opening more sets `aria-current` on more without route change | Q5 route vs expanded |

---

## Project structure (Stage 3 allow-list)

```text
specs/061-pr-r5-od-06-mobile-bottomnav/**
src/GameClub.Server/wwwroot/operator/index.html
src/GameClub.Server/wwwroot/operator/app.js
src/GameClub.Server/wwwroot/operator/cp-layer.js
tests/GameClub.Server.Tests/PrR5Od06MobileBottomNavTests.cs
tests/GameClub.Server.Tests/Scripts/pr-r5-od06-bottom-nav-selftest.mjs   # optional
tests/GameClub.Server.Tests/VariantCWave1Tests.cs                        # if needed
tests/GameClub.Server.Tests/OperatorPanelNavRedesignTests.cs             # if needed
tests/GameClub.Server.Tests/OperatorPanelRedesignScreenshotTests.cs      # if needed
tests/GameClub.Server.Tests/VariantCExitMatrixTests.cs                   # if needed
tests/GameClub.Server.Tests/VariantCWave2ExitMatrixTests.cs              # if needed
tests/GameClub.Server.Tests/OperatorPanelPlaywrightHelper.cs             # optional
```

**Forbidden**: `src/**/*.cs` (product), migrations, installer, workflows, `PackageRemoval*.cs`.

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec + clarify + plan + tasks only | PASS |
| Fence = `specs/061-*` this push | PASS |
| No server C# / migration | PASS (planned) |
| Q1–Q7 recorded verbatim | PASS |
| Merge order documented | PASS |
| Wave 1/2 kept green (update assertions) | Planned |
| No implement / NO PR this push | PASS |