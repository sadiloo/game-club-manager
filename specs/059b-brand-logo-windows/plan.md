# Implementation Plan: Official brand logo — Windows (`059b-brand-logo-windows`)

**Branch**: `cursor/brand-logo-windows` | **Date**: 2026-12-25 | **Spec**: [spec.md](./spec.md)

**Request Summary**: Apply the official Checkpoint app icon and theme marks to Windows Shell, kiosk, and both Inno installers, without touching Lane W, tray status icons, or receipts.

**Input**: Feature specification from `specs/059b-brand-logo-windows/spec.md` (locked **BQ-1..BQ-8**; **0 open clarify questions**).

**Stage 3**: implement in progress after `APPROVED: implement specs/059b-brand-logo-windows`. Stage 2 **ADJ-N1..ADJ-N5** applied: server ico dest `{app}\tools`; Windows ISCC-from-TEMP + embedded PNG/icon extract; exe icon pixel compare; WPF pixel/64px/persist/both-toggle proofs; assets copied from verified exports.

**Base**: `main` `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956`.

**UI/UX**: sha256 `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce`.

**Stage 0**: sha256 `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e`.

## Summary

On base `e2e7f3da`, Shell still ships a 16×16 placeholder `shell-brand.ico`, kiosk has no ApplicationIcon or in-UI mark, and both `.iss` files omit Setup/wizard/uninstall icon directives.

Stage 3 (after explicit implement approval) will:

1. Write RED tests first (asset hashes, WPF marks, installer directives/compile).
2. Replace only `src/GameClub.Shell/Assets/shell-brand.ico` bytes with `checkpoint-app.ico`. Leave the four tray icos untouched.
3. Add kiosk `ApplicationIcon` and 64px theme-aware PNG marks on `LockPanel` and beside the `SetupPanel` header, switching with `ThemeToggleButton`.
4. Vendor installer assets under `installer/assets/` and set Inno Setup 6.7.1 directives with script-relative paths.
5. Keep kiosk `DisableWelcomePage=yes`. Keep `PackageRemoval*` and Lane W files untouched.
6. Prove hashes on net10, WPF/exe icons on Windows net48, and ISCC compile on the windows-installer job.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# WPF kiosk `net48`; Shell `net48`; Inno Setup `.iss` 6.7.1; Windows PowerShell `.ps1` |
| Primary types | `KioskThemeResources`; `MainWindow` / `LockPanel`; `SetupPanel`; `ThemeToggleButton`; Inno `[Setup]` image directives |
| Storage | Committed binary assets. **No EF migration.** |
| Testing | xUnit via `scripts/agent/test.sh`; Windows `ci-integration.ps1` (`Category=WindowsWpf`); `ci-shell.ps1` (`Category=WindowsShell`); `ci-installer.ps1` ISCC 6.7.1 + static tests |
| Target | Linux net10 CI proves hashes/PNG size and compiles kiosk net48. Windows CI proves WPF, exe icons, tray load, ISCC |
| Constraints | Stage 1 = specs only; Stage 3 allow-list only; TDD; zero invented Persian; `.iss` UTF-8 no BOM + LF; Persian `.ps1` UTF-8 BOM + LF; `InnoScriptRealWindowsGuards` green |
| Scale | 1 Shell ico replace; 3 kiosk asset files; 2 XAML surfaces; 2 `.iss` files; 3 installer assets; new tests |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **BQ-1..BQ-2** | Lane W only | No `src/GameClub.Server/**` or Server tests |
| **BQ-3** | Replace `shell-brand.ico`; tray icos untouched | Byte copy; hash lock on four tray files; no Shell C#/XAML/csproj edit |
| **BQ-4** | No splash/tray/SVG; ApplicationIcon; 64px theme PNG on LockPanel and SetupPanel header | Kiosk csproj + Assets + XAML/code-behind; theme notification |
| **BQ-5** | Kiosk: keep `DisableWelcomePage=yes`; SetupIcon + UninstallDisplayIcon + WizardSmallImage only | No `WizardImageFile` on kiosk |
| **BQ-6** | Server: SetupIcon + UninstallDisplayIcon + WizardImage + WizardSmallImage; repo-relative paths | `installer/assets/*`; `[Files]` for uninstall ico |
| **BQ-7** | Lane N vs Lane W zero overlap | Allow-list below |
| **BQ-8** | Receipts skipped | No print/receipt files |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1 = `specs/059b-brand-logo-windows/**` only | PASS |
| TDD RED→GREEN | PASS — tasks require RED first |
| Zero invented Persian | PASS |
| At most one EF migration, named after spec ID | PASS — **zero** migrations |
| Stage 1 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

The repository constitution file is an unfilled template. This plan follows the Stage 1 brief, locked BQ-1..BQ-8, UI/UX spec, Stage 0 report, and `AGENTS.md` except where the brief overrides PR handling.

## Official asset inventory (copy in Stage 3; do not copy in Stage 1)

Source dir: `/cursor/stores/bot/059-official-brand-logo/exports/`

| Source file | sha256 | Dims / frames | Stage 3 destinations |
| --- | --- | --- | --- |
| `checkpoint-app.ico` | `00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945` | ICO, 6 PNG frames 16/32/48/64/128/256 | `src/GameClub.Shell/Assets/shell-brand.ico` (bytes replace); `src/GameClub.Kiosk/Assets/checkpoint-app.ico`; `installer/assets/checkpoint-app.ico` |
| `checkpoint-mark-dark-128.png` | `b4e48ca49dee00394b362fb68880b3e1c853c4c21a958d831c504892d350b2a7` | PNG 128×128 RGBA | `src/GameClub.Kiosk/Assets/checkpoint-mark-dark-128.png` |
| `checkpoint-mark-light-128.png` | `9b09185c985b2736dd87c50e3316f9cc3fa9664f9b92001ebaea632cf0175275` | PNG 128×128 RGBA | `src/GameClub.Kiosk/Assets/checkpoint-mark-light-128.png` |
| `wizard-banner-server.png` | `0e5d416cff29c23ef5f8d3f99f9ba2889506062c375ba5f399599ec37cb64781` | PNG 404×772 RGB | `installer/assets/wizard-banner-server.png` |
| `wizard-small-icon.png` | `17bc489c046fe2710bff667fcf180f255dbbcc994cbc0165571cf140c41b759f` | PNG 256×256 RGBA | `installer/assets/wizard-small-icon.png` |

Do **not** vendor SVG, favicon, splash lockup, small 16–48 marks, or a light `checkpoint-app.ico`.

### Base tray / placeholder hashes (must stay, except shell-brand after replace)

| File | sha256 on `e2e7f3da` |
| --- | --- |
| `src/GameClub.Shell/Assets/shell-brand.ico` | `346ae00bbeaafcc683c137b63a61fb299330412e6542899387ff8d275d843c46` (placeholder; Stage 3 replaces) |
| `src/GameClub.Shell/Assets/tray-stopped.ico` | `445ac9cce21f6ce7a318f137059c216ff7dfb98773f41fe52aca6874e6e2b9a2` |
| `src/GameClub.Shell/Assets/tray-green.ico` | `65ec231085fad1a3c8c75473421ad5631f4ae629f877906a2c673b5cb106f000` |
| `src/GameClub.Shell/Assets/tray-yellow.ico` | `3078dcd2d6fc2a8296db1e54fa287caae0525eb334e5ea90da56de33cdd12cef` |
| `src/GameClub.Shell/Assets/tray-red.ico` | `ece24835c1978c22aceac256afad9069b6a092e07df815bdd3543a30be9a57e3` |

## Stage 3 allow-list

- `specs/059b-brand-logo-windows/**`
- `src/GameClub.Kiosk/**`
- `src/GameClub.Shell/Assets/shell-brand.ico` **only**
- `installer/**`
- `scripts/windows/ci-installer.ps1`
- `tests/GameClub.Kiosk.Windows.IntegrationTests/**`
- `tests/GameClub.Shell.Windows.IntegrationTests/**`
- `tests/GameClub.Shell.Tests/**` (net10 hash tests)

## Stage 3 forbidden

- `src/GameClub.Server/**`
- `tests/GameClub.Server.Tests/**`
- `src/GameClub.Shell/**` except `Assets/shell-brand.ico`
- `src/GameClub.Shell/Assets/tray-stopped.ico`, `tray-green.ico`, `tray-yellow.ico`, `tray-red.ico`
- `src/GameClub.Kiosk.Core/**`, `src/GameClub.Kiosk.Guard/**`, `src/GameClub.Billing/**`
- `tests/GameClub.Billing.Tests/PackageRemoval*`
- `wwwroot/**`, receipts, Lane W brand files
- `.github/workflows/**` (existing jobs already run the needed test projects)

## Architecture

### 1. Shell (BQ-3)

`GameClub.Shell.csproj` already has:

```xml
<ApplicationIcon>Assets\shell-brand.ico</ApplicationIcon>
<Resource Include="Assets\shell-brand.ico" />
```

Stage 3 overwrites `shell-brand.ico` with the official 6-frame `checkpoint-app.ico`. `MainWindow.xaml` has no `Icon=`; the window inherits the exe icon. Installer `[Icons]` already point at `GameClub.Shell.exe`.

`ShellTrayHost` continues to load `tray-stopped/green/yellow/red.ico`. `ShellTrayHostIconLoadTests` stays the tray load proof. New tests hash the four tray files and the replaced brand file.

### 2. Kiosk (BQ-4)

`GameClub.Kiosk.csproj` today is net48 WPF with no ApplicationIcon and no Resources.

Stage 3:

1. Add `<ApplicationIcon>Assets\checkpoint-app.ico</ApplicationIcon>`.
2. Add `<Resource Include="Assets\checkpoint-app.ico" />` and `<Resource Include="Assets\checkpoint-mark-dark-128.png" />` / `checkpoint-mark-light-128.png`.
3. Insert a WPF `Image` (`x:Name="LockBrandMark"`) at the top of `LockPanel`, 64×64, `Stretch="Uniform"`, no caption.
4. Insert `Image` (`x:Name="SetupBrandMark"`) beside the existing `SetupPanel` header `کیوسک PC چک‌پوینت`. Keep that header text unchanged.
5. Add a theme-changed notification on `KioskThemeResources` (same assembly). `ToggleAndPersist` and `ApplyInstallDefault` raise it after dictionaries swap. `MainWindow` and `SetupPanel` refresh mark `Source` from pack URIs:
   - dark: `pack://application:,,,/Assets/checkpoint-mark-dark-128.png`
   - light: `pack://application:,,,/Assets/checkpoint-mark-light-128.png`
6. Preload both `BitmapImage` instances (UI/UX §3, PNG form).
7. Do not add splash, tray, WinForms, or SVG packages.
8. Do not add Persian text. Do not change pairing/login/setup field layout beyond inserting the 64px image.

`ThemeToggleButton` exists twice: `MainWindow.xaml` `ThemeToggle` (visible with `LockPanel`) and an unnamed toggle on `SetupPanel`. Both call `KioskThemeResources.ToggleAndPersist`. Marks listen to the shared theme notification so either toggle swaps both marks.

### 3. Kiosk installer (BQ-5)

Keep:

```
DisableWelcomePage=yes
DisableReadyPage=yes
```

Add to `[Setup]` (script-relative; `.iss` lives in `installer/kiosk/`):

```
SetupIconFile=..\assets\checkpoint-app.ico
WizardSmallImageFile=..\assets\wizard-small-icon.png
UninstallDisplayIcon={app}\checkpoint-app.ico
```

Add to `[Files]`:

```
Source: "..\assets\checkpoint-app.ico"; DestDir: "{app}"; Flags: ignoreversion
```

Do **not** add `WizardImageFile`. `KioskInstallStatic.Tests.ps1` must keep asserting `DisableWelcomePage=yes`.

### 4. Server installer (BQ-6)

Keep `DisableWelcomePage=no`, `WizardStyle=modern`, existing 058 dir-page behaviour, and welcome captions.

Add to `[Setup]` (`.iss` lives in `installer/server/`):

```
SetupIconFile=..\assets\checkpoint-app.ico
WizardImageFile=..\assets\wizard-banner-server.png
WizardSmallImageFile=..\assets\wizard-small-icon.png
UninstallDisplayIcon={app}\checkpoint-app.ico
```

Add to `[Files]`:

```
Source: "..\assets\checkpoint-app.ico"; DestDir: "{app}"; Flags: ignoreversion
```

`{app}\checkpoint-app.ico` is valid for legacy `{app}` = Server folder and unified `{app}` = install root. Do not point `UninstallDisplayIcon` at `GameClub.Shell.exe` with a layout-specific path. Do not use `{code:...}` in `[Setup]`.

`ci-installer.ps1` `Invoke-IsccCompile` passes an absolute `.iss` path while CWD is the repo root. Inno resolves `SetupIconFile` / `Wizard*File` / `[Files] Source` relative to the script directory, which satisfies “never dependent on runtime CWD”. No staging copy is required if those relative paths compile. If a compile log shows a missing image, Stage 3 may add a copy into a compiler-relative folder; it must still not read CWD.

Legacy compile of archived `7c3d1e37` `CheckpointServer.iss` stays on the old script and does not need the new assets.

### 5. Tests (TDD)

RED on `e2e7f3da` before product edits:

| Proof | Project | TFM | RED today because |
| --- | --- | --- | --- |
| Shell brand sha256 = official; tray sha256 unchanged | `tests/GameClub.Shell.Tests` | net10 | brand hash is placeholder |
| Shell exe icon frames (Windows) | `tests/GameClub.Shell.Windows.IntegrationTests` `Category=WindowsShell` | net48 | placeholder 16×16 |
| Kiosk asset sha256 + PNG 128×128 | `tests/GameClub.Kiosk.Windows.IntegrationTests` (no `#if NET48`) | net10 | files absent |
| Kiosk ApplicationIcon + WPF marks + toggle | same project, `#if NET48`, `Category=WindowsWpf` | net48 | no icon/mark |
| Installer directives, relative paths, hashes, kiosk welcome lock, UninstallDisplayIcon | new `installer/tests/BrandLogoWindows.Tests.ps1` | Windows installer job | directives absent |
| ISCC 6.7.1 compile both scripts | existing `ci-installer.ps1` Build | Windows | would fail after directives if assets missing; RED for tests is missing directives |

Hash/dimension tests are behavioural on committed bytes. WPF tests decode `Image.Source` and assert `PixelWidth`/`PixelHeight` or rendered 64px size. Exe icon tests extract frames on Windows. Static `.iss` checks are additional guards; they are not the only proof (Stage 0 trap 12).

`ci-installer.ps1` change: append `BrandLogoWindows.Tests.ps1` to `$staticTests`. Keep BOM + LF.

New `.ps1` test file: English/ASCII, LF. If any Persian appears, UTF-8 with BOM + LF.

### 6. Encoding and Inno guards

- Edit `.iss` as UTF-8 without BOM + LF.
- Do not introduce `PayloadDirExists`, `PayloadFileExists`, U+2068/U+2069, or `Format()` `%n` / `%1`..`%9`.
- `InnoScriptRealWindowsGuards.Tests.ps1` stays in `$staticTests` and must print ok.

### 7. CI map

| Job | What it proves for this feature |
| --- | --- |
| `linux` | net10 hash/PNG tests; kiosk net48 compile |
| `windows` | Shell.Tests hashes; kiosk net48 build |
| `windows-kiosk-integration` | `Category=WindowsWpf` mark/toggle tests |
| `windows-shell` | tray load + Shell icon tests (`Category=WindowsShell`) |
| `windows-installer` | static brand test, ISCC 6.7.1, acceptance legs |

## Stage 0 coverage map

| Stage 0 item | Plan section |
| --- | --- |
| AC-5 theme mark | §2 §5 |
| AC-6 kiosk exe icon | §2 §5 |
| AC-7 lock icon-only | §2 |
| AC-8 splash/tray skipped | §2 BQ-4 |
| AC-9 Shell icon + tray status | §1 |
| AC-10 Setup exe icons | §3 §4 §5 |
| AC-11 server banner | §4 |
| AC-12 small header 256px | §3 §4 |
| AC-13 compile + compiled-in images | §4 §7 |
| AC-14 no regressions | §5 §7 |
| TDD red-first | §5 |
| Shell sha256 + 4 tray untouched | §1 inventory |
| Kiosk ApplicationIcon + Lock/Setup + ThemeToggle net48+net10 | §2 §5 |
| Both `.iss` ISCC 6.7.1 + repo-relative + UninstallDisplayIcon | §3 §4 |
| Kiosk `DisableWelcomePage=yes` | §3 |
| `PackageRemoval*` untouched | forbidden list |
| Traps 1–7 | Architecture + tests |

## Project structure

### Documentation (this feature)

```text
specs/059b-brand-logo-windows/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md
```

### Source (Stage 3)

```text
src/GameClub.Shell/Assets/shell-brand.ico          # bytes only
src/GameClub.Kiosk/GameClub.Kiosk.csproj
src/GameClub.Kiosk/Assets/checkpoint-app.ico
src/GameClub.Kiosk/Assets/checkpoint-mark-dark-128.png
src/GameClub.Kiosk/Assets/checkpoint-mark-light-128.png
src/GameClub.Kiosk/MainWindow.xaml(.cs)
src/GameClub.Kiosk/Views/SetupPanel.xaml(.cs)
src/GameClub.Kiosk/Themes/KioskThemeResources.cs
installer/assets/checkpoint-app.ico
installer/assets/wizard-banner-server.png
installer/assets/wizard-small-icon.png
installer/server/CheckpointServer.iss
installer/kiosk/CheckpointKiosk.iss
installer/tests/BrandLogoWindows.Tests.ps1
scripts/windows/ci-installer.ps1
tests/GameClub.Shell.Tests/ShellBrandIconHashTests.cs
tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellBrandIconExtractTests.cs
tests/GameClub.Kiosk.Windows.IntegrationTests/Brand/KioskBrandAssetHashTests.cs
tests/GameClub.Kiosk.Windows.IntegrationTests/Wpf/KioskBrandMarkThemeTests.cs
```

**Structure Decision**: keep existing Shell/Kiosk/installer layout. Add asset folders. Do not add projects or packages.

## Complexity tracking

No constitution violations. No new dependency. No migration.

## NOTICED BUT NOT TOUCHING

- Stage 0 report still cites `origin/main` `7c3d1e37` and open PR #150; live base is `e2e7f3da`.
- `KioskThemeResources` comment still says “no user toggle in MVP-B”; toggle exists. Do not rewrite that comment unless a Stage 3 edit already touches the file.
- Guard exe has no ApplicationIcon; out of BQ scope.
- UI/UX §5 kiosk tray/splash rows remain unimplemented by BQ-4.
