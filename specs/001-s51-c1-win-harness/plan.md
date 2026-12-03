# Implementation Plan: S51-C1 Windows integration harness

**Branch**: `cursor/s51-c1-win-harness-9ec0` → staging `cursor/s51-c1-win-harness-staging` | **Date**: 2026-12-03 | **Spec**: [spec.md](./spec.md)

## Summary

Trustworthy Windows CI harness (kiosk + shell): **55432** + unique DBs; **strict** per-step schedule; distinct timeout strings; full dotnet-test inventory; console failures; [docs/ci/windows-kiosk-integration.md](../../docs/ci/windows-kiosk-integration.md).

## Cap formulas (clarifications 16:05 + 16:42)

| Context | n green runs | Cap (seconds) |
| --- | ---: | --- |
| Kiosk **main** integration step (job **n=9**) | **9** at job level | `max(ceil(longest × 1.5), longest + 120)` for **every** main-step phase—even when a phase appears in only 3 runs (بن 16:42: use job-level n). |
| Kiosk **firewall-only** step (job **n=3**) | **3** | `max(longest × 2, longest + 300)` |
| Shell job (each in-script phase, **n=1**) | **1** | `max(longest × 2, longest + 300)` |

Host / server waits: duration = adjacent `START` → next `START` in `ci-phase.log` when no `END`.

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
| Kiosk **main** step (caps) | **9** job | All 9 kiosk greens on `main` | ci-phase.log artifacts; per-phase n may be 3 for newer-only flows—**formula still uses job n=9**. |
| Kiosk **firewall-only** step | **3** | 46634524717, 45346177783, 45277374945 | Small-sample rule. |
| Shell in-script phases | **1** | 46634524717 | Only green shell job on `main`. |

## Measured phase caps — main step (`windows kiosk integration`)

| Phase | Phase n (samples) | Longest (s) | Cap (s) |
| --- | ---: | ---: | ---: |
| phase=script-entry | 9 | 8 | 128 |
| dotnet-build-1 | 9 | 107 | 227 |
| dotnet-build-2 | 9 | 3 | 123 |
| dotnet-build-3 | 9 | 3 | 123 |
| dotnet-build-4 | 9 | 3 | 123 |
| dotnet-build-5 | 9 | 4 | 124 |
| dotnet-build-6 | 9 | 5 | 125 |
| dotnet-build-7 | 3 | 5 | 125 |
| day-initial | 3 | 31 | **151** |
| dotnet-test-net10-server | 9 | 195 | 315 |
| dotnet-test-net48-live-checkpoint | 3 | 86 | 206 |
| day-post-net10 | 3 | 29 | 149 |
| night-wpf | 3 | 30 | 150 |
| dotnet-test-net48-wpf-night | 3 | 18 | 138 |
| day-post-night-wpf | 3 | 7 | 127 |
| dotnet-test-net48-host-timer-fail | 3 | 73 | 193 |
| dotnet-test-net48-guard-wpf-host-timers | 3 | 10 | 130 |
| dotnet-test-net48-guard-wpf-wpf-server | 3 | 56 | 176 |
| dotnet-test-pc-special-band-oracle | 3 | 2 | 122 |

**sum_cap_s** (explicit): `128+227+123+123+123+124+125+125+151+315+206+149+150+138+127+193+130+176+122` = **2955**.

Schedule: **deadman 3180** → **global 3240** → **step 3300** → **55 min** (was 25).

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

**setup_max_s = 1178** on run **45277374945** (re-verified 2026-12-03 via `gh api …/jobs` step timestamps, excluding `windows kiosk integration` and `pc internet firewall integration`) → `ceil(1178/60) = 20` min in job budget.

## Per-job schedule (proposed)

| GitHub job | Step | sum (s) | deadman (s) | global (s) | step (s) | step (min) | setup | job timeout (min) | prior job (min) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | --- | ---: | ---: |
| windows-2022 kiosk integration | windows kiosk integration | 2955 | 3180 | 3240 | 3300 | **55** | — | — | 25 step |
| windows-2022 kiosk integration | pc internet firewall integration | 2726 | 2940 | 3000 | 3060 | **51** | — | **128** | 54 job |
| windows-2022 kiosk integration | *(setup)* | — | — | — | — | **20** | 1178 s max | (in job row) | — |
| windows-2022 shell | windows shell integration | 4384 | 4620 | 4680 | 4740 | **79** | 595 s (46634524717) | **91** | 45 job |

**Kiosk job check**: `55 + 51 + ceil(1178/60) + 2` = `55 + 51 + 20 + 2` = **128 min**.

**Shell job check**: `79 + ceil(595/60) + 2` = `79 + 10 + 2` = **91 min**.

## Self-check (arithmetic)

| Check | Computation | Result |
| --- | --- | --- |
| Main sum | See 19 caps above | **2955** (2953 before day-initial 151 fix) |
| Main deadman | `ceil((2955+180)/60)×60` = `ceil(52.25)×60` | **3180** |
| Main global / step | `3180+60`, `3240+60` | **3240**, **3300** → **55 min** |
| Firewall sum / chain | `2726` → `2940` → `3000` → `3060` | **51 min** |
| Shell sum / chain | `4384` → `4620` → `4680` → `4740` | **79 min** |
| Kiosk job | `55+51+20+2` | **128 min** |
| Shell job | `79+10+2` | **91 min** |
| day-initial cap | `max(ceil(31×1.5), 31+120)` = `max(47, 151)` | **151** |

## Workstreams (abbrev.)

- **WS1**: 55432 + unique DB — kiosk, wpf-stability, **shell**.
- **WS2**: `pwsh.exe` + `;` PATH.
- **WS3**: Embed cap table; `Assert-CiTimeoutScheduleValid`; distinct strings.
- **WS4**: Inventory all dotnet test phases (kiosk + shell).
- **WS5**: Console failure lines.
- **WS6**: `docs/ci/windows-kiosk-integration.md`.

## Follow-ups

- Shell sub-phases re-measure at n ≥ 5 greens.
- Firewall re-measure if n ≥ 5.

## Next phase

**P5** → `APPROVED: implement specs/001-s51-c1-win-harness`.