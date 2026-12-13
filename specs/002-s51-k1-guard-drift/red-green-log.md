# S51-K1 red-green log

## r13 fix round (plain Auto; base `90876fdfa6cd9202132b9c1cd40205b74da46de2`, tree `55f4b1d2c3ed689250eaf0afafbd7aacdb8effc2`)

| Task | RED | GREEN |
|------|-----|-------|
| T-r13-1 | `97d3c4c` tree `3ed10ecf` tests-only; orphans K1R13_F1_* (n=16 PASS on Linux LF; n=18/30/100+structure+step_rc RED). Logs `t-r13-1-RED.txt` | `bf18615` tree `7e38bf38` AppendOp whole-op chunking; strengthen `20c8edf`/`36bd535` |
| T-r13-2 | `bbbe651` tree `27c8b6a1` K1R13_P2_* | `3f52201` tree `3727ccaa` policy+wrap+Guard fallback |
| T-r13-3 + F-6 | `14712fe` tree `e8fa98fb` K1R13_CI_UBUNTU_NOT_EXCLUDED + K1R13_F6_* | `6b1ddbc` tree `accbc9be` ci.yml MutantRed + quoted budget/margin/LF |
| T-r13-4/5/F-2 | Working-tree RED proofs `t-r13-4-M-F4-RED.txt` / `t-r13-5-M-F5-RED.txt` (combined commit; see note) | `af11859` tree `36561571` file runner, hang marker-first, WaitForExit flush + W100 diags |
| T-r13-7 TryRunStep | Combined with T-r13-8/9 in `6bb575c` (tests+impl); mutant M-B5a RED on K1R13_B5_RUNNER | same commit: `IsRunnerFailure` + dead-code removals |
| T-r13-8/9 | Mutant RED on final trees (L1/E2/E3/F14/K18/R19); K13+R13 equivalent proofs in mutants.md | product already correct; F14 script-text pins `67558b8` |
| T-r13-10/11 | — | Evidence + verify on final tree (this docs commit) |

### Rule 1 — F-4 (TEST defect)

- Expected: harness+step command line must stay under 32767 on Windows.
- Actual on 90876fdf helper: EncodedCommand path ≈40712 (`qa-probe/lenprobe_split40.txt`).
- Why actual is correct product: product step alone ≈32292 fits; the **test** prepended the 3175-char harness via `-EncodedCommand`.
- Wrong test line: `InternetFirewallDriftRepairExecutionTests` invoking DriftCapturePesterHost EncodedCommand for harness+step (fixed via `-File` helper).

### F-6 measure

- FileName measured as quoted `"powershell.exe"` (16).
- Chunks use explicit `\n` (not `Environment.NewLine` / AppendLine).
- `WindowsCommandLineSafetyMarginChars = 64`.
- FitsWindowsLimit iff measure + margin < 32767.

### F-2 WaitForExit docs

- After `WaitForExit(int)` returns true with async output handlers, call parameterless `WaitForExit()` to flush. Pattern applied in `WindowsIntegrationRunPowerShell.cs`. Docs: https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.waitforexit

### ci.yml other dotnet test lines

- Ubuntu `test net10` (line 66): Core-selecting → now excludes MutantRed.
- Ubuntu pc filter (~83): already excluded MutantRed.
- Windows solution filter (~151): already excluded MutantRed.
- Pester gate filters (FQN~drift_capture_pester…): cannot select MutantRed class tests.
- Shell inventory / other steps: not Core.Tests MutantRed selectors.


### T-r13-11 verify snapshot

- Release/Debug Core excl MutantRed: 400/400 (base 359 + 41 added cases incl. Theory rows).
- list-tests: ubuntu_net10=205, :83 Pc=195, Category!=MutantRed=400; MutantRed alone=14; 0 Category=MutantRed in each Core-selecting filter.
- Shuffle 20 seeds 101..2020 on tree `6db1a981` (pre-F14-text-pin): 19/20 green; seed **1919** K-RACE signature `KioskRuntimeInternetApplyTests...` Expected 2 / Actual 3 (line 328) — reported, not fixed. Seed 202 passed this run.
- Pester `drift_pester_gate total=5`; actionlint rc=0; net48 builds 0/0; newline PASS + strip FAIL; merge-tree clean; forbidden path diffs empty; gitleaks binary missing (diff grep clean).

### Note on TDD commit pairing for T-r13-4/5/7

T-r13-4/5/F-2 and T-r13-7/8/9 landed as combined fix commits (`af11859`, `6bb575c`) with working-tree RED logs rather than separate RED-only commits. Mutant RED proofs recorded on product trees.

## r12 fix round (plain Auto; base `a8539735ca19d495dfbbef6acf2bc8131ea2d739`, tree `1a21d23e8645f86f4158649f35b42844a9315d23`)

| Task | RED (commit / proof) | GREEN (commit / proof) |
|------|----------------------|------------------------|
| T-r12-1 B1'' | Commit B `78c3ef3` tree `58992f21`: CGMSG7 message only; old vacuous test still PASS (vacuity proof). Commit C `7625163` tree `9440d90d`: strengthened test RED on `K1R12_NZ_EXITCODE` with body markers `K1R12_NZ_BODY_START` / `RUNPROCESS_THREW` / `BEFORE_ASSERTS` | Commit D `62b16fa` tree `24df563e`: `CiYamlMutantRedGuard.cs` blob restored to a8539735 (`82bfb4a765d8e935ac93ec5e372c2b5cea67208a`); both guard tests PASS; CGMSG4/5/7 + CGMSG1–3/6 + CIGUARD1–3 + TEST_MUTANT RED→GREEN |
| T-r12-2 A1/D1 | Working-tree proof with section-2 hang removed: PROBE1/2/4 RED on hung_orphan alone (timeline); PROBE3/5 RED on contract | Commit `1b02032` tree `9ba8ba61`: section-2 hang block removed (20 lines); comment renumbered; proofs re-run on that tree |
| T-r12-3 A5/M1 | — | This docs commit: mutants.md title/count + r12 section |
| T-r12-4 evidence | Every RED log under handoff `logs/` quotes Assert/`K1R12_NZ_*`, failing test name, summary; TREE header of that commit | — |
| T-r12-5 verify | — | Final tree `b21e165a` / HEAD docs+impl: Release/Debug 359/359; list-tests :83=154 :151=359; shuffle 20/20 (101..2020) 359/359 no K-RACE; CGMSG4/5/7 + samples RED→GREEN; Pester `drift_pester_gate total=5`; actionlint rc=0; net48 build 0/0; newline PASS + strip FAIL; merge-tree clean; `git diff a8539735 HEAD -- src/` empty; gitleaks no leaks |

### D1 removed lines (exact; from `drift_probe_product_fail_closed_contract` only)

```
        // 2. Timeout fails closed and terminates the entire child process tree (kills PROBE1 and PROBE2).
        var (hang, pidFile) = WriteHangExecutable();
        try
        {
            var ok = DriftCapturePesterHost.ProbeExecutable(hang);
            Assert.False(ok);

            var pids = ReadRecordedPids(pidFile);
            Assert.Equal(2, pids.Length);
            AssertAllPidsExited(pids, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50));
        }
        finally
        {
            KillRecordedPidsBestEffort(pidFile);
            DeleteFileBestEffort(hang);
            DeleteFileBestEffort(pidFile);
            DeleteFileBestEffort(pidFile + ".tmp");
        }

        // 3. Resolved PowerShell path is cached after first PATH lookup (kills PROBE3).
```
Replaced the section-3 comment with `// 2. Resolved PowerShell path is cached after first PATH lookup (kills PROBE3).` — no other asserts removed.

### B1 mutant RED sample (tree `24df563e`, commit `62b16fa`)

- CGMSG4 → `K1R12_NZ_EXITCODE expected exit code 37 in: Command failed: ...` ; Failed: 1; GREEN after revert Passed: 1
- CGMSG5 → `K1R12_NZ_STDERR expected marker in: ...` ; Failed: 1; GREEN Passed: 1
- CGMSG7 → `K1R12_NZ_EXITCODE expected exit code 37 in: Command failed: ...` ; Failed: 1; GREEN Passed: 1
- TEST_MUTANT → `K1R12_NZ_PRECOND_SCRIPT script text must not contain contiguous marker or exit code 37` ; Failed: 1; GREEN Passed: 1

## r11 fix round (AB relaunch, base `10f798bba6694cc7c8aaa4384bbb5f8a5e72806b`, tree `05232817fb4aa899be045a04c6fbe91461ab9dfe`)

Rename recorded (R11-1): `drift_probe_product_fail_closed_contract_in_source` -> `drift_probe_product_fail_closed_contract` (body replaced in place; zero source-text reading).

| Task | RED (commit / proof) | GREEN (commit / proof) |
|------|----------------------|------------------------|
| T-r11-1 | `PROBE1_waitforexit_unchecked`, `PROBE2_no_kill_on_timeout`, `PROBE3_no_resolve_cache` all RED against rewritten behavioural `drift_probe_product_fail_closed_contract` (`41bbe23`) | 6/6 `DriftCapturePesterProbeTests` PASS standalone; no source-text grep |
| T-r11-2 | `PROBE1`/`PROBE2` RED in `drift_probe_hung_executable_returns_false_without_orphan` with child-PID polling timeline (`41bbe23`) | 6/6 standalone; 20/20 shuffle seeds GREEN (505, 808 included); no `Process.GetProcesses()` |
| T-r11-3 | `MARK1_chunk_no_ok_marker` RED (`Expected: 2, Actual: 0`) in `drift_repair_split_steps_second_chunk_runs_after_first_ok` (`983c994`) | 3/3 `InternetFirewallDriftRepairExecutionTests` PASS; `Assert.Equal(steps.Count, markerCount);` matches r9 byte for byte |
| T-r11-4 | RED commit `9ef2282`: `scripts/agent/test.sh ... --filter "FullyQualifiedName~CiYamlMutantRedGuardTests"` -> 2/2 FAILED (`No exception was thrown, Expected: typeof(System.TimeoutException)` on timeout; `Not found: "42"` on non-zero exit) | GREEN commit `8b0712d`: `CiYamlMutantRedGuard.RunProcess` async stdout/stderr drain, checks `WaitForExit`, kills tree on timeout, includes timeout/command/stderr; 3/3 PASS (`CiYamlMutantRedGuardTests` + `ci_yml_filters_list_tests_exclude_mutant_red_logs`); `CIGUARD1..3` RED -> GREEN |
| T-r11-5 | `PROBE1`, `PROBE2`, `PROBE3` RED -> GREEN under deterministic behavioural killers (`drift_probe_product_fail_closed_contract`, `drift_probe_hung_executable_returns_false_without_orphan`, `drift_probe_resolve_caches_first_success_when_override_cleared`) | All 3 GREEN after revert |

### r11-auto independent verification (fresh agent; parent chain starts at `db955bfacc4260b945956d4bf10f3959f8988acd`, tree `61a7d9a14528c7419be62c6bbbd77b9ca21412ca`)

Inherited commits `9248309..db955bf` treated as candidate only. Reproduced on this tree:

- Core excl MutantRed: Release 359/359, Debug 359/359 (`Category!=MutantRed`).
- Shuffle 20/20 seeds (101..2020 incl. 505, 808, 202): all 359/359; seed 202 no K-RACE signature.
- list-tests: ci.yml:83 → 154; :151 → 359; 0 MutantRedLog.
- Mutants RED→GREEN: PROBE1/2/3, MARK1, CIGUARD1/2/3, plus all required r10 killed set (F1–F9, F11–F13, K4–K9, K12, K15, R6, R7, R9, GUARD1/2/4/5, SPLIT1, P2b, P2f, PP1/2/4/5/6/7, SIM1/2, P2a/c/d/e) — 44/44 batch + PROBE1/2/CIGUARD.
- CI Pester step rc=0 (`drift_pester_gate total=5`); actionlint rc=0; net48 Windows integration build 0/0; newline PASS on `0af6267...HEAD`, FAIL on stripped copy; merge-tree vs `0af6267` = `61a7d9a1` clean.
- No product/test code change required beyond inherited commits; this docs commit records verification only.

## r10 fix round (parent `37e63d2cba999d5348b6759c16fe80327202f073`)

| Task | RED | GREEN |
|------|-----|-------|
| T-r10-1 | check-branch-final-newlines.sh exit 1 on 8 files | all NL + script self NL |
| T-r10-2 | GUARD1: trait-only guard | `ci_yml_filters_list_tests_exclude_mutant_red_logs` + list-tests |
| T-r10-3 | SPLIT1: marker-only split test | per-chunk NAME= + RULE_COUNT |
| T-r10-4 | P2b/P2f survive | `-LocalPort 'Any'` in-place + New TCP pins |
| T-r10-5 | PROBE1-3 no killers | hung/orphan + cache + source contract |

## r9 fix round (parent `b01c969c324f9bfe7dc0847b5b9a005731e9ff91`)

| Task | RED | GREEN |
|------|-----|-------|
| T-r9-1 | CI `$out -notmatch 'total=5'` on array (no marker in dotnet output) | `drift_pester_gate total=5` on stderr + `console;verbosity=normal`; local `PESTER_CI_GREEN` |
| T-r9-2 | r8: 14 `MutantRed`+`PcInternetFirewall` failures in CI | trait removed; `Category!=MutantRed` in ci.yml; `ci_pc_internet_firewall_filter_excludes_mutant_red_tests` |
| T-r9-3 | `F7_capture_profile_always_any` survived gate | `box_F7_capture_profile_not_any_kill` (mock Profile Domain) |
| T-r9-4 | string-only legacy order check | `InternetFirewallDriftRepairExecutionTests` pwsh harness (3 cases) |
| T-r9-5 | `Path.GetFullPath` on Linux | `InternetFirewallProgramPathTests` table |
| T-r9-6 | tautological simulator | in-place pin tests + convergence runs repair steps in pwsh before apply |
| T-r9-7 | probe timeout | `WaitForExit`+kill; shuffle 19/20 + seed101 K-RACE (`Expected 2` `Actual 3`) |
| T-r9-8 | 51/55 missing NL vs main | `scripts/agent/check-branch-final-newlines.sh 0af6267` OK |
| T-r9-9 | stale mutants.md | rewritten from r9 box table |

## r1 (parent `3c0af8d`)

See `handoff/k1-impl/` — 26 drift tests, M-a/M-b mutants.

## r2 fix round (parent `3c0af8d`, one commit)

| Blocker | RED (cmd / excerpt) | GREEN |
|---------|---------------------|-------|
| B1 verify re-capture | `--filter FullyQualifiedName~verify_fails` — 5 new tests fail before `InternetFirewallDriftVerify` + pass wiring | 41/41 `InternetFirewallDrift` |
| B1b split repair | `--filter splits_into_multiple` — chunker missing | pass 35/100 multi-step |
| B2 log tokens | `--filter drift_pass_log_tokens` | Core maps all kinds |
| B3 dispatch | `--filter drift_watchdog_dispatch` | ON skip, OFF runs capture only |
| B4 Windows | CI ONLY (net48) | 3 new facts in persistence suite |
| B5 SilentlyContinue kill | `drift_repair_mutating_cmdlets` + mutant log | mutant RED in store |

### r2 counts (Linux)

```
scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/...  → 269 passed
--filter FullyQualifiedName~InternetFirewallDrift         → 41 passed
scripts/agent/test.sh tests/GameClub.Billing.Tests/...     → 222 passed
scripts/agent/test.sh tests/GameClub.Shell.Tests/...     → 105 passed
dotnet test Server.Tests --list-tests                      → 694 listed (baseline 692)
```

### AC-M (r2 mutant logs under `handoff/k1-impl-r2/logs/`)

| ID | Kills | RED log |
|----|-------|---------|
| M-a | `drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean` | `mutant-ma-red.log` |
| M-b | `drift_off_pass_command_too_long_when_single_step_exceeds_limit` | `mutant-mb-red.log` |
| SilentlyContinue repair | `drift_repair_mutating_cmdlets_use_error_action_stop_not_silently_continue` | `mutant-silentlycontinue-red.log` |
| GREEN revert | 3 tests | `mutant-green-after-revert.log` |

### B1 RED sample (pre-impl)

`drift_off_pass_verify_does_not_treat_drift_repair_ok_marker_as_success` expected `Failed` got `Repaired` on parent `3c0af8d`.
