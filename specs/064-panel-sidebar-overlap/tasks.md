# Tasks: Desktop sidebar header overlaps nav

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/panel-sidebar-overlap-fix`  
**Status**: Stage 1 complete after this push — **STOP** (await implement approval)

**Rule**: **TDD** — RED geometry tests on `8817b74f` first, then GREEN `index.html` only (minimal). **No** BottomNav edits. **No** Figma parity.

---

## Phase 0 — Gate (before product edit)

- [ ] T000 Confirm explicit implement approval for `specs/064-panel-sidebar-overlap` before Stage 3
- [ ] T001 [P] Re-read owner minimal-scope lock in `spec.md` (no redesign / no BottomNav / Figma deferred)
- [ ] T002 [P] Confirm base SHA `8817b74fa4b80faac0e60fec2702bef6c01aef2b`; overlap repro: `index.html:369–371` + tall `#appHeader`
- [ ] T003 [P] Confirm allow-list: `wwwroot/operator/index.html` (+ `app.js` only if plan’s DOM option requires it); `tests/GameClub.Server.Tests/**`; this spec dir

**Checkpoint**: Fence confirmed. No product code yet (this PLAN push).

---

## Phase 1 — RED tests (Stage 3, first commit on implement)

**Files (new)**:

- `tests/GameClub.Server.Tests/PanelSidebarOverlapE2eTests.cs`

**Harness**: `[Collection("server")]`, `GameClubWebApplicationFactory`, `OperatorPanelPlaywrightHelper`, `BrowserInstallGate`, `S3TestHelpers.ResetAsync`, viewport **1280×960**, `?nav=single`.

- [ ] T101 **AC-1 / AC-4**: Manager — foreach `data-nav-target` in `hall,customers,pending,shift,reports,settings,security`: navigate, run overlap+hittable evaluate (**must FAIL on base** at least on `settings`)
- [ ] T102 **AC-2**: Operator — foreach `hall,customers,pending,shift,reports` (**RED on base** if overlap exists on all routes)
- [ ] T103 **AC-3**: Manager — force two-line `#appHeader h1` (test-only DOM/style); assert `hall` hittable and non-intersecting (**RED on base**)
- [ ] T104 **AC-5**: Mobile 390×844 — `#navBottomNav` hall tab hittable; document desktop assert skipped (**should PASS on base** — guard against accidental BottomNav/sidebar regressions)

**Checkpoint**: At least one desktop test red on base; mobile sanity green.

---

## Phase 2 — GREEN layout (Stage 3)

**Files**: `src/GameClub.Server/wwwroot/operator/index.html` (required)

- [ ] T201 Implement desktop flex sidebar shell per `plan.md` §Proposed fix — remove `top: 96px` magic offset (**M-1** killer target)
- [ ] T202 Verify `navGo` / `navBuildMenu` unchanged behaviour; no copy changes (**AC-6**)
- [ ] T203 If `#appHeader` reparented: update any broken `#app > #appHeader` tests (`BrandLogoWebE2eTests`, `VariantC*` as needed) — **test-only** adjustments

**Checkpoint**: T101–T103 green.

---

## Phase 3 — Mutants & regression (Stage 3)

- [ ] T301 Manually revert to **M-1** (`top: 96px`); confirm T101/T103 fail
- [ ] T302 Manually apply **M-2** / **M-3**; confirm killers fail
- [ ] T303 Run `OperatorPanelNavRedesignTests` + `VariantCWave1Tests` (desktop nav cases) + `BrandLogoWebE2eTests`
- [ ] T304 Run `scripts/agent/test.sh all` or CI-equivalent Server.Tests Release net10.0
- [ ] T305 **PackageRemoval*** — zero edits; still green (**AC-7**)

---

## Phase 4 — Ship checklist

- [ ] T401 Newline scan on touched files vs `8817b74f`
- [ ] T402 Encoding UTF-8 LF on `index.html` + new `.cs`
- [ ] T403 Single implement PR; spec dir updated if implementation diverges

**Checkpoint**: Ready for review / merge.
