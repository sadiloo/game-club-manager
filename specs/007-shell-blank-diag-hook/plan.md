# Implementation Plan: Shell-Blank Diagnostics Hook Removal & CI Probe Policy Guard Hardening

**Branch**: `007-shell-blank-diag-hook` (git branch: `cursor/shell-blank-ab`) | **Date**: 2026-12-08 | **Spec**: `specs/007-shell-blank-diag-hook/spec.md`

**Input**: Feature specification from `specs/007-shell-blank-diag-hook/spec.md` (with Coordinator ruling 2026-12-08 verbatim).

## Summary

1. **Item 1 (`ShellBlankRaceDiagnostics` hook removal — Q1 B, Q2 A, Q3 A)**:
   - Remove `internal static bool IsEnabledForTests` from `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs`.
   - Extract a single-code-path internal type `ShellBlankRaceTrace(Func<string, string?> getEnvironmentVariable, Action<string> writeLog)` inside `ShellBlankRaceDiagnostics.cs` that computes and caches `Enabled` once in its constructor and guards every `Log*` method with `if (!Enabled) return;`.
   - Have `ShellBlankRaceDiagnostics` hold `private static readonly ShellBlankRaceTrace Default = new(Environment.GetEnvironmentVariable, ShellFileLog.Write);` and forward `Enabled` and all 4 `Log*` methods to `Default`. Keep `src/GameClub.Shell/MainWindow.xaml.cs` completely untouched (0 diff).
   - Rewrite `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs` to exercise `ShellBlankRaceTrace` (injected env reader + in-memory log sink, zero `Environment.SetEnvironmentVariable` calls) and the default `ShellBlankRaceDiagnostics.Enabled` OFF invariant.
   - Add the "enabled by default" mutant (`z_diag_enabled_by_default`) to `scripts/windows/shell-blank-race-mutant-suite.ps1`.
2. **Item 2 (`shell-blank-race-ci-probe-policy-guard.ps1` hardening — Q4 B, Q5 B)**:
   - Pin `PyYAML` with `--require-hashes` in `scripts/windows/shell-blank-race-pyyaml-requirements.txt` (including Linux/Windows/sdist hashes for the pinned version) and install it in `.github/workflows/shell-blank-race-checks.yml` (`shell_blank_race_static_checks` job).
   - Strengthen `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1` in place to invoke `python3` with `yaml.safe_load` over `.github/workflows/ci.yml` and `.github/workflows/shell-blank-race-checks.yml`. Fail closed (non-zero + clear `::error::`, never skip) if `python3` or `PyYAML` is unavailable.
   - Verify structurally:
     - `ci.yml`: job `linux` (`runs-on: ubuntu-24.04`, no skipping/conditional `if:`), step `test net10` (no skipping/conditional `if:`), `run` executes `dotnet test GameClub.linux.slnf` with `-f net10.0` and `--filter` excluding `Category!=ShellBlankRaceCiMetadataProbe`; no other job in `ci.yml` excludes `Category!=ShellBlankRaceCiMetadataProbe`.
     - `shell-blank-race-checks.yml`: job `shell_blank_race_windows_archive_proof` (`runs-on: windows-2022`, no skipping/conditional `if:`), a step with no skipping/conditional `if:` executes `dotnet test` targeting `ci_shell_integration_filter_metadata_probe` without excluding `Category!=ShellBlankRaceCiMetadataProbe`; no `dotnet test` step in `shell-blank-race-checks.yml` excludes `Category!=ShellBlankRaceCiMetadataProbe`.
   - Add a fail-closed contract test for missing `PyYAML` in `scripts/windows/shell-blank-race-contract-tests.ps1` (using an isolated `python3` shim with `-I -S` on `PATH` so `import yaml` fails with `ModuleNotFoundError` without adding any test hook to the guard script).
   - Add mutants in `scripts/windows/shell-blank-race-mutant-suite.ps1`:
     - `z_probe_filter_moved_to_other_job` (moves `Category!=ShellBlankRaceCiMetadataProbe` / `test net10` step from `linux` to another job in `ci.yml`)
     - `z_probe_step_wrong_condition` (adds `if: false` to `linux`'s `test net10` step in `ci.yml`)
     - `z_checks_probe_moved_to_other_job` (moves `ci_shell_integration_filter_metadata_probe` out of `shell_blank_race_windows_archive_proof` in `shell-blank-race-checks.yml`).

## Technical Context

**Language/Version**: C# (.NET Framework 4.8 for `GameClub.Shell`, .NET 10.0 for `GameClub.Shell.Tests`), PowerShell 7.x (`pwsh`), Python 3.12 (`python3` + `PyYAML`).

**Primary Dependencies**: Existing repo manifests (`xunit` 2.9.2, `Microsoft.NET.Test.Sdk` 17.12.0) + `PyYAML` pinned with `--require-hashes` (approved via Q5 B).

**Storage**: N/A (diagnostics trace writes to `ShellFileLog`; tests inject an in-memory `Action<string>` sink).

**Testing**: `dotnet test` (`GameClub.Shell.Tests` on `net10.0`), `pwsh` contract tests (`shell-blank-race-contract-tests.ps1`) and mutant suite (`shell-blank-race-mutant-suite.ps1`), `actionlint`, `gitleaks`.

**Target Platform**: Linux CI (`ubuntu-24.04`, `.NET 10`, `pwsh`, `python3`) and Windows CI (`windows-2022`, `.NET 4.8` + `.NET 10`).

**Project Type**: Desktop WPF kiosk shell diagnostics library + CI verification harness scripts.

**Constraints**:
- Zero diff in `src/GameClub.Shell/MainWindow.xaml.cs` (Q2 A).
- Zero process-global env mutation in `ShellBlankRaceDiagnosticsTests` (Q1 B).
- Zero test-only hooks in `src/**` (FR-001).
- Strict TDD: separate RED commit (with recorded failing assertion) before GREEN commit for each item (FR-010).
- Fail-closed when `python3` or `PyYAML` is missing (Q5 B).
- All touched files end with trailing LF (`shell-blank-race-final-newline-check.ps1`).

## Constitution & Governance Check

*GATE: Checked against KERNEL-SK, AGENTS.md, and Round Override -1.*

| Gate | Status | Notes |
|------|--------|-------|
| Spec Kit Stage 1 -> 2 -> 3 | PASS | Stage 1 clarified verbatim; Stage 2 produces plan/tasks/analysis only; Stage 3 waits for exact `APPROVED: implement specs/007-shell-blank-diag-hook` token. |
| Allowed paths only | PASS | Only `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs`, `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs`, `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1`, `scripts/windows/shell-blank-race-pyyaml-requirements.txt`, `scripts/windows/shell-blank-race-contract-tests.ps1`, `scripts/windows/shell-blank-race-mutant-suite.ps1`, `.github/workflows/shell-blank-race-checks.yml`, `specs/007-shell-blank-diag-hook/`. `MainWindow.xaml.cs` untouched. |
| No test hooks in `src/` | PASS | `IsEnabledForTests` removed; `ShellBlankRaceTrace` is the single production code path used by `ShellBlankRaceDiagnostics.Default`. |
| TDD (RED commit first per item) | PASS | Item 1 RED commit -> GREEN commit; Item 2 RED commit -> GREEN commit; no tests deleted/skipped/weakened. |
| DDD (RULE 2b) | N/A | No server/domain/DB code touched. |
| Fail-closed parser (Q5 B) | PASS | Guard checks `python3` availability and `import yaml`, exiting non-zero with `::error::` if missing; contract test verifies fail-closed path. |
| No push / no PR / no rebase | PASS | New commits only on `cursor/shell-blank-ab`; push only after `GO push <sha>`. |

## Project Structure

### Documentation (this feature)

```text
specs/007-shell-blank-diag-hook/
├── spec.md                # Feature specification + verbatim Clarifications
├── clarify-questions.md   # Stage 1 unanswered questions (audit trail)
├── plan.md                # This file (Stage 2)
├── tasks.md               # Ordered TDD task list (Stage 2)
└── analysis.md            # Cross-artifact consistency & coverage check (Stage 2)
```

### Source Code & Scripts (touched in Stage 3)

```text
src/GameClub.Shell/Shell/
└── ShellBlankRaceDiagnostics.cs              # Remove IsEnabledForTests; single-path ShellBlankRaceTrace + Log* guards

tests/GameClub.Shell.Tests/
└── ShellBlankRaceDiagnosticsTests.cs         # Parallel-safe tests via ShellBlankRaceTrace + default-OFF test

scripts/windows/
├── shell-blank-race-ci-probe-policy-guard.ps1   # python3 + PyYAML structural verification of ci.yml & checks.yml
├── shell-blank-race-pyyaml-requirements.txt     # PyYAML pinned with --require-hashes
├── shell-blank-race-contract-tests.ps1          # Fail-closed missing-PyYAML test + guard invocations
└── shell-blank-race-mutant-suite.ps1            # Add z_diag_enabled_by_default & probe-policy structural mutants

.github/workflows/
└── shell-blank-race-checks.yml                  # Install pinned PyYAML (--require-hashes) in static checks job; trigger on requirements file
```

**Structure Decision**: Minimal surgical changes strictly inside the existing layout and allowed paths; `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1` stays in place (Q4 B) and `src/GameClub.Shell/MainWindow.xaml.cs` has zero diff (Q2 A).

## Detailed Design

### Item 1: `ShellBlankRaceDiagnostics` (`src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs`)

- Define `internal sealed class ShellBlankRaceTrace` in `ShellBlankRaceDiagnostics.cs`:
  - Constructor: `internal ShellBlankRaceTrace(Func<string, string?> getEnvironmentVariable, Action<string> writeLog)`
    - Validates non-null delegates (`ArgumentNullException`).
    - Computes and caches `Enabled = string.Equals(getEnvironmentVariable("GCM_SHELL_BLANK_RACE"), "1", StringComparison.Ordinal);` once.
  - Property: `internal bool Enabled { get; }`
  - Methods (`LogNavigationStarting`, `LogNavigationCompleted`, `LogPresentOffline`, `LogPanelNavTimeout`):
    - Each begins with `if (!Enabled) { return; }` (Q2 A).
    - Formats the identical `SHELL-BLANK-RACE UTC=...` payload and invokes `_writeLog(...)`.
- `internal static class ShellBlankRaceDiagnostics`:
  - `private static readonly ShellBlankRaceTrace Default = new(Environment.GetEnvironmentVariable, ShellFileLog.Write);`
  - `internal static bool Enabled => Default.Enabled;`
  - Forwards all 4 `Log*` static methods to `Default.Log*(...)`.
  - No `IsEnabledForTests` member.
- `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs`:
  - Remove `[Collection("shell_blank_race_env")]` / `ShellBlankRaceEnvCollection` (no process-global env mutation anymore, safe for parallel execution).
  - Tests (one behavior per test, snake_case per `.cursor/rules/dotnet-tests.mdc`):
    1. `shell_blank_race_diagnostics_default_is_off_when_env_unset` — verifies `ShellBlankRaceTrace` with unset reader has `Enabled == false`, and `ShellBlankRaceDiagnostics.Enabled == false` when the process env var is unset.
    2. `shell_blank_race_diagnostics_rejects_non_one_env_values` — `[Theory]` with `null`, `""`, `"0"`, `"true"`, `"false"`, `"1 "` -> `Enabled == false`.
    3. `shell_blank_race_diagnostics_caches_enabled_state_at_construction` — mutating the backing dictionary after construction does not change `Enabled` (both OFF->ON and ON->OFF directions).
    4. `shell_blank_race_diagnostics_log_methods_are_noop_when_disabled` — calls all 4 `Log*` methods on a disabled `ShellBlankRaceTrace` and asserts 0 lines written.
    5. `shell_blank_race_diagnostics_logs_trace_when_env_is_one` — calls `LogPresentOffline` (and `LogNavigationStarting`, `LogNavigationCompleted`, `LogPanelNavTimeout`) on an enabled `ShellBlankRaceTrace` and asserts `SHELL-BLANK-RACE` + `phase=...` + sanitized URI are written.
- **TDD RED -> GREEN sequence for Item 1**:
  - **RED commit**: Update `ShellBlankRaceDiagnosticsTests.cs` to assert (via reflection on `typeof(ShellBlankRaceDiagnostics)`) that `IsEnabledForTests` does NOT exist, AND test that calling `LogPresentOffline` when `Enabled` is false writes nothing — Wait: on the current `ShellBlankRaceDiagnostics.cs`, `ShellBlankRaceTrace` does not exist yet, so compiling a test referencing `ShellBlankRaceTrace` would be a compile error rather than a runtime assertion failure!
  - Let's make sure the RED commit compiles and fails on a **real runtime assertion** (not a compile error)!
    - How? On base tree `22b360bd`, `ShellBlankRaceDiagnosticsTests.cs` can add a `[Fact]` asserting via reflection that `typeof(ShellBlankRaceDiagnostics).GetProperty("IsEnabledForTests", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)` is `null` (fails RED because `IsEnabledForTests` currently exists!), AND a `[Fact]` asserting that `ShellBlankRaceDiagnostics.LogPresentOffline(...)` does not write when `GCM_SHELL_BLANK_RACE` is unset (or that `ShellBlankRaceDiagnostics` exposes a single-path `ShellBlankRaceTrace` type / constructor). Even better:
      - RED commit tests fail at runtime by assertion:
        1. `Assert.Null(typeof(ShellBlankRaceDiagnostics).GetProperty("IsEnabledForTests", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))` -> **RED** (Actual: `Boolean IsEnabledForTests`).
        2. `Assert.NotNull(typeof(ShellBlankRaceDiagnostics).Assembly.GetType("GameClub.Shell.Shell.ShellBlankRaceTrace"))` -> **RED** (Actual: `null`).
        3. Calling `ShellBlankRaceDiagnostics.LogPresentOffline(...)` when `ShellBlankRaceDiagnostics.Enabled` is `false` writes nothing (currently `LogPresentOffline` writes unconditionally without checking `Enabled`!) -> **RED**.
    - Then the **GREEN commit** removes `IsEnabledForTests`, implements `ShellBlankRaceTrace` with `if (!Enabled) return;` in all 4 `Log*` methods, updates `ShellBlankRaceDiagnosticsTests.cs` to directly instantiate `ShellBlankRaceTrace` for all 5 behavioral tests + keeps the reflection guard test asserting `IsEnabledForTests` is absent, and adds `z_diag_enabled_by_default` to `shell-blank-race-mutant-suite.ps1`.
    - Zero compile-error REDs — every RED is a real runtime assertion failure!

### Item 2: `shell-blank-race-ci-probe-policy-guard.ps1` + PyYAML pinning

- **Pinned PyYAML**:
  - Create `scripts/windows/shell-blank-race-pyyaml-requirements.txt` pinning a single `PyYAML` version with `--hash=sha256:...` for all official PyPI wheels + sdist so `python3 -m pip install --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt` succeeds on both `ubuntu-24.04` and `windows-2022`.
  - Update `.github/workflows/shell-blank-race-checks.yml`:
    - Add `scripts/windows/shell-blank-race-pyyaml-requirements.txt` to `on.pull_request.paths`.
    - In `shell_blank_race_static_checks`, add a step installing PyYAML via `python3 -m pip install --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt` before `shell blank race contract tests`.
- **Guard script (`scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1`)**:
  - Support optional `-CiYmlPath` and `-ChecksYmlPath` parameters? Wait — remember B5: do NOT add override params that could be abused under `GITHUB_ACTIONS=true`, OR if we don't even need override params, `shell-blank-race-mutant-suite.ps1` already mutates `.github/workflows/ci.yml` and `.github/workflows/shell-blank-race-checks.yml` in place with `try/finally` restore! Keeping zero override params avoids any B5/override surface completely.
  - Check `Get-Command python3 -ErrorAction SilentlyContinue`; if missing, emit `::error::python3 is required for shell-blank-race-ci-probe-policy-guard.ps1 (fail-closed)` and `exit 10`.
  - Run inline Python script via `python3 -c ... <ci.yml> <checks.yml>`:
    - Try `import yaml`; on `ImportError`, print `::error::PyYAML is required for shell-blank-race-ci-probe-policy-guard.ps1 (install with pip install --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt)` and `sys.exit(11)`.
    - Parse `ci.yml` with `yaml.safe_load`:
      - Verify `jobs` is a dict containing `linux`.
      - Verify `jobs["linux"]["runs-on"] == "ubuntu-24.04"`.
      - Verify `jobs["linux"]` has no `if` key (or reject any `if` key that is not absent/unconditional).
      - In `jobs["linux"]["steps"]`, locate step with `name == "test net10"`:
        - Verify it exists and has no `if` key (reject any `if:` condition on `test net10`).
        - Verify its `run` string contains a `dotnet test` command line referencing `GameClub.linux.slnf`, `-f net10.0`, and `--filter` with `Category!=ShellBlankRaceCiMetadataProbe`.
      - Across all OTHER jobs in `ci.yml` (`job_id != "linux"`), verify NO step's `run` string contains `Category!=ShellBlankRaceCiMetadataProbe`.
    - Parse `shell-blank-race-checks.yml` with `yaml.safe_load`:
      - Verify `jobs` contains `shell_blank_race_windows_archive_proof` with `runs-on == "windows-2022"` and no `if` key.
      - Verify inside `shell_blank_race_windows_archive_proof["steps"]`, at least one step with no `if` key has a `run` string running `dotnet test` with `ci_shell_integration_filter_metadata_probe` and NOT containing `Category!=ShellBlankRaceCiMetadataProbe`.
      - Across ALL jobs/steps in `shell-blank-race-checks.yml`, verify NO step's `run` string contains `dotnet test` with `Category!=ShellBlankRaceCiMetadataProbe`.
  - Propagate Python's exit code directly as scalar `[int]$LASTEXITCODE`.
- **Fail-closed missing-PyYAML contract test** (`scripts/windows/shell-blank-race-contract-tests.ps1`):
  - Create a temporary directory with an executable `python3` wrapper script (`#!/bin/sh\nexec /usr/bin/python3 -I -S "$@"` on Linux; on Windows `.cmd` if ever run there, though static checks run on Linux) prepended to `PATH` inside a `try/finally` block, invoke `shell-blank-race-ci-probe-policy-guard.ps1`, assert `$LASTEXITCODE -ne 0` and output matches `PyYAML is required`.
- **TDD RED -> GREEN sequence for Item 2**:
  - **RED commit**: Add the fail-closed missing-PyYAML test in `shell-blank-race-contract-tests.ps1` AND add the 3 new structural mutants (`z_probe_filter_moved_to_other_job`, `z_probe_step_wrong_condition`, `z_checks_probe_moved_to_other_job`) in `shell-blank-race-mutant-suite.ps1`. Run contract tests / mutant suite -> **RED** (current flat-regex guard exits 0 on all 4!).
  - **GREEN commit**: Add `scripts/windows/shell-blank-race-pyyaml-requirements.txt`, update `.github/workflows/shell-blank-race-checks.yml`, and implement the `python3` + `PyYAML` structural guard in `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1`. Re-run contract tests & mutant suite -> **GREEN**.

## Complexity Tracking

No constitution violations; zero new abstractions beyond the single-path `ShellBlankRaceTrace` required by Q1 B.
