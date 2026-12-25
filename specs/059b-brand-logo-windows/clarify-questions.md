# /speckit.clarify — 059b-brand-logo-windows (**RESOLVED**)

**Feature dir**: `specs/059b-brand-logo-windows`  
**Spec**: `spec.md` § Clarifications — `BQ-1`..`BQ-8` recorded verbatim.  
**Round**: clarify complete. This file remains the question roster. Answers are recorded verbatim in `spec.md`.  
**Lock**: 2026-12-25 via Stage 1 brief. UI/UX spec sha256 `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce`. Stage 0 sha256 `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e`.

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## Locked BQ-1..BQ-8 (verbatim)

- **BQ-1..BQ-2:** Belong to parallel Lane W (`059a-brand-logo-web`) — explicitly out of scope for Lane N.
- **BQ-3 (Desktop Shell `GameClub.Shell`):** Replace `Assets\shell-brand.ico` with `checkpoint-app.ico`; leave the 4 colored tray status icons (`tray-stopped/green/yellow/red.ico`) 100% untouched.
- **BQ-4 (Kiosk `GameClub.Kiosk`):** No new splash, no new tray, no SVG library. Set `ApplicationIcon` = `checkpoint-app.ico`; add icon-only PNG mark (`checkpoint-mark-dark-128.png` in dark theme, `checkpoint-mark-light-128.png` in light theme, `64px` display) on `LockPanel` (and beside `SetupPanel` header if appropriate), switching automatically with `ThemeToggleButton`.
- **BQ-5 (Kiosk installer `CheckpointKiosk.iss`):** Keep `DisableWelcomePage=yes` untouched; set `SetupIconFile` (`checkpoint-app.ico`), `UninstallDisplayIcon`, and `WizardSmallImageFile` (`wizard-small-icon.png`) only (no welcome banner).
- **BQ-6 (Server installer `CheckpointServer.iss`):** Set `SetupIconFile` (`checkpoint-app.ico`), `UninstallDisplayIcon`, `WizardImageFile` (`wizard-banner-server.png`), and `WizardSmallImageFile` (`wizard-small-icon.png`). Both installers must bundle assets cleanly from repo paths (never dependent on runtime CWD).
- **BQ-7 (2 Zero-Overlap Parallel Lanes):** Lane N (`059b-brand-logo-windows`, `cursor/brand-logo-windows`) is strictly Kiosk + Shell + Installers; Lane W (`059a-brand-logo-web`, `cursor/brand-logo-web`) is strictly web panel + Server tests.
- **BQ-8 (Receipts):** Explicitly out of scope / skipped (no receipt code in `src`, post-MVP).

---

## BUSINESS

No open BUSINESS questions.

BQ-1 and BQ-2 stay with Lane W. BQ-3..BQ-8 lock Shell, kiosk, both installers, lane split, and receipts.

**SetupPanel “if appropriate”:** resolved as appropriate. Live `Views/SetupPanel.xaml` already has header `کیوسک PC چک‌پوینت` and its own `ThemeToggleButton`. Stage 3 places the same 64px icon-only mark beside that header. This adds no new Persian sentence.

Stage 0 BQ-6 asked who produces the composed banner and ≥147px small header image. The Stage 1 brief supplies verified `wizard-banner-server.png` (404×772) and `wizard-small-icon.png` (256×256). No remaining production question.

---

## PERSIAN UI COPY

No open PERSIAN UI COPY questions.

Lane N adds icon-only images. It does not add a user-visible Persian sentence. Existing strings stay, including:

- Kiosk lock English title `Checkpoint PC Kiosk`
- Setup header `کیوسک PC چک‌پوینت`
- Server/kiosk installer captions already locked by prior specs

Any later request for a new Persian caption under a mark would be a new clarify round.

---

## TECHNICAL (non-blocking; recorded for plan)

These are implementation choices inside locked BQ text. They are not open questions.

| ID | Choice | Why |
| --- | --- | --- |
| T1 | Keep Shell filename `shell-brand.ico`; replace bytes only | BQ-3 names that file; Stage 3 Shell fence is that path only |
| T2 | Copy official assets into `src/GameClub.Kiosk/Assets/` and `installer/assets/` | Kiosk has no Assets folder today; installers need script-relative Sources |
| T3 | `UninstallDisplayIcon={app}\checkpoint-app.ico` on both scripts, and install that ico to `{app}` | Works on kiosk `{app}` and on both server layouts (legacy `{app}` vs unified `{app}\Server`). `{code:...}` is not used in `[Setup]` |
| T4 | Theme refresh via a `KioskThemeResources` change notification inside `GameClub.Kiosk` | Both toggles call `ToggleAndPersist`; marks must swap without a new tray/splash |
| T5 | net10 tests hash assets and read PNG IHDR; net48 Windows tests host WPF | `GameClub.Kiosk` is net48-only; Linux CI runs net10 |
| T6 | New installer static test registered in `$staticTests` | `ci-installer.ps1` fails on unlisted `installer/tests/*.Tests.ps1` |

---

## Stop rule

If a later round needs a new Persian sentence or a BUSINESS change to BQ-1..BQ-8, stop and ask. Do not invent copy or reopen locked rulings.
