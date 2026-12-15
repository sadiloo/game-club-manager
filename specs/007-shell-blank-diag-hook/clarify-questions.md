# /speckit.clarify — 007-shell-blank-diag-hook (unanswered)

Generated from `specs/007-shell-blank-diag-hook/spec.md` (Stage 1).
**Owner / coordinator answer only** — agent did not resolve these.

---

## Q1 — Production read mechanism replacing `IsEnabledForTests`

**Spec reference**: FR-001, FR-003, User Story 1 (`specs/007-shell-blank-diag-hook/spec.md`).
**Code context**:
- `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs:11-16`: `EnabledCached = IsEnabledCore();`, `internal static bool Enabled => EnabledCached;`, `internal static bool IsEnabledForTests => IsEnabledCore();`
- `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs:62-66`: `IsEnabledCore()` reads `Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE")` and compares exact `"1"`.
- `src/GameClub.Shell/MainWindow.xaml.cs:361,435,648,1760,1779`: 5 call sites checking `if (ShellBlankRaceDiagnostics.Enabled)`.
- `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs:20-34`: currently calls `ShellBlankRaceDiagnostics.IsEnabledForTests` under `[Collection("shell_blank_race_env")]`.

**Question**: Which production mechanism should replace `IsEnabledForTests` so tests drive the real production path?

- **A)** Remove `EnabledCached` and `IsEnabledForTests`; make `ShellBlankRaceDiagnostics.Enabled` call `IsEnabledCore()` directly on each read (`Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE")`). `MainWindow.xaml.cs` stays unchanged, and `[Collection("shell_blank_race_env")]` unit tests drive `ShellBlankRaceDiagnostics.Enabled` directly with the real environment variable.
- **B)** Keep process-start caching in `ShellBlankRaceDiagnostics.Enabled`, and expose a production options/evaluator entry point (e.g., `ShellBlankRaceDiagnostics.IsEnabled(Func<string, string?> getEnv)` or an options struct created via `FromEnvironment(Environment.GetEnvironmentVariable)`) that production itself calls to compute `Enabled` and that unit tests invoke with controlled env lookups (plus an unset-env check on `Enabled`).
- **C)** Keep `EnabledCached` in `ShellBlankRaceDiagnostics.Enabled` with no injected reader, and test `ShellBlankRaceDiagnostics.Enabled` by spawning real child processes (or isolated `AssemblyLoadContext`s) with `GCM_SHELL_BLANK_RACE` unset vs `"1"`.

---

## Q2 — Guarding `Log*` methods when `GCM_SHELL_BLANK_RACE` is unset

**Spec reference**: FR-002, FR-004, User Story 1 (`specs/007-shell-blank-diag-hook/spec.md`).
**Code context**:
- `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs:18-60`: `LogNavigationStarting`, `LogNavigationCompleted`, `LogPresentOffline`, `LogPanelNavTimeout` currently write to `ShellFileLog.Write(...)` unconditionally, relying on callers checking `ShellBlankRaceDiagnostics.Enabled`.
- `src/GameClub.Shell/MainWindow.xaml.cs:361-364,435-446,648-656,1760-1763,1779-1782`: all 5 call sites wrap `Log*` in `if (ShellBlankRaceDiagnostics.Enabled)`.

**Question**: Where should the `Enabled` guard live so tests can verify no log is written when `GCM_SHELL_BLANK_RACE` is unset?

- **A)** Keep the 5 `if (ShellBlankRaceDiagnostics.Enabled)` guards in `MainWindow.xaml.cs` (no `MainWindow.xaml.cs` diff) AND add `if (!Enabled) return;` at the top of each `Log*` method in `ShellBlankRaceDiagnostics.cs`, so direct `Log*` calls when unset are verified no-ops (no log file created).
- **B)** Keep `MainWindow.xaml.cs` and `Log*` guards as-is (call sites guard `Enabled`, `Log*` assumes caller checked); unit tests assert `Enabled == false` when unset and only invoke `Log*` when enabled.
- **C)** Move the `if (!Enabled) return;` guard solely into each `Log*` method and remove the `if (ShellBlankRaceDiagnostics.Enabled)` wrappers at the 5 `MainWindow.xaml.cs` call sites.

---

## Q3 — Where the "enabled by default" mutant lives

**Spec reference**: FR-005, User Story 1 (`specs/007-shell-blank-diag-hook/spec.md`).
**Code context**:
- `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs:62-66`: `IsEnabledCore()`.
- `scripts/windows/shell-blank-race-mutant-suite.ps1:1-740`: runs all 2e–2j mutants and emits `MUTANT-APPLY` / `MUTANT-GREEN` lines.
- `scripts/windows/shell-blank-race-contract-tests.ps1:94`: executes `shell-blank-race-mutant-suite.ps1`.

**Question**: Should the "enabled by default" mutant for `ShellBlankRaceDiagnostics` be added to the automated mutant suite?

- **A)** Yes — add it to `scripts/windows/shell-blank-race-mutant-suite.ps1` (mutate `ShellBlankRaceDiagnostics.cs` to default ON when unset, run `ShellBlankRaceDiagnosticsTests`, assert RED rc != 0 with failing assertion, revert, assert GREEN rc == 0) AND record it in Stage 3 evidence.
- **B)** No — keep `shell-blank-race-mutant-suite.ps1` for workflow/harness mutants only, and run/record the `ShellBlankRaceDiagnostics` "enabled by default" mutant as standalone Stage 3 RED/GREEN evidence.

---

## Q4 — Guard script location and exact structural checks

**Spec reference**: FR-006, FR-007, User Story 2 (`specs/007-shell-blank-diag-hook/spec.md`).
**Code context**:
- `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1:1-26`: existing guard script (called by `scripts/windows/shell-blank-race-contract-tests.ps1:108` and `scripts/windows/shell-blank-race-mutant-suite.ps1:624,631`). Note: Round Override -1 wrote `scripts/ci ci-probe-policy-guard.ps1`, whereas the file in tree `22b360bd` is `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1`.
- `.github/workflows/ci.yml:8-78`: job `linux` (`runs-on: ubuntu-24.04`), step `name: test net10` (no `if:` key), `run:` contains `dotnet test GameClub.linux.slnf -c Release -f net10.0 --nologo -m:1 --filter "Category!=LiveCheckpointServer&Category!=PcInternetFirewall&Category!=ShellBlankRaceCiMetadataProbe"`.
- `.github/workflows/ci.yml:122-383`: other jobs (`windows`, `windows-kiosk-integration`, `windows-installer`, `windows-shell`) do not exclude `ShellBlankRaceCiMetadataProbe`.
- `.github/workflows/shell-blank-race-checks.yml:62-90`: job `shell_blank_race_windows_archive_proof` (`runs-on: windows-2022`), step `name: ci-shell metadata probe (windows)` runs `ci_shell_integration_filter_metadata_probe`.

**Question**: Confirm the script path and structural scope for the strengthened guard.

- **A)** Keep the script at `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1`. Structurally verify in `ci.yml` that `Category!=ShellBlankRaceCiMetadataProbe` appears ONLY on the `dotnet test GameClub.linux.slnf ... -f net10.0` command inside job `linux` (`runs-on: ubuntu-24.04`), step `name: test net10`, with no skipping/non-default `if:` condition (and fails if moved to another job or another step or given a conditional `if:`). Keep existing `shell-blank-race-checks.yml` assertions as-is.
- **B)** Same as A, PLUS also structurally verify `shell-blank-race-checks.yml` so `ci_shell_integration_filter_metadata_probe` is checked inside job `shell_blank_race_windows_archive_proof` (`runs-on: windows-2022`) on a step with no skipping `if:` condition (and no `Category!=ShellBlankRaceCiMetadataProbe` exclusion anywhere in that workflow).
- **C)** Move/add the script under `scripts/ci/ci-probe-policy-guard.ps1` and update all callers (`shell-blank-race-contract-tests.ps1`, `shell-blank-race-mutant-suite.ps1`, `shell-blank-race-pr-paths-guard.ps1`).

---

## Q5 — YAML parsing method for `shell-blank-race-ci-probe-policy-guard.ps1`

**Spec reference**: FR-006 (`specs/007-shell-blank-diag-hook/spec.md`).
**Code context**:
- `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1:1-26`: PowerShell 7 script invoked by `shell-blank-race-contract-tests.ps1` on Ubuntu CI (`shell-blank-race-checks.yml:40-44`) and locally.
- `scripts/windows/shell-blank-race-workflow-guard.ps1:1-90` and `scripts/windows/shell-blank-race-pr-paths-guard.ps1:1-42`: pure PowerShell 7 with zero external modules or Python dependencies.

**Question**: How should `shell-blank-race-ci-probe-policy-guard.ps1` parse `ci.yml` (and `shell-blank-race-checks.yml`) structurally?

- **A)** Pure PowerShell 7 indentation-aware YAML job/step/key parser (zero new dependencies, deterministic on both Ubuntu and Windows CI runners, consistent with the other `shell-blank-race-*.ps1` guards).
- **B)** Shell out to `python3` with `PyYAML` (`yaml.safe_load`) emitting JSON for PowerShell to inspect (assumes `python3` + `PyYAML` are preinstalled on all CI runners).
- **C)** Install/require the `powershell-yaml` module in CI workflows.
