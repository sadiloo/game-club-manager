# Feature Specification: Desktop sidebar header overlaps nav (panel bugfix)

**Feature branch**: `cursor/panel-sidebar-overlap-fix`  
**Spec dir**: `specs/064-panel-sidebar-overlap/`  
**Created**: 2026-12-29  
**Status**: Stage 1 — **PLAN ONLY** (no `src/**` or test edits this push)

**Input**: Owner report (صادق, 2026-12-29 via بن): «دکمهٔ سالن» hidden under the sidebar header; on Rates («نرخ‌ها و تنظیمات») «مشتریان» is covered too.

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, Merge PR #163).

**Classification (planned Stage 3)**: **Light panel bugfix** — behavioural geometry tests; TDD RED on base; **zero** EF migrations; **zero** BottomNav changes; **zero** Persian copy changes.

---

## Owner scope (2026-12-29, locked)

This fix is **MINIMAL**:

- Stop the desktop sidebar header from covering sidebar nav items — nothing else.
- **No** visual redesign; **no** spacing, typography, or colour changes except what is **strictly required** to eliminate overlap.
- **No** BottomNav (`#navBottomNav`, `navBuildBottomNav`, mobile/tablet chrome) changes.
- **Do not** match Figma or the Wave 1 component sidebar spec in this lane.
- Mismatch between live sidebar chrome and Figma / `01-CORE-AND-DOMAIN-COMPONENTS-SPEC.md` §4.1 is **out of scope** and **deferred** to the upcoming navigation-shell rebuild (new Ui/Ux spec).

Geometry no-overlap tests (1280×960, two-line title, all sidebar routes) and app-code mutants remain **in scope**.

---

## Goal

At viewport **≥1024px**, every `#navMenu .nav-item` is fully visible and hittable at its center (`elementFromPoint`), with **no** intersection between `#appHeader` and any nav item — including when `#appHeader h1` wraps to two lines and when the active page title is long (e.g. «نرخ‌ها و تنظیمات»).

---

## Root cause (verified on base `8817b74f`)

| Layer | Location | Finding |
| --- | --- | --- |
| CSS desktop shell | `index.html:358–383` (`@media (min-width: 1024px)`) | `#app > #appHeader` and `#app > #navMenu` are **separate** `position: fixed` layers in the 240px right column. `#navMenu` uses hard-coded `top: 96px` (`:371`). |
| CSS header block | `index.html:356–357`, `612–621` | `#appHeader` is a flex row: 36×36 `#appHeaderMark` + `.app-header-titles` containing `<h1>` (no dedicated `font-size`; UA default ≈32px) + `#navRoleLabel` (13px, `index.html:351`). Padding `14px 12px 8px` on desktop (`:366`). Real header height **often exceeds 96px**. |
| CSS nav items | `index.html:419` | `.nav-item` `min-height: 44px`; first item («سالن») starts at fixed `top: 96px`, so it sits **under** the header when the header is taller. |
| Regression | `git show 07c3cc7d` | PR #156 round 3 set desktop `#navMenu { top: 96px }` (was intended for drawer spacing; does not track dynamic header height). |
| Markup | `index.html:604–621` | Sidebar chrome is **not** one flex column: empty `#navSidebar` (`:605`), `#navMenu` before `#appHeader` in DOM; layout relies on fixed offsets. |
| JS title sync | `app.js:9642–9646` | `navGo(pageId)` copies `NAV_PAGE_LABELS[pageId]` into `#appHeader h1` and `#navPageTitle` — longer titles (e.g. `settings` → «نرخ‌ها و تنظیمات», `app.js:9415`) increase header height and worsen overlap. |
| JS menu build | `app.js:9537–9545`, `9655–9681` | `NAV_ITEMS` / `navBuildMenu` — no geometry logic. |
| Mobile | `index.html:493–497` | Below 1024px sidebar is `display: none`; overlap bug is **desktop-only**. |

**Not a cause**: `app.js` does not set nav `top` offsets. `#serverStatusChip` is nested under `#appMainScroll` (`index.html:622–624`); dead selector `#app > #serverStatusChip` (`:399–409`) does not affect nav overlap.

---

## Reference UX (informational only — not implementation target this lane)

Wave 1 foundations describe a **future** desktop sidebar (`/cursor/stores/bot/briefs/variant-c-mvp-wave1/specs/01-CORE-AND-DOMAIN-COMPONENTS-SPEC.md` §4.1):

- RTL **240px** column; header block (mark + titles) **above** a vertical nav list; items **44px** tall; theme/logout at bottom.
- **Intended relationship**: nav begins **below** the header block (no stacked fixed layers with a magic `top`).

Live panel intentionally diverges (36px mark in-row, `#navRoleLabel`, `#navSidebarFooter` theme/logout). **Reconciling with Figma is explicitly deferred** to the nav-shell rebuild.

Implemented nav **labels and order** (not chrome pixels) match `NAV_ITEMS` (`app.js:9537–9545`) and Pr-R5 AC-NV12 (≥1024px: sidebar, no bottom nav).

---

## Acceptance criteria

| ID | Criterion |
| --- | --- |
| **AC-1** | At **1280×960**, logged-in **Manager**, for each sidebar target below: after `navGo(id)`, `#appHeader` bounding box does **not** intersect any visible `#navMenu .nav-item`; each item’s center hits itself via `elementFromPoint`. |
| **AC-2** | Same as AC-1 for logged-in **Operator** on operator-visible targets (no `settings` / `security` in menu). |
| **AC-3** | **Two-line header**: at 1280×960 Manager, force a wrapped `#appHeader h1` (e.g. narrow `.app-header-titles` in test **or** longest label + extra test-only suffix **without** shipping copy changes); then assert «سالن» (`data-nav-target="hall"`) remains non-intersecting and hittable. |
| **AC-4** | **Regression routes**: overlap failure is observable on base when navigating to `settings` («نرخ‌ها و تنظیمات») — first nav item must not sit under header after fix. |
| **AC-5** | **Mobile sanity** (e.g. **390×844**): `#navMenu` / `#app > #appHeader` desktop fixed rules do not apply; `#navBottomNav` hall tab remains hittable (existing behaviour; **no** BottomNav edits). |
| **AC-6** | **No** new Persian strings; **no** `NAV_ITEMS` / `NAV_PAGE_LABELS` copy changes. |
| **AC-7** | Stage 3 diff limited to allow-list files; `PackageRemoval*` tests unchanged and green. |

### Sidebar routes to exercise (AC-1 / AC-2)

From `NAV_ITEMS` + `navBuildMenu` visibility (`app.js:9660–9661`):

| `data-nav-target` | Label | Manager | Operator |
| --- | --- | --- | --- |
| `hall` | سالن | ✓ | ✓ |
| `customers` | مشتریان | ✓ | ✓ |
| `pending` | در انتظارها | ✓ | ✓ |
| `shift` | شیفت و صندوق | ✓ | ✓ |
| `reports` | گزارش‌ها و فاکتورها | ✓ | ✓ |
| `settings` | نرخ‌ها و تنظیمات | ✓ | — |
| `security` | کاربران و امنیت | ✓ | — |

Use `?nav=single` (normal product mode) unless a test needs `all` panels visible; geometry assertions use **sidebar only**.

---

## Functional requirements (Stage 3)

- **FR-1**: Replace magic `top: 96px` nav placement with layout where `#navMenu` starts **after** `#appHeader`’s laid-out height (preferred: single desktop sidebar flex column; `navMenu` `flex: 1; overflow-y: auto`; static/`sticky` flow — **not** a second fixed stack).
- **FR-2**: Preserve ≥1024 / ≤1023 breakpoints, `#navBottomNav` behaviour, `#navSidebarFooter`, theme controls, and `navGo` title sync.
- **FR-3**: Add Playwright tests (RED on `8817b74f`) in the existing operator panel harness (`OperatorPanelPlaywrightHelper`, `[Collection("server")]`).
- **FR-4**: Kill mutants **M-1..M-3** (see `plan.md`) with behavioural tests.

---

## Out of scope

- Figma / Wave 1 §4.1 pixel parity (mark box 44×44, «پنل مدیریت» subtitle, 232px width, `aria-label="ناوبری اصلی"`, etc.).
- BottomNav, drawer, `cp-layer`, hall grid, brand assets, server APIs.
- Moving `#serverStatusChip` into sidebar (separate issue; not required for overlap fix).

---

## Clarifications

See `clarify-questions.md`. **0 open** product questions after owner scope lock (2026-12-29).
