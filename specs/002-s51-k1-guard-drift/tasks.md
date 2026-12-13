# Tasks: S51-K1 Guard OFF-mode firewall drift repair

**Input**: `spec.md`, `plan.md`, `design-note.md`, `data-model.md`, `contracts/drift-pass-logging.md`

**Prerequisites**: `APPROVED: implement specs/002-s51-k1-guard-drift` before any product code.

**Rules**: Rule 2a — every `[IMPL]` task has a preceding `[RED]` task; record in `red-green-log.md`. Rule 2b — compare/plan/scripts in `GameClub.Kiosk.Core`; gate/orchestration/runner in `GameClub.Kiosk.Guard`.

## AC → task map

| AC | Task IDs |
|----|----------|
| AC-1 (R1) | T010–T019, T091 |
| AC-2 (R2) | T020–T025, T092 |
| AC-3 (R3) | T030–T034 |
| AC-4 (R4) | T040–T044 |
| AC-5 (R5) | T050–T056 |
| AC-6 (R6) | T060–T066 |
| AC-7 (R7) | T070–T074 |
| AC-M | T095 |
| SC-002 gates | G001–G010 |

---

## Phase 1: Implement prep (spec dir only until approved)

- [x] T001 Create `specs/002-s51-k1-guard-drift/red-green-log.md` scaffold (table: task id, tests, red cmd/output, green cmd/output)
- [x] T002 Confirm allowed-path touch list in `plan.md` § Project Structure (no kiosk-pw overlap)

**Checkpoint**: Coordinator token present before T010+ product paths.

---

## Phase 2: Foundational domain (GameClub.Kiosk.Core)

### US1 / R1 foundation — desired + compare

- [x] T010 **[RED] [US1] [AC-1]** Add failing tests in `tests/GameClub.Kiosk.Core.Tests/InternetFirewallDriftRepairTests.cs`: `drift_repair_detects_deleted_dhcp_rule_and_plans_add`, `drift_repair_detects_widened_remote_address_and_plans_update_before_any_remove`, duplicate/all-deleted scenarios per spec edge cases. Run: `scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "FullyQualifiedName~InternetFirewallDrift"` — expect failures. Log in `red-green-log.md`.
- [x] T011 **[IMPL] [US1]** Add `src/GameClub.Kiosk.Core/Guard/InternetFirewallOffDesiredRules.cs`, `InternetFirewallDriftCompare.cs`, `InternetFirewallCheckpointRuleNames.cs` (if needed). **Rule 2b:** pure domain, no Guard refs.
- [x] T012 **[IMPL] [US1]** Green T010 tests; log green in `red-green-log.md`.

---

## Phase 3: User Story 1 — Tamper recovery (R1, AC-1)

- [x] T013 **[RED] [US1] [AC-1]** Add failing capture/repair script tests in `tests/GameClub.Kiosk.Core.Tests/InternetFirewallMergedOffScriptBuilderTests.cs` for repair emission when plan non-empty.
- [x] T014 **[IMPL] [US1]** Extend `src/GameClub.Kiosk.Core/Guard/InternetFirewallMergedOffScriptBuilder.cs`: `BuildDriftCaptureScript`, `BuildDriftRepairScriptBody` with `$ErrorActionPreference = 'Stop'`.
- [x] T015 **[IMPL] [US1]** Green T013; log red-green.

- [x] T016 **[RED] [US1] [AC-1]** Add failing orchestration test via pwsh mock: drift pass runs repair+verify when compare detects drift (no full `Apply`).
- [x] T017 **[IMPL] [US1]** Add `src/GameClub.Kiosk.Guard/Internet/InternetFirewallDriftRepair.cs` — **capture → compare → (if drift) repair → verify** (Rule 2b: call Core for compare/plan).
- [x] T018 **[IMPL] [US1]** Green T016; log red-green.

- [x] T019 **[RED] [US1] [AC-1]** Windows: ensure `internet_off_drift_restores_deleted_rule_within_harness_interval` in `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsPcInternetGuardPersistenceIntegrationTests.cs` fails against current full-apply drift (red on Windows CI only; document NOT RUN locally).
- [x] T091 **[IMPL] [US1] [AC-1]** Wire `InternetPipeServer.RunDriftWatchdog` to drift pass (not `Apply`). Green integration on CI; log.

**Checkpoint**: AC-1 Core tests green; Windows AC-1 CI only.

---

## Phase 4: User Story 2 — Noop / idempotent (R2, AC-2)

- [x] T020 **[RED] [US2] [AC-2]** Failing: `drift_repair_plans_no_operations_when_rules_match_desired_set` (extend T010 file if not already green).
- [x] T021 **[RED] [US2] [AC-2]** Failing: `drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean` — pwsh mock/cmdlet log asserts **zero** `New-NetFirewallRule`/`Remove-NetFirewallRule`/`Set-NetFirewallProfile` on noop path; **no verify script invoked**.
- [x] T022 **[IMPL] [US2]** Guard drift orchestration: on clean compare, skip repair and verify; `result=noop`.
- [x] T023 **[IMPL] [US2]** Green T020–T021; log red-green.

- [x] T024 waiver: Core noop covers interval semantics **[RED] [US2]** Optional integration: noop does not rewrite rules across two intervals (mock or Windows if in 3–6 budget).
- [x] T025 waiver: see red-green T024 **[IMPL] [US2]** Green T024 or mark N/A in log with reason.

**Checkpoint**: AC-2.

---

## Phase 5: User Story 3 — ON skip under gate (R3, AC-3)

- [x] T030 **[RED] [US3] [AC-3]** **New test only:** `drift_pass_skips_repair_while_on_under_firewall_gate` in `tests/GameClub.Kiosk.Core.Tests/` (inject server/gate seam). **Do not edit** existing `main` firewall tests.
- [x] T031 **[IMPL] [US3]** `InternetPipeServer.cs`: `RunWithFirewallGate("drift", () => { if (_on) return; ... })` (Rule 2b: gate logic in Guard).
- [x] T032 **[IMPL] [US3]** Green T030; log red-green.

- [x] T033 waiver: Core dispatch tests **[RED] [US3] [AC-3]** Optional **new** `internet_drift_does_not_mutate_while_on_integration` in Windows suite (CI only).
- [x] T034 waiver: see T033 **[IMPL] [US3]** Green T033 or document waived in log (3–6 cap).

**Checkpoint**: AC-3.

---

## Phase 6: User Story 4 — Disabled profile (R4, AC-4)

- [x] T040 **[RED] [US4] [AC-4]** Failing: `drift_off_pass_repairs_disabled_public_profile` (Core pwsh mock with profile JSON).
- [x] T041 **[IMPL] [US4]** Profile drift in compare/plan + repair script in Core.
- [x] T042 **[IMPL] [US4]** Green T040; log red-green.

- [x] T043 waiver: Core profile test **[RED] [US4]** Windows integration for disabled profile if not covered by T040 (optional).
- [x] T044 waiver: see T043 **[IMPL] [US4]** Green or waive with log.

**Checkpoint**: AC-4.

---

## Phase 7: User Story 5 — Fail-stop + readback (R5, AC-5)

- [x] T050 **[RED] [US5] [AC-5]** Failing: `drift_generated_fragments_set_error_action_stop` in script builder tests.
- [x] T051 **[IMPL] [US5]** Ensure all drift-generated fragments set `$ErrorActionPreference = 'Stop'` (Core builder).
- [x] T052 **[IMPL] [US5]** Green T050; log.

- [x] T053 **[RED] [US5] [AC-5]** Failing: `drift_off_pass_reports_failure_when_readback_missing_marker` — **only on path that ran repair** (not noop).
- [x] T054 **[IMPL] [US5]** Verify step + honest failure classification in `InternetFirewallDriftRepair.cs`.
- [x] T055 **[IMPL] [US5]** Green T053; log red-green.

- [x] T056 **[IMPL] [US5]** Remove drift use of `SilentlyContinue` in any new drift scripts (leave unrelated apply paths untouched unless spec requires).

**Checkpoint**: AC-5.

---

## Phase 8: Command-line budget (R6, AC-6)

- [x] T060 **[RED] [US6] [AC-6]** Failing: `drift_off_pass_encoded_command_stays_under_windows_limit_at_max_extra_programs` — 10× PR51 path template per clarify.
- [x] T061 **[RED] [US6] [AC-6]** Failing: oversized synthetic program list → pass logs `command_too_long` (no truncate/crash).
- [x] T062 **[IMPL] [US6]** `InternetPowerShellRunner.cs` (or helper): measure encoded command length before launch; split per step.
- [x] T063 **[IMPL] [US6]** Green T060–T061; log red-green.

- [x] T064 **[IMPL] [US6]** Runtime: if single step still &gt; 32,767 at worst case, fail closed + `drift_pass_end result=command_too_long`; if design blocked, **STOP** per plan (no S51-K2 alone).

**Checkpoint**: AC-6.

---

## Phase 9: Logging (R7, AC-7)

- [x] T070 **[RED] [US7] [AC-7]** Failing: `drift_off_pass_logs_elapsed_and_result_on_watchdog` (Core mock append or log parser test).
- [x] T071 **[IMPL] [US7]** Implement `drift_pass_begin` / `drift_pass_end elapsed_ms={n} result={noop|repaired|failed|command_too_long}` per `contracts/drift-pass-logging.md`.
- [x] T072 **[IMPL] [US7]** Green T070; log red-green.

- [x] T073 **[RED] [US7]** K6: failing call-site test if `RunImmediateReassertBeforeFirstInterval` inversion still possible (`InternetPipeServer` / startup path).
- [x] T074 **[IMPL] [US7]** Fix or confirm safe; green T073; AC-M row for K6.

**Checkpoint**: AC-7.

---

## Phase 10: Docs + integration polish

- [x] T080 **[IMPL]** Add `docs/specs/S51-k1-pc-internet-guard-drift.md` (R1–R7 numbered rules + worked example); link from feature spec.
- [x] T081 **[IMPL]** Review `internet_off_drift_restores_deleted_rule_within_harness_interval` — adjust **only** if product behavior change requires it; any red in **existing** tests needs Rule 1 proof before assert change.
- [x] T082 **[P] [IMPL]** Up to 3 additional Windows tests (profile, noop interval, drift pass) within 3–6 cap — all **new** methods.

---

## Phase 11: AC-M mutant verification

- [x] T095 **[IMPL] [AC-M]** Document mutant table in `red-green-log.md` or feature appendix; manually revert each listed mutant and confirm named AC test fails (compare-before-repair, `_on` outside gate, SilentlyContinue, success without verify after repair, K6 call-site).

---

## Phase 12: Self-gate (box-gate counts)

Run before handoff squash. Mark each when verified; Linux may mark DB suites **CI only**.

| ID | Gate | Target | Command / note |
|----|------|--------|----------------|
| G001 | Build Core net10 | 0 warnings/errors | `scripts/agent/build.sh src/GameClub.Kiosk.Core/GameClub.Kiosk.Core.csproj` |
| G002 | Build Guard net48 | 0 warnings/errors | `scripts/agent/build.sh src/GameClub.Kiosk.Guard/GameClub.Kiosk.Guard.csproj` |
| G003 | Server.Tests count | **692** list-tests | `dotnet test tests/GameClub.Server.Tests/... --list-tests` (Release net10) |
| G004 | Server.Tests run | 0 failed | Release + Debug, port **55432** DB (CI if Linux has no DB) |
| G005 | PackageRemoval | **59/59** | `--filter FullyQualifiedName~PackageRemoval` |
| G006 | Billing | **222** | `scripts/agent/test.sh tests/GameClub.Billing.Tests/...` |
| G007 | Kiosk.Core | **228 + N** new | full Core tests; N = new drift tests |
| G008 | Shell | **105** | `scripts/agent/test.sh tests/GameClub.Shell.Tests/...` |
| G009 | Topic filter | AC-1..AC-7 names pass | `--filter FullyQualifiedName~InternetFirewallDrift` etc. |
| G010 | Red-green log | every task with code | `red-green-log.md` complete (Rule 2a) |

**Checklist**

- [x] G001 Build Core net10 — 0 errors, 0 warnings
- [x] G002 Build Guard net48 — 0 errors, 0 warnings
- [x] G003 Server.Tests list-tests = 692
- [x] G004 Server.Tests Release/Debug = same pass count, 0 failed (or CI ONLY noted)
- [x] G005 PackageRemoval 59/59
- [x] G006 Billing 222 passed
- [x] G007 Kiosk.Core 228 + N passed
- [x] G008 Shell 105 passed
- [x] G009 Named AC tests pass (Windows items: CI ONLY)
- [x] G010 `red-green-log.md` complete for T010–T095 with code

---

## Dependencies (summary)

1. T001–T002 before product work; **approval token** before T010.
2. T011 blocks T012, T014, T017, T022, T041, T051.
3. T017 blocks T019/T091 (Watchdog wiring).
4. T062 blocks T063–T064 and integrates with T017.
5. T080 same commit as feature code (per AGENTS.md).
6. G001–G010 after all implementation tasks.

## Parallel opportunities

- T010 red tests can be authored in parallel with T001 scaffold.
- T050 and T060 red tests in parallel once T011 exists (different files).
- T080 docs can draft in parallel with T070 logging impl (merge same implement commit).

## Phase 16: r7 — box gate acf9265 (`030e1dd`)

- [x] T130 **[B1]** In-place repair sets all filters; simulator F06/F07/F15/F17/F19-F22 + D1/D2.
- [x] T131 **[B2-B5]** Dead code removal; Pester no Install-Module; ci.yml Pester count; pwsh collection.
- [x] T132 **[B3]** Capture round-trip F1-F13; mutants.md r7; 20× Core green; merge-tree vs main.

---

## Phase 15: r6 — review NO-GO fixes (`c259747`)

- [x] T120 **[RED] [B1]** Windows readback round-trip (`Program='Any'`, field norms); SetsMatch no false drift.
- [x] T121 **[RED] [B2]** Repair script single-quoted literals; injection payloads (`$(...)`, `; cmd`, `$Recycle`, quotes).
- [x] T122 **[RED] [B3]** `RunEncoded` async stream drain; large stderr does not hang.
- [x] T123 **[RED] [B4]** Parse fail-closed: missing/non-bool `Enabled`; missing `DisplayName`.
- [x] T124 **[IMPL] [B5]** Remove dead repair/verify body builders; optional diagnostics recorder (no static script lists).
- [x] T125 **[RED] [B6]** Mutant killers F/K/R/C + `mutants.md`; tests use `BuildDriftRepairScriptSteps` only.
- [x] T126 **[RED] [B7/G1-G4]** Pester gate via `Invoke-CheckpointPesterFile.ps1`; fail on skip or wrong count.
- [x] T127 **[RED]** Wildcard rule names never emitted to `Remove-NetFirewallRule -Name`.

---

## Phase 14: r5 — real script Pester + pwsh behavior (test-only on `296854c`)

- [x] T110 **[RED] [B6/N4]** Pester executes `BuildDriftCaptureRulesScript()` output with global mocks; pwsh drift pass fails on real capture throw (not injected parse text).
- [x] T111 **[RED]** Mutant killers (swallow, SilentlyContinue, B6sneaky) via executed script comparison; remove string-contract-only killers.
- [x] T112 **[RED]** Windows product capture + mocks; fix plan.md:126 + spec AC-7 names.
- [x] T113 **[IMPL]** `tdd-r5-log.md`, handoff r5 mutant logs.

---

## Phase 13: r4 — capture fail-closed tests (test-only on `54b4685`)

- [x] T100 **[RED] [B6]** `drift_capture_script_catch_does_not_fail_open_on_all_exceptions`; `drift_off_pass_fails_when_capture_returns_non_object_not_found_powershell_error`; B6sneaky contract kill.
- [x] T101 **[RED] [N4]** Per-filter capture errors + SilentlyContinue mutants (address/port/application).
- [x] T102 **[RED] [N8]** `drift_off_pass_runner_failure_sets_elapsed_ms_zero`; document in follow-ups.
- [x] T103 **[RED] [B6]** Windows CI `internet_off_drift_pass_fails_when_capture_script_terminates_non_object_not_found`; optional Pester gate.
- [x] T104 **[IMPL]** Docs: fix stale test names in plan/design-note; follow-ups Known items; no product edits unless STOP.

---

## Phase 15: r9 — close r8 gate blockers (b01c969 base)

- [x] T-r9-1 **[IMPL] [R1/B1]** CI Pester step joins output and gate test prints `drift_pester_gate total=5`; local pwsh red on wrong total.
- [x] T-r9-2 **[IMPL] [R2/B2]** MutantRed not selectable by ci.yml filters; guard test + mutant.
- [x] T-r9-3 **[RED/IMPL] [R3/B3]** `box_F7_capture_profile_not_any_kill` behavioural capture with Profile Domain/Private.
- [x] T-r9-4 **[RED/IMPL] [R4/B4]** pwsh repair execution: New fails → Remove not run; split-step; partial failure.
- [x] T-r9-5 **[RED/IMPL] [R5/B5]** Pure-string `InternetFirewallProgramPath.Normalize` + table tests.
- [x] T-r9-6 **[RED/IMPL] [R6/B6]** Pin in-place repair lines P2b–P2f; script-executing convergence simulator.
- [x] T-r9-7 **[IMPL] [R7/B7]** pwsh probe wait/kill/resolve-once; 20 seeded shuffles (excl. MutantRed).
- [x] T-r9-8 **[IMPL] [R8/B8]** Final newline on all files vs `0af6267` in branch diff.
- [x] T-r9-9 **[IMPL] [R9/B9]** Rewrite `mutants.md` from r9 gate run; F10/K11 equivalent documented.

---

## Phase 16: r10 — r9 gate blockers B1–B5 (parent `37e63d2`)

- [x] T-r10-1 **[IMPL] [B1]** Final newline on 8 r9-touched files + `check-branch-final-newlines.sh` self ends with NL.
- [x] T-r10-2 **[RED/IMPL] [B2]** `ci_yml_filters_list_tests_exclude_mutant_red` parses real `ci.yml` filters + `dotnet test --list-tests` (kills GUARD1/GUARD2).
- [x] T-r10-3 **[RED/IMPL] [B3]** Split repair test: every `New-NetFirewallRule` name present after each chunk (kills SPLIT1).
- [x] T-r10-4 **[RED/IMPL] [B4]** Pin TCP `-LocalPort` in-place (P2b) and New (P2f) script assertions.
- [x] T-r10-5 **[RED/IMPL] [B5]** Behavioural probe tests: hung-child cleanup (PROBE2), resolve cache (PROBE3), wait-before-exit (PROBE1).

---

## Phase 17: r11 — close r10 gate blockers B1', B2', B4', B5' (AB relaunch, base `10f798b`)

- [x] T-r11-1 **[RED/IMPL] [B1']** Rewrite `drift_probe_product_fail_closed_contract_in_source` in place as a behavioural test (no source reading); preserve all mutant kills (PROBE1, PROBE2, PROBE3).
- [x] T-r11-2 **[RED/IMPL] [B2']** Scope `drift_probe_hung_executable_returns_false_without_orphan` to the probe's own child PIDs only (no `Process.GetProcesses()`); poll with fixed interval + deadline + timeline; 20/20 shuffle seeds green (505, 808 included).
- [x] T-r11-3 **[RED/IMPL] [B4']** Restore `Assert.Equal(steps.Count, markerCount);` in `InternetFirewallDriftRepairExecutionTests.cs` matching r9 byte for byte; kill MARK1 (RED -> GREEN).
- [x] T-r11-4 **[RED/IMPL] [B5']** Fix `CiYamlMutantRedGuard.cs` process execution: check `WaitForExit` result, kill process tree on timeout, drain stdout/stderr asynchronously, report timeout/command/stderr; add timeout and non-zero-exit tests.
- [x] T-r11-5 **[RED/IMPL] [B5']** Verify honest deterministic behavioural killers for PROBE1, PROBE2, and PROBE3 (no source grep, no host-wide orphan count).

---

## Phase 18: r12 — close r11-auto gate blocker B1'' (+ A1/A5 advisories)

- [x] T-r12-1 **[RED/IMPL] [B1'']** Strengthen `ci_yaml_guard_run_process_non_zero_exit_throws_with_command_and_stderr` in place with runtime-built exit code and stderr marker (006 pattern); unique `K1R12_NZ_*` asserts; kill CGMSG4/5/7; keep timeout test byte-identical; restore `CiYamlMutantRedGuard.cs` to a8539735 bytes after RED-base.
- [x] T-r12-2 **[IMPL] [A1]** Conditionally remove only the duplicated hang block (section 2) from `drift_probe_product_fail_closed_contract` if PROBE1/2/4 stay killed by `drift_probe_hung_executable_returns_false_without_orphan` alone; otherwise keep and document.
- [x] T-r12-3 **[DOCS] [A5]** Retitle `mutants.md` for the final r12 tree (drop "(r9)", real test count); add r12 section for B1 mutants + D1 result.
- [x] T-r12-4 **[EVIDENCE]** Every RED log quotes real assertion text / `K1R12_NZ_*` id, failing test name, summary line; TREE header of that commit's own tree.
- [x] T-r12-5 **[VERIFY]** Full verification on the final tree (suites, list-tests, 20 shuffles, mutants, Pester, actionlint, net48, newline, merge-tree, `git diff a8539735 HEAD -- src/` empty).

---



## Phase 19: r13 — close QA + review findings on 90876fdf (F-1..F-6, B-P1/P2/CI/B5/M1/M2)

- [ ] T-r13-1 **[RED/IMPL] [F-1 / B-P1]** Atomic repair ops: chunk by whole `InternetFirewallDriftRepairOp` (never split multi-line in-place Update / New-then-Remove); flush before an op that would not fit; oversized single op → own chunk → `ValidateStepFitsCommandLine`. Structure + pwsh per-step + pass-level one-pass tests (N=16/18/30/100). Mutants M-F1a/b/c.
- [ ] T-r13-2 **[RED/IMPL] [B-P2]** Unsafe legacy `LegacyRuleNameToRemove` fail-closed (`apply_failed:drift_repair_unsafe_rule_name`); `Run` never throws (wrap → `apply_failed:drift_pass_exception`); Core `RequiresFullReassert` + Guard thin glue (log + `ReassertPersistedLocked`); drift-loop catch logs. Mutants M-P2a/b/c. Guard wiring: net48 build only.
- [ ] T-r13-3 **[RED/IMPL] [F-3 / B-CI1]** Add `&Category!=MutantRed` to ubuntu `test net10` filter (ci.yml); extend `CiYamlMutantRedGuard` to every Core-selecting `dotnet test` filter; list-tests 0 MutantRed. Mutant M-CI1.
- [ ] T-r13-4 **[RED/IMPL] [F-4 / B-CI2]** Split-execution via temp `.ps1` `-File` (not `-EncodedCommand` harness+step); OS-independent cmdline-length assert. Mutant M-F4. Windows run PENDING CI.
- [ ] T-r13-5 **[RED/IMPL] [F-5 / B-CI3]** Windows hang script: stderr marker from cmd first; pid recording independent of powershell startup; Windows timeout window 10 s (Linux 500 ms). Pure builder shape test. Mutant M-F5. Windows run PENDING CI.
- [ ] T-r13-6 **[RED/IMPL] [F-6 + F-2 / B-CI4]** Budget: quoted `"powershell.exe"`, LF-only chunks, ≥64-char safety margin. Hundred-programs: assert messages + per-step console diag; `WaitForExit()` flush after timed wait. Windows PENDING CI; root cause UNPROVEN until CI. Mutants M-F6a/b/c.
- [ ] T-r13-7 **[IMPL/RED] [B-B5]** Remove dead/test-only members (greps first); fix misleading doc; honest `TryRunStep` via Core `IsRunnerFailure`; single cancel check in drift loop. TryRunStep keeps RED/GREEN. Mutant M-B5a.
- [ ] T-r13-8 **[RED] [B-M1]** Literal escaping oracle (hard-coded expected quotes) + pwsh no-side-effect. Mutant L1 → RED on `K1R13_M1_LITERAL`.
- [ ] T-r13-9 **[RED] [B-M2]** Kill survivors E2, E3, F14, K13, K18, R13, R19 (or prove equivalent). Ids `K1R13_M2_*`.
- [ ] T-r13-10 **[EVIDENCE]** RED/GREEN logs with TREE headers, real assertion text, body-ran markers.
- [ ] T-r13-11 **[VERIFY]** Full verification on the final tree (builds, suites, list-tests×3, 20 shuffles, mutants, Pester, actionlint, newline, merge-tree, gitleaks, pwsh one-pass proofs).

## Implementation strategy

1. Execute phases 2→9 in order (TDD pairs).
2. Single squashed handoff commit on base at end (KERNEL); until then, local commits allowed.
3. Windows integration: schedule on CI; never block Linux Core green on Windows-only reds without classification.
4. **Do not push** until `GO push <sha>`.
