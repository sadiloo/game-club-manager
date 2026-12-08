# Feature Specification: Shell-Blank Diagnostics Hook Removal & CI Probe Policy Guard Hardening

**Feature Branch**: `007-shell-blank-diag-hook` (git branch: `cursor/shell-blank-ab`)

**Created**: 2026-12-08

**Status**: Draft — Stage 1 (awaiting `/speckit.clarify` answers)

**Input**: Round Override -1 (2026-12-08 12:54 Asia/Tehran, reviewer rulings on SHELL-BLANK step 2j tree `22b360bd` / base `82cc31e`, `verdict-2j-r2.md`).

## Context & Scope Boundary

The box gate of SHELL-BLANK step 2j (`TREE 22b360bd`, base commit `82cc31eb94bfb77bfa68c445770b54199baa505d`) proved T-2j-1..T-2j-7 and flagged only two remaining items for this feature:

1. **Production test hook removal (`ShellBlankRaceDiagnostics`)**: `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs:16` exposes `internal static bool IsEnabledForTests => IsEnabledCore();`, which is a test-only hook in production code (hard-rule violation).
2. **CI probe policy guard hardening**: `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1:8` currently checks only that `Category!=ShellBlankRaceCiMetadataProbe` appears anywhere in `.github/workflows/ci.yml` via a flat string match, rather than verifying the exact job, step, and condition.

**Out of scope**: Re-proving T-2j-1..T-2j-7, any product behaviour change beyond diagnostics logging, any money/billing/lease code, or any edits outside the allowed paths (`src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs`, `src/GameClub.Shell/MainWindow.xaml.cs` diagnostics call sites only if needed, their tests, the guard script and its tests, and `specs/007-shell-blank-diag-hook/`).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Remove production test hook from `ShellBlankRaceDiagnostics` (Priority: P1)

As a maintainer enforcing no test-only hooks in production code, `ShellBlankRaceDiagnostics` must have no test-only member (`IsEnabledForTests`) while still allowing `GCM_SHELL_BLANK_RACE` diagnostics tracing (default OFF, logging-only) to be verified by automated tests through the real production read path.

**Why this priority**: Reviewer BLOCKER — production code contains a test-only property (`IsEnabledForTests`).

**Independent Test**: Run `ShellBlankRaceDiagnosticsTests` on Linux (`net10.0`) proving `GCM_SHELL_BLANK_RACE` unset/empty/non-`"1"` is OFF (no log written) and `"1"` is ON (trace written), with no `IsEnabledForTests` symbol in `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs`. Apply the "enabled by default" mutant and verify the test goes RED, then GREEN after revert.

**Acceptance Scenarios**:

1. **Given** `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs` is inspected and compiled, **When** searching for test-only hooks (`IsEnabledForTests` or equivalent), **Then** no test-only property/method exists in production code.
2. **Given** `GCM_SHELL_BLANK_RACE` is unset (or empty / `"0"` / non-`"1"`), **When** the production diagnostics enablement path is evaluated, **Then** diagnostics are OFF and no `SHELL-BLANK-RACE` log line is written.
3. **Given** `GCM_SHELL_BLANK_RACE` is set to `"1"`, **When** the production diagnostics enablement and logging path runs, **Then** diagnostics are ON and `SHELL-BLANK-RACE` trace lines are written to `ShellFileLog` with no behavioural side effects on `MainWindow.xaml.cs` (call sites at lines 361-364, 435-446, 648-656, 1760-1763, 1779-1782).
4. **Given** a mutant changes `ShellBlankRaceDiagnostics` to be enabled by default when `GCM_SHELL_BLANK_RACE` is unset, **When** `ShellBlankRaceDiagnosticsTests` runs, **Then** the test suite fails (RED) on a real assertion and passes (GREEN) after reverting the mutant.

---

### User Story 2 - Strengthen CI probe policy guard to verify job, step, and condition (Priority: P1)

As a CI maintainer, `shell-blank-race-ci-probe-policy-guard.ps1` must structurally verify that `Category!=ShellBlankRaceCiMetadataProbe` is attached to the Linux `dotnet test` step in the right job (`linux` / `ubuntu-24.04`, step `test net10`) with the right condition, so moving the filter or step to another job or disabling it via an `if:` condition cannot pass vacuously.

**Why this priority**: Reviewer requirement — flat substring match allows vacuous passes if the exclusion moves to a different job or a skipped step.

**Independent Test**: Run `shell-blank-race-ci-probe-policy-guard.ps1` against the clean `.github/workflows/ci.yml` (PASS, rc=0), then against a mutant that moves the step/filter to another job (FAIL, rc!=0) and a mutant that alters the step condition (FAIL, rc!=0).

**Acceptance Scenarios**:

1. **Given** the unmodified `.github/workflows/ci.yml` and `.github/workflows/shell-blank-race-checks.yml`, **When** `shell-blank-race-ci-probe-policy-guard.ps1` runs, **Then** it exits `0` (`PASS`).
2. **Given** a mutant moves the `Category!=ShellBlankRaceCiMetadataProbe` filter (or the entire step) from the `linux` job to another job (e.g., `windows` or a dummy job) in `ci.yml`, **When** `shell-blank-race-ci-probe-policy-guard.ps1` runs, **Then** it fails (RED, nonzero exit code with a diagnostic `::error::` message).
3. **Given** a mutant adds a skipping/wrong `if:` condition on the `linux` `test net10` step (or removes the exclusion from the `dotnet test GameClub.linux.slnf` command in that step), **When** `shell-blank-race-ci-probe-policy-guard.ps1` runs, **Then** it fails (RED, nonzero exit code).

---

### Edge Cases

- `GCM_SHELL_BLANK_RACE` set to `null` (unset), `""`, `"0"`, `"true"`, `"false"`, `"1 "` (trailing space): all must evaluate to OFF; only exact `"1"` enables tracing.
- `ci.yml` contains `Category!=ShellBlankRaceCiMetadataProbe` in a YAML comment, in another job (e.g. `windows`), or in a non-`dotnet test` step: guard must reject it.
- `ci.yml` has `Category!=ShellBlankRaceCiMetadataProbe` in both `linux` and another job (e.g. `windows`): guard must reject exclusion outside `linux` (if enforced per Q4).
- All modified and added text files must end with a trailing newline (LF) to satisfy `shell-blank-race-final-newline-check.ps1`.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs` MUST NOT contain `IsEnabledForTests` or any other test-only hook/switch.
- **FR-002**: `ShellBlankRaceDiagnostics` MUST default to OFF when `GCM_SHELL_BLANK_RACE` is unset, and MUST remain logging-only with zero effect on application behaviour at all 5 call sites in `src/GameClub.Shell/MainWindow.xaml.cs` (lines 361-364, 435-446, 648-656, 1760-1763, 1779-1782).
- **FR-003**: Production env-read / injection mechanism for `ShellBlankRaceDiagnostics` MUST be used directly by both production code and unit tests [NEEDS CLARIFICATION: Q1 — direct env read in `Enabled` vs injected reader/options vs child-process test].
- **FR-004**: Guarding of `ShellBlankRaceDiagnostics.Log*` methods when disabled MUST be consistent with call-site policy [NEEDS CLARIFICATION: Q2 — guard in both `MainWindow` and `Log*` vs call sites only vs `Log*` only].
- **FR-005**: Unit tests MUST prove `ShellBlankRaceDiagnostics` is OFF when `GCM_SHELL_BLANK_RACE` is unset (and ON when `"1"`), and an "enabled by default" mutant MUST go RED on a real assertion and GREEN on revert [NEEDS CLARIFICATION: Q3 — integrate mutant into `shell-blank-race-mutant-suite.ps1` vs standalone gate evidence].
- **FR-006**: The CI probe policy guard MUST verify structurally that `Category!=ShellBlankRaceCiMetadataProbe` is present on the Linux `dotnet test` step (`test net10`, running `dotnet test GameClub.linux.slnf ... -f net10.0`) inside the `linux` job (`runs-on: ubuntu-24.04`) with the right condition (unconditional / no skipping `if:`), and MUST fail if moved to another job or if the step/condition is wrong [NEEDS CLARIFICATION: Q4 — exact script path & `checks.yml` structural scope; Q5 — pure PowerShell parser vs Python/PyYAML].
- **FR-007**: A mutant that moves the step or `Category!=ShellBlankRaceCiMetadataProbe` filter to another job in `ci.yml` MUST cause the guard to go RED (nonzero exit code) and return GREEN after revert.
- **FR-008**: Implementation MUST follow strict TDD: a separate RED commit (with recorded failing assertion run) before the GREEN commit for each item, with zero tests deleted, skipped, or loosened.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: `grep -rn IsEnabledForTests src/ tests/` returns zero matches.
- **SC-002**: `ShellBlankRaceDiagnosticsTests` passes on `net10.0`, proves default OFF when `GCM_SHELL_BLANK_RACE` is unset, and fails (RED) under the "enabled by default" mutant.
- **SC-003**: `shell-blank-race-ci-probe-policy-guard.ps1` exits `0` on the clean tree and exits nonzero (RED) when the exclusion or step is moved to another job or given a wrong/skipping condition.
- **SC-004**: Existing builds (`GameClub.Shell` net48, `GameClub.Shell.Windows.IntegrationTests` net48, `GameClub.Shell.Tests` net10.0 with `-warnaserror`), `Shell.Tests` (Linux filter), contract tests, mutant suite, workflow/pr-paths/newline guards, `actionlint`, and `gitleaks` remain green.

## Assumptions

- Base tree `22b360bd` (commit `82cc31eb94bfb77bfa68c445770b54199baa505d`) already satisfies T-2j-1..T-2j-7 per `verdict-2j-r2.md`; those items are not re-worked.
- All work stays on local git branch `cursor/shell-blank-ab` with NEW commits only (no amend, rebase, force, push, or PR until instructed).
- Windows runtime tests remain CI-only; Linux verifies builds (`-warnaserror`), `net10.0` unit tests, PowerShell scripts, and guards.
