# Feature Specification: S51-C1 Windows integration harness

**Feature Branch**: `001-s51-c1-win-harness` (implementation staging: `cursor/s51-c1-win-harness-staging`)

**Created**: 2026-12-03

**Status**: Draft (plan OK @ b348e23; tasks + analyze → `APPROVED: implement specs/001-s51-c1-win-harness`)

**Input**: KERNEL-SK task S51-C1 — make Windows CI integration jobs give a trustworthy signal via additive harness changes only.

**Product spec**: None. This topic is CI harness only. It must not restate billing, kiosk, or Guard product rules from `docs/specs/`. Forbidden product areas remain governed by existing specs (e.g. S51-K1 Guard behaviour is out of scope).

**Base commit**: `8c188639a340530af7aeb06aa47bce0a35dc2eed` (`origin/main`)

**Read-only reference**: `cursor/pr51-r5-staging` @ `17a6aa0d09d33989e6af66a6eb4e6ee7409a9ca2` (ideas only; no cherry-picks).

---

## Problem statement

Windows kiosk integration jobs on `windows-2022` have produced unreliable signals: unrelated product work was pulled into PR51 because the harness did not show which tests ran, whether a phase stopped early, or whether failure was a watchdog/deadman versus a test assert. Postgres port collision, shared `gameclub_test_ci` on port 5432, and firewall failure text not reaching the job console have compounded diagnosis cost (defects C1, C3, T21, T27 history).

Operators and coordinators need CI logs that **definitively** state: pwsh resolution, per-phase test inventory (discovered vs executed vs pass/fail/skip), which timeout fired (`CI_WALL_DEADMAN` vs `CI_WATCHDOG_TIMEOUT` vs `CI_GLOBAL_DEADLINE` vs GitHub step timeout), firewall test failure lines on the console, Postgres availability without port collision, and out-of-process live server DB isolation matching Server.Tests patterns.

---

## Scope

### In scope

| ID | Goal |
| --- | --- |
| R1 | Resolve `pwsh.exe` on Windows (`PATH` split on `;`); clear failure if missing |
| R2 | Wall-clock deadman, per-phase watchdog, and global deadline are **distinct**; each prints a labelled failure string and last active phase/test; per-job schedule obeys clarify (a) |
| R3 | Firewall test failure text visible on the GitHub job console (not only trx/files) |
| R4 | Windows jobs avoid Postgres port collision; detect/bind/check; fail loudly on collision |
| R5 | OOP live server uses unique `gameclub_test_*` from `GAMECLUB_TEST_DATABASE` (55432 + `gameclub` credentials pattern where applicable); drop DB; no implicit 5432 fallback for OOP paths |
| R6 | Inventory per Windows integration **phase**: list counts run/passed/failed/skipped; fail if phase ran 0 tests or executed &lt; discovered |

Allowed paths (implementation): `.github/workflows/ci.yml` (except `runs-on`), `scripts/windows/ci-integration*.ps1`, `scripts/windows/ci-shell.ps1`, `scripts/ci/*` harness smokes, `tests/GameClub.Kiosk.Windows.IntegrationTests/**` harness helpers only (no assert changes), new Pester/ps1 unit tests, `specs/001-s51-c1-win-harness/**`, `docs/ci/windows-kiosk-integration.md`.

### Out of scope

- Any `src/**` product code
- Changing existing test bodies, filters that hide tests, or asserts (بن)
- Timeout widening used as synchronization
- Guard/firewall **behaviour** (S51-K1)
- `tests/GameClub.Server.Tests/GameClubWebApplicationFactory.cs` (S51-01)
- `runs-on` changes
- Opening/editing PR51 branches

---

## Current state (orientation on `main` @ base)

### Harness entrypoints

- `scripts/windows/ci-integration.ps1` — main + `-PcInternetFirewallOnly` integration driver
- `scripts/windows/ci-integration-deadman.ps1` — supervisor started via `Start-Process -FilePath "pwsh"` with **fixed 18-minute UTC deadline** (`ci-integration.ps1` ~L800–820), independent of per-phase `Invoke-DotNetWithWatchdog` caps and `GlobalDeadline` (19 min main / 2 h firewall-only)
- `scripts/windows/ci-integration-wpf-stability.ps1` — separate step; defaults `GAMECLUB_TEST_DATABASE` to **port 5432** / `gameclub_test_ci` when unset
- `.github/workflows/ci.yml` `windows-kiosk-integration` — env sets `GAMECLUB_TEST_DATABASE` on **port 5432**; PostgreSQL installed on default port via Chocolatey

### Partial inventory today

- `Write-VstestPhaseList` logs discovered test names per phase
- `Assert-FirewallPhaseTestsExecuted` compares trx rows to discovered count (firewall phase only)
- `FW_EXECUTED` / console parse helpers exist for firewall
- Live checkpoint inventory throws if count ≠ 4 (`ci-integration.ps1` ~L1017+)
- **Gap**: no unified end-of-job summary for all phases with pass/fail/skip; main integration phases beyond firewall lack trx-vs-discovered enforcement; T21 suggests 18m deadman can abort firewall while step cap still has budget

### Failure surfacing

- `Assert-TestPhaseExit` throws generic `"$PhaseName failed with exit code $Exit"` — does not echo vstest `Failed` lines to console (R3 / C3)
- No `FW_TEST_FAIL` marker grepped on `main` (C3 fix may be partial via `FW_PARTIAL_TRX` / console log paths)

### Postgres / DB

- CI workflow and `ci-integration.ps1` default connection strings use **localhost:5432** and shared DB name `gameclub_test_ci`
- `LiveDatabaseResetHarnessTests` delegates to `GameClub.Server.Tests.LiveDatabaseReset` using env `GAMECLUB_TEST_DATABASE`
- `OutOfProcessLiveServer` copies `GAMECLUB_TEST_DATABASE` into child process env (`OutOfProcessLiveServer.cs` ~L226–251) but inherits whatever CI sets (today 5432 shared DB)
- Task policy: harness test DBs should use `Host=localhost;Port=55432;Database=gameclub_test_<unique>;Username=gameclub;Password=gameclub` and drop created DBs

### pwsh (R1 / T14)

- `GetPwshExecutable` lived in `InternetFirewallDriftRepairTests.cs` on PR51 ref; **not present on `main`** (test file removed). Remaining risk: `ci-integration.ps1` L816 hardcodes `pwsh` without `pwsh.exe` / `;`-PATH resolution helper (contrast `Get-CiPwshExe` in `scripts/ci/ps-entry-smoke.ps1` L14–31, Linux-oriented)
- **R1 still applies** to Windows harness scripts and any new harness helpers that spawn pwsh

### Known defect hints (from task brief)

| Hint | Status on base | Notes |
| --- | --- | --- |
| T14 pwsh PATH | Likely N/A on main | Drift-repair test removed; verify any remaining pwsh-spawn helpers |
| T17 Port 55432 in test | Fixed (per brief) | Confirm no hard-coded 55432 in forbidden test bodies |
| T21 DEADMAN vs firewall | Addressed by R2 | Fixed wall schedule: distinct deadman/global/step + strict sum+3m; removes 18m fixed deadman (T21) |
| T27 shared test DB on 5432 | Addressed by R4/R5 | Workflow + `ci-integration.ps1`, `ci-integration-wpf-stability.ps1`, and shell use 55432 + unique `gameclub_test_*`; 5432 service-only per clarify B |
| C1 firewall step red | Open (product + harness) | Harness must not mask; inventory required |
| C3 FW_TEST_FAIL console | Partial | Additive console echo required per R3 |
| Postgres collision 02772f0 | Open risk | 5432 + shared DB on Windows runner |

### P1 gate counts (Linux regression gates)

Verified on implement VM (`dotnet test … -f net10.0 --list-tests`):

| Suite | Expected test count |
| --- | ---: |
| GameClub.Server.Tests | 692 |
| PackageRemoval (`FullyQualifiedName~PackageRemoval` on Server.Tests) | 59 |
| GameClub.Billing.Tests | 222 |
| GameClub.Kiosk.Core.Tests | 228 |
| GameClub.Shell.Tests | 105 |

---

## User scenarios & testing

### User Story 1 — Coordinator reads a failed Windows job (Priority: P1)

**Why**: Unblocks triage without opening artifacts first.

**Independent test**: Run harness unit/smoke tests plus inspect CI log lines for inventory and timeout labels.

**Acceptance scenarios**:

1. **Given** a firewall integration test fails, **When** the `pc internet firewall integration` step completes, **Then** the job log contains the failing test name and message (not only trx on disk).
2. **Given** a phase is discovered with N tests, **When** fewer than N execute, **Then** the job fails with an inventory error naming phase, discovered, executed, and last vstest activity.

---

### User Story 2 — Agent implements harness-only fix (Priority: P1)

**Why**: Additive changes must not alter product asserts.

**Independent test**: Pester/ps1 tests for pwsh resolution, port check, schedule invariant; red-green per Rule 2a.

**Acceptance scenarios**:

1. **Given** `pwsh.exe` is on PATH, **When** the harness resolves the executable, **Then** resolution uses `;` splitting and prefers `pwsh.exe`.
2. **Given** misconfigured phase caps at harness start, **When** `deadman_s ≤ sum_cap_s + 180`, **Then** the script fails before arming the supervisor with `CI_DEADMAN_SCHEDULE_INVALID`.

---

### User Story 3 — OOP live server DB isolation (Priority: P2)

**Why**: Prevents cross-job DB bleed and 5432 collisions.

**Acceptance scenarios**:

1. **Given** Windows integration starts OOP `GameClub.Server.TestHost`, **When** env is built, **Then** `GAMECLUB_TEST_DATABASE` uses unique `gameclub_test_*` and documented port policy; DB dropped on teardown.
2. **Given** port 5432 already serves Postgres for CI install, **When** harness selects test port, **Then** either dedicated 55432 listener or explicit preflight proves no collision.

---

## Functional requirements

- **FR-R1 (pwsh)**: Windows harness MUST resolve PowerShell 7 via `PATH` split on `;`, matching `pwsh.exe` (and explicit `CI_PWSH_PATH` when set). Missing pwsh MUST fail fast with a single clear error before test phases.
- **FR-R2 (timeouts)**: Per **job** (sequential steps), harness MUST assert **strictly** `sum(phase caps) + 3 min < deadman` (implemented as `deadman_s = ceil((sum_cap_s + 180) / 60) × 60`). Then **exactly** `global_s = deadman_s + 60` and `step_s = global_s + 60`; workflow step `timeout-minutes = ceil(step_s / 60)`. Job `timeout-minutes ≥ Σ(step timeouts) + setup + 2 min`. Failure strings MUST be distinct: `CI_WALL_DEADMAN`, `CI_WATCHDOG_TIMEOUT`, `CI_GLOBAL_DEADLINE`. Caps use sample-size rules in § Clarifications (16:42). **No idle/no-output detection** in this PR.
- **FR-R3 (firewall console)**: On non-zero firewall phase exit, harness MUST print failed test identities and failure text to **stdout** of the job step (reusing console log / trx parse where needed).
- **FR-R4 (Postgres port)**: Before integration tests rely on Postgres, harness or workflow MUST verify the chosen port is free or is the intended instance; collision MUST throw with port and process hint.
- **FR-R5 (OOP DB)**: OOP live server and harness reset paths MUST use `GAMECLUB_TEST_DATABASE` with unique database name; MUST NOT silently default OOP server to shared `gameclub_test_ci` on 5432 when policy requires isolation; MUST drop harness-created databases.
- **FR-R6 (inventory)**: After each major phase (see table below), harness MUST emit `PHASE_INVENTORY name=… discovered=… executed=… passed=… failed=… skipped=…` and MUST fail if `executed=0` or `executed < discovered`.

### Phase inventory table (minimum)

| Phase key | Source in `ci-integration.ps1` (approx.) |
| --- | --- |
| `builds` | dotnet-build-* sequence |
| `dotnet-test-net10-server` | server tests |
| `live-checkpoint-inventory` | net10 + net48 LiveCheckpointServer |
| `dotnet-test-net48-live-checkpoint` | live checkpoint run |
| `dotnet-test-pc-internet-firewall-core` | core firewall unit |
| `dotnet-test-pc-internet-firewall` | net48 PcInternetFirewall |
| `dotnet-test-net48-guard-wpf-*` | guard/wpf phases |
| `dotnet-test-pc-special-band-oracle` | oracle |
| `dotnet-test-windows-shell` | `scripts/windows/ci-shell.ps1` (Category=WindowsShell) |

Extending the table is allowed if it matches existing phase labels; MUST NOT remove phases from coverage.

---

## Acceptance criteria (harness)

| AC | Requirement | Check |
| --- | --- | --- |
| AC-1 | R1 | CI log or ps1 unit: missing pwsh fails clearly; with pwsh, resolution logged once |
| AC-2 | R2 | Unit or dry-run: fail when `deadman_s ≤ sum_cap_s + 180`; pass requires `deadman_s = ceil-minute(sum_cap_s + 180)`, `global_s = deadman_s + 60`, `step_s = global_s + 60`, and job budget ≥ step minutes + setup + 2; distinct timeout labels in live logs |
| AC-3 | R3 | Deliberate failing firewall test (harness dry-run): failure text in GitHub console |
| AC-4 | R4 | Port collision simulation or unit: loud failure |
| AC-5 | R5 | Log shows unique `gameclub_test_*` for OOP server; reset drops DB |
| AC-6 | R6 | Full integration log lists every phase inventory line; short phase fails job |
| AC-M | All | Each item has a revert test (Pester/ps1 or documented dry-run) that fails when behaviour removed |

---

## Success criteria

- **SC-001**: A single Windows integration failure log identifies phase, test count delta, and timeout kind without downloading artifacts.
- **SC-002**: No new product assert changes; all green jobs on `main` remain green except intentional harness failure tests.
- **SC-003**: OOP live server never uses undocumented 5432 fallback for harness-created DBs.

---

## Constraints (implementation)

- Additive only; no assert edits; no `[Flaky]`, retries, or `continue-on-error`.
- Rule 2a: red-then-green evidence per task in `red-green-log.md` at handoff.
- Rule 1: any remaining red integration test classified PRODUCT unless Rule 1 proof for TEST defect.
- Docs: harness behaviour changes documented in same commit (harness doc in feature dir or `docs/` if coordinator directs).

---

## Clarifications

(بن, technical, 2026-12-03 16:05)

1) B. All integration test traffic uses 55432 with unique gameclub_test_<id> names, matching the Linux rule. 5432 is install and health-check only. Fail loud if 55432 isn't listening, with no fallback to 5432.
2) A, plus one invariant: the wall-clock deadman deadline must always be later than the sum of the phase caps. The harness asserts that at start and fails loud otherwise (fixes T21). Deadman, WATCHDOG TIMEOUT and GlobalDeadline each get a distinct labelled failure string. No idle detection in this PR (it can go to follow-ups).
3) C. Every dotnet test phase enforces discovered vs executed with trx/console reconciliation, failing on 0 or early stop. Build phases only log inventory and still fail on build errors.
4) B. A durable docs/ci/windows-kiosk-integration.md (log markers, failure strings, port rule), linked from README or AGENTS. The feature dir keeps only the Spec Kit artifacts and a link to that page.

(بن, technical, 2026-12-03 16:25)

(a) B, with A as a measured fallback. Phases run in sequence, so the invariant is per job: sum(phase caps) + 2 min < deadman < GlobalDeadline < step timeout-minutes, each step at least 1 min apart. Rebalance caps from measured data: take each phase's longest duration over the last 10 green runs of that job from GitHub Actions logs, set cap = max(longest x 1.5, longest + 2 min), and record the measurements in plan.md. If the rebalanced sum still doesn't fit under 18 minutes, raise the deadman to sum + 2, then GlobalDeadline +1 and step timeout +2, and record why. Never lower a cap below the measured longest x 1.5. The harness asserts the invariant at start and fails loud. C is rejected because it brings back the T21 bug: a later phase can still be killed by the deadman before its own cap.
(b) Include it. The windows-2022 shell job (ci-shell.ps1) moves to 55432 with unique gameclub_test_<id> names, fails loud with no 5432 fallback, and stays additive (no assert changes). Its cap invariant follows (a).

(بن, technical, 16:42)

S51-C1 shell sample ruling: (2). For any job or phase with fewer than 5 green runs, cap = max(longest x 2, longest + 5 min). With 5 or more, the 16:25 formula stays. Record n and the run ids in plan.md, plus a follow-up to re-measure once 5 or more greens exist. Kiosk n=9 and firewall n=3 are accepted as they are, with firewall falling under the small-sample rule. The invariant stays strict: deadman >= sum + 2 min is wrong, it must be strictly greater (use sum + 3).

(بن, technical, 2026-12-03)

ANY job OR PHASE with fewer than 5 green runs gets cap = max(longest × 2, longest + 300 s). Every phase inside the kiosk main step with n < 5 (e.g. the n = 3 phases) uses the small-sample formula, even though the job has n = 9. “Kiosk n = 9 accepted” only means the job’s samples are accepted as they are. Phases with n ≥ 5 keep max(ceil(1.5 × longest), longest + 120 s).

---

## Follow-ups (not in this PR)

- **Idle / no-output deadman** (heartbeat or phase-log stall): deferred per clarify Q2; would be a separate harness topic after wall-clock schedule fix (T21).
- **Re-measure caps**: when `windows-2022 shell` reaches **n ≥ 5** green runs and `ci-shell.ps1` emits START/END per phase, recompute caps (shell sub-phases currently n=1 placeholders). When kiosk **main-step** phases currently at **n = 3** reach **n ≥ 5** greens, recompute those phase caps with the large-sample formula. Revisit **firewall-only** host/`script-entry` when n ≥ 5 if still on small-sample rule.

---

## Assumptions (spec author)

1. Windows CI installs Postgres via Chocolatey on **5432** for the **service** only (health check). **All harness integration test traffic** MUST use **55432** and unique `gameclub_test_<id>` per clarify B; no fallback to 5432 for tests.
2. `GetPwshExecutable` test defect T14 is **absorbed** by removal of `InternetFirewallDriftRepairTests.cs` on main; R1 targets harness scripts, not deleted tests.
3. Firewall phase minimum discovered count (40) remains as on main unless clarify changes it.
4. Implementation will add Pester or ps1 tests runnable on Linux where possible; full proof remains Windows CI.
5. Spec Kit integration in `.specify/integration.json` is `none`; workflow proceeds via KERNEL-SK manual gates (not a blocker).
