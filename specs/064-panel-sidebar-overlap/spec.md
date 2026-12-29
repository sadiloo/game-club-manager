# Feature Specification: Desktop sidebar header overlaps nav (panel bugfix)

**Feature branch**: `cursor/panel-sidebar-overlap-fix`  
**Spec dir**: `specs/064-panel-sidebar-overlap/`  
**Created**: 2026-12-29  
**Plan revision**: **r3 implemented** (light route — REPORT-r2 BL-R2-1; sha256 `a3c712528ce2129887d3bb5d8c60272d294c4d6285e64c896e0ad7eb382f5c52`)  
**Status**: Stage 3 — **implemented** (`index.html` + `PanelSidebarOverlapE2eTests.cs`)

**Input**: Owner report (صادق, 2026-12-29 via بن): «دکمهٔ سالن» hidden under the sidebar header; on Rates («نرخ‌ها و تنظیمات») «مشتریان» is covered too.

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, Merge PR #163).

**Classification (planned Stage 3)**: **Light panel bugfix** — behavioural geometry tests; TDD RED on base; **zero** EF migrations; **zero** BottomNav changes; **zero** Persian copy changes; **zero** test selector changes (`#app > #appHeader` preserved).

---

## Owner scope (2026-12-29, locked)

This fix is **MINIMAL**:

- Stop the desktop sidebar header from covering sidebar nav items — nothing else.
- **No** visual redesign; **no** spacing, typography, or colour changes except what is **strictly required** to eliminate overlap.
- **No** BottomNav (`#navBottomNav`, `navBuildBottomNav`, mobile/tablet chrome) changes.
- **Do not** match Figma or the Wave 1 component sidebar spec in this lane.
- Mismatch between live sidebar chrome and Figma / `01-CORE-AND-DOMAIN-COMPONENTS-SPEC.md` §4.1 is **out of scope** and **deferred** to the upcoming navigation-shell rebuild (new Ui/Ux spec).

Full per-item geometry tests (multiple viewports, footer position guard, accessibility tree) and behavioural mutants **M-1′..M-7** remain **in scope**.

---

## Goal

At viewport **≥1024px**, after `scrollIntoView` per item, every `#navMenu .nav-item` is **fully** inside the viewport and the visible menu clip, does **not** intersect `#appHeader` or `#navSidebarFooter`, and is **topmost** at centre and near top/bottom edge hit points. Mobile/tablet header and logo remain visible; desktop sidebar nav, theme, logout and titles stay in the accessibility tree.

---

## Root cause (verified on base `8817b74f`; r2 measurements)

| Layer | Location | Finding |
| --- | --- | --- |
| CSS desktop shell | `index.html:358–383` (`@media (min-width: 1024px)`) | `#app > #appHeader` and `#app > #navMenu` are **separate** `position: fixed` layers in the 240px right column. `#navMenu` uses `top: 96px; bottom: 72px` (`:371–372`). |
| History | `6e707091` | Introduced the fixed-layer sidebar column layout. |
| History | `07c3cc7d` | Changed `#navMenu` `top` from **84px → 96px** only; did **not** introduce fixed stacking. |
| Header height (Chrome + Vazirmatn) | Measured on base | Header bottom edge: **132.9px** (hall/customers), **134.9px** (pending) — one-line `h1`. **184.9px** on **shift, reports, settings, security** — `h1` wraps to two lines on all four. Overlap vs `top: 96px` affects **«سالن» on every route**; **«مشتریان»** additionally on the four two-line routes (matches owner report). |
| Contributors | UA + width | Default `<h1>` margins **21.44px** top/bottom (line box ~50px). Titles column width ≈ **171px** (240 − 24 padding − 36 mark − 9 gap) — drives wrap on longer labels. |
| CSS header block | `index.html:356–357`, `612–621` | 36×36 `#appHeaderMark`, `.app-header-titles` + `#navRoleLabel` (`:351`). Desktop padding `14px 12px 8px` (`:366`). |
| Footer / menu stack | `index.html:369–397` | `#navMenu` extends to `bottom: 72px`; `#navSidebarFooter` at `bottom: 48px` (~104px tall). Menu list can extend **under** the footer (pre-existing). |
| Markup | `index.html:604–621` | `#appHeader`, `#navMenu`, `#navSidebarFooter` are **direct children** of `#app`. `#navSidebar` is empty, `aria-hidden="true"` (`:605`), `display: none !important` at ≤1023px (`:493`). **Must not reparent** chrome into `#navSidebar`. |
| JS | `app.js:9642–9646`, `9415` | `navGo` sets `#appHeader h1` from `NAV_PAGE_LABELS` — longer titles increase header height. |
| Desktop theme | `index.html:568–569` | `#appHeaderThemeToggle { display: none }` at ≥1024 — **unchanged** by this fix (F-4). |

**Not a cause**: `app.js` does not set nav `top` offsets.

### Pre-existing (out of scope — F-2)

At **1024×500**, after scrolling the menu to the end, **settings** / **security** can hit-test to `#navSidebarFooter` on base. Record for **nav-shell rebuild**; not introduced or required to be fixed in this lane.

---

## Reference UX (informational only — not implementation target this lane)

Wave 1 §4.1 (`01-CORE-AND-DOMAIN-COMPONENTS-SPEC.md`): header block above vertical nav; items 44px. **Figma parity deferred** to nav-shell rebuild.

---

## Acceptance criteria

### Desktop geometry (per item, after `scrollIntoView({ block: 'nearest' })`)

For **each** visible `#navMenu .nav-item`:

1. Item rect fully inside the **viewport**.
2. Item rect fully inside `#navMenu`’s visible client box (not clipped by menu `overflow`).
3. No intersection with `#appHeader` or `#navSidebarFooter`.
4. `elementFromPoint` at **centre**, and at points **inset 2px** from top and bottom edges, hits the item or a descendant.

### Viewports and roles

| ID | Criterion |
| --- | --- |
| **AC-1** | **1280×960**, **Manager**: all **7** routes (`hall` … `security`); assert per item on each route after navigation. **RED on base** (fails on `hall` on every route). |
| **AC-2** | **1280×960**, **Operator**: all **5** operator-visible routes. **RED on base**. |
| **AC-3** | **1280×960**, **Manager**: force `#appHeader h1` to **actually wrap** (`getClientRects().length >= 2` or `clientHeight` ≥ one-line baseline + threshold); assert **every** nav item (not only `hall`) passes the per-item checks. **RED on base**. |
| **AC-4** | **1280×720** and **1024×768**, **Manager** on `settings`: all items pass after scroll. |
| **AC-5** | **Forced overflow**: short height (e.g. append test-only items in `evaluate`, **or** height where menu scrolls) — after scroll to **last** item (`security`), that item is fully visible, hittable, and **not** under `#navSidebarFooter`. |
| **AC-6** | **1280×960**: `#navSidebarFooter` and `#logoutBtn` bounding boxes match **base** recorded positions within **1px**; logout hittable at centre. (Base reference: footer top ≈ **808**, bottom ≈ **912** at 1280×960 per review.) |
| **AC-7** | **390×844** and **1023×768**: `#appHeader` and `#appHeaderMark` non-zero box, hittable at centre; `#navBottomNav` hall tab hittable. (Guards **M-6**; no BottomNav edits.) |
| **AC-8** | **1280×960**: `#navMenu` (`navigation`, name «بخش‌های پنل»), its items, sidebar theme toggle, `#logoutBtn`, and header `h1` are **not** inside `aria-hidden` ancestors (`closest('[aria-hidden=true]') === null` or Playwright role/snapshot). |
| **AC-9** | **No** copy changes; **no** `NAV_ITEMS` / `NAV_PAGE_LABELS` edits. |
| **AC-10** | Stage 3 fence; `PackageRemoval*` untouched and green. **No** changes to existing test selectors (F-3). |

### Sidebar routes (AC-1 / AC-2)

| `data-nav-target` | Label | Manager | Operator |
| --- | --- | --- | --- |
| `hall` | سالن | ✓ | ✓ |
| `customers` | مشتریان | ✓ | ✓ |
| `pending` | در انتظارها | ✓ | ✓ |
| `shift` | شیفت و صندوق | ✓ | ✓ |
| `reports` | گزارش‌ها و فاکتورها | ✓ | ✓ |
| `settings` | نرخ‌ها و تنظیمات | ✓ | — |
| `security` | کاربران و امنیت | ✓ | — |

URL: `/operator/index.html?nav=single`.

---

## Functional requirements (Stage 3)

- **FR-1 (implemented)**: `#app` at ≥1024px: `height/max-height: 100dvh; overflow: hidden; grid-template-rows: auto minmax(0,1fr) auto; align-items: stretch`. Sidebar direct children: `#appHeader` row 1 static, `#navMenu` row 2 `align-self: stretch; min-height: 0; overflow-y: auto`, `#navSidebarFooter` row 3 static with **`margin-bottom: 48px`** (footer band height = footer’s laid-out height + 48px, not a fixed px reserve). Main content scroll: **`#appMainScroll`** `grid-row: 1 / -1; overflow-y: auto` (**change** from base window scroll on desktop). No reparenting; no `app.js`.
- **FR-2 (locked — BL-2)**: Footer vertical position unchanged within 1px at 1280×960.
- **FR-3**: New `PanelSidebarOverlapE2eTests.cs` — full assertions per BL-3 / AC above; TDD RED first.
- **FR-4**: Kill mutants **M-1′..M-7** behaviourally (see `plan.md`).
- **FR-5**: Keep `#appHeaderThemeToggle` hidden at ≥1024 (`index.html:568–569`).

---

## Out of scope

- Figma / nav-shell rebuild (including **1024×500** footer/menu clash — F-2).
- Reparenting into `#navSidebar`.
- BottomNav, `cp-layer`, server APIs, selector edits in existing tests.

---

## Clarifications

See `clarify-questions.md`. **0 open** after r2 GO criteria lock.
