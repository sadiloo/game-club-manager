# Feature Specification: Official brand logo — Windows Shell, Kiosk, and installers (`059b-brand-logo-windows`)

**Feature Branch**: `cursor/brand-logo-windows` (git); SpecKit dir `specs/059b-brand-logo-windows`

**Created**: 2026-12-25

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Locked **BQ-1..BQ-8**. **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / installer / script / asset copy this push**.

**Input**: Stage 1 brief for Lane N `059b-brand-logo-windows` — apply the approved official Checkpoint brand logo to the Windows desktop Shell exe icon, the WPF kiosk exe icon and lock/setup marks, and both Inno Setup 6.7.1 installers.

**Base commit (branch root)**: `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956` (`main`, Merge PR #150).

**Stage 0 criteria**: `/cursor/stores/bot/059-official-brand-logo/stage0/REPORT.md` sha256 `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e`.

**UI/UX spec**: `/cursor/stores/bot/059-official-brand-logo/spec-brand-official-logo.md` sha256 `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce`.

**Classification (planned Stage 3, after `APPROVED: implement specs/059b-brand-logo-windows`)**: Windows Shell icon bytes + WPF kiosk branding + Inno Setup 6.7.1 wizard images. TDD RED→GREEN. Zero invented Persian copy. Zero EF migrations. Lane W (`059a-brand-logo-web`) is a parallel, zero-overlap lane.

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/059b-brand-logo-windows/**`

### Strictly forbidden in Stage 1

- Any edit under `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**`
- Copying brand assets into `src/` or `installer/`
- Opening / closing / merging a PR
- Implementation

---

## Goal

On live `main` (`e2e7f3da`), the official Checkpoint mark is approved, but Windows surfaces still show placeholders or the .NET default:

1. `GameClub.Shell.exe` uses `src/GameClub.Shell/Assets/shell-brand.ico`, a single 16×16 32bpp frame (1150 bytes, sha256 `346ae00bbeaafcc683c137b63a61fb299330412e6542899387ff8d275d843c46`).
2. `GameClub.Kiosk` has no `<ApplicationIcon>`, no `Assets` folder, and no in-UI brand mark. `LockPanel` shows the English title `Checkpoint PC Kiosk`. `SetupPanel` shows the existing header `کیوسک PC چک‌پوینت`. Theme switching already exists via `ThemeToggleButton` and `KioskThemeResources`.
3. `installer/server/CheckpointServer.iss` and `installer/kiosk/CheckpointKiosk.iss` have no `SetupIconFile`, `WizardImageFile`, `WizardSmallImageFile`, or `UninstallDisplayIcon`. The kiosk installer keeps `DisableWelcomePage=yes`, locked by `installer/tests/KioskInstallStatic.Tests.ps1`.

After this feature (Stage 3, after implement approval):

1. Shell exe/window/taskbar/desktop-shortcut icon bytes equal official `checkpoint-app.ico`. The four status tray icons stay byte-identical.
2. Kiosk exe/taskbar icon equals `checkpoint-app.ico`. `LockPanel` and the `SetupPanel` header show the icon-only 64px PNG mark for the current theme and swap when `ThemeToggleButton` is used. No splash, no kiosk tray, no SVG library, no new Persian sentence.
3. Both compiled Setup exes carry `checkpoint-app.ico`. The server wizard shows `wizard-banner-server.png` (404×772) and `wizard-small-icon.png` (256×256). The kiosk wizard shows the small header image only, with `DisableWelcomePage=yes` preserved. Compile-time image paths are script-relative, never CWD-relative.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956` (`origin/main` after fetch) |
| Stage 0 sha256 | **PASS** — `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e` |
| UI/UX sha256 | **PASS** — `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce` |
| Brand asset sha256 | **PASS** — five Lane N files match the brief (inventory in `plan.md`) |
| Feature dir | **PASS** — `specs/059b-brand-logo-windows` |
| Git branch | **PASS** — `cursor/brand-logo-windows` from `e2e7f3da` |
| Spec Kit | **PASS** — `.specify/` present; constitution is an unfilled template; no `.specify/feature.json` |
| `docs/CONTEXT.md` | Unfilled. README Domain through Still open has no brand-logo rule |
| Goal already met on base? | **NO** — placeholder Shell ico; kiosk has no ApplicationIcon/mark; both `.iss` files lack wizard/setup icon directives |
| Clarify | **PASS** — **0 open**; BQ-1..BQ-8 locked |
| Stage 1 fence | **PASS** — specs only |
| PR #150 | **PASS** — merged; this branch starts from `e2e7f3da` |

### Observed `main` (`e2e7f3da`) ground truth (read-only)

| Claim | Confirmed on `e2e7f3da` |
| --- | --- |
| Shell ApplicationIcon | `src/GameClub.Shell/GameClub.Shell.csproj:13` `<ApplicationIcon>Assets\shell-brand.ico</ApplicationIcon>` |
| Shell brand resource | `GameClub.Shell.csproj:32` `<Resource Include="Assets\shell-brand.ico" />` |
| Shell placeholder ico | `Assets/shell-brand.ico` 1 frame 16×16, 1150 bytes, sha256 `346ae00bbeaafcc683c137b63a61fb299330412e6542899387ff8d275d843c46` |
| Shell tray icons | `tray-stopped.ico` `445ac9cce21f6ce7a318f137059c216ff7dfb98773f41fe52aca6874e6e2b9a2`; `tray-green.ico` `65ec231085fad1a3c8c75473421ad5631f4ae629f877906a2c673b5cb106f000`; `tray-yellow.ico` `3078dcd2d6fc2a8296db1e54fa287caae0525eb334e5ea90da56de33cdd12cef`; `tray-red.ico` `ece24835c1978c22aceac256afad9069b6a092e07df815bdd3543a30be9a57e3` |
| Tray loader | `ShellTrayHost.cs:32,67–71,152–183` loads `tray-stopped/green/yellow/red.ico` from pack resources |
| Tray load test | `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellTrayHostIconLoadTests.cs` |
| Shell window Icon | `MainWindow.xaml` has no explicit `Icon=`; inherits exe icon |
| Shell TFM | `net48` WPF + WinForms |
| Kiosk TFM | `src/GameClub.Kiosk/GameClub.Kiosk.csproj` `net48` WPF only; no WinForms; no ApplicationIcon; no Resource items |
| Kiosk lock UI | `MainWindow.xaml:18–22` `LockPanel` + `TextBlock` `Checkpoint PC Kiosk` |
| Kiosk theme toggle | `MainWindow.xaml:12–16` `ThemeToggleButton x:Name="ThemeToggle"`; visibility tied to `LockPanel` in `MainWindow.xaml.cs:146–153` |
| Setup header | `Views/SetupPanel.xaml:6–14` own `ThemeToggleButton` + header `کیوسک PC چک‌پوینت` |
| Theme swap | `Themes/KioskThemeResources.cs` `ToggleAndPersist` / `ApplyToApplicationResources`; default dark `#0B0F19`; light bg `#E8EEF8` |
| Kiosk WPF tests | `tests/GameClub.Kiosk.Windows.IntegrationTests` TFMs `net48;net10.0`; WPF tests wrapped in `#if NET48`; `Category=WindowsWpf` |
| Server installer | `CheckpointServer.iss:40–41` `DisableWelcomePage=no`, `WizardStyle=modern`; no SetupIcon/WizardImage/UninstallDisplayIcon |
| Kiosk installer | `CheckpointKiosk.iss:30–31` `DisableWelcomePage=yes`, `DisableReadyPage=yes`; no SetupIcon/WizardImage/UninstallDisplayIcon |
| Kiosk welcome lock | `KioskInstallStatic.Tests.ps1:12–13` fails if `DisableWelcomePage=yes` is removed |
| ISCC pin | `scripts/windows/ci-installer.ps1:209` `[Version]"6.7.1"`; `Invoke-IsccCompile` passes absolute `.iss` path |
| Static test roster | `ci-installer.ps1:142–171` `$staticTests`; unlisted `installer/tests/*.Tests.ps1` fail CI |
| `.iss` encoding | both `.iss` files UTF-8 without BOM + LF |
| `ci-installer.ps1` encoding | UTF-8 with BOM + LF |
| Receipts | no receipt/print rendering under `src/` |
| `installer/assets` | absent |
| `src/GameClub.Kiosk/Assets` | absent |

---

## Clarifications

Locked verbatim from the Stage 1 brief. Recorded again in `clarify-questions.md`.

- **BQ-1..BQ-2:** Belong to parallel Lane W (`059a-brand-logo-web`) — explicitly out of scope for Lane N.
- **BQ-3 (Desktop Shell `GameClub.Shell`):** Replace `Assets\shell-brand.ico` with `checkpoint-app.ico`; leave the 4 colored tray status icons (`tray-stopped/green/yellow/red.ico`) 100% untouched.
- **BQ-4 (Kiosk `GameClub.Kiosk`):** No new splash, no new tray, no SVG library. Set `ApplicationIcon` = `checkpoint-app.ico`; add icon-only PNG mark (`checkpoint-mark-dark-128.png` in dark theme, `checkpoint-mark-light-128.png` in light theme, `64px` display) on `LockPanel` (and beside `SetupPanel` header if appropriate), switching automatically with `ThemeToggleButton`.
- **BQ-5 (Kiosk installer `CheckpointKiosk.iss`):** Keep `DisableWelcomePage=yes` untouched; set `SetupIconFile` (`checkpoint-app.ico`), `UninstallDisplayIcon`, and `WizardSmallImageFile` (`wizard-small-icon.png`) only (no welcome banner).
- **BQ-6 (Server installer `CheckpointServer.iss`):** Set `SetupIconFile` (`checkpoint-app.ico`), `UninstallDisplayIcon`, `WizardImageFile` (`wizard-banner-server.png`), and `WizardSmallImageFile` (`wizard-small-icon.png`). Both installers must bundle assets cleanly from repo paths (never dependent on runtime CWD).
- **BQ-7 (2 Zero-Overlap Parallel Lanes):** Lane N (`059b-brand-logo-windows`, `cursor/brand-logo-windows`) is strictly Kiosk + Shell + Installers; Lane W (`059a-brand-logo-web`, `cursor/brand-logo-web`) is strictly web panel + Server tests.
- **BQ-8 (Receipts):** Explicitly out of scope / skipped (no receipt code in `src`, post-MVP).

**SetupPanel header ruling (from BQ-4 “if appropriate” + live UI):** appropriate. `SetupPanel` already has a header and its own `ThemeToggleButton`. Stage 3 MUST place the same 64px icon-only mark beside that header. No new header sentence.

---

## User Scenarios & Testing

### User Story 1 — Operator desktop Shell shows the official app icon (Priority: P1)

A cafe operator launches `GameClub.Shell.exe` from the desktop shortcut, Start menu, or taskbar and sees the official Checkpoint app icon. Tray status colours still change with server state.

**Why this priority**: The Shell is the operator-facing Windows window. BQ-3 locks this surface.

**Independent Test**: After a Release build of `GameClub.Shell`, `shell-brand.ico` sha256 equals `checkpoint-app.ico`, the four tray ico sha256 values are unchanged, and `ShellTrayHostIconLoadTests` plus tray status tests stay green.

**Acceptance Scenarios**:

1. **Given** a built `GameClub.Shell.exe`, **When** the exe icon is extracted, **Then** frames match `checkpoint-app.ico` (16/32/48/64/128/256), not the 16×16 placeholder.
2. **Given** the Shell tray host, **When** server state is stopped/green/yellow/red, **Then** the tray still loads `tray-stopped/green/yellow/red.ico`.
3. **Given** the Stage 3 diff, **When** listing Shell paths, **Then** the only Shell file changed is `src/GameClub.Shell/Assets/shell-brand.ico`.

---

### User Story 2 — Kiosk window and lock/setup screens show the official mark (Priority: P1)

A player or staff member sees the official app icon on the kiosk exe/taskbar. On the lock screen and first-run setup header they see the icon-only mark at 64px, dark-theme PNG on dark theme and light-theme PNG on light theme. Using `ThemeToggleButton` swaps the mark with the theme. Existing lock, pairing, login, and setup controls stay in place.

**Why this priority**: UI/UX §5 kiosk rows that BQ-4 kept in scope.

**Independent Test**: Windows STA WPF tests show `LockPanel` and `SetupPanel` `Image` sources, 64px size, decoded bitmaps, and theme swap. net10 tests prove committed PNG/ICO sha256 and 128×128 PNG size. Built `GameClub.Kiosk.exe` icon matches `checkpoint-app.ico`.

**Acceptance Scenarios**:

1. **Given** default dark theme and completed setup, **When** `MainWindow` shows `LockPanel`, **Then** an icon-only mark is visible at 64×64 using `checkpoint-mark-dark-128.png`, with no wordmark image.
2. **Given** the lock screen, **When** `ThemeToggleButton` is clicked, **Then** the mark becomes `checkpoint-mark-light-128.png` and the light theme background applies.
3. **Given** first-run setup (`SetupPanel` visible, `LockPanel` collapsed), **When** the setup `ThemeToggleButton` is clicked, **Then** the mark beside the existing header swaps with the theme.
4. **Given** a built `GameClub.Kiosk.exe`, **When** the exe icon is extracted, **Then** frames match `checkpoint-app.ico`.
5. **Given** Stage 3 kiosk UI, **When** inspecting the window, **Then** there is no splash window, no kiosk tray, and no SVG package reference.

---

### User Story 3 — Windows installers show official Setup icons and wizard art (Priority: P1)

A technician running `CheckpointServerSetup-*.exe` sees the official Setup icon, the composed welcome banner, and the small header mark. A technician running `CheckpointKioskSetup-*.exe` sees the official Setup icon and small header mark, and still gets no welcome page. After install, Programs and Features shows the official uninstall icon. Setup compiled from a clean checkout still shows those images when the Setup exe is copied off the repo.

**Why this priority**: UI/UX §5 installer rows as locked by BQ-5 and BQ-6.

**Independent Test**: Inno Setup 6.7.1 compiles both scripts. Extracted Setup exe icons match `checkpoint-app.ico`. Static tests prove directives, script-relative asset paths, kiosk `DisableWelcomePage=yes`, and `UninstallDisplayIcon` pointing at an installed `.exe` or `.ico`. Existing installer acceptance legs stay green.

**Acceptance Scenarios**:

1. **Given** a clean checkout, **When** ISCC 6.7.1 compiles `CheckpointServer.iss`, **Then** compile succeeds and the Setup exe icon matches `checkpoint-app.ico`.
2. **Given** the server wizard on real Windows, **When** the Welcome page is shown, **Then** the side image is `wizard-banner-server.png`, undistorted, and existing welcome captions remain visible.
3. **Given** inner server and kiosk wizard pages, **When** the header is shown, **Then** the small image is `wizard-small-icon.png` (256×256 icon-only mark), not a lockup and not a 48px undersized image.
4. **Given** the kiosk installer, **When** reading `[Setup]`, **Then** `DisableWelcomePage=yes` remains and `WizardImageFile` is absent.
5. **Given** an installed product, **When** reading the Uninstall registry `DisplayIcon`, **Then** it points at an installed `.exe` or `.ico` that carries the official app icon.
6. **Given** ISCC invoked with a working directory other than the script folder, **When** compiling, **Then** brand files still resolve from paths relative to the `.iss` file.

---

### User Story 4 — Parallel lane and non-goals stay untouched (Priority: P2)

Lane W web-panel work, receipts, billing `PackageRemoval*` tests, Server runtime, and Shell tray status icons are unchanged by this lane.

**Why this priority**: BQ-1, BQ-2, BQ-7, BQ-8 and the Stage 1 fence.

**Independent Test**: Stage 3 `git diff --name-only` is a subset of the allow-list. Forbidden paths have empty diffs.

**Acceptance Scenarios**:

1. **Given** the Stage 3 diff, **When** listing files, **Then** zero paths under `src/GameClub.Server/**` or `tests/GameClub.Server.Tests/**`.
2. **Given** the four tray ico files, **When** hashing, **Then** sha256 values equal the base inventory.
3. **Given** `PackageRemoval*` tests, **When** listing the diff, **Then** those files are absent.

---

### Edge Cases

- First-run kiosk hides `LockPanel` and the MainWindow `ThemeToggle`; setup still has its own toggle and mark.
- Theme preference persists through `KioskThemeResources.ToggleAndPersist`; marks MUST follow the persisted theme on next launch.
- PNG marks are 128×128 sources displayed at 64px with aspect ratio preserved (`Stretch=Uniform`). They MUST NOT be stretched, rotated, recoloured, or given an extra shadow (UI/UX §4).
- Wizard small image is 256×256, larger than the modern 58×58 @100% area, so Inno scales it instead of centering a 48px image.
- Server banner is 404×772 (2× the modern 202×386 area; aspect ≈ 164:314).
- `[LangOptions] RightToLeft=yes` mirrors wizard layout; images still compile in. Visual RTL check is a Windows acceptance observation, not a new copy change.
- Legacy server layout (`{app}` is the Server folder) and unified layout (`{app}\Server`) both exist after feature 058. `UninstallDisplayIcon` MUST resolve on both layouts.
- Kiosk installer has no welcome page; `WizardImageFile` MUST NOT be added to “show a banner on Finished”.
- Adding a `installer/tests/*.Tests.ps1` file without listing it in `$staticTests` fails `ci-installer.ps1`.
- `InnoScriptRealWindowsGuards` scans every `.iss`/`.isl` for `PayloadDirExists`/`PayloadFileExists`, FSI/PDI, and illegal `Format()` placeholders. New `.iss` lines MUST stay clean.
- Linux CI compiles kiosk `net48` and runs `net10.0` tests. WPF runtime proof is Windows CI. net10 tests MUST still prove asset hashes and PNG dimensions.

---

## Requirements

### Functional Requirements

- **FR-001**: Stage 3 MUST replace the bytes of `src/GameClub.Shell/Assets/shell-brand.ico` with official `checkpoint-app.ico` (sha256 `00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945`). The filename and `<ApplicationIcon>Assets\shell-brand.ico</ApplicationIcon>` stay. No other file under `src/GameClub.Shell/**` MAY change.
- **FR-002**: Stage 3 MUST leave `tray-stopped.ico`, `tray-green.ico`, `tray-yellow.ico`, and `tray-red.ico` byte-identical to the base sha256 inventory in this spec. `ShellTrayHost` status mapping MUST stay.
- **FR-003**: Stage 3 MUST set kiosk `<ApplicationIcon>` to `Assets\checkpoint-app.ico` and include that file as a project icon. Built `GameClub.Kiosk.exe` MUST carry the official frames.
- **FR-004**: Stage 3 MUST add icon-only PNG marks to `LockPanel`: `checkpoint-mark-dark-128.png` when `KioskThemeResources.Current` is dark, `checkpoint-mark-light-128.png` when light, displayed at 64×64, aspect preserved, no wordmark.
- **FR-005**: Stage 3 MUST add the same 64px theme-aware icon-only mark beside the existing `SetupPanel` header `کیوسک PC چک‌پوینت`.
- **FR-006**: Marks in FR-004 and FR-005 MUST switch automatically when either `ThemeToggleButton` runs `KioskThemeResources.ToggleAndPersist`. Both PNG sources MUST be loaded before first paint of a mark so the swap does not flash a missing image (UI/UX §3 preload rule, applied to PNG because WPF has no SVG).
- **FR-007**: Stage 3 MUST NOT add a kiosk splash, kiosk tray, `UseWindowsForms`, or any SVG library.
- **FR-008**: Stage 3 MUST NOT add any new user-visible Persian sentence. Existing kiosk/installer/Shell strings stay. Icon-only marks have no caption.
- **FR-009**: `installer/kiosk/CheckpointKiosk.iss` MUST keep `DisableWelcomePage=yes`. It MUST set `SetupIconFile` to script-relative `checkpoint-app.ico`, `WizardSmallImageFile` to script-relative `wizard-small-icon.png`, and `UninstallDisplayIcon` to an installed `.exe` or `.ico`. It MUST NOT set `WizardImageFile`.
- **FR-010**: `installer/server/CheckpointServer.iss` MUST set `SetupIconFile` to script-relative `checkpoint-app.ico`, `WizardImageFile` to script-relative `wizard-banner-server.png`, `WizardSmallImageFile` to script-relative `wizard-small-icon.png`, and `UninstallDisplayIcon` to an installed `.exe` or `.ico` that remains valid on both legacy `{app}` and unified `{app}\Server` layouts.
- **FR-011**: Installer brand files MUST live in-repo (`installer/assets/`) and MUST be referenced with paths relative to the `.iss` file. Compile MUST NOT depend on process CWD. Wizard images MUST be compiled into the Setup exe.
- **FR-012**: If `UninstallDisplayIcon` names an `.ico`, Stage 3 MUST install that `.ico` to the referenced `{app}` path via a `[Files]` entry whose `Source` is script-relative.
- **FR-013**: `.iss` files MUST remain UTF-8 without BOM + LF. `.ps1` files that contain Persian MUST remain UTF-8 with BOM + LF. `scripts/windows/ci-installer.ps1` MUST keep UTF-8 with BOM + LF. `InnoScriptRealWindowsGuards` MUST stay green.
- **FR-014**: Any new `installer/tests/*.Tests.ps1` MUST be appended to `$staticTests` in `scripts/windows/ci-installer.ps1`.
- **FR-015**: Stage 3 MUST add or update tests for every behaviour change, using TDD RED on base `e2e7f3da` first. Tests MUST cover Shell ico sha256 + tray hashes, kiosk ApplicationIcon, LockPanel/SetupPanel theme swap on Windows net48, asset hashes on net10, both installers’ directives and compile, and `UninstallDisplayIcon`.
- **FR-016**: Stage 3 MUST NOT edit `src/GameClub.Server/**`, `tests/GameClub.Server.Tests/**`, `PackageRemoval*`, receipts, Lane W web assets, or `src/GameClub.Kiosk.Core/**`.
- **FR-017**: New Shell Windows integration tests MUST carry `[Trait("Category", "WindowsShell")]` so `shell-windowshell-inventory.ps1` stays consistent. New kiosk WPF tests MUST carry `[Trait("Category", "WindowsWpf")]` so `ci-integration.ps1` runs them.
- **FR-018**: Existing login, pairing, setup, theme-toggle chrome, installer welcome captions, `DisableDirPage`/`DisableWelcomePage` decisions from prior specs, and the  installer acceptance ledger MUST keep working (Stage 0 AC-14).
- **FR-019**: Official asset copies MUST match this sha256 inventory:
  - `checkpoint-app.ico` `00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945`
  - `checkpoint-mark-dark-128.png` `b4e48ca49dee00394b362fb68880b3e1c853c4c21a958d831c504892d350b2a7`
  - `checkpoint-mark-light-128.png` `9b09185c985b2736dd87c50e3316f9cc3fa9664f9b92001ebaea632cf0175275`
  - `wizard-banner-server.png` `0e5d416cff29c23ef5f8d3f99f9ba2889506062c375ba5f399599ec37cb64781` (404×772)
  - `wizard-small-icon.png` `17bc489c046fe2710bff667fcf180f255dbbcc994cbc0165571cf140c41b759f` (256×256)
- **FR-020**: Stage 1 MUST change only `specs/059b-brand-logo-windows/**`. Stage 3 allow-list is defined in `plan.md`.

### Key Entities

- **Official app icon**: `checkpoint-app.ico`, 6 PNG frames 16/32/48/64/128/256 from the dark app icon.
- **Theme mark**: icon-only PNG, dark or light, 128×128 source, 64px display.
- **Wizard banner**: composed server welcome raster `wizard-banner-server.png`.
- **Wizard small image**: icon-only `wizard-small-icon.png`.
- **Tray status icon**: existing 16×16 Shell tray ico; out of rebrand scope.

---

## Success Criteria

### Measurable Outcomes

- **SC-001**: `shell-brand.ico` sha256 equals `00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945`. Four tray sha256 values equal the base inventory.
- **SC-002**: Built `GameClub.Kiosk.exe` and `GameClub.Shell.exe` icons contain the official 16/32/48/256 frames.
- **SC-003**: On Windows STA, lock and setup marks are 64×64, decoded, theme-correct, and swap on toggle, with existing controls still present.
- **SC-004**: ISCC 6.7.1 compiles both installers. Setup exe icons match `checkpoint-app.ico`. Kiosk script still has `DisableWelcomePage=yes` and no `WizardImageFile`.
- **SC-005**: `UninstallDisplayIcon` on both scripts points at an installed `.exe` or `.ico`.
- **SC-006**: Linux `net10.0` tests prove committed asset sha256 and PNG dimensions. Windows CI proves WPF swap, exe icons, and installer compile.
- **SC-007**: Stage 3 diff ⊆ allow-list. Zero Server / Server.Tests / PackageRemoval / tray-icon / receipt / Lane W edits.
- **SC-008**: Zero new Persian user-visible sentences.

---

## Lane N acceptance criteria (from Stage 0, locked by BQ)

| ID | Criterion | Check |
| --- | --- | --- |
| AC-5 | Kiosk lock/setup mark is dark PNG on dark theme and light PNG on light theme; toggle swaps without a broken image | Windows WPF STA test |
| AC-6 | Built `GameClub.Kiosk.exe` carries `checkpoint-app.ico` frames | Windows extract + csproj ApplicationIcon |
| AC-7 | Lock screen shows icon-only mark; pairing/login layout remains | Windows WPF STA test |
| AC-8 | Splash/tray **not in scope** (BQ-4 = no) | Diff has no splash/tray/SVG |
| AC-9 | `GameClub.Shell.exe` icon equals `checkpoint-app.ico`; tray status icons still change with server state | sha256 + existing tray tests |
| AC-10 | Compiled server and kiosk Setup exe icons equal `checkpoint-app.ico` | Windows ISCC + extract |
| AC-11 | Server Welcome page shows composed official banner; locked welcome captions remain | Windows installer job / visual + existing caption tests |
| AC-12 | Inner wizard pages show icon-only small mark, not lockup, not 48px | directive + 256×256 asset |
| AC-13 | ISCC compiles from clean checkout with script-relative brand files; images compiled in | `ci-installer.ps1` Build |
| AC-14 | Existing kiosk Windows integration, Shell tray tests, installer static tests, `InnoScriptRealWindowsGuards`, and acceptance legs stay green | CI |

Stage 0 AC-1..AC-4 are Lane W and out of scope.

## Mutant intents (Lane N)

| ID | Mutant | Killer |
| --- | --- | --- |
| MI-6 | Theme toggle leaves the dark mark on the light theme | AC-5 WPF test |
| MI-7 | Kiosk `<ApplicationIcon>` missing or wrong file | AC-6 |
| MI-8 | Lock/setup shows a lockup/wordmark image | AC-7 |
| MI-9 | `shell-brand.ico` left as the 16×16 placeholder; or tray mapping collapsed to one icon | AC-9 |
| MI-10 | `SetupIconFile` omitted on server or kiosk | AC-10 |
| MI-11 | Server `WizardImageFile` omitted or default | AC-11 |
| MI-12 | `WizardSmallImageFile` omitted, lockup, or 48px | AC-12 |
| MI-13 | Wizard/setup image path depends on CWD or is not compiled in | AC-13 |
| MI-14 | Kiosk `DisableWelcomePage=yes` removed or `WizardImageFile` added | FR-009 + `KioskInstallStatic` |
| MI-15 | Tray ico bytes changed | FR-002 hash test |

Stage 0 MI-1..MI-5 are Lane W.

## Stage 0 traps that Lane N must honour

1. Desktop Shell exists and is in scope for the exe icon only (BQ-3).
2. WPF has no native SVG; use PNG (BQ-4).
3. Kiosk installer welcome page stays disabled (BQ-5).
4. Wizard small image must be ≥58px; use 256×256 `wizard-small-icon.png`.
5. Banner must be the composed 404×772 raster, not a raw lockup SVG.
6. Static `.iss` text checks are not sufficient alone; Windows compile + icon extract + WPF decode are required.
7. Interactive installer acceptance legs must stay green after image directives are added.

---

## Assumptions

1. Replacing `shell-brand.ico` bytes is sufficient for Shell because `ApplicationIcon` and `<Resource Include="Assets\shell-brand.ico" />` already point at that filename. If that assumption is wrong, the Shell window would keep the placeholder; AC-9 catches it.
2. `UninstallDisplayIcon={app}\checkpoint-app.ico` plus a `[Files]` install of that ico is valid on both server layouts. If Inno rejected `{app}` in that directive, Setup compile would fail on Windows CI.
3. `SetupPanel` header placement is appropriate under BQ-4. If product later hides setup branding, that would be a new ruling.
4. net10 tests cannot host kiosk WPF (`GameClub.Kiosk` is net48-only). net10 proves assets; net48 Windows proves WPF. If a future kiosk TFM adds WPF on net10, tests can expand then.
5. Stage 0 report `origin/main` `7c3d1e37` is stale; this Stage 1 uses `e2e7f3da` after PR #150, as the brief requires.

## Out of scope

- Lane W web panel, favicon, login lockup, Server static files, Server tests (BQ-1, BQ-2, BQ-7)
- Kiosk splash, kiosk tray, SVG library (BQ-4)
- Kiosk installer welcome banner / enabling welcome page (BQ-5)
- Receipts and thermal print (BQ-8)
- Guard exe icon
- Launcher header mark
- Light variant of `checkpoint-app.ico` (UI/UX §8 optional, not approved)
- Changing tray status colours or Shell C# / XAML
- `src/GameClub.Server/**`, `tests/GameClub.Server.Tests/**`
- Invented Persian copy
