# Implementation Plan: S51-C1 Windows integration harness

**Branch**: `cursor/s51-c1-win-harness-9ec0` → staging `cursor/s51-c1-win-harness-staging` | **Date**: 2026-12-03 | **Spec**: [spec.md](./spec.md)

## Summary

Trustworthy Windows CI harness (kiosk + shell): **55432** + unique DBs; **strict** per-step schedule; distinct timeout strings; full dotnet-test inventory; console failures; [docs/ci/windows-kiosk-integration.md](../../docs/ci/windows-kiosk-integration.md).

## Cap formulas (clarifications 16:05 + 16:42 + بن per-phase)

| Phase / job n (greens) | Cap (seconds) |
| --- | --- |
| **n < 5** (job or phase) | `max(longest × 2, longest + 300)` |
| **n ≥ 5** | `max(ceil(longest × 1.5), longest + 120)` |

Apply **per phase** in the kiosk main step (§ Clarifications, بن technical): job **n = 9** accepts sample coverage; each phase still uses its own n. Host / server waits: duration = adjacent `START` → next `START` in `ci-phase.log` when no `END`.

## Schedule invariant (strict)

Per harness **step**:

1. `sum_cap_s` = sum of phase caps in that step (listed below).
2. `deadman_s = ceil((sum_cap_s + 180) / 60) × 60`  *(strict: deadman > sum + 3 min)*.
3. `global_s = deadman_s + 60` *(equality)*.
4. `step_s = global_s + 60` *(equality)* → step **`timeout-minutes = step_s / 60`**.

**Job** `timeout-minutes ≥` sum of that job’s step `timeout-minutes` + `ceil(setup_s / 60)` + **2** min buffer.

## Sample sizes (honest)

| Job / step | n | Run ids used | Notes |
| --- | ---: | --- | --- |
| Kiosk job (greens) | **9** | All 9 kiosk greens on `main` | Job samples accepted as-is; caps use **per-phase** n below. |
| Kiosk **main** phases | **9 or 3** | Same 9 runs | Phases present only in last 3 runs → **n = 3** → small-sample caps. |
| Kiosk **firewall-only** step | **3** | 46634524717, 45346177783, 45277374945 | Entire step n = 3. |
| Shell in-script phases | **1** | 46634524717 | Only green shell job on `main`. |

## Measured phase caps — main step (`windows kiosk integration`)

| Phase | Phase n | Longest (s) | Cap (s) | Formula |
| --- | ---: | ---: | ---: | --- |
| phase=script-entry | 9 | 8 | 128 | large |
| dotnet-build-1 | 9 | 107 | 227 | large |
| dotnet-build-2 | 9 | 3 | 123 | large |
| dotnet-build-3 | 9 | 3 | 123 | large |
| dotnet-build-4 | 9 | 3 | 123 | large |
| dotnet-build-5 | 9 | 4 | 124 | large |
| dotnet-build-6 | 9 | 5 | 125 | large |
| dotnet-build-7 | 3 | 5 | 305 | small |
| day-initial | 3 | 31 | 331 | small |
| dotnet-test-net10-server | 9 | 195 | 315 | large |
| dotnet-test-net48-live-checkpoint | 3 | 86 | 386 | small |
| day-post-net10 | 3 | 29 | 329 | small |
| night-wpf | 3 | 30 | 330 | small |
| dotnet-test-net48-wpf-night | 3 | 18 | 318 | small |
| day-post-night-wpf | 3 | 7 | 307 | small |
| dotnet-test-net48-host-timer-fail | 3 | 73 | 373 | small |
| dotnet-test-net48-guard-wpf-host-timers | 3 | 10 | 310 | small |
| dotnet-test-net48-guard-wpf-wpf-server | 3 | 56 | 356 | small |
| dotnet-test-pc-special-band-oracle | 3 | 2 | 302 | small |

**sum_cap_s** (explicit): `128+227+123+123+123+124+125+305+331+315+386+329+330+318+307+373+310+356+302` = **4935**.

Schedule: **deadman 5160** → **global 5220** → **step 5280** → **88 min** (was 25).

## Measured phase caps — firewall-only step (`pc internet firewall integration`, n=3)

| Phase | Longest (s) | Cap (s) |
| --- | ---: | ---: |
| phase=script-entry | 7 | 307 |
| firewall-only | 7 | 307 |
| dotnet-test-pc-internet-firewall-core | 2 | 302 |
| dotnet-test-pc-internet-firewall | 905 | 1810 |

**sum_cap_s**: `307+307+302+1810` = **2726** → deadman **2940** → global **3000** → step **3060** → **51 min**.

## Measured phase caps — shell step (`windows shell integration`, n=1)

| Phase | Longest (s) | Cap (s) |
| --- | ---: | ---: |
| dotnet-publish-server | 0† | 300 |
| dotnet-build-shell | 0† | 300 |
| dotnet-build-shell-integration-tests | 0† | 300 |
| shell-windowshell-inventory | 0† | 300 |
| dotnet-test-windows-shell | 1592 | 3184 |

† START/END added in implementation; re-measure follow-up.

**sum_cap_s**: `300+300+300+300+3184` = **4384** → deadman **4620** → global **4680** → step **4740** → **79 min**.

## Kiosk job setup (non-integration steps)

Measured via `gh api …/actions/runs/{id}/jobs` (excludes `windows kiosk integration` and `pc internet firewall integration` steps). Per-run totals (s):

| Run id | Setup (s) |
| --- | ---: |
| 46634524717 | 1143 |
| 45346177783 | 1163 |
| **45277374945** | **1178** (max; sum of non-integration steps) |
| 45234218284 | 1010 |
| 44757796383 | 1034 |
| 44276759016 | 968 |
| 44061140758 | 626 |
| 44002537356 | 624 |
| 43610135397 | 584 |

**setup_max_s = 1178** on run **45277374945** → `ceil(1178/60) = 20` min in job budget.

## Per-job schedule (proposed)

| GitHub job | Step | sum (s) | deadman (s) | global (s) | step (s) | step (min) | setup | job timeout (min) | prior job (min) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | --- | ---: | ---: |
| windows-2022 kiosk integration | windows kiosk integration | 4935 | 5160 | 5220 | 5280 | **88** | — | — | 25 step |
| windows-2022 kiosk integration | pc internet firewall integration | 2726 | 2940 | 3000 | 3060 | **51** | — | **161** | 54 job |
| windows-2022 kiosk integration | *(setup)* | — | — | — | — | **20** | 1178 s max | (in job row) | — |
| windows-2022 shell | windows shell integration | 4384 | 4620 | 4680 | 4740 | **79** | 595 s (46634524717) | **91** | 45 job |

**Kiosk job check**: `88 + 51 + ceil(1178/60) + 2` = `88 + 51 + 20 + 2` = **161 min**.

**Shell job check**: `79 + ceil(595/60) + 2` = `79 + 10 + 2` = **91 min**.

## Self-check (arithmetic)

| Check | Computation | Result |
| --- | --- | --- |
| Main sum | 19 caps (per-phase n) above | **4935** |
| Main deadman | `ceil((4935+180)/60)×60` = `ceil(85.25)×60` | **5160** |
| Main global / step | `5160+60`, `5220+60` | **5220**, **5280** → **88 min** |
| day-initial (n=3) | `max(31×2, 31+300)` | **331** (n≥5 would be **151**) |
| Firewall sum / chain | `2726` → `2940` → `3000` → `3060` | **51 min** |
| Shell sum / chain | `4384` → `4620` → `4680` → `4740` | **79 min** |
| Kiosk job | `88+51+20+2` | **161 min** |
| Shell job | `79+10+2` | **91 min** |
| AC-2 chain | equalities + job ≥ steps + setup + 2 | matches rows above |

## Workstreams (abbrev.)

- **WS1**: 55432 + unique DB — kiosk, wpf-stability, **shell**.
- **WS2**: `pwsh.exe` + `;` PATH.
- **WS3**: Embed cap table; `Assert-CiTimeoutScheduleValid`; distinct strings.
- **WS4**: Inventory all dotnet test phases (kiosk + shell).
- **WS5**: Console failure lines.
- **WS6**: `docs/ci/windows-kiosk-integration.md`.

## Follow-ups

- Shell sub-phases re-measure at n ≥ 5 greens.
- Main-step phases still at n = 3 re-measure when n ≥ 5 (caps drop to large-sample formula).

## Next phase

**P5** → `APPROVED: implement specs/001-s51-c1-win-harness`.
