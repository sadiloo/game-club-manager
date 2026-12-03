# Implementation Plan: S51-C1 Windows integration harness

**Branch**: `cursor/s51-c1-win-harness-9ec0` → staging `cursor/s51-c1-win-harness-staging` | **Date**: 2026-12-03 | **Spec**: [spec.md](./spec.md)

**Input**: Clarifications (بن, technical, 2026-12-03 16:05) and plan review (بن, technical, 2026-12-03 16:25) in spec § Clarifications.

## Summary

Make `windows-2022` kiosk and shell CI logs **trustworthy** through **additive harness-only** changes: resolve `pwsh.exe` on Windows; route **all** integration DB traffic (kiosk + shell + wpf-stability) to **55432** with unique `gameclub_test_<id>` (5432 install/health only); enforce per-job timeout schedule **sum(caps)+2m < deadman < GlobalDeadline < step timeout** from measured green runs; distinct failure strings; per–dotnet-test-phase inventory; console failure text; document in [docs/ci/windows-kiosk-integration.md](../../docs/ci/windows-kiosk-integration.md) (linked from README or AGENTS).

## Technical Context

| Item | Value |
| --- | --- |
| **Stack** | .NET 10 + net48; PowerShell 7; PostgreSQL 16 (5432) + test listener 55432 |
| **Harness scripts** | `ci-integration.ps1`, `ci-integration-deadman.ps1`, `ci-integration-wpf-stability.ps1`, **`ci-shell.ps1`**, `ps-entry-smoke.ps1` |
| **Workflow jobs** | `windows-2022 kiosk integration` (two integration steps), **`windows-2022 shell`** |
| **Constraints** | No `src/**`; no assert edits; no idle deadman; Rule 2a red-green |

## Constitution Check

**Pass** — harness-only; apply KERNEL-SK + brief hard rules.

## Clarifications → design decisions

| # | Decision | Plan implication |
| --- | --- | --- |
| **1 B + (b)** | 55432 for kiosk, shell, stability | Workflow + all four scripts; `ci-shell.ps1` loses 5432 fallback |
| **(a)** | Per-job cap table from GH Actions; raise deadman/global/step when sum > legacy 18m | See **Measured phase caps** below; workflow step `timeout-minutes` increases |
| **3 C** | Inventory on all dotnet test phases; builds log only | Includes `dotnet-test-windows-shell` after harness labels phases |
| **4 B** | `docs/ci/windows-kiosk-integration.md` | Runbook + link |

## Measured phase caps (GitHub Actions, `main`, 2026-12-03)

**Method**: Download artifact `kiosk-windows-integration` → `kiosk-windows-logs/ci-phase.log`; pair `START`/`END` lines (UTC). Cap formula: `max(longest_s × 1.5, longest_s + 120)`. Job/step wall times corroborated via `gh api …/actions/runs/{id}/jobs`.

**Sample coverage**

| Job / step | Green runs requested | Green runs used | Source |
| --- | ---: | ---: | --- |
| `windows kiosk integration` | 10 | **9** | ci-phase.log per run; run ids below |
| `pc internet firewall integration` | 10 | **3** (artifact phases) + 9 step durations | ci-phase.log `START mode=pc-internet-firewall-only` section |
| `windows shell integration` | 10 | **1** | Only run `46634524717` has green `windows-2022 shell` on `main`; step wall time until harness emits phase logs |

**Main integration step** — longest seconds and proposed cap (selected phases; full watchdog set in implementation):

| Phase | Run ids (sample) | Longest (s) | New cap (s) |
| --- | --- | ---: | ---: |
| `dotnet-build-1` … `dotnet-build-6` | 46634524717–43610135397 | 107 (b1) | 227 + 123×5 (per-build caps) |
| `dotnet-test-net10-server` | 46634524717–43610135397 | 195 | 315 |
| `dotnet-test-net48-live-checkpoint` | 46634524717, 45346177783, 45277374945 | 86 | 206 |
| `dotnet-test-net48-wpf-night` | same | 18 | 138 |
| `dotnet-test-net48-host-timer-fail` | same | 73 | 193 |
| `dotnet-test-net48-guard-wpf-host-timers` | same | 10 | 130 |
| `dotnet-test-net48-guard-wpf-wpf-server` | same | 56 | 176 |
| `dotnet-test-pc-special-band-oracle` | same | 2 | 122 |
| `day-post-net10` / `day-post-night-wpf` (host wait) | 46634524717 | 29 each | 130 each |

**Per-job schedule (rebalanced — clarify a)**

| GitHub job | Workflow step | Sum caps (s) | Deadman (s) | GlobalDeadline (s) | Proposed step timeout (min) | Prior step timeout (min) | Why raised |
| --- | --- | ---: | ---: | ---: | ---: | ---: | --- |
| windows-2022 kiosk integration | windows kiosk integration | 2385 | 2505 | 2565 | **44** | 25 | Measured sum ≈39.8m >> legacy 18m deadman / 19m global (T21) |
| windows-2022 kiosk integration | pc internet firewall integration | 1610 | 1730 | 1790 | **31** | 22 | `dotnet-test-pc-internet-firewall` longest 905s in runs 46634524717, 45346177783, 45277374945 |
| windows-2022 shell | windows shell integration | 2388 | 2508 | 2568 | **44** | 45 (job) | Single-step wall 1592s on 46634524717; split phases in impl; job timeout may need +2 min vs 45 |

Invariant each row: `sum + 120s < deadman < global + 60s < step + 60s` (≥1 min between layers).

**Firewall-only step phase detail** (artifact-backed)

| Phase | Run ids | Longest (s) | New cap (s) |
| --- | --- | ---: | ---: |
| `firewall-only-server-start` | 46634524717, 45346177783, 45277374945 | 7 | 130 |
| `dotnet-test-pc-internet-firewall-core` | same | 2 | 122 |
| `dotnet-test-pc-internet-firewall` | same | 905 | 1358 |

**Shell** (until phased logging lands): cap from step wall time run **46634524717** = 1592s → **2388s**; implementation adds explicit `dotnet build` / `dotnet test` phase caps + inventory labels.

## Project Structure (this feature)

```text
scripts/windows/ci-shell.ps1            # 55432, schedule assert, inventory
scripts/windows/ci-integration*.ps1
docs/ci/windows-kiosk-integration.md
```

## Workstreams

### WS1 — Postgres 55432 + unique DBs (R4, R5, clarify 1 + b)

- Kiosk workflow, `ci-integration.ps1`, `ci-integration-wpf-stability.ps1`, **`ci-shell.ps1`**, orphan check: **55432** + `gameclub_test_<id>`; 5432 health/install only; loud fail if 55432 not listening; **no 5432 test fallback**.
- OOP live server inherits minted env.

### WS2 — pwsh resolution (R1)

- `Resolve-CiPwshExecutable` (`;` PATH, `pwsh.exe`, `CI_PWSH_PATH`); use for deadman spawn.

### WS3 — Per-job timeout schedule (R2, clarify a) — **replaces idle / wall-only wording**

1. **Per job** (main integration step, firewall-only step, shell step): load phase caps from committed table (above) or generated companion in repo; never below measured `max(1.5×longest, longest+2m)`.
2. **`Assert-CiTimeoutScheduleValid`** at harness start for that job:
   - `sum(phaseCapsSeconds) + 120 < deadmanSeconds < globalDeadlineSeconds < stepTimeoutSeconds`
   - Adjacent gaps ≥ 60s; else `CI_DEADMAN_SCHEDULE_INVALID` (no supervisor armed).
3. Set **deadman** `DeadlineUtcIso` from `deadmanSeconds` (not fixed 18m); set **`GlobalDeadline`** from `globalDeadlineSeconds`; update workflow **`timeout-minutes`** on the step to `ceil(stepTimeoutSeconds/60)` per table (main 44, firewall 31, shell TBD).
4. **Distinct failure strings** (no idle detection):
   - `CI_WALL_DEADMAN fired … lastPhase=…` (`ci-integration-deadman.ps1`)
   - `CI_WATCHDOG_TIMEOUT phase=… after …s` (`Invoke-DotNetWithWatchdog`)
   - `CI_GLOBAL_DEADLINE exhausted phase=…` (`Get-EffectiveTimeoutMs` / global clamp)
5. **Reject clarify 2-C**: do not use idle-only supervisor; wall deadman remains backstop **after** sum(caps)+2m.

**Verify**: AC-2; T21 regression — firewall phase cap must fire before wall deadman on schedule-valid runs.

### WS4 — Phase inventory (R6, clarify 3 + b)

- Shared `Assert-PhaseTestInventory` on **every dotnet test phase** in `ci-integration.ps1` **and** `ci-shell.ps1` (`dotnet-test-windows-shell` or split builds/tests).
- Build phases: log-only inventory.

### WS5 — Console failure text (R3)

- `CI_TEST_FAIL` / `FW_TEST_FAIL` lines on phase failure (all dotnet test phases).

### WS6 — Documentation (clarify 4)

- `docs/ci/windows-kiosk-integration.md`: 55432 rule, schedule table reference, markers, shell job; link from README or AGENTS; feature dir links only.

## Out of scope (reconfirmed)

Product Guard behaviour, assert changes, **idle deadman** (follow-ups in spec), `runs-on` changes.

## Next phase

**P5** tasks + analyze → STOP until `APPROVED: implement specs/001-s51-c1-win-harness`.