# Tasks: PR-R5 OD-06 mobile BottomNav + «بیشتر» sheet

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (r3)  
**Branch**: `cursor/batch01-pr-r5-mobile-bottomnav`  
**Status**: Plan r3 — **STOP before implement**.

**Rules**: Red-first Playwright. Behavioural killers only — **no** source-regex. Zero invented Persian. No `Skip=`. No server C#. Screenshots: `OPERATOR_PANEL_SCREENSHOT_DIR` or `Path.GetTempPath()`. Rebase after PR-R1 before product edits.

---

## Phase 0 — Gate

- [ ] T000 Explicit `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav`
- [ ] T001 Rebase onto `main` with PR-R1 merged; minimal `cp-layer.js` merge (checkbox branch ~1371–1382 untouched by PR-R5)
- [ ] T002 Allow-list / forbidden list (`plan.md`)
- [ ] T003 Clarifications Q1–Q7 in `spec.md`
- [ ] T004 **PR-R1 void UI gate**: after rebase, run PR-R1 void tests (checkbox default ON; **409** closed-shift dialog) at viewports **390** and **768** — must pass before PR-R5 GREEN work continues

**Checkpoint**: T000 + T001 + T004 before `index.html` / `app.js` / `cp-layer.js` edits.

---

## Phase 1 — RED tests (`PrR5Od06MobileBottomNavTests.cs`)

Create class once (**T010**), then add facts (each maps to locked killer in `plan.md`):

| Task | Killer | Fact summary |
| --- | --- | --- |
| T010 | — | Harness: `[Collection("server")]`, Chromium, panel route, helper methods for login manager/operator |
| T011 | M1 | RTL labels + decreasing `.left` at 320/390/768/1023 both roles |
| T012 | M2 | «شیفت و صندوق» exact both roles |
| T013 | M4 | Active `::before` 3px bar geometry + height parity |
| T014 | M5 | `aria-current` presence rules |
| T016 | M10, M-R5-23 partial | `aria-label` ناوبری اصلی |
| T015 | M7, M-R5-19 | Operator sheet rows 390+768; no manager-only text |
| T017 | M11, M-R5-13 | 599 handle + sheet geometry; 600 dialog no handle |
| T018 | M6 | Bottom badge token probe light+dark |
| T019 | M-R5-26 | Pending accessible name patterns (0 / 3 / 99+) |
| T020 | M12, M-R5-28 partial | Reports route → more active chrome |
| T021 | — | Optional jsdom selftest — **not** a killer |
| T033 | M-R5-21, BL-1 | Footer only [بستن]; initial focus first row |
| T034 | M-R5-22, BL-2 | cpMoreSheet id only while more open |
| T035 | M-R5-14, BL-3 | Resize 390↔768 content+focus; handle count |
| T036 | M-R5-15, BL-3 | More closes @1024; confirm stays @1024 |
| T037 | M3 | Nav visible+inert under more **and** confirm at 390/768 |
| T038 | M8 | Handle count 1 across reopen cycles |
| T039 | M9, M-R5-32 partial | Theme toggle in sheet |
| T040 | M12 | aria-expanded vs aria-current when opening more |
| T041 | M-R5-13 | Sheet attaches to bottom &lt;600 |
| T042 | M-R5-16 | Focus trap + dismiss paths |
| T043 | M-R5-17 | history.back behaviour |
| T044 | M-R5-18 | inert lift before focus |
| T045 | M-R5-19 | No primary tab duplication in sheet |
| T046 | M-R5-20 | Manager row vertical order |
| T047 | M-R5-23 | No role=tab; haspopup/controls on more |
| T048 | M-R5-24 | 44×44 + safe-area emulation |
| T049 | M-R5-25 | 320/360 clipping; 375+ labels or accName |
| T050 | M-R5-26 | Badge edge cases (may merge with T019) |
| T051 | M-R5-27 | 1024/1440 desktop chrome |
| T052 | M-R5-28 | settings/security → more active |
| T053 | M-R5-29 | Row navigation + logout |
| T054 | M-R5-30 | Reload on reports restores more active |
| T055 | M-R5-31 | Token-only colours probe |
| T056 | M-R5-32 | Theme row label on open |
| T057 | Q5 follow-up | `forcedColors: 'active'` active bar Highlight |
| T058 | M-R5-33 | Sidebar badge unchanged @1440 |
| T059 | — | Run `FullyQualifiedName~PrR5Od06` — expect **RED** |

**Checkpoint**: RED before Phase 2.

---

## Phase 2 — GREEN product

- [ ] T030 `index.html`: delete nav hide rule; 11/16/700 labels; **8px** tab radius; Q5/Q6 CSS; `.cp-more-*`; ≤360 `font-size:0` preserved; forced-colors bar
- [ ] T031 `app.js` `navBuildBottomNav` / `navSyncBottomNav` / ARIA
- [ ] T032 `app.js` `navOpenMoreSheet` — `cpCustom({ cancelOnly: true, … })`, Q1 rows, BL-2 id lifecycle
- [ ] T033 `app.js` `navPaintBadge` + pending tab name (Q6)
- [ ] T034 `cp-layer.js` `cpCustom` **cancelOnly** + initial focus (BL-1, away from ~1371–1382)
- [ ] T035 `cp-layer.js` `setPageInert` + `#navBottomNav`
- [ ] T036 `cp-layer.js` `closeActive` inert-then-focus (Q4)
- [ ] T037 `cp-layer.js` `syncLayerPresentationForViewport` + resize (BL-3); more-only ≥1024 close
- [ ] T038 `cp-layer.js` handle survival after `clearPanel` (M8)
- [ ] T039 Targeted PrR5 filter **GREEN**

---

## Phase 3 — Wave 1 / PR-R1 regression

- [ ] T060 Update **W1_T13**, **W1_T16**, **W1_T30** selectors for new more-sheet rows; **same** behaviour (logout; operator omit; owner include) — no Skip, no weaken
- [ ] T061 Other `VariantCWave1Tests` only if order/label assertions require Q2 alignment
- [ ] T062 Re-run **T004** PR-R1 void tests @390/768 after PR-R5 GREEN
- [ ] T063 `scripts/agent/test.sh` filter Wave1+PrR5 — green
- [ ] T064 `scripts/agent/test.sh all` — green

---

## Phase 4 — Screenshots (optional artifacts)

- [ ] T070 F1–F14 + 599 (`plan.md`) light/dark → `Path.GetTempPath()/checkpoint-pr-r5-od06-screenshots` when env unset

---

## Phase 5 — Mutants (local, reverted)

- [ ] T080 Inject **M1–M12** and **M-R5-13..M-R5-33** per `plan.md`; mapped Phase 1 fact goes RED; revert each — no committed mutant diff
- [ ] T081 `git diff --name-only` ⊆ allow-list

---

## Dependencies

Phase 0 → Phase 1 → Phase 2 → Phase 3 → Phase 5. T004 runs after T001 and again after T062.

**STOP**: No implementation until `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav`.
