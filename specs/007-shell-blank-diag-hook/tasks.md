---
description: "Task list for 007-shell-blank-diag-hook (Stage 3 implementation)"
---

# Tasks: Shell-Blank Diagnostics Hook Removal & CI Probe Policy Guard Hardening

**Input**: Design documents from `specs/007-shell-blank-diag-hook/` (`spec.md` with Coordinator ruling 2026-12-08, `plan.md`).

**Prerequisites**: `spec.md` (clarified), `plan.md`, `analysis.md`, and exact coordinator approval token `APPROVED: implement specs/007-shell-blank-diag-hook` before executing any task below.

**TDD Rule**: Separate RED commit (with recorded failing assertion run) before the GREEN commit for each user story. Never delete, skip, or loosen a test.

---

## Phase 1: User Story 1 — Remove `IsEnabledForTests` & Single-Path Cached `ShellBlankRaceTrace` (Priority: P1)

**Goal**: Remove `IsEnabledForTests` from `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs`, keep process-start caching behind a single-path injected env reader + log sink (`ShellBlankRaceTrace`), guard all `Log*` methods with `if (!Enabled) return;` with zero diff in `MainWindow.xaml.cs`, eliminate process-global env mutation in unit tests, and add the "enabled by default" mutant to `shell-blank-race-mutant-suite.ps1`.

**Independent Test**: `dotnet test tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj -c Release -f net10.0 --filter FullyQualifiedName~ShellBlankRaceDiagnosticsTests` passes; `z_diag_enabled_by_default` mutant goes RED then GREEN.

### RED Commit (Item 1)

- [ ] **T001** [US1] Add failing runtime-assertion tests in `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs`:
  - `shell_blank_race_diagnostics_exposes_no_test_only_hook`: reflection asserts `IsEnabledForTests` property does not exist on `ShellBlankRaceDiagnostics` (fails RED on base).
  - `shell_blank_race_diagnostics_provides_single_path_trace_type`: reflection asserts `GameClub.Shell.Shell.ShellBlankRaceTrace` exists (fails RED on base).
- [ ] **T002** [US1] Run `dotnet test tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj -c Release -f net10.0 --filter FullyQualifiedName~ShellBlankRaceDiagnosticsTests`, record exact failing assertion output in `specs/007-shell-blank-diag-hook/red-green-log.md`, and create the **Item 1 RED commit**.

### GREEN Commit (Item 1)

- [ ] **T003** [US1] Update `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs`:
  - Remove `internal static bool IsEnabledForTests`.
  - Add `internal sealed class ShellBlankRaceTrace(Func<string, string?> getEnvironmentVariable, Action<string> writeLog)` computing and caching `Enabled` once in its constructor and guarding every `Log*` method (`LogNavigationStarting`, `LogNavigationCompleted`, `LogPresentOffline`, `LogPanelNavTimeout`) with `if (!Enabled) { return; }`.
  - Delegate `ShellBlankRaceDiagnostics.Enabled` and all 4 static `Log*` methods to `private static readonly ShellBlankRaceTrace Default = new(Environment.GetEnvironmentVariable, ShellFileLog.Write);`.
  - Verify `git diff -- src/GameClub.Shell/MainWindow.xaml.cs` is empty (Q2 A).
- [ ] **T004** [US1] Update `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs` (zero `Environment.SetEnvironmentVariable` calls, remove `[Collection("shell_blank_race_env")]`):
  - Keep `shell_blank_race_diagnostics_exposes_no_test_only_hook` and `shell_blank_race_diagnostics_provides_single_path_trace_type`.
  - Add `shell_blank_race_diagnostics_default_is_off_when_env_unset` (tests both `ShellBlankRaceTrace` with unset reader and `ShellBlankRaceDiagnostics.Enabled` default OFF).
  - Add `shell_blank_race_diagnostics_rejects_non_one_env_values` (`[Theory]` for `null`, `""`, `"0"`, `"true"`, `"false"`, `"1 "`).
  - Add `shell_blank_race_diagnostics_caches_enabled_state_at_construction` (mutating backing dictionary after construction does not change `Enabled`).
  - Add `shell_blank_race_diagnostics_log_methods_are_noop_when_disabled` (all 4 `Log*` methods write 0 lines when disabled).
  - Add `shell_blank_race_diagnostics_logs_trace_when_env_is_one` (verifies `SHELL-BLANK-RACE` trace lines and URI sanitization when enabled).
- [ ] **T005** [US1] Add mutant `z_diag_enabled_by_default` to `scripts/windows/shell-blank-race-mutant-suite.ps1` (mutates `ShellBlankRaceDiagnostics.cs` so unset `GCM_SHELL_BLANK_RACE` evaluates to `true`, runs `ShellBlankRaceDiagnosticsTests`, asserts RED rc != 0 with failing assertion, reverts, asserts GREEN rc == 0).
- [ ] **T006** [US1] Run `ShellBlankRaceDiagnosticsTests` and the `z_diag_enabled_by_default` mutant check, record GREEN evidence in `specs/007-shell-blank-diag-hook/red-green-log.md`, and create the **Item 1 GREEN commit**.

---

## Phase 2: User Story 2 — Strengthen `shell-blank-race-ci-probe-policy-guard.ps1` with Pinned `PyYAML` (Priority: P1)

**Goal**: Parse `.github/workflows/ci.yml` and `.github/workflows/shell-blank-race-checks.yml` using `python3` + `PyYAML` pinned with `--require-hashes`, fail closed if `python3` or `PyYAML` is missing, and verify exact job, runner, step, command filter, and unconditional execution (`if:` absent).

**Independent Test**: `pwsh -NoProfile -File scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1` passes on clean tree, fails closed when `PyYAML` is missing, and fails RED under job-move and condition mutants.

### RED Commit (Item 2)

- [ ] **T007** [US2] Add failing contract test in `scripts/windows/shell-blank-race-contract-tests.ps1` invoking `shell-blank-race-ci-probe-policy-guard.ps1` with a temporary `python3` shim (`python3 -I -S`) on `PATH` so `PyYAML` is missing, asserting non-zero exit code and clear `PyYAML` error message (fails RED on current flat-regex guard).
- [ ] **T008** [US2] Add 3 failing structural mutants in `scripts/windows/shell-blank-race-mutant-suite.ps1`:
  - `z_probe_filter_moved_to_other_job`: removes `Category!=ShellBlankRaceCiMetadataProbe` from `linux` `test net10` in `ci.yml` and places it in another job (`windows`) -> expects guard RED (fails on current flat-regex guard).
  - `z_probe_step_wrong_condition`: adds `if: false` to `linux`'s `test net10` step in `ci.yml` -> expects guard RED (fails on current guard).
  - `z_checks_probe_moved_to_other_job`: moves `ci_shell_integration_filter_metadata_probe` out of `shell_blank_race_windows_archive_proof` into `shell_blank_race_static_checks` in `shell-blank-race-checks.yml` -> expects guard RED (fails on current guard).
- [ ] **T009** [US2] Run the new contract test and mutants against the current guard, record exact RED output in `specs/007-shell-blank-diag-hook/red-green-log.md`, and create the **Item 2 RED commit**.

### GREEN Commit (Item 2)

- [ ] **T010** [US2] Create `scripts/windows/shell-blank-race-pyyaml-requirements.txt` pinning `PyYAML` with `--hash=sha256:...` for `--require-hashes` installation (verified with `python3 -m pip install --require-hashes --dry-run` or isolated venv).
- [ ] **T011** [US2] Update `.github/workflows/shell-blank-race-checks.yml`:
  - Add `scripts/windows/shell-blank-race-pyyaml-requirements.txt` to `on.pull_request.paths`.
  - In `shell_blank_race_static_checks`, add a step installing pinned `PyYAML` via `python3 -m pip install --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt` before `shell blank race contract tests`.
- [ ] **T012** [US2] Strengthen `scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1` (keeping path unchanged per Q4 B) to invoke `python3` + `yaml.safe_load` over `ci.yml` and `shell-blank-race-checks.yml`, failing closed (non-zero + `::error::`) when `python3` or `PyYAML` is missing, and verifying FR-007 and FR-008.
- [ ] **T013** [US2] Run `shell-blank-race-ci-probe-policy-guard.ps1`, `shell-blank-race-contract-tests.ps1`, and `shell-blank-race-mutant-suite.ps1`, record GREEN output in `specs/007-shell-blank-diag-hook/red-green-log.md`, and create the **Item 2 GREEN commit**.

---

## Phase 3: Full Verification & Stage 3 Handoff

- [ ] **T014** Run full verification suite on the final tree (with `TREE=$(git rev-parse HEAD^{tree})` header on every log):
  - 3 builds with `-warnaserror`: `GameClub.Shell` (`net48`), `GameClub.Shell.Windows.IntegrationTests` (`net48`), `GameClub.Shell.Tests` (`net10.0`).
  - Linux-equivalent `Shell.Tests` filter (`Category!=LiveCheckpointServer&Category!=PcInternetFirewall&Category!=ShellBlankRaceCiMetadataProbe`).
  - `GITHUB_ACTIONS=true` and unset runs: `shell-blank-race-trx-selftest.ps1`, `shell-blank-race-contract-tests.ps1` (includes `shell-blank-race-mutant-suite.ps1`), `shell-blank-race-workflow-guard.ps1`, `shell-blank-race-pr-paths-guard.ps1`, `shell-blank-race-ci-probe-policy-guard.ps1`, `shell-blank-race-final-newline-check.ps1` (PASS on HEAD + FAIL on deliberately stripped copy).
  - `actionlint` and `gitleaks`.
  - Verify `grep -rn IsEnabledForTests src/ tests/` is empty, `git diff 82cc31eb94bf..HEAD -- src/GameClub.Shell/MainWindow.xaml.cs` is empty, and `git status --porcelain` is empty.
- [ ] **T015** Write final handoff artifacts to `/cursor/stores/bot/handoff/shell-blank-ab/` (patches `82cc31eb94bf..HEAD`, bundle + verify output, `rev.txt`, `red-green-log.md`, `mutants.md` + logs, suite logs with TREE header, newline-check PASS/FAIL logs, `gitleaks` log, `SHA256SUMS` LAST) and STOP (no push, no PR until `GO push <sha>`).

---

## Dependencies & Execution Order

- **Phase 1 (US1)**: T001 -> T002 (RED commit) -> T003, T004, T005 -> T006 (GREEN commit).
- **Phase 2 (US2)**: T007, T008 -> T009 (RED commit) -> T010, T011, T012 -> T013 (GREEN commit).
- **Phase 3**: T014 -> T015 after Phases 1 and 2 are complete.
- US1 and US2 are independent; executing sequentially keeps RED/GREEN commit history clean and auditable.
- **Phase 4 (Amendments 1–5)**: T016–T020 bind additional mutants, base env quote, fail-closed-on-GREEN, and TREE headers; execute alongside T004/T005/T007/T008/T012/T014/T015 (no existing task text above is edited).

---

## Phase 4: Amendments (coordinator AUTHORITATIVE list 2026-12-08 13:23; additions only)

Provenance: coordinator AUTHORITATIVE amendments 1–5 (verbatim) supersede every paraphrase / "binding minimum reading". Added as T016–T020 with cross-references; existing T001–T015 text is unchanged.

### Amendment 1 — Mutants for the T004 behaviour tests (cross-ref T001, T004, T005)

AUTHORITATIVE: "The T001 reflection tests are only the RED trigger; the T004 behaviour tests are the real proof, so each needs a mutant that turns it RED (add to the mutant suite next to z_diag_enabled_by_default):
- remove the `if (!Enabled) return` in one Log* method -> RED on log_methods_are_noop;
- re-read env on every call instead of caching -> RED on caches_enabled_state;
- break the URI sanitization -> RED on logs_trace_when_env_is_one."

- [ ] **T016** [US1] Add named mutants to `scripts/windows/shell-blank-race-mutant-suite.ps1` next to `z_diag_enabled_by_default` (T005). Each must apply (blob differs from GREEN), fail RED on the named T004 assertion, then GREEN after revert:
  - `z_diag_log_guard_removed` — remove `if (!Enabled) return;` in one `Log*` method → RED on `shell_blank_race_diagnostics_log_methods_are_noop_when_disabled`.
  - `z_diag_env_reread_no_cache` — re-read env on every call instead of caching → RED on `shell_blank_race_diagnostics_caches_enabled_state_at_construction`.
  - `z_diag_uri_sanitize_broken` — break URI sanitization → RED on `shell_blank_race_diagnostics_logs_trace_when_env_is_one`.
  - Keep `z_diag_enabled_by_default` (T005) as the killer for default-OFF / unset-env behaviour.
  - Mutant table (handoff): name, killing test, RED assertion line, applied (blob differs), GREEN.

### Amendment 2 — Base accepted-values quote (cross-ref T004)

AUTHORITATIVE: "No behaviour change: the set of accepted env values must match base exactly. Before the rejects_non_one theory goes in, quote the base parsing line (file:line at 82cc31e) in red-green-log. If base accepted any of \"1 \" / \"true\", that row follows base, not your preference."

- [ ] **T017** [US1] Before adding `shell_blank_race_diagnostics_rejects_non_one_env_values`, quote the base (82cc31e) accepted-values parse in `specs/007-shell-blank-diag-hook/red-green-log.md` with the command that printed it.
  - Verified at 82cc31e: `src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs:62-66` — `IsEnabledCore()` is `var raw = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE"); return string.Equals(raw, "1", StringComparison.Ordinal);` (exact ordinal `"1"` only). Cached field at `:11` `private static readonly bool EnabledCached = IsEnabledCore();`.
  - Therefore theory rows `"1 "` and `"true"` MUST assert `Enabled == false` (follow base; do not widen acceptance). Refactor must keep that accepted set.

### Amendment 3 — Guard mutants `z_probe_filter_removed` and `z_probe_step_continue_on_error` (cross-ref T008)

AUTHORITATIVE: "Guard mutants, add: z_probe_filter_removed (drop the exclusion entirely) and z_probe_step_continue_on_error (`continue-on-error: true` on that step). Both must go RED."

- [ ] **T018** [US2] In addition to the three T008 mutants, add to `scripts/windows/shell-blank-race-mutant-suite.ps1`:
  - `z_probe_filter_removed` — drop `Category!=ShellBlankRaceCiMetadataProbe` entirely from the Linux `test net10` step of `ci.yml` → guard exits non-zero (RED on `::error::` text); GREEN after revert.
  - `z_probe_step_continue_on_error` — add `continue-on-error: true` on that same `test net10` step (temporary mutation only) → guard exits non-zero (RED on `::error::` text); GREEN after revert.

### Amendment 4 — T007 fail-closed check on GREEN (cross-ref T007, T011, T012)

AUTHORITATIVE: "The guard runs in shell_blank_race_static_checks after the pinned PyYAML install (--require-hashes). Also prove that a run without the install step fails closed (non-zero, clear message) - that is the T007 contract, and it must hold on the GREEN tree as well."

- [ ] **T019** [US2] After T012 GREEN:
  - Confirm `.github/workflows/shell-blank-race-checks.yml` job `shell_blank_race_static_checks` installs pinned PyYAML via `--require-hashes` **before** the step that runs the probe-policy guard (directly or via contract tests).
  - Re-execute the T007 fail-closed contract (python3 shim so PyYAML is missing → non-zero + clear PyYAML message) on the GREEN tree and record PASS with a TREE header.
  - Also record the positive case on GREEN: PyYAML present → guard exits 0 on the clean tree (TREE header). No skip path when python3/PyYAML is missing.

### Amendment 5 — TREE headers (cross-ref T014, T015)

AUTHORITATIVE: "Every log carries a TREE header; each mutant is reported as applied (blob differs from GREEN) plus RED by assertion."

- [ ] **T020** [P3] Every handoff log (suites, RED/GREEN runs, mutant logs, newline checks, actionlint, gitleaks, build logs) begins with `TREE=<output of git rev-parse HEAD^{tree}>` of the tree that produced it; intermediate-commit logs carry that commit's tree and say so. Mutant evidence: applied (blob differs from GREEN) + RED by assertion. Stage-3 handoff directory (replaces the path named in T015): `/cursor/stores/bot/handoff/shell-blank-ab/stage3-impl/`.
