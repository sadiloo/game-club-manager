# /speckit.clarify — 064-panel-sidebar-overlap

**Feature dir**: `specs/064-panel-sidebar-overlap`  
**Base inspected**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`  
**Round**: PLAN **r2** — **2026-12-29** (GO from develop/Ben; r1 REPORT sha256 `95a84b8759490b047a03a8c780ff992d1c545e734e5e9f709cdeff8f484086a0`)

**0 open clarify questions.** Proceed to Stage 3 implement when approved.

Owner rulings are locked in `spec.md` § Owner scope (minimal overlap fix; Figma / full nav shell **deferred**).

---

## BUSINESS / PRODUCT

### Q1. Should this lane match Figma / Wave 1 §4.1 sidebar pixels? — **RESOLVED: No**

**Tag**: BUSINESS (صادق, 2026-12-29 scope update)

**Answer**: **No.** Fix overlap only. Sidebar mismatch with Figma is **out of scope**; deferred to the navigation-shell rebuild.

---

### Q2. May we change BottomNav or mobile drawer chrome? — **RESOLVED: No**

**Tag**: BUSINESS (صادق, 2026-12-29)

**Answer**: **No.** BottomNav and ≤1023px shell stay untouched. Mobile test is sanity-only (bottom nav hittable).

---

### Q3. Reported overlap on «نرخ‌ها و تنظیمات» — root cause? — **RESOLVED: Yes (documented)**

**Tag**: TECHNICAL (verified on base)

**Answer**: Longer `#appHeader h1` from `navGo('settings')` (`app.js:9415`, `9645–9646`) increases header height while `#navMenu` stays at `top: 96px` (`index.html:371`). No further product question.

---

## TECHNICAL (implementation — decided in plan, not blocking)

### Q4. Reparent vs grid on `#app`? — **RESOLVED: Grid, no reparent (BL-1)**

**Tag**: TECHNICAL (r1 review blocker)

**Answer**: **CSS grid** on `#app` at ≥1024px; `#appHeader`, `#navMenu`, `#navSidebarFooter` stay **direct children** of `#app`. **Do not** move chrome into `#navSidebar`. **No** selector changes (F-3).

---

### Q6. Footer position when fixing flow layout? — **RESOLVED: Keep bottom 48px (BL-2)**

**Tag**: TECHNICAL (r1 review)

**Answer**: Preserve footer box within **1px** of base at 1280×960 (top ≈808, bottom ≈912). Keep `bottom: 48px` fixed or equivalent reservation.

---

### Q7. Pre-existing short viewport footer overlap? — **RESOLVED: Out of scope (F-2)**

**Tag**: TECHNICAL

**Answer**: **1024×500** last items under footer on base — deferred to nav-shell rebuild; not a failure criterion for this lane.

---

### Q5. Two-line header test without shipping copy? — **PLAN: Test-only DOM**

**Tag**: TECHNICAL

**Answer for implement**: Playwright may narrow `.app-header-titles` or append test-only content to `h1` in `evaluate`; **no** `NAV_PAGE_LABELS` change (**AC-6**).

---
