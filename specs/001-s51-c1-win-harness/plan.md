# Implementation Plan: S51-C1 Windows integration harness

**Branch**: `cursor/s51-c1-win-harness-9ec0` → staging `cursor/s51-c1-win-harness-staging` | **Date**: 2026-12-03 | **Spec**: [spec.md](./spec.md)

## Summary

Trustworthy Windows CI harness (kiosk + shell): **55432** + unique DBs; **strict** per-step schedule; distinct timeout strings; full dotnet-test inventory; console failures; [docs/ci/windows-kiosk-integration.md](../../docs/ci/windows-kiosk-integration.md).

## Cap formulas (clarifications 16:05 + 16:42)

| Context | n green runs | Cap (seconds) |
| --- | ---: | --- |
| Kiosk **main** integration step | **9** | `max(ceil(longest × 1.5), longest + 120)` |
| Kiosk **firewall-only** step | **3** | `max(longest × 2, longest + 300)` |
| Shell job (each in-script phase) | **1** | `max(longest × 2, longest + 300)` |

Host / server waits: duration = adjacent `START` → next `START` in `ci-phase.log` when no `END` (same PhaseLabel).

## Schedule invariant (strict)

For each workflow **step** that runs a harness script:

1. `sum_cap_s` = sum of phase caps in that step (every phase the script runs).
2. `deadman_s` = `ceil((sum_cap_s + 180) / 60) × 60`  *(strictly > sum + 3 min)*.
3. `global_s` = `deadman_s + 60`.
4. `step_s` = `global_s + 60` → workflow **`timeout-minutes`** = `ceil(step_s / 60)`.

**Job** `timeout-minutes` ≥ sum of that job’s step timeouts + measured setup (non-integration steps) + **2 min** buffer.

Labels: `CI_WALL_DEADMAN` | `CI_WATCHDOG_TIMEOUT` | `CI_GLOBAL_DEADLINE`.

## Sample sizes (honest)

| Job / step | n | Run ids used | Notes |
| --- | ---: | --- | --- |
| Kiosk **main** step phases | **9** | 46634524717, 45346177783, 45277374945, 45234218284, 44757796383, 44276759016, 44061140758, 44002537356, 43610135397 | Full green population with `windows-2022 kiosk integration` on `main` (e.g. 42470498781 has no kiosk job). Artifact `ci-phase.log` for all 9. |
| Kiosk **firewall-only** step phases | **3** | 46634524717, 45346177783, 45277374945 | Small-sample caps; only these runs log `START mode=pc-internet-firewall-only` in artifact. |
| Shell **in-script** phases | **1** | 46634524717 | Only green `windows-2022 shell` on `main` to date. Four phases lack START/END until harness lands (n=1 placeholders below). |

**Source**: `gh run download … -n kiosk-windows-integration` → `kiosk-windows-logs/ci-phase.log`; `gh api …/actions/runs/{id}/jobs` for setup and shell step wall time (run **46634524717**).

## Measured phase caps — main step (`windows kiosk integration`, n=9 job)

| Phase | n | Run ids | Longest (s) | Cap (s) |
| --- | ---: | --- | ---: | ---: |
| phase=script-entry | 9 | (all 9) | 8 | 128 |
| dotnet-build-1 | 9 | (all 9) | 107 | 227 |
| dotnet-build-2 | 9 | (all 9) | 3 | 123 |
| dotnet-build-3 | 9 | (all 9) | 3 | 123 |
| dotnet-build-4 | 9 | (all 9) | 3 | 123 |
| dotnet-build-5 | 9 | (all 9) | 4 | 124 |
| dotnet-build-6 | 9 | (all 9) | 5 | 125 |
| dotnet-build-7 | 3 | 45277374945, 45346177783, 46634524717 | 5 | 125 |
| day-initial | 3 | 45277374945, 45346177783, 46634524717 | 31 | 149 |
| dotnet-test-net10-server | 9 | (all 9) | 195 | 315 |
| dotnet-test-net48-live-checkpoint | 3 | 45277374945, 45346177783, 46634524717 | 86 | 206 |
| day-post-net10 | 3 | same | 29 | 149 |
| night-wpf | 3 | same | 30 | 150 |
| dotnet-test-net48-wpf-night | 3 | same | 18 | 138 |
| day-post-night-wpf | 3 | same | 7 | 127 |
| dotnet-test-net48-host-timer-fail | 3 | same | 73 | 193 |
| dotnet-test-net48-guard-wpf-host-timers | 3 | same | 10 | 130 |
| dotnet-test-net48-guard-wpf-wpf-server | 3 | same | 56 | 176 |
| dotnet-test-pc-special-band-oracle | 3 | same | 2 | 122 |

**sum_cap_s** = **3201** → deadman **3420** → global **3480** → step **3540** → **`timeout-minutes: 59`** (was 25).

## Measured phase caps — firewall-only step (`pc internet firewall integration`, n=3)

| Phase | n | Run ids | Longest (s) | Cap (s) |
| --- | ---: | --- | ---: | ---: |
| phase=script-entry | 3 | 46634524717, 45346177783, 45277374945 | 7 | 307 |
| firewall-only | 3 | same | 7 | 307 |
| dotnet-test-pc-internet-firewall-core | 3 | same | 2 | 302 |
| dotnet-test-pc-internet-firewall | 3 | same | 905 | 1810 |

**sum_cap_s** = **2726** → deadman **2940** → global **3000** → step **3060** → **`timeout-minutes: 51`** (was 22).

## Measured phase caps — shell step (`windows shell integration`, n=1)

| Phase | n | Run ids | Longest (s) | Cap (s) |
| --- | ---: | --- | ---: | ---: |
| dotnet-publish-server | 1 | 46634524717 | 0† | 300 |
| dotnet-build-shell | 1 | 46634524717 | 0† | 300 |
| dotnet-build-shell-integration-tests | 1 | 46634524717 | 0† | 300 |
| shell-windowshell-inventory | 1 | 46634524717 | 0† | 300 |
| dotnet-test-windows-shell | 1 | 46634524717 | 1592 | 3184 |

† No START/END in `ci-shell.ps1` today; cap uses small-sample rule on longest=0 until harness logs phases (follow-up re-measure).

**sum_cap_s** = **4384** → deadman **4620** → global **4680** → step **4740** → **`timeout-minutes: 79`** for the integration step.

## Per-job schedule (proposed)

| GitHub job | Step | sum (s) | deadman (s) | global (s) | step (s) | step (min) | setup (s) | setup run ids | job timeout (min) | prior job (min) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: | ---: |
| windows-2022 kiosk integration | windows kiosk integration | 3201 | 3420 | 3480 | 3540 | 59 | — | — | — | 25 |
| windows-2022 kiosk integration | pc internet firewall integration | 2726 | 2940 | 3000 | 3060 | 51 | — | — | — | 22 |
| windows-2022 kiosk integration | *(job setup)* | — | — | — | — | — | **1172** max | 45346177783 (max); measured 581–1172 on all 9 kiosk runs | **132** | 54 |
| windows-2022 shell | windows shell integration | 4384 | 4620 | 4680 | 4740 | 79 | **595** | 46634524717 (checkout+dotnet+postgres; excl. integration step) | **90** | 45 |

Job timeout check (kiosk): `59 + 51 + ceil(1172/60) + 2` ≈ **132** min. Job timeout check (shell): `79 + ceil(595/60) + 2` ≈ **90** min.

## Workstreams (abbrev.)

- **WS1**: 55432 + unique DB — kiosk, wpf-stability, **shell**; no 5432 test fallback.
- **WS2**: `pwsh.exe` + `;` PATH.
- **WS3**: Embed cap table; `Assert-CiTimeoutScheduleValid`; distinct strings; **no idle deadman**.
- **WS4**: Inventory all dotnet test phases (kiosk + shell); build log-only.
- **WS5**: Console `CI_TEST_FAIL` / `FW_TEST_FAIL`.
- **WS6**: `docs/ci/windows-kiosk-integration.md` + link.

## Follow-ups

- Re-measure shell sub-phases when **n ≥ 5** greens and START/END exist.
- Re-measure firewall host rows if still n &lt; 5 after more greens.

## Next phase

**P5** tasks + analyze → `APPROVED: implement specs/001-s51-c1-win-harness`.