# Feature Specification: PR-R5 — OD-06 mobile BottomNav + «بیشتر» Bottom Sheet

**Feature branch (implementation)**: `cursor/batch01-pr-r5-mobile-bottomnav`  
**SpecKit dir**: `specs/060-pr-r5-od-06-mobile-bottomnav`  
**Created**: 2026-12-28  
**Status**: Stage 1 Spec Kit — **`specify` done** · **`/speckit.clarify` OPEN** (see `clarify-questions.md`) · **STOP before `plan`/`tasks`/`implement`**. **NO PR**. **NO product or test code this push**.

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, Merge PR #163 Variant C MVP wave 2).

**Locked inputs (sha256 verified)**:

| Document | sha256 |
| --- | --- |
| `/cursor/stores/bot/briefs/batch-01/pr-r5/PR-R5-OD-06-MOBILE-BOTTOMNAV-AND-MORE-SHEET-SPEC.md` | `4bb1e084f8e2ad08c0be7aa3436f040ffee2aef02dcd36c450a56a6c6eeb5ca0` |
| `/cursor/stores/bot/briefs/batch-01/locked/05-UX-003-AND-OD-06-LOCKED-SPEC.md` | `4dbedaf010d5f8d02a953e55a982c7972d8edc352615aa8af77d64ab75ecd4a1` |
| `/cursor/stores/bot/briefs/batch-01/locked/01-LOCKED-DECISIONS-REGISTER.md` | `b674f4fc3c525e41eba4288e4c17821169d81b7d41ce9ec8722d68ee8b4c1a5e` |

**Classification (planned Stage 3, after `APPROVED: implement specs/060-pr-r5-od-06-mobile-bottomnav`)**: operator panel static UI only (`src/GameClub.Server/wwwroot/operator/*`) + Server Playwright/xUnit tests. **No** server C# product code, **no** EF migrations, **no** Billing/API contract changes. Red-first Playwright tests; RTL; Persian copy **verbatim** from UX spec locked table (§6) and existing sidebar labels — **zero invented copy**.

**Parallel lane constraint**: Server lane PR-R1 (`VoidAsync` / `OperatorBillService`) must not overlap this lane’s files.

---

## Goal

Align mobile operator/manager navigation with **LD-01 / OD-06**: identical **5 bottom slots** (4 primary tabs + «بیشتر» opening a **Bottom Sheet**), exact Persian labels and RTL order, accessible focus/ARIA, Version C tokens only, and «بیشتر» sheet destinations derived from desktop sidebar minus the 4 primary tabs (Manager-only rows hidden for Operator). Preserve **Wave 1 / Wave 2** operator-panel test green except where this spec intentionally tightens assertions.

**Replaces** earlier adaptive role-based primary-tab proposal (`01-LOCKED-DECISIONS-REGISTER.md` LD-01).

---

## Scope

### In scope (PR-R5)

- Bottom bar at **mobile widths** per UX spec §3–§4 (primary breakpoint **&lt; 600px**; see clarify Q2 for 600–1023px interaction with **AC-NV15**).
- «بیشتر» **Bottom Sheet** (&lt; 600px): handle, focus trap, history/back, role-filtered rows.
- Tab order, labels, badge, active state, ARIA/navigation semantics, light/dark tokens (§4.6).
- Fix observed gaps vs spec: tab order `سالن → در انتظارها → مشتریان → شیفت و صندوق → بیشتر`; shift label «شیفت و صندوق»; sheet handle survival after reopen (§5.1 / AC-NV3).

### Out of scope

- Desktop sidebar (OD-01) except as the **source list** for sheet destinations.
- Financial rules, void, working day, server authorization logic (UI may hide Manager rows; server remains authoritative).
- Figma file edits.
- Changing tablet/desktop breakpoints **without** owner approval (**AC-NV15**).

### Stage 1 fence (this push)

- `specs/060-pr-r5-od-06-mobile-bottomnav/**` only.

### Planned Stage 3 allow-list (implementation)

```text
specs/060-pr-r5-od-06-mobile-bottomnav/**
src/GameClub.Server/wwwroot/operator/index.html
src/GameClub.Server/wwwroot/operator/app.js
src/GameClub.Server/wwwroot/operator/cp-layer.js
tests/GameClub.Server.Tests/PrR5Od06MobileBottomNavTests.cs          # NEW — primary AC coverage
tests/GameClub.Server.Tests/VariantCWave1Tests.cs                    # UPDATE — tab order/label/ARIA if needed
tests/GameClub.Server.Tests/OperatorPanelNavRedesignTests.cs         # UPDATE if assertions conflict
tests/GameClub.Server.Tests/OperatorPanelRedesignScreenshotTests.cs  # UPDATE frames per §8 checklist
tests/GameClub.Server.Tests/VariantCExitMatrixTests.cs               # UPDATE only if exit-matrix nav shots change
tests/GameClub.Server.Tests/VariantCWave2ExitMatrixTests.cs          # same
tests/GameClub.Server.Tests/OperatorPanelPlaywrightHelper.cs         # OPTIONAL — shared nav helpers
```

### Planned Stage 3 forbidden

```text
src/GameClub.Server/**/*.cs          # except wwwroot static (no C# product edits)
src/GameClub.Billing/**
src/GameClub.Kiosk/**
migrations/**
installer/**
.github/workflows/**
tests/GameClub.Server.Tests/PackageRemoval*.cs
```

---

## Locked product rules (implement exactly)

### Bottom nav — 5 slots (RTL, slot 1 = rightmost)

| Slot (R→L) | Label (exact) | Target | Roles |
| ---: | --- | --- | --- |
| 1 | سالن | `hall` | Manager & Operator |
| 2 | در انتظارها | `pending` | both |
| 3 | مشتریان | `customers` | both |
| 4 | شیفت و صندوق | `shift` | both |
| 5 | بیشتر | open sheet | both |

**Not** «مشتریان و کیف‌پول». **Not** role-specific primary tabs.

### «بیشتر» sheet destinations (rule)

- **Include**: remaining sidebar destinations for the current role **excluding** the 4 primary tabs.
- **Always include** for both roles: «گزارش‌ها و فاکتورها».
- **Manager only**: «نرخ‌ها و تنظیمات», «کاربران و امنیت» — **must not** render for Operator (**AC-NV4**).
- **Do not** add Wave 2 CRUD modules as top-level sheet rows (stations/rates/buffet).
- Exact **row order**, **theme** row, **separator**, and **logout** placement: **not locked** — see `clarify-questions.md` Q1–Q3.

### Interaction & a11y (locked direction)

- «بیشتر» opens **Bottom Sheet**, not drawer (**AC-NV2**, LD-07).
- Focus into sheet while open; trap; Escape/scrim/close dismiss; focus returns to «بیشتر» when dismissed from those paths (**AC-NV3**, §2.1 locked spec).
- Current page: `aria-current="page"` plus non-colour indicator (**AC-NV7** — details in clarify Q4).
- Pages in `NAV_MORE_PAGES` (`reports`, `settings`, `security`): «بیشتر» tab gets `aria-current="page"` (preserve).
- Touch targets ≥ 44×44 CSS px design target (**AC-NV6**).
- Bottom nav **hidden** at ≥ 1024px; no duplicate theme control on desktop (**AC-NV12**).

### Persian copy — locked / reuse only (§6 UX spec)

| Location | Text | Status |
| --- | --- | --- |
| Tabs 1–5 | سالن، در انتظارها، مشتریان، شیفت و صندوق، بیشتر | Locked |
| Sheet title | بیشتر | Locked |
| Sheet destinations | گزارش‌ها و فاکتورها؛ نرخ‌ها و تنظیمات؛ کاربران و امنیت | Existing sidebar |
| Logout | خروج | Existing |
| Close | بستن | Existing cpPick |
| Theme labels | تم تیره / تم روشن | **متن موقت** — clarify Q3 |
| `nav` aria-label | ناوبری اصلی | **متن موقت** — clarify Q5 |
| Empty sheet | مورد دیگری برای نمایش نیست. | **متن موقت** — only if empty state implemented |

---

## Acceptance criteria (from UX spec §7)

| ID | Summary |
| --- | --- |
| AC-NV1 | &lt;600px: both roles see identical 5 slots, labels, order §4.1 |
| AC-NV2 | «بیشتر» opens Bottom Sheet, not Drawer |
| AC-NV3 | `cp-sheet-handle` visible when open; survives reopen |
| AC-NV4 | Operator never sees Manager-only sheet rows |
| AC-NV5 | Reports in sheet; 4 primary tabs not duplicated in sheet |
| AC-NV6 | 44×44 targets; safe-area |
| AC-NV7 | Active tab `aria-current` + non-colour indicator |
| AC-NV8 | «بیشتر» `aria-expanded`/`aria-controls`; `nav` `role="navigation"` |
| AC-NV9 | Focus trap + return to «بیشتر» on Escape/scrim/close |
| AC-NV10 | Browser back closes sheet, does not leave page |
| AC-NV11 | Pending badge only when count &gt; 0 |
| AC-NV12 | ≥1024px: no bottom nav/sheet; no duplicate theme |
| AC-NV13 | Version C tokens only (§4.6) |
| AC-NV14 | Old tab order/«شیفت» label must not appear |
| AC-NV15 | **Do not** change 600–1023px tablet behavior without بن/صادق approval |

---

## Observed base (`8817b74f`) — ground truth

| Area | Current behavior | PR-R5 delta |
| --- | --- | --- |
| `navBuildBottomNav` tab order | hall, **customers**, **pending**, shift («شیفت»), more | Reorder + rename shift label |
| `#navBottomNav` visibility | `max-width: 1023px` | UX wants &lt;600px “mobile”; **AC-NV15** blocks silent shrink to 599-only without decision (clarify Q2) |
| `navOpenMoreSheet` | reports → settings/security (mgr) → logout; **no theme row** | Theme placement TBD (clarify Q1) |
| Bottom nav + layer | `body.cp-layer-open` hides bottom nav | UX **پیشنهاد** differs (clarify Q4) |
| Tab semantics | `role="tab"` on buttons | UX: `button` in `nav`, not tablist (implement) |
| `aria-current` | `"false"` string when inactive | UX: omit attribute (implement) |
| Badge colour | `--cp-danger` | UX §4.4 suggests `--cp-error-dot` (clarify Q6) |
| `cp-layer` handle | `showChrome` → `clearPanel` → `prependSheetHandleIfMobile` | AC-NV3: verify after multi-open; may need handle outside cleared region |

---

## Preflight (Stage 1)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Locked input sha256 | **PASS** — all three match |
| Feature dir | **PASS** — `specs/060-pr-r5-od-06-mobile-bottomnav` |
| Git branch | **PASS** — `cursor/batch01-pr-r5-mobile-bottomnav` |
| Clarify | **OPEN** — `clarify-questions.md` (do not run `plan` until 0 open) |
| Stage 1 fence | **PASS** — specs only this push |

---

## Spec Kit progress

| Step | Status |
| --- | --- |
| `/speckit.specify` | **Done** — this file |
| `/speckit.clarify` | **OPEN** — `clarify-questions.md` |
| `/speckit.plan` | **Blocked** |
| `/speckit.tasks` | **Blocked** |
| `/speckit.implement` | **NOT AUTHORIZED** |

**Implementation gate**: explicit `APPROVED: implement specs/060-pr-r5-od-06-mobile-bottomnav` after PLAN GO + clarify resolution.