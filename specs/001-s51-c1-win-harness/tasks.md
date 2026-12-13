# Tasks: S51-C1 Windows integration harness

**Input**: `spec.md`, `plan.md` @ commit `b348e23`+  
**Prerequisites**: Plan OK (r3); P6 analyze must report 0 CRITICAL / 0 HIGH before implement.  
**TDD**: Rule 2a — every behavioural task below is **RED then GREEN** (record in `red-green-log.md`).

## Schedule constants (MUST match `plan.md`)

| Workflow job | GitHub step | sum_cap_s | deadman_s | global_s | step_s | step `timeout-minutes` | job `timeout-minutes` |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| windows-2022 kiosk integration | windows kiosk integration | 4935 | 5160 | 5220 | 5280 | **88** | — |
| windows-2022 kiosk integration | pc internet firewall integration | 2726 | 2940 | 3000 | 3060 | **51** | **161** (=88+51+ceil(1178/60)+2) |
| windows-2022 shell | windows shell integration | 4384 | 4620 | 4680 | 4740 | **79** | **91** (=79+ceil(595/60)+2) |

---

## Phase 1: Setup

- [x] **T001** Create `specs/001-s51-c1-win-harness/red-green-log.md` (Rule 2a ledger; links each task RED/GREEN evidence).
- [x] **T002** [P] Add `scripts/ci/Invoke-WinHarnessPester.ps1` runner (pattern: `scripts/windows/Test-CheckpointPesterRunner.ps1`) for harness `*.Tests.ps1` under `scripts/ci/`.

**Checkpoint**: Pester runner exits non-zero on first failure.

---

## Phase 2: Foundational — schedule validation (blocks all stories)

**Goal**: Shared schedule table + strict invariant (FR-R2, AC-2).

### Tests FIRST (RED)

- [x] **T003** [US2] **RED** Add `scripts/ci/WinHarnessSchedule.Tests.ps1` — **12** Pester cases: main chain (sum **4935** → deadman **5160** → global **5220** → step **5280** → **88** min), firewall chain (**2726** → **2940** → **3000** → **3060** → **51** min), shell chain (**4384** → **4620** → **4680** → **4740** → **79** min), kiosk job budget **161**, shell job **91**, fail when `deadman_s ≤ sum+180`, pass equalities only. **FR-R2, AC-2.**

### Implementation (GREEN)

- [x] **T004** [US2] **GREEN** Add `scripts/ci/WinHarnessSchedule.ps1`: embedded cap table from `plan.md`, `Assert-CiTimeoutScheduleValid`, export main/firewall/shell constants above. **FR-R2, AC-2.**
- [x] **T005** [US2] **GREEN** Dot-source schedule module from `scripts/windows/ci-integration.ps1` (main + firewall-only modes) and assert before arming deadman; throw `CI_DEADMAN_SCHEDULE_INVALID` when invalid. **FR-R2, AC-2, US2-2.**

**Checkpoint**: `Invoke-WinHarnessPester.ps1` → **12** schedule tests PASS.

---

## Phase 3: User Story 2 — Agent implements harness-only fix (P1)

### R1 pwsh (AC-1)

- [x] **T006** [US2] **RED** `scripts/ci/WinHarnessPwsh.Tests.ps1` — **3** tests: prefers `pwsh.exe` via `;` PATH on Windows path list; honors `CI_PWSH_PATH`; fails clear when missing. **FR-R1, AC-1.**
- [x] **T007** [US2] **GREEN** `scripts/ci/WinHarnessCommon.ps1` — `Get-CiWindowsPwshExe` (Windows `;` split); log resolved path once. **FR-R1, AC-1.**
- [x] **T008** [US2] **GREEN** `ci-integration.ps1`, `ci-integration-deadman.ps1`, `ci-shell.ps1` use `Get-CiWindowsPwshExe` instead of bare `pwsh`. **FR-R1, AC-1.**

### R2 distinct timeout labels (AC-2)

- [x] **T009** [US2] **RED** `scripts/ci/WinHarnessTimeoutLabels.Tests.ps1` — **3** dry-run/parse tests: strings `CI_WALL_DEADMAN`, `CI_WATCHDOG_TIMEOUT`, `CI_GLOBAL_DEADLINE` distinct and include phase context. **FR-R2, AC-2.**
- [x] **T010** [US2] **GREEN** Update `ci-integration.ps1` / deadman supervisor: deadman **5160**s (main) from schedule module; emit distinct labels on each failure path; set GlobalDeadline **5220**s, step watchdog **5280**s for main step. **FR-R2, AC-2.**
- [x] **T011** [US2] **GREEN** Firewall-only step: deadman **2940** → global **3000** → step **3060** (**51** min) from schedule module. **FR-R2, AC-2.**

**Checkpoint**: Harness Pester **18** tests PASS (schedule + pwsh + labels).

---

## Phase 4: User Story 1 — Coordinator reads a failed job (P1)

### R3 firewall console (AC-3)

- [x] **T012** [US1] **RED** `scripts/ci/WinHarnessFirewallConsole.Tests.ps1` — **2** tests: simulated non-zero exit must print failing test identity + message to stdout (fixture trx/console). **FR-R3, AC-3.**
- [x] **T013** [US1] **GREEN** `ci-integration.ps1` `Assert-TestPhaseExit` / firewall path: echo vstest failure lines to console before throw. **FR-R3, AC-3.**

### R6 inventory (AC-6)

- [x] **T014** [US1] **RED** `scripts/ci/WinHarnessInventory.Tests.ps1` — **4** tests: `PHASE_INVENTORY` line format; fail on `executed=0`; fail on `executed < discovered`; builds log-only. **FR-R6, AC-6.**
- [x] **T015** [US1] **GREEN** Implement `Write-PhaseInventory` usage for every phase in spec table across `ci-integration.ps1` and `ci-shell.ps1`; trx/console reconciliation per clarify C. **FR-R6, AC-6.**

**Checkpoint**: Harness Pester **24** tests PASS (+6).

---

## Phase 5: User Story 3 — OOP live server DB isolation (P2)

### R4 port (AC-4) + T27

- [x] **T016** [US3] **RED** `scripts/ci/WinHarnessPostgresPort.Tests.ps1` — **2** tests: collision throws with port hint; pass when 55432 listener is intended. **FR-R4, AC-4.**
- [x] **T017** [US3] **GREEN** Port preflight in `ci-integration.ps1` / workflow helpers; update `ci-integration-wpf-stability.ps1` to 55432 policy (no shared 5432 test default). **FR-R4, AC-4, R1-scope T27.**

### R5 OOP DB (AC-5)

- [x] **T018** [US3] **RED** `scripts/ci/WinHarnessOopDb.Tests.ps1` — **2** tests: unique `gameclub_test_*` env; no silent `gameclub_test_ci` on 5432 for OOP paths. **FR-R5, AC-5.**
- [x] **T019** [US3] **GREEN** `.github/workflows/ci.yml` env `GAMECLUB_TEST_DATABASE` for kiosk + shell + wpf-stability; harness drop DB on teardown; OOP child inherits env. **FR-R5, AC-5, clarify B.**

**Checkpoint**: Harness Pester **28** tests PASS (+4).

---

## Phase 6: Workflow timeouts & shell harness (cross-cutting)

- [x] **T020** [US2] **GREEN** `.github/workflows/ci.yml` — kiosk job: step `windows kiosk integration` **88** min; `pc internet firewall integration` **51** min; job **161** min. **FR-R2, plan per-job table.**
- [x] **T021** [US2] **GREEN** `.github/workflows/ci.yml` — shell job: step **79** min; job **91** min. **FR-R2, plan per-job table.**
- [x] **T022** [US3] **GREEN** `scripts/windows/ci-shell.ps1`: dot-source `WinHarnessSchedule.ps1` + port/DB policy (55432); shell step chain **79** min. **FR-R2, FR-R4, FR-R5, clarify 16:25 (b).**

---

## Phase 7: Documentation & revert tests

- [x] **T023** [P] **GREEN** `docs/ci/windows-kiosk-integration.md` — markers, timeout strings, 55432 rule; link from README or `AGENTS.md` per clarify B. **FR-R2–R6, SC-001.**
- [x] **T024** [P] **RED→GRN** For each AC-1…AC-6, add one revert note in `red-green-log.md` (Pester or documented dry-run that fails if behaviour removed). **AC-M.**

---

## Phase 8: Regression gates (implement exit)

| Check | Command | Expected count |
| --- | --- | ---: |
| Server | `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj` | **692** passed |
| PackageRemoval | same project, filter `FullyQualifiedName~PackageRemoval` | **59** passed |
| Billing | `scripts/agent/test.sh tests/GameClub.Billing.Tests/GameClub.Billing.Tests.csproj` | **222** passed |
| Kiosk.Core | `scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj` | **228** passed |
| Shell | `scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj` | **105** passed |
| Harness Pester | `pwsh scripts/ci/Invoke-WinHarnessPester.ps1` | **28** passed |

- [x] **T025** Run full `scripts/agent/test.sh all` once; all counts above PASS.
- [x] **T026** Run `Invoke-WinHarnessPester.ps1`; **28** harness tests PASS.

---

## Dependencies

```text
T001–T002 → T003 (RED) → T004–T005 → T006–T011 (parallel after T005)
T005 blocks T010–T011, T020–T022
T007 blocks T008
T015 can proceed after T014 RED
T019 depends T017 (port policy)
T025–T026 last
```

## Parallel opportunities

- **T002**, **T023** after Phase 2 schedule module exists.
- Pester RED files **T003**, **T006**, **T009**, **T012**, **T014**, **T016**, **T018** can be authored in parallel before any GREEN.

## Implementation strategy

1. Complete Phases 1–2 (schedule) — no workflow edits until caps validated in unit tests.
2. US2 pwsh + labels + ci.yml timeouts (T006–T011, T020–T021).
3. US1 console + inventory.
4. US3 55432 + workflow env.
5. Docs + full regression.

**Total new harness Pester tests**: **28** (12+3+3+2+4+2+2).

---

## Phase R2 — Gate r2 (62185f1)

| Task | FR/AC | Description |
| --- | --- | --- |
| **T027** | R6, B-1 | **RED** `WinHarnessPhaseInventoryWiring.Tests.ps1` — phases with discovery must have trx/console count source |
| **T028** | R6, B-1 | **GREEN** `Get-PhaseVstestResultCounts` (trx preferred) + wire `-TrxPath` / loggers on all listed phases |
| **T029** | R2 | **RED/GREEN** `WinHarnessCiWorkflow.Tests.ps1` — `ci.yml` vs plan (88, 161, Port=55432) |
| **T030** | R2 | **GREEN** `New-CiWallDeadmanMarkerMessage` + behavioural tests (M-1); nits: FW budget 51, builds CI_WATCHDOG, ensure CREATE DATABASE |
| **T031** | R6 | Mutant **M-8**: remove `Assert-PhaseInventory` → wiring test RED |
| **T032** | — | Handoff `c1-impl-r2/` |

**Harness Pester after R2**: **36** total (**35** pass, **1** skip off-Windows).

---

## Phase R3 — Gate r3 (5292e52)

| Task | FR/AC | Description |
| --- | --- | --- |
| **T033** | B-1 | **RED/GREEN** DROPLOG — `WinHarnessNet10ServerTrxLogger.Tests.ps1` binds trx logger to `$serverTestArgs` |
| **T034** | R2 | **RED/GREEN** Shell job `ci.yml` vs plan (**91**, **79**, **55432**) |
| **T035** | R4 | **GREEN** `Assert-CiHarness55432DatabaseProvisioned` — no silent skip when port up |
| **T036** | — | Harness Pester count **exactly 45**; remove shadow `Get-VstestConsoleResultCounts` |

**Harness Pester after R3**: **45** total (**44** pass, **1** skip off-Windows PATH).

---

## Phase R4 — Gate r4 (f2bb662)

| Task | ID | Description |
| --- | --- | --- |
| **T037** | F1 | **RED/GREEN** `Invoke-CiPhaseInventoryGate` — fail `discovered=0` on `dotnet-test-*`; core FW lists **Kiosk.Core.Tests** |
| **T038** | F2 | **GREEN** `ci-shell.ps1` — deadman + `PHASE_INVENTORY` for `dotnet-test-windows-shell` |
| **T039** | F3 | **RED/GREEN** Skipped/NotExecuted excluded from trx `executed` |
| **T040** | H-1 | **GREEN** Linux CI runs `Invoke-WinHarnessPester.ps1`; exact **66** tests |
| **T041** | H-6 | **GREEN** PG data under `RUNNER_TEMP`; not `ProgramData\Checkpoint` |
| **T042** | — | `WinHarnessCiSurvivors.Tests.ps1` (M3/M4/M5/M7/M8); doc EOF newlines |

**Harness Pester after R4**: **66** total (**65** pass, **1** skip off-Windows PATH).

---

## Phase R5 — Gate r5 (behavioural survivors + shell caps)

| Task | ID | Description |
| --- | --- | --- |
| **T043** | S1–S5 | Behavioural gates: inventory condition, deadman, final exit, PG **55432**, DB policy |
| **T044** | S6–S8 | Parse **ci.yml** YAML (PyYAML): firewall + harness Pester steps; **RUNNER_TEMP** data root |
| **T045** | N1–N2 | **ci-shell.ps1** per-phase caps + **GlobalDeadline** watchdog; log **SHELL_LIST_TEST** lines |
| **T046** | N3 | **Assert-WinHarnessPesterSuite.ps1** in CI; missing Pester fails (no auto-install); exact **91** |
| **T047** | N4 | `mutants.md` — all families with RED / GREEN-after-revert logs |
| **T048** | — | Pin **python3-yaml** in linux CI; `Assert-CiHarnessWorkflowYamlPrereq` fails if PyYAML missing |
| **T049** | N4 | Full **32×2** RED/GREEN logs in `handoff/c1-r5b/mutants/` |

**Harness Pester after R5**: **91** total (**90** pass, **1** skip off-Windows PATH off-Windows `WinHarnessPwsh` PATH test).

---

## Phase R6 — Gate r6 (behavioural drivers + strict YAML + process tree)

| Task | ID | Description |
| --- | --- | --- |
| **T050** | R6-1 | Driver behavioural tests (`WinHarnessDriverBehavior.Tests.ps1`); shared inventory/exit/shell dotnet helpers; process-tree kill on timeout |
| **T051** | R6-2 | Strict YAML multiline `run`; **windows-shell** step; `-ExpectedTotal` pinned in **ci.yml** (**112**) |
| **T052** | R6-3 | **ensure-ci-postgres-55432.ps1** port/data via harness helpers; no **55432** / **ProgramData\\Checkpoint** literals in ensure script |
| **T053** | N4 | Full mutant RED/GREEN logs in `handoff/c1-r6/mutants/` |

**Harness Pester after R6**: **112** total (**110** pass, **1** skip off-Windows `WinHarnessPwsh` PATH test).

---

## Phase R7 — Gate r7 (r6 blockers + mutant kill)

| Task | Blocker | Description |
| --- | --- | --- |
| **T-r7-1** | R1 | Child pwsh: `-PesterModuleSearchPath`, `__CI_HARNESS_IN_CHILD`, exclude `ChildPwshRecursion` tag; suite finishes total pinned, no nested pwsh |
| **T-r7-2** | R2 | Strict driver exit resolver (every exit / FinalExitCode assign); AST wiring for integration + shell call sites |
| **T-r7-3** | R3 | Remove dead `__CI_HARNESS_BLOCK_PESTER` hook; test `Assert-WinHarnessPesterSuite` exits non-zero when Invoke fails (N3e) |
| **T-r7-4** | R4 | AST tests on `ensure-ci-postgres-55432.ps1`; restore ProgramData + port-already-listening behavioural cases |
| **T-r7-5** | R5 | S7f totals 111/113; defaults tied to ci.yml pin; S5a/S5b reject bad ports; S7h PyYAML pin step presence |
| **T-r7-6** | R6 | Linux recursive `Stop-CiHarnessProcessTree`; real no-child-left test; N2c per-test phase-log assert |
| **T-r7-7** | R7 | Mutant log generator: assertion-fail RED, valid YAML mutants, no ParseException / Passed-1 / empty GREEN |
| **T-r7-8** | R8 | Final newline on PR-touched text files + automated diff check |

**Harness Pester after R7**: **123** total (**122** pass, **1** skip off-Windows `WinHarnessPwsh` PATH test); pinned in **ci.yml**.

---

## Phase R8 — Gate r8 (r7 NO-GO blockers, pin N=136)

| Task | Blocker | Description |
| --- | --- | --- |
| **T-r8-1** | R1 | Remove broken `generate-all-mutant-logs.sh`; green suite on delivered tree |
| **T-r8-2** | R2 | Fail-closed `WinHarnessFinalNewline.ps1` + shared merge-base constant + negative tests |
| **T-r8-3** | R3 | F1g: `discovered=0` with `executed>0` throws for dotnet-test phases |
| **T-r8-4** | R4 | `Start-CiHarnessTestPwshProcess`, child timeout, recursion AST scan, G12 exclude-tag test |
| **T-r8-5** | R5 | Strict AST exit/FinalExitCode audit (`init-zero` / `allowed` / `rejected`) |
| **T-r8-6** | R6 | AST driver wiring (deadman, core-fw testProject, shell dotnet helper, inventory LogPhase) |
| **T-r8-7** | R7 | AST ensure-postgres wiring + restored listening-branch guard |
| **T-r8-8** | R8 | Restore four r6 `WinHarnessDriverBehavior` tests; literal pin **140** at eight sites |
| **T-r8-9** | R9 | Linux process-tree test (own PIDs, polled sync); polled TERM→KILL in `WinHarnessProcessTree` |
| **T-r8-10** | R10 | Gate runner on final HEAD; update `mutants.md` + `red-green-log.md` |
| **T-r8-11** | R11 | `WinHarnessRunnerSafety` AST: no catch `exit 0` in suite runners |
| **T-r8-12** | R12 | PR-diff final-newline check on all touched files |
| **T-r8-13** | R13 | `test-ledger.tsv` from discovery (112 r6 names + added, 0 deleted) |
| **T-r8-14** | R14 | `WinHarnessPinGuard.Tests.ps1` + `P1_single_pin_site_changed` mutant in gate package |

**Harness Pester after R8**: **136** total (**135** pass, **1** skip off-Windows); pinned **136** in **ci.yml** and eight pin sites.

---

## Phase R9 — Gate r9 (r8 NO-GO blockers B1–B8 + S4d; Option A)

| Task | Blocker | Description |
| --- | --- | --- |
| **T-r9-1** | R9-1 [B1] | Evidence integrity: scripted `rev.txt`, `format-patch e03ea5c..HEAD`, bundle, TREE headers, replay-check, evidence-tree-check, docs-only final commit, mutants.md rewrite, red-green-log per task |
| **T-r9-2** | R9-2 [B2] | Runner masking: AST audit fails empty/missing/parse/trap/`exit (0)`/swallowing catch; Pester-enforced audit; G18/G21/N3e-port RED_ASSERT. **Option A (reviewer ruling):** remove pre-Invoke self-audit from `Assert-WinHarnessPesterSuite.ps1` in its own removal-only commit; keep Pester audit; prove with 2 mutants; if needed use `[Environment]::Exit` so `trap { exit 0 }` cannot mask (own RED first) |
| **T-r9-3** | R9-3 [B3] | Real temp-git final-newline e2e tests (missing newline, last-of-5, skip-all, disabled, empty diff, git failure, binary skip); G24–G26 RED_ASSERT |
| **T-r9-4** | R9-4 [B4] | Pure-refactor split `Stop-CiHarnessProcessDescendants` (own commit, no existing-test edit); `CI_PROCESS_TREE_PGREP_MISSING`; Tests A/B; wait-loop poll+timeline (own commit); split mutant; G8/G20/G23/X-tree RED_ASSERT |
| **T-r9-5** | R9-5 [B5] | AST child-pwsh scan over every `scripts/ci/*.ps1`; allowlist only; move raw Start-Process to helper; remove stale 123 defaults; pin guard; G22 RED_ASSERT |
| **T-r9-6** | R9-6 [B6] | Exact (file,name) ledger match + 4-alias table; derived counts; no prefix match; ledger.tsv on final tree |
| **T-r9-7** | R9-7 [B7] | `N3e_assert_exit0__port_gate` RED_ASSERT at runner (not a test-flip port); keep originals |
| **T-r9-8** | R9-8 [S4d] | `Initialize-CiHarnessTestDatabaseEnv` tests (unset / 5432 replaced / 55432 kept); S4d RED_ASSERT |
| **T-r9-9** | R9-9 | Every GAP9 mutant (G18–G26 + N3e port) RED_ASSERT+GREEN on final tree; hang mutants reported by id; full ALL + EQUIV runs |
| **T-r9-optA** | Option A | Own commit removes only the pre-Invoke self-audit from `Assert-WinHarnessPesterSuite.ps1`; Pester audit kept; 2 audit mutants RED_ASSERT; G21 + N3e RED_ASSERT on final HEAD |

**Harness Pester after R9**: pin **N** = discovered `TotalCount` on the final tree (literal at all eight pin sites); N ≥ 140.

---

## Phase R10 — Gate r10 (r9 NO-GO blockers B1–B3 + A1–A3)

| Task | Blocker | Description |
| --- | --- | --- |
| **T-r10-1** | R10-1 [B1] | Audit rejects `[Environment]::Exit(0)` / `[System.Environment]::Exit(0)`: negative fixtures in `WinHarnessRunnerSafety.Tests.ps1` assert `Test-CiHarnessScriptHasNoSwallowingCatch` returns `$false`. Kill GM14_audit_accepts_envexit_zero RED_ASSERT. |
| **T-r10-2** | R10-2 [B2] | Caller `trap { exit 0 }` cannot mask Invoke: child-pwsh behavioural test via `Start-CiHarnessTestPwshProcess` asserts process exit code non-zero. Keep AST test at RunnerSafety :94–115. Kill GM16_invoke_catch_removed_plain_call RED_ASSERT. |
| **T-r10-3** | R10-3 [B3] | Real temp-git repo where merge base exists but `git diff --name-only` fails: assert exact message `CI_FINAL_NEWLINE git diff failed rc=<rc>` (`Should -Throw -ExpectedMessage`, no wildcards). Keep :106–111 unchanged. Kill GM03_newline_gitdiff_fail_returns_true RED_ASSERT. |
| **T-r10-4** | R10-4 [A1] | CI entry `Assert-WinHarnessPesterSuite.ps1` process exits non-zero when tests fail even if Invoke's failure exit is `exit 0` / `[Environment]::Exit(0)`: child-pwsh Invoke + independent Pester result artifact check. Behavioural proof on a TestDrive copy. Kill GM11/GM12 MASKED→RED_ASSERT (ports if needed). |
| **T-r10-5** | R10-5 [A2] | Option A leaves no code path: (1) anchor-absent scan of product `scripts/ci`/`scripts/windows` `*.ps1` for removed self-audit anchors; kill GR10_A2 / GR10_A2b. (2) Rename G10 test to match body; add exactly one r8 alias pair; r6 table unchanged (4 pairs); ledger synthetic tests; update `test-name-mapping.md` (5 aliases). |
| **T-r10-6** | R10-6 [A3] | Two NEW AUDIT10 mutants (not G18/G21/GM*): each disables one check inside `Test-CiHarnessScriptHasNoSwallowingCatch`; RED_ASSERT on a Pester audit assert; record in `mutants.md`. |
| **T-r10-7** | R10-7 | Regressions + evidence: full package ALL + EQUIV RED_ASSERT/accepted; 0 SURVIVED/MASKED/HANG in MUST/REG/GAP/EXTRA/GAP9/PORT/GATE10/AUDIT10; ledger regen; suite AC-1; rev/replay/evidence-tree; docs-only final commit. |

**Harness Pester after R10**: pin **N=182** = discovered `TotalCount` on the final tree (literal at all eight pin sites). T-r10-1..7 implemented; evidence on docs-only HEAD.
