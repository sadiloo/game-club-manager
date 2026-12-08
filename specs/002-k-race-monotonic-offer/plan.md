# Implementation Plan: k-race-monotonic-offer (r2)

**Branch**: `cursor/k-race-fix`  
**Date**: 2026-12-04  
**Spec**: [spec.md](./spec.md) **v1.0.1**

## Summary

Kiosk-only monotonic internet offer gate with synthetic `rejected_stale`, queue purge, dequeue guard, and per-path watermark RED tests before any GREEN. Server characterization (**T002**) proves Q3=B terminality without server changes.

## Baseline verification (measured VM)

| Suite | Config | Result | Log |
|-------|--------|--------|-----|
| `GameClub.Kiosk.Core.Tests` | Release net10.0 @ `0855ea0` | **228 passed**, 0 failed | `/tmp/agent-test-487I.log` |
| `GameClub.Kiosk.Core.Tests` | @ `cursor/k-race-fix` (no kiosk reds yet) | **228 passed** | `/tmp/agent-test-BJSY.log` |
| `KRaceMonotonicOfferServerCharacterizationTests` | @ branch (0855ea0 server code) | **1 passed** | `/tmp/krace-server-char-run.log`, full `/tmp/agent-test-UgBN.log` |

dotnet **10.0.404** via `.cursor/install.sh`; PostgreSQL **16** local (`gameclub`/`gameclub`) for server tests.

## Server characterization (Q3=B / Q8)

**Test**: `KRace_stale_v1_rejected_stale_after_v2_applied_station_not_pending_grid_not_pending`  
**Result**: **PASS** — after v2 applied, v1 `rejected_stale` heartbeat does not regress `AppliedVersion`, `IsPending` stays false, operator grid `internetPending` false, next ack `Internet.Payload.Version == DesiredVersion (2)`.

**STOP (business reopen)**: **Not triggered.**

## Q3=B terminality (unchanged)

`rejected_stale` uses existing `app.js` copy; `ApplyReportAsync` no-op when `version <= applied`.

## Design (DDD)

`InternetOfferMonotonicGate` — watermark per epoch, offer admission, stale report factory, purge, cross-epoch checks (mirror `InternetCommandAdmission`).  
`KioskRuntime` — call gate at offer, dequeue, publish-side watermark advance.

### M1 (T004b)

When publishing synthetic stale v1, **do not** overwrite guard-decided v2 success in `LastInternetReport` / heartbeat `InternetApplied` (existing generation/finality rules + explicit test).

### RED coverage before GREEN

| Path | RED task |
|------|----------|
| v1 after v2 + M1 | T004, T004b |
| Q2 transport superseded | T005 |
| Q7 `apply_failed` watermark | T006 |
| Success watermark | T007 |
| Guard JSON error watermark | T008 |
| Queue purge / dequeue | T009–T010 |
| `StartAsync` watermark | T011 |
| Cross-epoch / invalid `IssuedAtUtc` | T012–T013 |
| Legacy defect test | T014 |

GREEN: T016–T021 (blocked). Watermark wiring **T017** moved out of “finish” into RED-first pair.

## Post-implementation expectation

`GameClub.Kiosk.Core.Tests`: **228 + N** (N ≈ 10–12 new reds). Server: **+1** characterization test only.
