# /speckit.analyze — Official brand logo Windows (`specs/059b-brand-logo-windows`)

**Date:** 2026-12-25  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; BQ-1..BQ-8 verbatim  
**Base:** `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956`  
**Stage 0 sha256:** `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e`  
**UI/UX sha256:** `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce`  
**Verdict:** **PASS** — Stage 1 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match the Stage 1 Lane N brief, locked BQ-1..BQ-8, UI/UX kiosk/installer/Shell rules that those BQs kept, Stage 0 Lane N criteria AC-5..AC-14, mutants MI-6..MI-15, and the Windows traps that apply after BQ answers. Live `e2e7f3da` still has the 16×16 Shell placeholder, no kiosk ApplicationIcon or in-UI mark, and no installer Setup/wizard/uninstall icon directives. Stage 3 will replace Shell brand ico bytes, add kiosk icon + 64px theme marks, brand both Inno 6.7.1 installers from script-relative assets, and prove the work with TDD tests on net10 hashes and Windows net48 WPF/ISCC.

Stage 1 fence is **`specs/059b-brand-logo-windows/**` only**. Planned Stage 3 allow-list is kiosk sources, `shell-brand.ico` only, installer tree, `ci-installer.ps1`, and Windows/kiosk/Shell tests. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Stage 0 report still names `origin/main` `7c3d1e37` and open PR #150 | **Accepted** — brief requires branch from `e2e7f3da` after #150 merge |
| A2 | LOW | UI/UX §5 still lists kiosk splash and tray | **Accepted** — BQ-4 locks no splash, no tray, no SVG |
| A3 | LOW | UI/UX §5 installer small image names `checkpoint-mark-small-48.png` or 55px | **Accepted** — Stage 0 trap 7 + brief asset `wizard-small-icon.png` 256×256 |
| A4 | LOW | UI/UX §5 welcome banner names lockup SVG | **Accepted** — Stage 0 trap 8 + brief asset `wizard-banner-server.png` 404×772; kiosk has no welcome banner (BQ-5) |
| A5 | LOW | BQ-4 “SetupPanel header if appropriate” | **Accepted** — live SetupPanel has header + ThemeToggle; spec locks placement; no new Persian |
| A6 | LOW | `GameClub.Kiosk` is net48-only, so WPF cannot run on net10 | **Accepted** — plan T5: net10 hashes/PNG size; net48 Windows WPF |
| A7 | LOW | Stage 0 AC-1..AC-4 / MI-1..MI-5 are web | **Accepted** — BQ-1/BQ-2/BQ-7 Lane W out of scope |
| A8 | LOW | `UninstallDisplayIcon` value was not spelled in BQ-5/BQ-6 | **Accepted** — plan T3 `{app}\checkpoint-app.ico` plus `[Files]` install; valid `.ico` on both server layouts |
| A9 | LOW | Shell Stage 3 fence is one ico path, so csproj cannot change | **Accepted** — ApplicationIcon already points at `shell-brand.ico` |
| A10 | LOW | Tray hash tests PASS on base | **Accepted** — they are guards (MI-15), not feature RED tests |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-5 kiosk theme mark | US2 FR-004 FR-005 FR-006 | §2 §5 | T014–T017 T051–T053 |
| AC-6 kiosk exe icon | US2 FR-003 | §2 §5 | T018 T050 |
| AC-7 lock icon-only | US2 FR-004 FR-008 | §2 | T015 T052 T054 |
| AC-8 splash/tray skipped | FR-007 BQ-4 | §2 | T019 |
| AC-9 Shell icon + tray status | US1 FR-001 FR-002 | §1 | T010–T013 T030 T040–T042 |
| AC-10 Setup exe icons | US3 FR-009 FR-010 | §3 §4 §5 | T020 T060 T061 T064 |
| AC-11 server welcome banner | US3 FR-010 | §4 | T061 T063 T066 |
| AC-12 wizard small header | US3 FR-009 FR-010 | §3 §4 | T020 T032 T060 T061 |
| AC-13 compile + script-relative | US3 FR-011 | §4 §7 | T020 T063 |
| AC-14 no regressions | FR-018 | §5 §7 | T013 T042 T065 T066 T073 |
| BQ-1..BQ-2 Lane W out | Clarifications FR-016 | forbidden | T002 T070 T071 |
| BQ-3 Shell ico / tray | FR-001 FR-002 | §1 | T010 T011 T030 |
| BQ-4 kiosk rules | FR-003..FR-007 | §2 | T014–T019 T050–T055 |
| BQ-5 kiosk installer | FR-009 | §3 | T020 T060 T065 |
| BQ-6 server installer | FR-010 FR-011 | §4 | T020 T061 T063 |
| BQ-7 lane split | FR-016 | allow-list | T070 T071 |
| BQ-8 receipts skipped | Out of scope | forbidden | T071 |
| TDD red-first | FR-015 | §5 | T010–T022 |
| Shell sha256 + 4 tray untouched | SC-001 FR-001 FR-002 | inventory | T010 T011 T033 |
| Kiosk ApplicationIcon + Lock/Setup + ThemeToggle net48+net10 | FR-003..FR-006 | §2 §5 | T014–T018 |
| Both `.iss` ISCC 6.7.1 + repo-relative + UninstallDisplayIcon | FR-009..FR-012 | §3 §4 | T020 T060–T064 |
| Kiosk `DisableWelcomePage=yes` | FR-009 | §3 | T020 T060 T065 |
| `PackageRemoval*` untouched | FR-016 | forbidden | T071 |
| MI-6..MI-15 | spec mutants | §5 | T010–T020 T065 |
| Encoding `.iss` / `.ps1` | FR-013 | §6 | T004 T062 T074 |
| `InnoScriptRealWindowsGuards` | FR-013 | §6 | T062 |
| FR-001..FR-020 | Requirements | Architecture | Phase 0–6 |
| Zero invented Persian | FR-008 SC-008 | T054 | T054 |
| No EF migration | Classification | Technical context | (none) |

## Ground-truth symbol verification (`e2e7f3da`)

| Symbol / claim | Verified |
|----------------|----------|
| Shell `<ApplicationIcon>Assets\shell-brand.ico</ApplicationIcon>` `GameClub.Shell.csproj:13` | Yes |
| `shell-brand.ico` 16×16 placeholder sha256 `346ae00b…3c46` | Yes |
| Tray hashes listed in spec/plan | Yes |
| `ShellTrayHost` loads four tray icos | Yes |
| `ShellTrayHostIconLoadTests` | Yes |
| Kiosk csproj net48, no ApplicationIcon | Yes |
| `LockPanel` / `ThemeToggle` / `SetupPanel` header + toggle | Yes |
| `KioskThemeResources.ToggleAndPersist` | Yes |
| `CheckpointServer.iss` no SetupIcon/Wizard/UninstallDisplayIcon; `DisableWelcomePage=no` | Yes |
| `CheckpointKiosk.iss` `DisableWelcomePage=yes`; no brand directives | Yes |
| `KioskInstallStatic.Tests.ps1` locks welcome disabled | Yes |
| `ci-installer.ps1` ISCC 6.7.1 + `$staticTests` unlisted-file fail | Yes |
| `.iss` UTF-8 no BOM + LF; `ci-installer.ps1` BOM + LF | Yes |
| Official export hashes and PNG sizes | Yes |
| No receipt rendering in `src/` | Yes |
| `docs/CONTEXT.md` unfilled | Yes |

## Stage 1 file list (this push)

- `specs/059b-brand-logo-windows/spec.md`
- `specs/059b-brand-logo-windows/clarify-questions.md`
- `specs/059b-brand-logo-windows/plan.md`
- `specs/059b-brand-logo-windows/tasks.md`
- `specs/059b-brand-logo-windows/analyze.md`

## Constitution / fence

- Stage 1 writes specs only.
- No `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**` edits.
- No asset copy into the repo.
- No PR.
- No implement.

**PASS.** Stage 1 complete. **STOP before implement.** Do not write `APPROVED: implement specs/059b-brand-logo-windows`. No PR.
