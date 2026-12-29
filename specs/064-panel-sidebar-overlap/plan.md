# Implementation Plan: Desktop sidebar header overlaps nav

**Branch**: `cursor/panel-sidebar-overlap-fix` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**: PLAN brief sha256 `17f5d259d5d914ef4069ddb7f2d2ef0cd2e3aff4e8920b87fff3266df80dad21`; owner minimal-scope update (same date).

**Stage this push**: **PLAN ONLY** — `specs/064-panel-sidebar-overlap/**` only. **No PR.**

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

On base `8817b74f`, desktop sidebar uses **two fixed layers** (`#appHeader` + `#navMenu` at `top: 96px`). The header’s **natural height** (36px mark + default `<h1>` + role line + padding) exceeds 96px on several routes, so the first nav items («سالن», «مشتریان») sit **under** the header.

Stage 3 will make **one** minimal layout change in `index.html` (and **only if unavoidable**, tiny `app.js`): a **flex column** sidebar shell so `#navMenu` flows **below** `#appHeader` with scroll on the list — **no** `top: 96px`, **no** redesign tokens, **no** BottomNav edits.

## Technical context

| Item | Value |
| --- | --- |
| App files (allow-list) | `src/GameClub.Server/wwwroot/operator/index.html` (primary); `app.js` only if markup reorder requires a one-line hook (default: **CSS/HTML only**) |
| Tests | New `PanelSidebarOverlapE2eTests.cs` (+ optional shared evaluate helper); reuse `OperatorPanelPlaywrightHelper`, `S3TestHelpers.ResetAsync`, `BrowserInstallGate` |
| Viewport | **1280×960** desktop; **390×844** mobile sanity |
| CI | Linux `net10` Release `-warnaserror`; run overlap class + existing operator nav UI projects (see Gates) |
| Gate | Light bugfix; **no** `PackageRemoval*` edits |

## Proposed fix (minimal)

### 1. Desktop sidebar shell (`@media (min-width: 1024px)`)

Re-purpose `#navSidebar` from an empty scrim placeholder into the **fixed** 240px right column host (or add an inner wrapper if `aria-hidden` must stay on the outer node):

1. **DOM order** inside the shell (top → bottom): `#appHeader` → `#navMenu` → `#navSidebarFooter` (matches UX “header then list then footer”).
2. **CSS**: `#navSidebar { position: fixed; inset-block: 0; right: 0; width: 240px; display: flex; flex-direction: column; z-index: 2; pointer-events: auto; background: var(--cp-sidebar); … }`
3. `#appHeader`, `#navMenu`, `#navSidebarFooter`: `position: static` (drop per-element `fixed` + `top`/`bottom` on desktop).
4. `#navMenu`: `flex: 1 1 auto; min-height: 0; overflow-y: auto;` — keeps footer + status area unchanged.
5. **Remove** `#app > #navMenu { top: 96px; … }` fixed block (`index.html:369–383`).

### 2. Preserve mobile / tablet

Leave `@media (max-width: 1023px)` rules untouched (`index.html:484–498`): sidebar hidden, `#appHeader` static in single column, BottomNav visible — **no edits** to `#navBottomNav` rules (`:451–483`, `:457`).

### 3. Test selector fallout

Some tests use `#app > #appHeader` (`BrandLogoWebE2eTests.cs`, `VariantCWave1Tests` / exit matrix). If `#appHeader` moves under `#navSidebar`, Stage 3 either:

- Keeps `#appHeader` as `#app` direct child via flex **grid** on `#app` without reparenting (alternative layout), **or**
- Updates selectors to `#appHeader` / `#navSidebar #appHeader` in tests touched by the markup change.

Prefer the smallest DOM diff that achieves flex flow; document chosen approach in implement PR.

### 4. Explicit non-changes

- No new colours, fonts, padding tweaks “for polish”.
- No Figma mark/title stack from §4.1.
- No `aria-label` changes on `#navMenu`.
- No `navBuildBottomNav` / `#navBottomNav` changes.

## Test plan (TDD)

### Harness

- Pattern: `OperatorPanelNavRedesignTests` / `VariantCWave1Tests` — `OperatorPanelPlaywrightHelper`, route to `http://panel.test`, login `manager`/`1234` and `operator`/`1111`.
- Viewport: `page.SetViewportSizeAsync(1280, 960)`.
- URL: `/operator/index.html?nav=single` (product-faithful).

### Shared assert (inline `page.EvaluateAsync`)

```javascript
() => {
  const header = document.getElementById('appHeader');
  if (!header || getComputedStyle(header).display === 'none') return { ok: true, skip: 'mobile' };
  const hr = header.getBoundingClientRect();
  const items = [...document.querySelectorAll('#navMenu .nav-item')];
  for (const item of items) {
    const ir = item.getBoundingClientRect();
    const overlap = ir.top < hr.bottom && ir.bottom > hr.top && ir.left < hr.right && ir.right > hr.left;
    if (overlap) return { ok: false, why: 'intersect', target: item.getAttribute('data-nav-target') };
    const cx = ir.left + ir.width / 2, cy = ir.top + ir.height / 2;
    const hit = document.elementFromPoint(cx, cy);
    if (!item.contains(hit) && hit !== item)
      return { ok: false, why: 'hit', target: item.getAttribute('data-nav-target') };
    if (ir.top < hr.bottom - 0.5)
      return { ok: false, why: 'below-header', target: item.getAttribute('data-nav-target') };
  }
  return { ok: true };
}
```

### Cases

| Test | Role | Action |
| --- | --- | --- |
| `desktop_sidebar_nav_not_under_header_all_manager_routes` | Manager | Loop `hall`…`security`; click or `navGo` via item; assert after each |
| `desktop_sidebar_nav_not_under_header_operator_routes` | Operator | Loop five operator items |
| `desktop_sidebar_survives_two_line_header_title` | Manager | After login, `evaluate` narrow `.app-header-titles` **or** append zero-width spaces / long test suffix to `h1` until `clientHeight` increases; assert `hall` hittable |
| `settings_route_regression_long_page_title` | Manager | Navigate `settings`; assert **customers** and **hall** not intersecting (owner repro) |
| `mobile_unchanged_bottom_nav_hittable` | Manager | 390×844; assert bottom nav hall tab hittable (`OperatorPanelNavRedesignTests` pattern); **no** desktop overlap assert |

**RED on base**: first manager test fails at `hall` or `settings` due to overlap.

### Existing projects to run (Gates)

- `PanelSidebarOverlapE2eTests` (new)
- `OperatorPanelNavRedesignTests`
- `VariantCWave1Tests` (subset or full if time — at minimum nav/desktop cases)
- `BrandLogoWebE2eTests` (header mark — selector drift)
- `PackageRemoval*` — must stay green, **untouched**

## Mutant killers (app code, Stage 3)

| ID | Mutation | Expected failure |
| --- | --- | --- |
| **M-1** | Restore `#navMenu { top: 96px }` fixed offset | AC-1 / settings regression — overlap returns |
| **M-2** | Keep header `position: fixed` overlaying nav without flex reservation | `elementFromPoint` / intersect on first item |
| **M-3** | Remove nav list top spacing/padding only (no flex fix) | Overlap or `below-header` assert |

Record killers in test names or a small `[Theory]` mutant fixture (manual revert verification in implement PR).

## Gates (Stage 3)

| Gate | Action |
| --- | --- |
| Newline | All touched text files LF + final newline; diff vs `8817b74f` for touched paths only |
| Encoding | `index.html` UTF-8 (no BOM) |
| Build/test | `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~PanelSidebarOverlap"` then broader operator UI filter |
| Fence | No files outside allow-list; no `PackageRemoval*` edits |

## Constitution / parallel lanes

- Panel lane sequential — only operator wwwroot + Server.Tests.
- **0** EF migrations. **0** OpenAPI drift.
