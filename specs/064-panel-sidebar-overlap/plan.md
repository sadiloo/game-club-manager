# Implementation Plan: Desktop sidebar header overlaps nav

**Branch**: `cursor/panel-sidebar-overlap-fix` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Plan revision**: **r3 implemented** — addresses REPORT-r2 **BL-R2-1** (`/cursor/stores/bot/briefs/panel-sidebar-overlap/r1/REPORT.md`, sha256 `95a84b8759490b047a03a8c780ff992d1c545e734e5e9f709cdeff8f484086a0`). **GO** from develop/Ben on criteria below.

**Stage**: **implemented** (light route). Desktop scroll container: **`#appMainScroll`** (documented change vs base window).

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

Desktop sidebar overlap is caused by **fixed** `#appHeader` + `#navMenu { top: 96px }` while the real header bottom is **133–185px** on base. Stage 3 applies a **CSS-only grid** on `#app` (≥1024px) so `#navMenu` flows below `#appHeader` **without reparenting** and **without moving** `#navSidebarFooter` (48px from bottom). No selector changes; full per-item Playwright proofs + mutants **M-1′..M-7**.

## Technical context

| Item | Value |
| --- | --- |
| App files | `src/GameClub.Server/wwwroot/operator/index.html` only (desktop `@media (min-width: 1024px)` block) |
| Tests | `tests/GameClub.Server.Tests/PanelSidebarOverlapE2eTests.cs` (new); `OperatorPanelPlaywrightHelper` |
| Viewports | 1280×960 (primary), 1280×720, 1024×768, 390×844, 1023×768; forced-overflow case |
| CI | `FullyQualifiedName~PanelSidebarOverlap` + `VariantCWave1Tests.W1_T02c` (unchanged selector) |

---

## Proposed fix (locked — BL-1 / BL-2)

### Forbidden (r1 blocker)

- **No** moving `#appHeader`, `#navMenu`, or `#navSidebarFooter` into `#navSidebar` (`display: none !important` at ≤1023px, `aria-hidden="true"`).

### Required layout (≥1024px only)

1. Keep `#navSidebar` as the empty background scrim (`pointer-events: none`, `aria-hidden` unchanged).
2. Keep `#appHeader`, `#navMenu`, `#navSidebarFooter` as **direct children** of `#app` (preserves `#app > #appHeader` — F-3).
3. Extend existing `#app` grid (`index.html:352–353`):
   - Define **sidebar column** row template, e.g. `grid-template-rows: auto minmax(0, 1fr) auto` (exact values tuned in implement).
   - Assign `#app > #appHeader` → `grid-column: 1; grid-row: 1;` **`position: static`** (remove fixed `top/right`).
   - Assign `#app > #navMenu` → `grid-column: 1; grid-row: 2;` **`position: static`**, `overflow-y: auto`, `min-height: 0`; **remove** `top: 96px`, `bottom: 72px`, fixed positioning.
   - **`#navSidebarFooter`**: keep **`position: fixed; bottom: 48px`** (and current width/right/padding) **or** grid-row 3 with **equivalent** box (top ≈808, bottom ≈912 at 1280×960 on base). Do **not** let static footer sit flush on viewport bottom (r1 prototype moved +48px).
   - `#appMainScroll` and other main content stay `grid-column: 2`, spanning sidebar rows as today.
4. **`#appHeaderThemeToggle`**: leave `display: none` at ≥1024 (`:568–569`) — F-4.
5. **≤1023px** rules: **unchanged** (no edits to `#navBottomNav` or mobile header path).

All changes confined to the **`@media (min-width: 1024px)`** block in `index.html`.

### Explicit non-changes

- No typography/colour/spacing polish.
- No `app.js` / BottomNav / aria-label changes.

---

## Test plan (TDD — BL-3)

### Harness

`[Collection("server")]`, `OperatorPanelPlaywrightHelper`, `?nav=single`, Manager `1234` / Operator `1111`, `S3TestHelpers.ResetAsync`.

### Shared helper — `assertSidebarItemFullyReachable(item)`

Run **after** `item.scrollIntoView({ block: 'nearest' })` for **each** `.nav-item`:

```javascript
(item) => {
  const header = document.getElementById('appHeader');
  const footer = document.getElementById('navSidebarFooter');
  const menu = document.getElementById('navMenu');
  const ir = item.getBoundingClientRect();
  const vw = window.innerWidth, vh = window.innerHeight;
  if (ir.top < 0 || ir.left < 0 || ir.bottom > vh || ir.right > vw)
    return { ok: false, why: 'viewport' };
  const mr = menu.getBoundingClientRect();
  const menuClip = menu.scrollHeight > menu.clientHeight;
  if (ir.top < mr.top || ir.bottom > mr.bottom) return { ok: false, why: 'menu-clip' };
  const hr = header.getBoundingClientRect();
  const fr = footer.getBoundingClientRect();
  const intersects = (a, b) => a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
  if (intersects(ir, hr)) return { ok: false, why: 'header' };
  if (intersects(ir, fr)) return { ok: false, why: 'footer' };
  const hit = (x, y) => {
    const el = document.elementFromPoint(x, y);
    return el === item || item.contains(el);
  };
  const pts = [
    [ir.left + ir.width / 2, ir.top + ir.height / 2],
    [ir.left + ir.width / 2, ir.top + 2],
    [ir.left + ir.width / 2, ir.bottom - 2],
  ];
  for (const [x, y] of pts) if (!hit(x, y)) return { ok: false, why: 'hit', x, y };
  return { ok: true };
}
```

Loop all items after navigating to each route.

### Test matrix

| Test | Viewport | Role | Notes |
| --- | --- | --- | --- |
| `manager_all_routes_1280x960` | 1280×960 | Manager | 7 routes × all items; **RED base** |
| `operator_all_routes_1280x960` | 1280×960 | Operator | 5 routes; **RED base** |
| `two_line_title_all_items` | 1280×960 | Manager | Assert `h1` wrapped **then** all items |
| `settings_1280x720_and_1024x768` | 1280×720, 1024×768 | Manager | `settings` route |
| `forced_overflow_last_item_security` | 1280×960 (+ test-only tall menu) | Manager | Scroll end; `security` not under footer |
| `footer_position_and_logout_1280x960` | 1280×960 | Manager | Footer/logout box vs **base** ±1px; logout hittable |
| `mobile_tablet_header_visible_390_and_1023` | 390×844, 1023×768 | Manager | Header + mark hittable; bottom nav hall hittable |
| `desktop_sidebar_aria_exposed_1280x960` | 1280×960 | Manager | Nav, items, theme, logout, h1 not under `aria-hidden` |

**Base capture (implement)**: record `#navSidebarFooter` / `#logoutBtn` rects at 1280×960 on `8817b74f` for AC-6 golden compare.

**F-2**: Do **not** fail the suite on 1024×500 base footer overlap; optional comment-only test documenting pre-existing behaviour is OK.

### Existing suites (no selector edits)

- `VariantCWave1Tests.W1_T02c` — `#app > #appHeader` unchanged.
- `BrandLogoWebE2eTests`, `OperatorPanelNavRedesignTests`, `PackageRemoval*` — regression; **no** test file edits for selectors (F-3).

---

## Mutant killers (Stage 3 — behavioural)

| ID | Mutation | Killed by |
| --- | --- | --- |
| **M-1′** | Restore `#navMenu { position: fixed; top: 96px; bottom: 72px }` | `manager_all_routes_1280x960` (hall) |
| **M-2** | Header `position: fixed; top: 0` overlay; menu not offset below header | T101 / two-line test |
| **M-3′** | Menu `position: absolute; top: 0` or negative `margin-top` ≈ header height | T101 |
| **M-4** | `#navMenu { overflow: hidden }` (or `overflow-y: hidden`) | forced-overflow / scroll case |
| **M-5** | Header `z-index` above menu with overlap, or negative margin pulling menu under header | edge `elementFromPoint` checks |
| **M-6** | Header inside hidden `#navSidebar` at ≤1023, or mobile header 0×0 | 390×844 + 1023×768 header tests |
| **M-7** | Static footer without 48px bottom reservation (footer moved) | footer_position assert |

Manual revert verification in implement PR; each mutant must fail at least one named test.

---

## Gates (Stage 3)

| Gate | Action |
| --- | --- |
| TDD | Phase 1 tests RED on `8817b74f` before CSS green |
| Newline / encoding | LF, final newline; UTF-8 `index.html` |
| Tests | `PanelSidebarOverlapE2eTests` + spot `VariantCWave1Tests`; full Server.Tests before merge |
| Fence | `index.html` + new test class + this spec dir only |

---

## Constitution / parallel lanes

- CSS-only desktop block minimises conflict with planned PR-R5 BottomNav edits; rebase if panel lanes serialize.
- **0** EF migrations.
