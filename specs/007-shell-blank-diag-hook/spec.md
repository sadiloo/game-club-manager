# Feature Specification: Shell-Blank Diagnostics Hook Removal & CI Probe Policy Guard Hardening

**Feature Branch**: `007-shell-blank-diag-hook` (git branch: `cursor/shell-blank-ab`)

**Created**: 2026-12-08

**Status**: Clarified & Planned — Stage 2 (awaiting `APPROVED: implement specs/007-shell-blank-diag-hook`)

**Input**: Round Override -1 (2026-12-08 12:54 Asia/Tehran, reviewer rulings on SHELL-BLANK step 2j tree `22b360bd` / base `82cc31e`, `verdict-2j-r2.md`) and Coordinator ruling 2026-12-08 (reviewer, technical).

## Clarifications

### 2026-12-13 (صادق, via بن)

On initial panel open, a blank `about:blank` page during the ~4s first in-flight `/operator/` navigation is NOT acceptable — show a non-blank loading/placeholder `data:` page immediately before the first panel navigation starts.

### Coordinator ruling 2026-12-08 (reviewer, technical)

- Q1 B: keep the cache, behind an injected env reader/option that production uses too (a single code path). No process-global env mutation inside tests, because it races with parallel tests.
- Q2 A: the guard goes in both Log* and the call sites, with no MainWindow diff.
- Q3 A: add the mutant to the suite.
- Q4 B: the guard covers ci.yml and shell-blank-race-checks.yml; the script stays where it is.
- Q5 B: python3 + PyYAML, pinned with --require-hashes. It fails closed (non-zero, with a clear message) if the parser is missing. Never skip.

## Context & Scope Boundary

The box gate of SHELL-BLANK step 2j (`TREE 22b360bd`, base commit `82cc31eb94bfb77bfa68c445770b54199baa505d`) proved T-2j-1..T-2j-7 and flagged only two remaining items for this feature:

1. **Production test hook removal (`ShellBlankRaceDiagnostics`)**: `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs:16` exposes `internal static bool IsEnabledForTests => IsEnabledCore();`, which is a test-only hook in production code (hard-rule violation).
2. **CI probe policy guard hardening**: `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1:8` currently checks only that `Category!=ShellBlankRaceCiMetadataProbe` appears anywhere in `.github/workflows/ci.yml` via a flat string match, rather than verifying the exact job, step, and condition.

**Out of scope**: Re-proving T-2j-1..T-2j-7, any product behaviour change beyond diagnostics logging, any edits to `src/GameClub.Shell/MainWindow.xaml.cs` (zero diff per Q2 A), any money/billing/lease code, or any edits outside the allowed paths (`src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs`, its tests, the guard script and its tests, pinned PyYAML requirements + `shell-blank-race-checks.yml` workflow setup, and `specs/007-shell-blank-diag-hook/`).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Remove production test hook from `ShellBlankRaceDiagnostics` (Priority: P1)

As a maintainer enforcing no test-only hooks in production code, `ShellBlankRaceDiagnostics` must have no test-only member (`IsEnabledForTests`) while still allowing `GCM_SHELL_BLANK_RACE` diagnostics tracing (default OFF, cached once at construction, logging-only) to be verified by automated tests through the exact same production code path with zero process-global environment mutation.

**Why this priority**: Reviewer BLOCKER — production code contains a test-only property (`IsEnabledForTests`).

**Independent Test**: Run `ShellBlankRaceDiagnosticsTests` on Linux (`net10.0`) proving `GCM_SHELL_BLANK_RACE` unset/empty/non-`"1"` is OFF (cached once, `Log*` writes nothing), `"1"` is ON (trace written), and `ShellBlankRaceDiagnostics.Enabled` is OFF by default, with no `IsEnabledForTests` symbol in `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs` and zero `MainWindow.xaml.cs` diff. Apply the "enabled by default" mutant via `shell-blank-race-mutant-suite.ps1` and verify RED on a real assertion, then GREEN after revert.

**Acceptance Scenarios**:

1. **Given** `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs` is inspected and compiled, **When** searching for test-only hooks (`IsEnabledForTests` or equivalent), **Then** no test-only property/method exists in production code.
2. **Given** `GCM_SHELL_BLANK_RACE` is unset (or empty / `"0"` / `"true"` / non-`"1"`), **When** the production diagnostics instance is constructed with the injected env reader (and when the static `ShellBlankRaceDiagnostics.Enabled` default instance runs with env unset), **Then** `Enabled` is `false` (cached once), and calling any `Log*` method writes zero log lines.
3. **Given** `GCM_SHELL_BLANK_RACE` is `"1"` from the injected env reader, **When** the production diagnostics instance runs, **Then** `Enabled` is `true` (cached once even if the reader's backing value later changes) and `Log*` writes `SHELL-BLANK-RACE` trace lines with no behavioural side effects and zero diff in `MainWindow.xaml.cs` (call sites at lines 361-364, 435-446, 648-656, 1760-1763, 1779-1782).
4. **Given** a mutant in `scripts/windows/shell-blank-race-mutant-suite.ps1` changes `ShellBlankRaceDiagnostics` to be enabled by default when `GCM_SHELL_BLANK_RACE` is unset, **When** `ShellBlankRaceDiagnosticsTests` runs, **Then** the test suite fails (RED) on a real assertion and passes (GREEN) after reverting the mutant.

---

### User Story 2 - Strengthen CI probe policy guard to verify job, step, and condition (Priority: P1)

As a CI maintainer, `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1` must parse `.github/workflows/ci.yml` and `.github/workflows/shell-blank-race-checks.yml` with `python3` + pinned `PyYAML` (`--require-hashes`), failing closed if the parser is missing, and structurally verify that `Category!=ShellBlankRaceCiMetadataProbe` is on the Linux `dotnet test` step in the right job (`linux` / `ubuntu-24.04`, step `test net10`) with the right condition, and that `shell-blank-race-checks.yml` runs the metadata probe in the right Windows job with the right condition.

**Why this priority**: Reviewer requirement — flat substring match allows vacuous passes if the exclusion moves to another job or a skipped step.

**Independent Test**: Run `shell-blank-race-ci-probe-policy-guard.ps1` against clean workflows (PASS, rc=0), against a missing-PyYAML environment (FAIL closed, rc!=0 with clear error), against a mutant that moves the probe step/filter to another job in `ci.yml` (FAIL, rc!=0), and against mutants altering step condition or `shell-blank-race-checks.yml` job placement (FAIL, rc!=0).

**Acceptance Scenarios**:

1. **Given** unmodified `.github/workflows/ci.yml` and `.github/workflows/shell-blank-race-checks.yml` with `python3` + `PyYAML` available, **When** `shell-blank-race-ci-probe-policy-guard.ps1` runs, **Then** it exits `0` (`PASS`).
2. **Given** `python3` or `PyYAML` is unavailable in the runtime environment, **When** `shell-blank-race-ci-probe-policy-guard.ps1` runs, **Then** it fails closed with a non-zero exit code and a clear `::error::` message (never skips).
3. **Given** a mutant moves the `Category!=ShellBlankRaceCiMetadataProbe` filter or the `test net10` step from the `linux` job to another job (e.g. `windows` or a sibling job) in `ci.yml`, **When** `shell-blank-race-ci-probe-policy-guard.ps1` runs, **Then** it fails (RED, non-zero exit code with `::error::`).
4. **Given** a mutant adds a wrong/skipping `if:` condition to `linux`'s `test net10` step, or puts `Category!=ShellBlankRaceCiMetadataProbe` in a non-`linux` job in `ci.yml`, or moves/disables `ci_shell_integration_filter_metadata_probe` outside `shell_blank_race_windows_archive_proof` (`runs-on: windows-2022`) in `shell-blank-race-checks.yml`, **When** `shell-blank-race-ci-probe-policy-guard.ps1` runs, **Then** it fails (RED, non-zero exit code).

---

### Edge Cases

- `GCM_SHELL_BLANK_RACE` values: `null` (unset), `""`, `"0"`, `"true"`, `"false"`, `"1 "` (trailing space) all evaluate to `false`; only exact `"1"` evaluates to `true`.
- Caching invariant: changing the backing env source after `ShellBlankRaceTrace` construction does not flip `Enabled`.
- `ci.yml` contains `Category!=ShellBlankRaceCiMetadataProbe` in a YAML comment, in another job, or in a non-`dotnet test` step: YAML parser ignores comments and rejects wrong job/step placement.
- `ci.yml` has `if:` set on `linux` job or `test net10` step (e.g., `if: false`, `if: failure()`, `if: github.event_name == 'workflow_dispatch'`): guard rejects non-unconditional execution.
- `python3` missing or `PyYAML` absent (`ModuleNotFoundError`): guard exits non-zero with clear `::error::` text and never skips.
- All modified and added text files end with a trailing newline (LF) to satisfy `shell-blank-race-final-newline-check.ps1`.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs` MUST NOT contain `IsEnabledForTests` or any other test-only hook/switch.
- **FR-002**: `ShellBlankRaceDiagnostics` MUST default to OFF when `GCM_SHELL_BLANK_RACE` is unset, MUST remain logging-only with zero effect on application behaviour, and MUST NOT require any diff to `src/GameClub.Shell/MainWindow.xaml.cs` (all 5 call sites at lines 361-364, 435-446, 648-656, 1760-1763, 1779-1782 retain `if (ShellBlankRaceDiagnostics.Enabled)`).
- **FR-003**: `ShellBlankRaceDiagnostics` MUST retain process-start caching behind an injected env reader + log sink type (`ShellBlankRaceTrace`) that production itself constructs (`new ShellBlankRaceTrace(Environment.GetEnvironmentVariable, ShellFileLog.Write)`) so production and tests execute a single code path, with zero process-global environment mutation inside unit tests (Q1 B).
- **FR-004**: Every `Log*` method (`LogNavigationStarting`, `LogNavigationCompleted`, `LogPresentOffline`, `LogPanelNavTimeout`) MUST guard on `if (!Enabled) return;` in addition to the existing `MainWindow.xaml.cs` call-site guards (Q2 A).
- **FR-005**: Unit tests in `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs` MUST prove `Enabled` is OFF when `GCM_SHELL_BLANK_RACE` is unset (and for non-`"1"` values), ON when `"1"`, cached once at construction, and that `Log*` writes nothing when OFF and writes structured trace lines when ON. An "enabled by default" mutant MUST be added to `scripts/windows/shell-blank-race-mutant-suite.ps1` and go RED on a real assertion, then GREEN on revert (Q3 A).
- **FR-006**: `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1` MUST stay at its existing path and use `python3` + `PyYAML` (pinned with `--require-hashes` in `scripts/windows/shell-blank-race-pyyaml-requirements.txt`, installed in `.github/workflows/shell-blank-race-checks.yml`) to parse both `.github/workflows/ci.yml` and `.github/workflows/shell-blank-race-checks.yml` (Q4 B, Q5 B). It MUST fail closed (non-zero exit code with clear `::error::` message, never skip) if `python3` or `PyYAML` is missing.
- **FR-007**: In `.github/workflows/ci.yml`, the guard MUST verify via parsed YAML that:
  1. Job `linux` exists, has `runs-on: ubuntu-24.04`, and has no skipping/conditional `if:`.
  2. Inside job `linux`, step `test net10` exists, has no skipping/conditional `if:`, and its `run` script executes `dotnet test GameClub.linux.slnf` targeting `-f net10.0` with `--filter` containing `Category!=ShellBlankRaceCiMetadataProbe`.
  3. No other job in `ci.yml` excludes `Category!=ShellBlankRaceCiMetadataProbe`.
- **FR-008**: In `.github/workflows/shell-blank-race-checks.yml`, the guard MUST verify via parsed YAML that:
  1. Job `shell_blank_race_windows_archive_proof` exists, has `runs-on: windows-2022`, and has no skipping/conditional `if:`.
  2. Inside that job, a step with no skipping/conditional `if:` runs `dotnet test` with `ci_shell_integration_filter_metadata_probe` (and does not exclude `Category!=ShellBlankRaceCiMetadataProbe`).
  3. No `dotnet test` step in `shell-blank-race-checks.yml` excludes `Category!=ShellBlankRaceCiMetadataProbe`.
- **FR-009**: Contract tests MUST include a fail-closed test for missing `PyYAML` (proving non-zero exit + clear error message, never skipping), and `scripts/windows/shell-blank-race-mutant-suite.ps1` MUST include mutants for: (a) moving the probe step/filter to another job in `ci.yml`, (b) adding a wrong/skipping `if:` condition to `linux`'s `test net10` step, and (c) moving the metadata probe out of `shell_blank_race_windows_archive_proof` in `shell-blank-race-checks.yml` — all going RED and returning GREEN after revert.
- **FR-010**: Implementation MUST follow strict TDD: a separate RED commit (with recorded failing assertion run) before the GREEN commit for each item, with zero tests deleted, skipped, or loosened.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: `grep -rn IsEnabledForTests src/ tests/` returns zero matches, and `git diff 82cc31eb94bf..HEAD -- src/GameClub.Shell/MainWindow.xaml.cs` is empty.
- **SC-002**: `ShellBlankRaceDiagnosticsTests` passes on `net10.0` with zero `Environment.SetEnvironmentVariable` calls, proves default OFF / caching / `Log*` no-op when OFF, and fails (RED) under the "enabled by default" mutant in `shell-blank-race-mutant-suite.ps1`.
- **SC-003**: `shell-blank-race-ci-probe-policy-guard.ps1` exits `0` on the clean tree, exits non-zero (fail-closed) when `PyYAML` is missing, and exits non-zero (RED) under the "moved to another job", "wrong step condition", and "checks.yml probe moved" mutants in `shell-blank-race-mutant-suite.ps1`.
- **SC-004**: Existing builds (`GameClub.Shell` net48, `GameClub.Shell.Windows.IntegrationTests` net48, `GameClub.Shell.Tests` net10.0 with `-warnaserror`), `Shell.Tests` (Linux filter), contract tests, mutant suite, workflow/pr-paths/newline guards, `actionlint`, and `gitleaks` all pass green with clean `git status --porcelain`.

## Assumptions

- Base tree `22b360bd` (commit `82cc31eb94bfb77bfa68c445770b54199baa505d`) already satisfies T-2j-1..T-2j-7 per `verdict-2j-r2.md`; those items are not re-worked.
- All work stays on local git branch `cursor/shell-blank-ab` with NEW commits only (no amend, rebase, force, push, or PR until instructed).
- Windows runtime tests remain CI-only; Linux verifies builds (`-warnaserror`), `net10.0` unit tests, PowerShell scripts, Python/PyYAML guard, and static checks.
