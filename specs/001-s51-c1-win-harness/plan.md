# Implementation Plan: S51-C1 Windows integration harness

**Branch**: `cursor/s51-c1-win-harness-9ec0` → staging `cursor/s51-c1-win-harness-staging` | **Date**: 2026-12-03 | **Spec**: [spec.md](./spec.md)

**Input**: Approved clarifications (بن, technical, 2026-12-03 16:05) in spec § Clarifications.

## Summary

Make `windows-2022` kiosk integration CI logs **trustworthy** through **additive harness-only** changes: resolve `pwsh.exe` on Windows; route all integration DB traffic to **55432** with unique `gameclub_test_<id>` databases (5432 install/health only); assert deadman deadline exceeds summed phase caps with **distinct** failure strings for deadman, `WATCHDOG TIMEOUT`, and `GlobalDeadline`; echo firewall (and other) test failures to the job console; enforce **per–dotnet-test-phase** inventory (discovered vs executed via trx/console); document behaviour in `docs/ci/windows-kiosk-integration.md`. No product or assert changes.

## Technical Context

| Item | Value |
| --- | --- |
| **Stack** | .NET 10 + net48 integration tests; PowerShell 7 (`pwsh`) on Windows runners; Chocolatey PostgreSQL 16 |
| **Harness scripts** | `scripts/windows/ci-integration.ps1`, `ci-integration-deadman.ps1`, `ci-integration-wpf-stability.ps1`, `scripts/ci/ps-entry-smoke.ps1` |
| **Workflow** | `.github/workflows/ci.yml` → `windows-kiosk-integration` |
| **Harness tests (additive)** | Pester/ps1 under `scripts/` or `tests/GameClub.Kiosk.Windows.IntegrationTests` helpers; Linux smoke where possible |
| **Target platform** | GitHub `windows-2022` (primary proof); Linux compiles net48, cannot run integration |
| **Constraints** | No `src/**`; no assert edits; no timeout-as-sync; one squashed handoff commit after GO; Rule 2a red-green per task |

## Constitution Check

| Gate | Status |
| --- | --- |
| Spec Kit constitution (`.specify/memory/constitution.md`) | Placeholder only — apply KERNEL-SK + brief hard rules |
| Product logic in controllers (Rule 2b) | N/A — no product code |
| TDD red-first (Rule 2a) | Required per harness task in `tasks.md` (next phase) |
| AGENTS.md build/test commands | `scripts/agent/build.sh`, `scripts/agent/test.sh all` before handoff |
| Docs with behaviour change | `docs/ci/windows-kiosk-integration.md` + link from README or AGENTS |

**Pass** — no constitution violations; complexity justified by C1/T21/C3/02772f0 history.

## Clarifications → design decisions

| # | Decision | Plan implication |
| --- | --- | --- |
| **1 B** | 55432 + unique DBs for all integration test traffic | Change workflow env, `ci-integration*.ps1` defaults, OOP server child env; add `Assert-Postgres55432Listening` (or shared helper); **never** fall back to 5432 for tests; mint/drop `gameclub_test_<id>` |
| **2 A+** | Wall deadman; distinct strings; deadman deadline > sum of phase caps at start | Extract/compute phase budget table; `Assert-DeadmanScheduleValid` at script entry; rename/log `CI_WALL_DEADMAN` vs `CI_WATCHDOG_TIMEOUT` vs `CI_GLOBAL_DEADLINE`; adjust deadman deadline arithmetic (fixes T21) — **no idle detection** |
| **3 C** | Every dotnet test phase: inventory + fail on 0/early stop; builds log only | Generalize `Assert-FirewallPhaseTestsExecuted` → shared `Assert-PhaseTestInventory`; wire each `Invoke-DotNetWithWatchdog` phase; builds keep exit-code failure only + `PHASE_INVENTORY` log without test counts |
| **4 B** | Durable doc under `docs/ci/` | Create `docs/ci/windows-kiosk-integration.md`; link from README or AGENTS; feature dir links to doc |

## Project Structure (this feature)

```text
specs/001-s51-c1-win-harness/
├── spec.md
├── clarify-questions.md
├── plan.md              # this file
└── tasks.md             # P5 — not created yet

.github/workflows/ci.yml                    # env 55432, health 5432, optional second port setup
scripts/windows/ci-integration.ps1          # pwsh, DB, inventory, caps, console fail echo
scripts/windows/ci-integration-deadman.ps1  # distinct deadman marker string
scripts/windows/ci-integration-wpf-stability.ps1
scripts/windows/CiHarness*.ps1              # NEW shared helpers (pwsh, postgres, inventory) if needed
scripts/ci/ps-entry-smoke.ps1               # extend smokes for new invariants
tests/GameClub.Kiosk.Windows.IntegrationTests/  # harness helpers only (e.g. DB name minting hook)
docs/ci/windows-kiosk-integration.md        # NEW runbook
```

## Workstreams (implementation order)

Workstreams map to spec R1–R6. Each becomes one or more tasks in P5 with **red-then-green** evidence.

### WS1 — Postgres 55432 and unique databases (R4, R5, clarify 1)

1. **Workflow**: After Chocolatey install on 5432, configure **55432** listener (document exact steps: `postgresql.conf` / `pg_hba` / `ALTER SYSTEM` or installer params — research on runner once; fail loud if not listening).
2. **Health vs test**: Step uses 5432 only for `pg_isready`/install verification; set job `GAMECLUB_TEST_DATABASE` to `Host=localhost;Port=55432;Database=gameclub_test_<run_id>;Username=gameclub;Password=gameclub` (create role/db as needed).
3. **Scripts**: Remove 5432 fallbacks in `ci-integration.ps1`, `ci-integration-wpf-stability.ps1`, `ci-orphan-check.ps1` where used for **test** traffic (orphan check must read env, not hard-code 5432).
4. **Harness helper (additive)**: Ensure unique DB creation + teardown (reuse `GameClub.Server.Tests` patterns via harness test / env only — no `GameClubWebApplicationFactory` edits).
5. **OOP live server**: Ensure `OutOfProcessLiveServer` / `Start-CiGameClubTestHost` always pass minted `GAMECLUB_TEST_DATABASE` into child process (no 5432).

**Verify**: AC-4, AC-5; deliberate wrong-port dry-run fails with explicit message.

### WS2 — pwsh resolution (R1)

1. Add `Resolve-CiPwshExecutable` in shared harness module: split `PATH` on `;`, find `pwsh.exe`, honor `CI_PWSH_PATH`.
2. Use for deadman `Start-Process` and any harness-spawned pwsh.
3. Pester test on Linux: mock PATH string with `;` (unit test file parsing logic).

**Verify**: AC-1, AC-M revert test.

### WS3 — Timeout labels and deadman schedule (R2, clarify 2)

1. At `ci-integration.ps1` entry (per mode: main vs `-PcInternetFirewallOnly`), compute **sum of configured phase caps** + teardown reserve; set deadman `DeadlineUtcIso` = now + margin **strictly greater** than that sum.
2. `Assert-DeadmanScheduleValid` throws `CI_DEADMAN_SCHEDULE_INVALID` with requested deadline, summed caps, and mode — **before** arming supervisor.
3. Standardize strings:
   - `CI_WALL_DEADMAN fired … lastPhase=…` (supervisor / marker)
   - `CI_WATCHDOG_TIMEOUT phase=…` (existing `Write-TimeoutLine` path)
   - `CI_GLOBAL_DEADLINE exhausted phase=…` (when `Get-EffectiveTimeoutMs` clamps to 0 / global budget)
4. On phase non-zero exit, extend `Assert-TestPhaseExit` or wrapper to print vstest **Failed** lines to console (R3 / firewall all phases).

**Verify**: AC-2; ps-entry-smoke or unit parsing of schedule; regression note for T21 (firewall phase not killed by deadman before phase cap).

### WS4 — Phase inventory (R6, clarify 3)

1. Central `Write-PhaseInventorySummary` consuming: phase name, discovered list (from `Write-VstestPhaseList`), trx path, console log path.
2. Emit: `PHASE_INVENTORY phase=… discovered=… executed=… passed=… failed=… skipped=…`.
3. `Assert-PhaseTestInventory`: fail if `executed=0` or `executed < discovered`.
4. Apply to every dotnet test phase in `ci-integration.ps1` (server, live-checkpoint, guard/wpf, oracle, firewall, core fw, etc.).
5. Build phases: log `PHASE_INVENTORY phase=dotnet-build-N type=build` without test reconciliation.

**Verify**: AC-6; AC-M with deliberate truncated filter dry-run.

### WS5 — Console failure text (R3)

1. On failed test exit: scan console log (and trx if present) for failed tests; `Write-Host` each with prefix `FW_TEST_FAIL` or neutral `CI_TEST_FAIL` (doc standardizes).
2. Reuse `Get-VstestConsoleResultCounts` / `Select-Xml` patterns; firewall phase keeps existing partial trx builder.

**Verify**: AC-3 on Windows CI (or harness dry-run with injected failing test in ps1 smoke).

### WS6 — Documentation (clarify 4)

1. Create `docs/ci/windows-kiosk-integration.md`: port 55432 rule, markers (`PHASE_INVENTORY`, timeout strings, `CI_TEST_FAIL`), deadman schedule invariant, artifact paths.
2. Link from `README.md` or `AGENTS.md` (one line in existing CI section).
3. Add link in `specs/001-s51-c1-win-harness/spec.md` or `plan.md` only if needed (feature dir stays Spec Kit).

## Testing & verification strategy

| Layer | What |
| --- | --- |
| **Linux agent** | Build net48 + net10 `-warnaserror`; `test.sh all` net10 gates (692/59/222/228/105); Pester/ps1 for PATH parsing, schedule math, inventory parser |
| **Workflow YAML** | actionlint / parse check if available; review env blocks only |
| **Windows CI** | Full integration job log checks for AC-1..AC-6 after GO push |
| **Rule 2a** | `red-green-log.md` at handoff — one entry per task |

## Risks & mitigations

| Risk | Mitigation |
| --- | --- |
| Windows Postgres second port misconfiguration | Dedicated workflow step; fail in harness before tests; document in `docs/ci/` |
| Trx missing but console has results | Clarify 3 allows console reconciliation; keep `FW_PARTIAL_TRX` path |
| Deadman schedule underestimates dynamic caps | Conservative margin; log composed table at start |
| Changing env breaks firewall-only job | Same 55432 env for both steps |

## Out of scope (reconfirmed)

Product Guard/firewall behaviour, assert changes, `runs-on`, idle deadman, Server.Tests factory isolation PR (S51-01).

## Complexity Tracking

No constitution violations. Helper module split is justified by three scripts + smoke tests sharing pwsh/DB/inventory.

## Next phase

**P5** `/speckit.tasks`: break workstreams into task IDs with red-green checks and file ownership; run `/speckit.analyze`; **STOP** until `APPROVED: implement specs/001-s51-c1-win-harness`.