# Tasks: PR-R5 OD-06 mobile BottomNav + «بیشتر» sheet

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/batch01-pr-r5-mobile-bottomnav`  
**Status**: Stage 1 — tasks written; **STOP before implement**.

**Rules**: Red-first Playwright (+ optional Node selftest). Behavioural asserts only — **no** source-regex killers. Zero invented Persian. No `Skip=`. No server C#. Screenshot dir: `OPERATOR_PANEL_SCREENSHOT_DIR` or `Path.GetTempPath()`. Rebase onto `main` **after PR-R1 merges** before product edits.

---

## Phase 0 — Gate

- [ ] T000 Explicit `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav`
- [ ] T001 Rebase branch onto `main` with PR-R1 merged; resolve `cp-layer.js` without reformatting unrelated code
- [ ] T002 Confirm allow-list / forbidden list in `plan.md`
- [ ] T003 Confirm 0 open clarify; Q1–Q7 in `spec.md` § Clarifications

**Checkpoint**: No product edits until T000 + T001.

---

## Phase 1 — RED tests

- [ ] T010 Create `PrR5Od06MobileBottomNavTests.cs` — Playwright `[Collection("server")]`, Chromium, panel routing
- [ ] T011 Fact: RTL tab labels order `سالن` → `در انتظارها` → `مشتریان` → `شیفت و صندوق` → `بیشتر` at 390 and 768 (`PrR5Od06MobileBottomNavTests.cs`)
- [ ] T012 Fact: `aria-label="ناوبری اصلی"` on `#navBottomNav` (Q7)
- [ ] T013 Fact: inactive tabs lack `aria-current`; active has `aria-current="page"` + 3px indicator probe (Q5)
- [ ] T014 Fact: operator more sheet rows — reports, no manager labels; manager has both (Q1)
- [ ] T015 Fact: theme row shows `تم تیره` or `تم روشن`; toggling keeps layer open (Q3)
- [ ] T016 Fact: layer open at 390 — `#navBottomNav` still `display:flex`, `inert` true (Q4)
- [ ] T017 Fact: 599px — `.cp-sheet-handle` visible; 600px more open — no handle (Q2)
- [ ] T018 Fact: pending badge `#navPendingBadgeBottom` uses error-dot/on-primary when count &gt; 0 (Q6)
- [ ] T019 Fact: pending tab accessible name `در انتظارها، {n} مورد` with Persian digits when badge shown (Q6)
- [ ] T020 Fact: `navGo('reports')` → more tab active chrome, not primary tabs (Q5)
- [ ] T021 Optional: `Scripts/pr-r5-od06-bottom-nav-selftest.mjs` + `PrR5Od06BottomNavJsTests.cs` wiring for DOM order without browser
- [ ] T022 Run targeted filter — expect **RED**

**Checkpoint**: RED documented before HTML/JS edits.

---

## Phase 2 — GREEN product (ordered)

- [ ] T030 `index.html`: remove `body.cp-layer-open #navBottomNav` hide; Q5/Q6 CSS; `.cp-more-*` styles; `aria-label` on nav (Q7)
- [ ] T031 `app.js` `navBuildBottomNav` + `navSyncBottomNav` — order, labels, ARIA (Q2/Q5/Q7)
- [ ] T032 `app.js` `navOpenMoreSheet` — cpCustom more UI, `cpMoreSheet`, Q1 rows + Q3 theme + logout + بستن
- [ ] T033 `app.js` `navPaintBadge` — Q6 button accessible name on pending tab
- [ ] T034 `cp-layer.js` `setPageInert` — include `#navBottomNav` (Q4)
- [ ] T035 `cp-layer.js` `closeActive` — inert lift before focus return to more opener (Q4)
- [ ] T036 `cp-layer.js` resize / `syncLayerPresentationForViewport` — 600 sheet↔dialog, ≥1024 close (Q2)
- [ ] T037 `cp-layer.js` handle re-append after `clearPanel` on reopen (AC-NV3)
- [ ] T038 Targeted Playwright filter **GREEN**

---

## Phase 3 — Wave 1 / 2 regression

- [ ] T040 Update `VariantCWave1Tests.cs` only if old order/label/hidden-nav assertions fail — align with Q2/Q5
- [ ] T041 Update `OperatorPanelNavRedesignTests.cs` / screenshot tests if needed
- [ ] T042 `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~VariantCWave1|FullyQualifiedName~PrR5"` — green
- [ ] T043 `scripts/agent/test.sh all` — full green

---

## Phase 4 — Screenshots (non-gating artifacts)

- [ ] T050 Implement capture for frames F1–F14 (`plan.md`) light+dark → temp dir default `Path.GetTempPath()/checkpoint-pr-r5-od06-screenshots`
- [ ] T051 Document screenshot paths in implement PR notes (not committed PNGs)

---

## Phase 5 — Mutants (local, reverted)

- [ ] T060 M1–M12 (`plan.md` table): inject each mutant, confirm mapped test RED, revert — zero leftover diff
- [ ] T061 `git diff --name-only` ⊆ Stage 3 allow-list

---

## Dependencies

- Phase 0 → 1 → 2 → 3 → 5; Phase 4 may follow Phase 2 GREEN
- PR-R1 merge before Phase 2 `cp-layer.js` work (Phase 0 T001)

**STOP**: No implementation until `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav`.