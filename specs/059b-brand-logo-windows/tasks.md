# Tasks: Official brand logo — Windows (`059b-brand-logo-windows`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/brand-logo-windows`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD RED→GREEN. Locked BQ-1..BQ-8. Zero invented Persian. Zero EF migrations. Tray icos untouched. `PackageRemoval*` untouched. Lane W untouched.

**Encoding (mandatory)**:

- `.iss` files: **UTF-8 without BOM + LF**
- Any `.ps1` / `.psm1` file containing Persian text: **UTF-8 with BOM + LF**
- `scripts/windows/ci-installer.ps1`: keep **UTF-8 with BOM + LF**

**Files (Stage 3 allow-list)**: see `plan.md` Stage 3 allow-list.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/059b-brand-logo-windows` before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and BQ-1..BQ-8 still hold
- [ ] T003 [P] Confirm base ancestry `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956` or rebase onto latest `main` before Stage 3 product edits
- [ ] T004 [P] Confirm encoding rule: `.iss` UTF-8 without BOM + LF; Persian `.ps1`/`.psm1` UTF-8 with BOM + LF; `ci-installer.ps1` BOM + LF
- [ ] T005 [P] Confirm official source hashes in `plan.md` inventory still match `/cursor/stores/bot/059-official-brand-logo/exports/`

**Checkpoint**: Implement unlocked. No product code until T000.

---

## Phase 1 — RED tests first

> Write these tests FIRST. They MUST FAIL on base `e2e7f3da` except tray-hash guards, which MUST PASS on base and stay PASS after Stage 3.

- [ ] T010 [P] [US1] net10: `src/GameClub.Shell/Assets/shell-brand.ico` sha256 equals `00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945` (AC-9, MI-9, FR-001, FR-019) — `tests/GameClub.Shell.Tests/ShellBrandIconHashTests.cs`
- [ ] T011 [P] [US1] net10: tray sha256 lock — `tray-stopped.ico` `445ac9cce21f6ce7a318f137059c216ff7dfb98773f41fe52aca6874e6e2b9a2`, `tray-green.ico` `65ec231085fad1a3c8c75473421ad5631f4ae629f877906a2c673b5cb106f000`, `tray-yellow.ico` `3078dcd2d6fc2a8296db1e54fa287caae0525eb334e5ea90da56de33cdd12cef`, `tray-red.ico` `ece24835c1978c22aceac256afad9069b6a092e07df815bdd3543a30be9a57e3` (FR-002, MI-15) — same file as T010. This guard PASSes on base.
- [ ] T012 [P] [US1] Windows net48 `Category=WindowsShell`: extract `GameClub.Shell.exe` icon frames; 16/32/48/256 match official `checkpoint-app.ico` (AC-9) — `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellBrandIconExtractTests.cs`
- [ ] T013 [P] [US1] Existing `ShellTrayHostIconLoadTests` and tray status tests remain the status-colour proof (AC-9, AC-14)
- [ ] T014 [P] [US2] net10: kiosk asset files exist with plan hashes; dark/light PNG IHDR is 128×128 (AC-5, FR-019) — `tests/GameClub.Kiosk.Windows.IntegrationTests/Brand/KioskBrandAssetHashTests.cs` (no `#if NET48`)
- [ ] T015 [P] [US2] Windows net48 `Category=WindowsWpf`: `LockPanel` mark visible, 64×64, dark PNG on default dark theme, decoded, no wordmark image; pairing/login controls still present (AC-5, AC-7, MI-6, MI-8) — `tests/GameClub.Kiosk.Windows.IntegrationTests/Wpf/KioskBrandMarkThemeTests.cs`
- [ ] T016 [US2] Windows net48: click MainWindow `ThemeToggleButton`; lock mark Source becomes light PNG (AC-5, MI-6)
- [ ] T017 [US2] Windows net48: first-run `SetupPanel` mark beside existing header; setup `ThemeToggleButton` swaps dark/light PNG (AC-5, FR-005)
- [ ] T018 [P] [US2] Windows: built `GameClub.Kiosk.exe` icon frames match `checkpoint-app.ico` (AC-6, MI-7)
- [ ] T019 [P] [US2] Diff/csproj: no splash, no tray, no SVG package, no `UseWindowsForms` on kiosk (AC-8, FR-007)
- [ ] T020 [P] [US3] New `installer/tests/BrandLogoWindows.Tests.ps1`: both `.iss` files contain required directives; kiosk keeps `DisableWelcomePage=yes` and has no `WizardImageFile`; paths are `..\assets\...` (not CWD); `UninstallDisplayIcon={app}\checkpoint-app.ico`; installer asset hashes match inventory (AC-10..AC-13, MI-10..MI-14, FR-009..FR-012)
- [ ] T021 [US3] Register `BrandLogoWindows.Tests.ps1` in `$staticTests` in `scripts/windows/ci-installer.ps1` (FR-014)
- [ ] T022 [P] [US3] RED evidence: T010/T012/T014–T018/T020 fail on base `e2e7f3da`; save logs under `specs/059b-brand-logo-windows/` only if Stage 3 records RED; do not loosen tests

**Checkpoint**: RED proven. Implementation may start.

---

## Phase 2 — Foundational assets (blocking)

- [ ] T030 [P] Copy `checkpoint-app.ico` bytes onto `src/GameClub.Shell/Assets/shell-brand.ico` (FR-001). Do not edit any other Shell file.
- [ ] T031 [P] Create `src/GameClub.Kiosk/Assets/` and copy `checkpoint-app.ico`, `checkpoint-mark-dark-128.png`, `checkpoint-mark-light-128.png` with inventory hashes (FR-003, FR-004, FR-019)
- [ ] T032 [P] Create `installer/assets/` and copy `checkpoint-app.ico`, `wizard-banner-server.png`, `wizard-small-icon.png` with inventory hashes (FR-011, FR-019)
- [ ] T033 Verify four tray ico hashes still match T011 (FR-002)

**Checkpoint**: Official bytes are in allowed destinations. UI/installer wiring can proceed.

---

## Phase 3 — User Story 1 Shell icon (Priority: P1)

**Goal**: Shell exe uses official app icon; tray status icons unchanged.  
**Independent Test**: T010–T013 green; `git diff -- src/GameClub.Shell` lists only `Assets/shell-brand.ico`.

- [ ] T040 [US1] GREEN T010/T012 after T030
- [ ] T041 [US1] Confirm `GameClub.Shell.csproj` ApplicationIcon path unchanged
- [ ] T042 [US1] Run existing tray load/status tests on Windows CI (AC-14)

**Checkpoint**: US1 independently done.

---

## Phase 4 — User Story 2 Kiosk icon and marks (Priority: P1)

**Goal**: Kiosk exe icon + theme-aware 64px marks on lock and setup.  
**Independent Test**: T014–T019 green on net10 hashes and Windows WPF.

- [ ] T050 [US2] Set kiosk `<ApplicationIcon>Assets\checkpoint-app.ico</ApplicationIcon>` and `<Resource>` items in `src/GameClub.Kiosk/GameClub.Kiosk.csproj` (FR-003)
- [ ] T051 [US2] Add theme-changed notification to `src/GameClub.Kiosk/Themes/KioskThemeResources.cs`; raise after `ToggleAndPersist` and `ApplyInstallDefault` (FR-006)
- [ ] T052 [US2] Add 64×64 `LockBrandMark` `Image` to `LockPanel` in `MainWindow.xaml`; preload both PNGs; refresh on theme change in `MainWindow.xaml.cs` (FR-004, FR-006)
- [ ] T053 [US2] Add 64×64 `SetupBrandMark` beside header `کیوسک PC چک‌پوینت` in `Views/SetupPanel.xaml`; refresh on theme change in `SetupPanel.xaml.cs` (FR-005, FR-006)
- [ ] T054 [US2] No new Persian/English caption on either mark (FR-008)
- [ ] T055 [US2] GREEN T014–T018; compile kiosk with `scripts/agent/build.sh src/GameClub.Kiosk/GameClub.Kiosk.csproj`

**Checkpoint**: US2 independently done. Linux cannot run WPF — record “kiosk not run locally — verify in Windows CI”.

---

## Phase 5 — User Story 3 Installers (Priority: P1)

**Goal**: Official Setup icons, server banner, small header, uninstall icon; kiosk welcome stays disabled.  
**Independent Test**: T020–T021 green; ISCC 6.7.1 Build succeeds.

- [ ] T060 [US3] Edit `installer/kiosk/CheckpointKiosk.iss`: keep `DisableWelcomePage=yes`; add `SetupIconFile`, `WizardSmallImageFile`, `UninstallDisplayIcon`, and `[Files]` ico install (FR-009, FR-012, FR-013)
- [ ] T061 [US3] Edit `installer/server/CheckpointServer.iss`: add `SetupIconFile`, `WizardImageFile`, `WizardSmallImageFile`, `UninstallDisplayIcon`, and `[Files]` ico install (FR-010, FR-012, FR-013)
- [ ] T062 [US3] Confirm both scripts stay UTF-8 without BOM + LF; `InnoScriptRealWindowsGuards` still ok (FR-013)
- [ ] T063 [US3] GREEN T020; `ci-installer.ps1 -Phase Build` compiles both installers with ISCC 6.7.1 (AC-13)
- [ ] T064 [US3] Extract compiled Setup exe icons; frames match `checkpoint-app.ico` (AC-10)
- [ ] T065 [US3] Existing `KioskInstallStatic.Tests.ps1` still sees `DisableWelcomePage=yes` (MI-14)
- [ ] T066 [US3] Existing installer acceptance legs stay green (AC-11, AC-14). Watch UIA welcome-text lookups; do not change caption strings.

**Checkpoint**: US3 independently done.

---

## Phase 6 — User Story 4 fence and polish

- [ ] T070 [US4] `git diff --name-only` ⊆ Stage 3 allow-list (FR-016, FR-020, SC-007)
- [ ] T071 [US4] Zero diff on `src/GameClub.Server/**`, `tests/GameClub.Server.Tests/**`, tray icos, `PackageRemoval*`, `src/GameClub.Kiosk.Core/**`
- [ ] T072 [P] Targeted tests while iterating: `scripts/agent/test.sh` on Shell.Tests and Kiosk Windows integration filters named in Phase 1
- [ ] T073 Full test run once at the end: `scripts/agent/test.sh all`
- [ ] T074 Final newline / encoding scan on touched `.iss` / `.ps1` / spec files
- [ ] T075 Confirm no new `Skip=` and no loosened assertions

---

## Dependencies

- Phase 0 before any Stage 3 edit
- Phase 1 RED before Phase 2–5 product edits
- Phase 2 assets before Phase 3–5 GREEN
- US1 / US2 / US3 can proceed after Phase 2; US3 T021 can land with T020
- Phase 6 after US1–US3

## Parallel opportunities

- T010–T020 tests (except T021 register) can be written in parallel
- T030–T032 asset copies can run in parallel
- US1 Shell byte replace is independent of kiosk XAML after assets exist

## Implementation strategy

1. Finish Phase 0–1 (RED)
2. Copy assets (Phase 2)
3. Shell bytes (US1) → kiosk UI (US2) → installers (US3)
4. Fence + full test run
5. Stop. Do not open a PR unless a later brief asks.

## Stage 0 / FR coverage

| Criterion | Tasks |
| --- | --- |
| TDD red-first | T010–T022 |
| Shell `shell-brand.ico` sha256 | T010 T012 T030 T040 |
| Four tray icons untouched | T011 T013 T033 T042 |
| Kiosk ApplicationIcon | T018 T050 |
| LockPanel/SetupPanel dark/light 64px + ThemeToggle | T015–T017 T051–T053 |
| net48 + net10 | T010 T014 (net10); T012 T015–T018 (net48) |
| Both `.iss` ISCC 6.7.1 | T063 |
| Repo-relative paths, no CWD | T020 T060 T061 |
| `UninstallDisplayIcon` installed `.exe`/`.ico` | T020 T060 T061 |
| Kiosk `DisableWelcomePage=yes` | T020 T060 T065 |
| `PackageRemoval*` untouched | T071 |
| AC-5..AC-14 | T010–T066 |
| MI-6..MI-15 | T010–T020 T065 |
| FR-001..FR-020 | mapped above |
| BQ-1..BQ-8 | T002 T070 T071 |

## Notes

- Stage 1 does not execute these tasks.
- A task not listed here MUST NOT be done in Stage 3 without a plan update.
- Do not mark a task done before its validation passes.
