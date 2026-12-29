# /speckit.clarify — 064-panel-sidebar-overlap

**Feature dir**: `specs/064-panel-sidebar-overlap`  
**Base inspected**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`  
**Round**: PLAN only — **2026-12-29**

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

### Q4. Flex reparent vs measured `top` offset? — **PLAN: Flex column**

**Tag**: TECHNICAL

**Answer for implement**: Prefer **flex column** in `#navSidebar` with **no** magic `top`. If reparenting breaks `#app > #appHeader` tests, adjust selectors — **do not** expand scope to redesign chrome.

*(Not an open question — recorded so implement does not re-litigate.)*

---

### Q5. Two-line header test without shipping copy? — **PLAN: Test-only DOM**

**Tag**: TECHNICAL

**Answer for implement**: Playwright may narrow `.app-header-titles` or append test-only content to `h1` in `evaluate`; **no** `NAV_PAGE_LABELS` change (**AC-6**).

---
