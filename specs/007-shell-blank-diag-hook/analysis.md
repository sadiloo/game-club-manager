# /speckit.analyze — 007-shell-blank-diag-hook (Stage 2)

**Inputs**: `specs/007-shell-blank-diag-hook/spec.md` (with Coordinator ruling 2026-12-08), `specs/007-shell-blank-diag-hook/plan.md`, `specs/007-shell-blank-diag-hook/tasks.md`
**Date**: 2026-12-08

## Severity Summary

| Severity | Count |
|----------|------:|
| CRITICAL | **0** |
| HIGH | **0** |
| MEDIUM | **0** |
| LOW | **2** |

---

## CRITICAL

*(none)*

## HIGH

*(none)*

## MEDIUM

*(none)*

## LOW

### L1 — Historical `clarify-questions.md` remains unanswered

**Finding**: `specs/007-shell-blank-diag-hook/clarify-questions.md` retains the Stage 1 unanswered questions.
**Resolution**: **Justified** — audit trail; `spec.md` `## Clarifications` (Coordinator ruling 2026-12-08) is authoritative and resolves all 5 items (Q1 B, Q2 A, Q3 A, Q4 B, Q5 B).

### L2 — Optional Spec Kit artifacts (`research.md`, `data-model.md`, `contracts/`) omitted

**Finding**: Only `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`, and `analysis.md` are present.
**Resolution**: **Justified** — scoped diagnostics/CI-guard fix with no database schema, API contracts, or new domain entities.

---

## Requirement & Ruling Traceability Matrix

| Source Requirement / Ruling | Covered in `plan.md` | Covered in `tasks.md` | Verification / Mutant |
|-----------------------------|----------------------|-----------------------|-----------------------|
| FR-001 (remove `IsEnabledForTests`) | Detailed Design Item 1 | T001, T003, T014 | Reflection test + `grep -rn IsEnabledForTests src/ tests/` |
| FR-002 / Q2 A (default OFF, logging-only, 0 `MainWindow` diff) | Detailed Design Item 1 | T003, T004, T014 | `git diff -- src/GameClub.Shell/MainWindow.xaml.cs` empty |
| FR-003 / Q1 B (keep cache, single-path injected reader, no global env mutation) | Detailed Design Item 1 | T003, T004 | `ShellBlankRaceTrace` tests, zero `SetEnvironmentVariable` |
| FR-004 / Q2 A (guard in both `Log*` and call sites) | Detailed Design Item 1 | T003, T004 | `shell_blank_race_diagnostics_log_methods_are_noop_when_disabled` |
| FR-005 / Q3 A (default-OFF test + mutant in suite) | Detailed Design Item 1 | T004, T005, T006 | `z_diag_enabled_by_default` in `shell-blank-race-mutant-suite.ps1` |
| FR-006 / Q4 B / Q5 B (script in place, `python3` + pinned `PyYAML` `--require-hashes`, fail closed) | Detailed Design Item 2 | T007, T010, T011, T012 | Missing-PyYAML contract test in `shell-blank-race-contract-tests.ps1` |
| FR-007 (`ci.yml` job `linux`, `ubuntu-24.04`, step `test net10`, unconditional, no exclusion in other jobs) | Detailed Design Item 2 | T008, T012, T013 | `z_probe_filter_moved_to_other_job`, `z_probe_step_wrong_condition` |
| FR-008 (`shell-blank-race-checks.yml` job `shell_blank_race_windows_archive_proof`, `windows-2022`, unconditional) | Detailed Design Item 2 | T008, T012, T013 | `z_checks_probe_moved_to_other_job` |
| FR-009 (fail-closed test + structural mutants) | Detailed Design Item 2 | T007, T008, T009, T013 | Contract test + mutant suite RED -> GREEN |
| FR-010 (TDD RED commit first per item, no weakened tests) | Constitution Check | T001–T002, T007–T009 | Separate RED commits + `red-green-log.md` |

## Allowed-Paths Audit

Every file planned for Stage 3 edits falls inside the allowed paths of Block 4 + Round Override -1:
- `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs` (Round Override -1)
- `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs` (Block 4 + Round Override -1)
- `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1` (Block 4 + Round Override -1)
- `scripts/windows/shell-blank-race-pyyaml-requirements.txt` (Block 4 `scripts/windows/shell-blank-race-*`)
- `scripts/windows/shell-blank-race-contract-tests.ps1` (Block 4 + Round Override -1)
- `scripts/windows/shell-blank-race-mutant-suite.ps1` (Block 4 + Round Override -1)
- `.github/workflows/shell-blank-race-checks.yml` (Block 4 `.github/workflows/shell-blank-race*.yml`)
- `specs/007-shell-blank-diag-hook/*` (Round Override -1)

## Prerequisites for Stage 3

`spec.md` (clarified) ✓ `plan.md` ✓ `tasks.md` ✓ `analysis.md` ✓
Blocked only on coordinator token: `APPROVED: implement specs/007-shell-blank-diag-hook`.
