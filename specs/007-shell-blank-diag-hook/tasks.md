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
- **Phase 5 (stage3-r2)**: T021–T027 after Phase 4 base 38eb4eee; RED then GREEN per behavioural item; docs commit first.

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

---

## Phase 5: stage3-r2 fixes (gate verdict 2026-12-08; additions only)

Fix round for stage-3 NO-GO B1 and advisories A1–A7. One task per ruling. Do not edit T001–T020 text above. Handoff: `/cursor/stores/bot/handoff/shell-blank-ab/stage3-r2-impl/`.

### R-B1 / B1+A1 — Isolated pinned PyYAML in both jobs (cross-ref T011, T019)

- [ ] **T021** [R-B1] Replace system-pip install with an isolated Python (venv or `actions/setup-python`) in:
  - `.github/workflows/shell-blank-race-checks.yml` job `shell_blank_race_static_checks` (today system `python3 -m pip install --require-hashes ...` at ~:42-43);
  - `.github/workflows/shell-blank-race.yml` job `validate` (today no pinned install before contract tests ~:61-63).
  - Put that interpreter first on PATH for subsequent steps (e.g. venv `bin` → `$GITHUB_PATH`). Never `--break-system-packages`, `|| true`, continue-on-error, or skip. Requirements file unchanged.
  - Reproduce with TREE logs: (a) system-pip fails with `externally-managed-environment` (or prove non-PEP668); (b) new `run:` text succeeds; (c) contract tests pass with only that python3 on PATH. CI step visibility = PENDING CI.
  - Add guard/contract check + mutant that goes RED if either job loses the isolated install or reverts to system pip.

### R-A2 — Default → ShellFileLog.Write wiring (cross-ref T004, T016)

- [ ] **T022** [R-A2] Add a test proving the production default trace writes through `ShellFileLog.Write`. Add mutant `z_diag_default_sink_dropped` (gate M6: Default sink `_ => { }`) to the mutant suite; it must be killed by that test. Any new production seam MUST be the path production itself uses to build `Default` (no test-only member/flag/switch). Env mutation only under R-A6 collection pattern.

### R-A3 — YAML-parsed `--filter` (cross-ref T012, T018)

- [ ] **T023** [R-A3] In `shell-blank-race-ci-probe-policy-guard.ps1`, stop substring-matching the exclusion on the whole `run` text. Structurally load YAML, find job/step, parse the actual `dotnet test --filter` argument (ignore `#` comment lines), assert the filter value excludes `Category!=ShellBlankRaceCiMetadataProbe`. Add mutant `z_probe_filter_in_comment_only` (filter removed from command; needle left only in a `#` comment) → RED on `::error::`. Existing probe mutants stay RED.

### R-A4 — No grep-dodging (cross-ref T001, T014)

- [ ] **T024** [R-A4] Revert the `"IsEnabled" + "ForTests"` split (c86cce6 / 38eb4ee) with a NEW commit. Preferred: assert `ShellBlankRaceDiagnostics` static members equal an explicit allow-list so any extra hook member fails (no need for the hook name string). Alternative: one documented name constant with gate rule `grep -rn IsEnabledForTests src/` empty and `tests/` hits exactly that one line — write that rule here if used. Assertion strength must not drop.
  - Gate rule (allow-list path): `grep -rn IsEnabledForTests src/ tests/` remains empty because the allow-list test never spells the hook name.

### R-A6 — Host-independent default-off (cross-ref T004)

- [ ] **T025** [R-A6] Make `shell_blank_race_diagnostics_default_is_off_when_env_unset` isolate `GCM_SHELL_BLANK_RACE` (save/clear/restore in `finally`). Must pass when the variable is set on the machine — prove with runs under `GCM_SHELL_BLANK_RACE=1` and unset. Because `Default`/`Enabled` are process-cached, assert on a trace built via the production construction path **after** the clear (not the stale static). Keep env-reading tests in a non-parallel xUnit collection (only allowed env mutation; Q1 B).

### R-A7 — T007 shim PATH resolve (cross-ref T007, T019)

- [ ] **T026** [R-A7] In `shell-blank-race-contract-tests.ps1` T007 shim, resolve the real `python3` via PATH **before** the shim directory is prepended (never hard-code `/usr/bin/python3`; shim must not resolve itself). Fail-closed and positive cases still hold on GREEN.

### R-A5 — Full evidence (cross-ref T014, T020)

- [ ] **T027** [R-A5] Evidence quality for stage3-r2 handoff: `builds.log` includes exact command lines; every RED commit has its own TREE-headed log quoting the failing assertion; every `mutants.md` row has name, killing test/check, applied GREEN blob sha ≠ mutant blob sha, verbatim RED assertion/`::error::` + rc, GREEN after revert. No reused misleading RED-evidence scripts. Helper scripts committed or included in handoff (not only `/tmp`).

---

## Phase 6: stage3-r3 fixes (gate verdict stage3-r2 VERDICT.md; additions only)

Fix round for stage3-r2 NO-GO B1/B2 and advisories A-1/A-2. One task per item. Do not edit T001–T027 text above. Handoff: `/cursor/stores/bot/handoff/shell-blank-ab/stage3-r3-impl/`.

### S-B1a / B1 — RED-proof pair for R-A2 write-through (cross-ref T022)

- [ ] **T028** [S-B1a / B1] Retroactive RED-proof for `shell_blank_race_diagnostics_create_default_writes_through_shell_file_log`: NEW commit reverts only `CreateDefault` → `ShellFileLog.Write` wiring in `ShellBlankRaceDiagnostics.cs` (keep tests unchanged); record verbatim Assert failure on that commit's TREE; NEW restore commit returns production file to GREEN bytes (`git diff <green> <restore> -- <file>` empty) and re-passes the test.

### S-B1b / B1 — RED-proof pair for R-A6 host-independent default-off (cross-ref T025)

- [ ] **T029** [S-B1b / B1] Retroactive RED-proof for `shell_blank_race_diagnostics_default_is_off_when_env_unset`: NEW commit reverts only production CreateDefault env-reading so the cleared-env construction path is broken (keep tests unchanged); run under `GCM_SHELL_BLANK_RACE=1`; record verbatim Assert failure; NEW restore to GREEN bytes. After S-B1a+S-B1b restores: `git diff 6e65601a HEAD -- src/` must be empty.

### S-B2 / B2 — A7 check integrity (cross-ref T026)

- [ ] **T030** [S-B2 / B2] Replace the A7 hardcode check so it inspects only the shim-generation code (PowerShell AST of the array piped to `Set-Content -Path $pyShim`), never the check's own lines/messages; no split-string needle. Vacuity: PATH-resolved shim → check passes; hard-coded shim → throws; both via a full contract run that reaches the check. RED-proof pair: revert only the shim line to `exec /usr/bin/python3 -I -S`, keep the new check; RED by the check's own throw; restore. Record `6e65601` needle fix (why: d8f47b2 contract_rc=1; no RED of its own) in red-green-log.md — record only, no history rewrite.

### S-A1 / A-1 — Harden pyyaml-install-guard (ignore comments; kill B1-G1..G5)

- [ ] **T031** [S-A1 / A-1] Harden `shell-blank-race-pyyaml-install-guard.ps1` so comment text (full-line and trailing `#`) never satisfies or hides requirements. Check non-comment command lines of both jobs. Kill gate survivors B1-G1 (venv only in comment + `pip3 … --break-system-packages`), B1-G2 (extra `sudo python3 -m pip … --break-system-packages`), B1-G3 (`GITHUB_PATH` line removed), B1-G5 (`--break-system-packages` on venv pin). TDD: RED adds 4 named mutants (suite fails `mutant contract failed: <name>`); GREEN hardens guard (each killed with guard `::error::` + rc). Existing `z_pyyaml_system_pip_reintroduced` / `z_pyyaml_validate_install_removed` stay killed.

### S-A2 / A-2 — Enforce Default via CreateDefault (kill G-M6b)

- [ ] **T032** [S-A2 / A-2] Enforce that production `Default` is built through `CreateDefault` (test/guard fails when Default is constructed any other way). No test-only production member; production behaviour unchanged. Add mutant `z_diag_default_bypasses_create_default` (exactly G-M6b). TDD: RED adds mutant (suite fails `mutant contract failed: z_diag_default_bypasses_create_default`); GREEN adds enforcement; mutant killed by enforcing assertion.

### S-EV / F — Evidence and follow-ups

- [ ] **T033** [S-EV] Every RED log quotes real failure text with that commit's own TREE; every `mutants.md` row has full green/mut blob shas (not truncated), verbatim RED text + rc, GREEN after revert.
- [ ] **T034** [F] Write `specs/007-shell-blank-diag-hook/follow-ups.md` (additions only) for out-of-scope items: A-3 probe trailing-comment/echo survivors; A-4 allow-list ignoring static fields; A-6 unused `install-pinned-pyyaml.sh` + unpinned `pip install --upgrade pip`; trx fixture naming removed test (addendum 5). Touch nothing else for these.

---

## Phase 7: stage3-r4 fixes (gate verdict stage3-r3; coordinator ruled A-1 BLOCKER; additions only)

Fix round for stage3-r3 NO-GO (A-1 blocker) and advisories A-2/A-4/A-5, plus follow-up F. One task per item. Do not edit T001–T034 text above. Handoff: `/cursor/stores/bot/handoff/shell-blank-ab/stage3-r4-impl/`.

### S-R4-A1 / A-1 — Structural Default via CreateDefault only (cross-ref T032)

- [ ] **T035** [S-R4-A1 / A-1] Enforce that production `Default` is built ONLY through `CreateDefault()` with a STRUCTURAL/SYNTAX-AWARE check (Reflection IL or C# syntax tree; no source-text/regex needle; no new NuGet). Comments/whitespace/formatting must not matter. Covers: good line only in comment + `new`; static ctor / any later reassignment; field initializers that bypass CreateDefault; Default as property / other member shape. Existing test `shell_blank_race_diagnostics_default_is_built_through_create_default` stays byte-identical. NEW test name starts with `shell_blank_race_diagnostics_default_structure_`; each assert has its own unique rule-naming message; non-vacuous (proves it found Default field, single .cctor store, CreateDefault call). No production change (`git diff 356d68ea HEAD -- src/` empty at end). TDD: RED adds seven suite mutants (`z_diag_default_comment_only_line_plus_new`, `z_diag_default_block_comment_line_plus_new`, `z_diag_default_static_ctor_reassign`, `z_diag_default_other_assignment_site`, `z_diag_default_initializer_coalesce_bypass`, `z_diag_default_property_replaces_field`, `z_diag_default_static_ctor_reassign_via_create_default`) with kill needle `shell_blank_race_diagnostics_default_structure_` (anchors/replacements match gate-mutants-r4-diag.py.txt mut_sha); GREEN adds only the new test (tests then frozen). RED-proof pair: commit changing ONLY `ShellBlankRaceDiagnostics.cs` to D2 form (static ctor reassigns Default); new test fails on own assertion; restore to 356d68ea blob. Existing `z_diag_default_bypasses_create_default` stays killed. Add extra suite mutants for any assert not covered by the seven (non-vacuity gate item b).

### S-R4-A2 / A-2 — pyyaml-install guard quote-aware + ban extra system installs (cross-ref T031)

- [ ] **T036** [S-R4-A2 / A-2] Harden `shell-blank-race-pyyaml-install-guard.ps1`: quote-aware comment stripping for BOTH single and double quotes (a `#` inside quotes is not a comment); forbid any non-comment system pip install line (`pip`/`pip3`/`python3 -m pip` install, with/without sudo, whether or not it names the requirements file), EXCEPT the venv interpreter's upgrade-pip and pinned `--require-hashes -r …requirements.txt` lines; `--break-system-packages` stays forbidden anywhere. Real workflow YAMLs unchanged; guard still PASSes on them. TDD: RED adds 10 named mutants (5 bases × `_checks`/`_validate`): `z_pyyaml_single_quote_hash_hides_sudo_break`, `z_pyyaml_extra_sudo_pip_install_pyyaml`, `z_pyyaml_extra_pip3_install_pyyaml`, `z_pyyaml_single_quote_hash_hides_pip3_break`, `z_pyyaml_extra_system_python_pip_install` (anchors match gate-mutants-r4-guards.py.txt C7–C11 mut_sha); GREEN hardens the guard only. Existing pyyaml mutants and B1-G1..G5 / C1–C6 / A3-own / A3-G3 stay killed. A3-G1/A3-G2 out of scope (follow-up).

### S-R4-EV / A-4 — Evidence quality (cross-ref T033)

- [ ] **T037** [S-R4-EV / A-4] `mutants.md` one row for EVERY pyyaml, probe (`z_probe_filter_in_comment_only`), and diag family mutant on final HEAD: name, killing test/check, FULL 64-hex green sha256, FULL 64-hex mutant sha256 (they differ), COMPLETE verbatim failure text with rc (xUnit `Error Message:` lines joined with ` | `; guard full `::error::` line), and "GREEN after revert". No truncation. Authored text (mutants.md, red-green-log.md, follow-ups.md, tasks.md, commit messages) contains no `/tmp` and no `/agent/` paths. Fresh blob logs only (do not copy stage3-r3 handoff). Every RED log headed with that RED commit's own TREE.

### S-R4-REC / A-5 — Record verified inputs SUMS (cross-ref T020)

- [ ] **T038** [S-R4-REC / A-5] First message quotes `sha256sum SHA256SUMS` value and file count from INPUTS-SUMS-VERIFIED. Handoff contains `inputs-verified.log` (verbatim verify-base.sh output); its INPUTS-SUMS-VERIFIED sha equals the brief L4 expected sha.

### F — Follow-ups only (cross-ref T034)

- [ ] **T039** [F] Additions only to `specs/007-shell-blank-diag-hook/follow-ups.md` with prefix `r3-gate`: A-3 (A7 AST check covers only shim-generation; hard-coding `$realPython3` resolver line passes by design). Older follow-ups stay unchanged. Touch nothing else for these.

---

## Phase 8: stage3-r5 fixes (gate verdict stage3-r4; coordinator ruled B-1/B-2/B-3/F-1 REQUIRED; additions only)

Fix round for stage3-r4 NO-GO blockers B-1, B-2, B-3 and required follow-up F-1. One task per verdict item. Do not edit T001–T039 text above. Handoff: `handoff/sb-stage3-r5/`.

### B-1 / S-R4-A1 core — exact IL `call CreateDefault; stsfld Default` (cross-ref T035, verdict B-1)

- [ ] **T040** [B-1] Enforce that the value stored into `Default` IS the `CreateDefault()` result: in `ShellBlankRaceDiagnostics` type initializer, the single `stsfld Default` is IMMEDIATELY preceded by `call CreateDefault` (same MethodInfo via metadata tokens; nothing between, not even `nop`). No other `stsfld Default` anywhere in assembly `GameClub.Shell` (`Assembly.GetTypes()`; ReflectionTypeLoadException = failure). No branch/switch/leave in the type initializer targets that `stsfld` offset (B-1c). Keep r4 `ldsflda`/`ldflda` rules. NEW test name starts with `shell_blank_race_diagnostics_default_structure_` (e.g. `…_exact_il_sequence`); BODY-RAN markers `SB_R5_IL_*`; unique assert messages; non-vacuous (found field, store, CreateDefault, preceding insn, scanned method count > 0). No production change (`git diff d4fbe202 HEAD -- src/` empty at end). No new package. TDD: RED adds suite mutants `z_diag_default_comment_plus_helper_pick` (GX-A2), `z_diag_default_comment_plus_activator_coalesce` (GX-C2), `z_diag_default_comment_plus_helper_coalesce` (GX-B2), `z_diag_default_branch_bypass_helper` (B-1c) with kill needle `shell_blank_race_diagnostics_default_structure_` (GX mut_sha match gate); F-1 commit (T043) then GREEN adds only the new test (tests frozen after); RED-proof pair on GX-A2 form then restore to d4fbe202 blob. GX-A2/GX-C2 REQUIRED KILLS by the new test alone. r4 diag mutants stay killed.

### B-2 / S-R4-A2 — bash `#` word-boundary + every system-pip spelling (cross-ref T036, verdict B-2)

- [ ] **T041** [B-2] Harden `shell-blank-race-pyyaml-install-guard.ps1`: `#` starts a comment ONLY at start of a word (line start or after unquoted whitespace/`;`/`&`/`|`/`(`/`)`/`<`/`>`); mid-word `#`, `$#`, `${#x}`, `\#`, and `#` inside quotes are not comments. Detect every system pip install spelling: `pip`/`pip3`/`pip3.x`, absolute paths, `python3 -m pip` AND `python3 -mpip` (also `python3.x` and absolute interpreter paths), with/without sudo; `--break-system-packages` stays forbidden; venv upgrade/pin lines stay allowed. Workflow YAMLs unchanged; baseline PASS. TDD: RED adds 16 mutants (8 bases × `_checks`/`_validate`): `z_pyyaml_midword_hash_hides_sudo_pip` (GX1), `z_pyyaml_abs_usr_bin_pip3_install` (GX2), `z_pyyaml_abs_usr_bin_pip_install` (GX3), `z_pyyaml_pip3_11_install`, `z_pyyaml_pip3_12_install` (GX4), `z_pyyaml_python3_mpip_nospace_install` (GX5), `z_pyyaml_python3x_m_pip_install`, `z_pyyaml_abs_python3_mpip_nospace_install` (GX1–GX5 mut_sha match gate); GREEN hardens the guard only. GX13 keeps PASS; GX8–GX12 stay killed; older pyyaml mutants stay killed.

### B-3 / S-R4-EV — no truncation in mutants.md (cross-ref T037, verdict B-3)

- [ ] **T042** [B-3] `mutants.md` one row for EVERY pyyaml, probe (`z_probe_filter_in_comment_only`), and diag family mutant on final HEAD: name, killing test/check (every failing test when several), FULL 64-hex green sha256, FULL 64-hex mutant sha256 (they differ), COMPLETE verbatim failure text with rc (xUnit full `Error Message:` lines joined with ` | `; guard full `::error::`; suite full `mutant contract failed:`), and "GREEN after revert". No row may be a strict prefix of the logged text. Truncation self-check script + output in `logs/`. Fresh FINAL-tree logs only.

### F-1 — two unprovable asserts in r4 structure test (verdict F-1, REQUIRED)

- [ ] **T043** [F-1] For `shell_blank_race_diagnostics_default_structure_only_through_create_default` asserts at "Default must be a static field" and "Default must not be a property": choose KEEP+document (compiler CS0708 / CS0102) OR REMOVE with justification. ONE test-only commit touching only those two spots; no other assert deleted or loosened. Close F-1 in `follow-ups.md` (additions only). Remains between B-1 RED and B-1 GREEN so tests freeze after GREEN still holds.

### T044 / S-R4-REC — record verified inputs SUMS (cross-ref T038)

- [ ] **T044** [T044] First message quotes `sha256sum SHA256SUMS` value and file count from INPUTS-SUMS-VERIFIED (`sha=2712fa76… files=20`). Handoff contains `inputs-verified.log` (verbatim verify-base.sh output); its INPUTS-SUMS-VERIFIED sha equals brief L4.

---

## Phase 9: stage3-r6 fixes (gate verdict stage3-r5; coordinator ruled B-2R REQUIRED + advisory 1 docs; additions only)

Fix round for stage3-r5 NO-GO blocker B-2R and advisory 1 documentation. One task per verdict item. Do not edit T001–T044 text above. Handoff: `handoff/sb-stage3-r6/`. Base: e250219 (r5 tip); preserve all r5 work unchanged.

### B-2R / S-R5-B2R — option tokens between pip invocation and install (cross-ref T041, verdict B-2R)

- [ ] **T045** [B-2R] Harden `has_forbidden_system_install` in `scripts/windows/shell-blank-race-pyyaml-install-guard.ps1` so any non-comment system pip install is forbidden when option tokens sit between the pip invocation and the subcommand `install` (short/long options and options with values; still one simple command — `;` `&` `|` `(` `)` `<` `>` end the match; `install` matched as a whole word). Keep `--break-system-packages` forbidden anywhere and the two allowed venv lines; keep r5 bash comment tokenisation and all existing spellings (`pip`/`pip3`/`pip3.N`, abs paths, `python3(.N) -m pip` / `-mpip`, bare `python -m pip`, with/without sudo). No workflow YAML edit; baseline PASS. TDD: RED adds 28 mutants (14 bases × `_checks`/`_validate`) with exact names/lines from the stage3-r6 brief (rows 1–7 mut_sha first-12 match gate); GREEN hardens the guard only. Differential vs d4fbe202: REGRESSIONS 0 / SURVIVE-BOTH 0 / CONTROL-DEFECTS 0 for pip-subcommand `install` lines. Non-vacuity: each regex alternative (pip branch, python -m pip branch) and the option-token part proven by branch-removal survivors. Existing pyyaml/probe/diag mutants stay killed.

### Advisory 1 / S-R5-ADV1 — document kept vacuity-guard asserts (cross-ref T040, verdict advisory 1)

- [ ] **T046** [advisory 1] DOCS ONLY (additions): in `follow-ups.md` and a short `red-green-log.md` entry, one row per vacuity-guard assert in `shell_blank_race_diagnostics_default_structure_exact_il_sequence` that no compilable mutant can reach (`storeIndex > 0`, preceding-call `InlineToken` not-null, `ReflectionTypeLoadException` branch, `scannedMethods > 0`, `types.Length > 0`, final conjunction). Per row: test-file line at HEAD, what it guards, concrete unreachable reason, KEPT as mandated vacuity guard; note the two shared-message asserts are told apart by `SB_R5_IL_FOUND_STORE` marker values. No `tests/` change (`git diff e250219 HEAD -- tests/` empty).

### T047 / S-R6-REC — record verified inputs SUMS (cross-ref T044)

- [ ] **T047** [T047] First message quotes `sha256sum SHA256SUMS` value and file count from INPUTS-SUMS-VERIFIED (`sha=dfcf20ce… files=15`). Handoff contains `inputs-verified.log` (verbatim verify-base.sh output); its INPUTS-SUMS-VERIFIED sha equals brief L4.
