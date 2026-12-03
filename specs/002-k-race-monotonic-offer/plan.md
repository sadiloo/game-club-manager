# Implementation Plan: k-race-monotonic-offer

**Branch**: `cursor/k-race-fix`  
**Date**: 2026-12-04  
**Spec**: [spec.md](./spec.md) **v1.0.1** (clarifications بن ~01:06 Tehran)

## Summary

Fix kiosk internet offer dedupe so versions **≤ guard-decided watermark** never enqueue or call the guard; stale offers publish kiosk-synthesized **`rejected_stale`** (same as Guard). Purge stale queue entries when the watermark rises and skip at dequeue (defence in depth). Extract monotonic/admission rules into a **domain service** in `GameClub.Kiosk.Core`; `KioskRuntime` wires offer, publish, purge, and dequeue.

No Guard, Server, Billing, or money code changes.

## Technical Context

**Language**: C# / .NET 10 (`GameClub.Kiosk.Core` multi-target; tests `net10.0` on Linux).

**Primary files today**: `Runtime/KioskRuntime.cs`; reference `Guard/InternetCommandAdmission.cs`.

**Testing**: `tests/GameClub.Kiosk.Core.Tests` — `scripts/agent/test.sh`; filter `FullyQualifiedName~PcInternet`.

**Constraints**: TDD (red tests before production code); DDD (no business rules left only in `KioskRuntime` private methods); deterministic gates (TCS/SemaphoreSlim) — **no `Task.Delay` / sleeps in new tests**; never touch billing/money projects.

**Baseline (parent `0855ea0` + spec commit `606295b`)**: `GameClub.Kiosk.Core.Tests` — expect **228** passed on Linux net10.0 (per prior agent baseline); defect test `PcInternet_command_offered_after_worker_exit…` **fails** today (`InternetApplyInvocationCountForTests` 4 vs 2).

## Constitution Check

| Check | Result |
|-------|--------|
| `.specify/memory/constitution.md` | Unfilled — **not a rule source** |
| Binding | `AGENTS.md`, `src/GameClub.Kiosk.Core/AGENTS.md`, `.cursor/rules/dotnet-tests.mdc` |
| **GATE** | Pass — kiosk-only, no migrations, no API contract change |

## Q3=B terminality check (server / dashboard)

| Layer | Finding |
|-------|---------|
| **Server** | `StationInternetStateService.ApplyReportAsync` ignores reports where `version <= row.AppliedVersion` — stale v1 report after v2 applied does **not** mutate DB. |
| **Audit** | `KioskServices.OnHeartbeatAsync` audits `internet.applied` / `internet.apply_failed` only when `ApplyReportAsync` returns true — synthetic stale for old version does not create new audit rows incorrectly. |
| **UI** | `wwwroot/operator/app.js` already maps `rejected_stale` → «دستور قدیمی بود و رد شد» — **no new operator strings**. |

**STOP condition**: Not triggered — `rejected_stale` is existing terminal copy; no new pending-dashboard state per Q8 removal.

## Project Structure

### Documentation

```text
specs/002-k-race-monotonic-offer/
├── spec.md      # v1.0.1 + Clarifications
├── plan.md      # this file
├── tasks.md     # TDD task list
└── analysis.md  # /speckit.analyze output
```

### Source (implement phase only — not in this commit)

```text
src/GameClub.Kiosk.Core/
  Internet/InternetOfferMonotonicGate.cs   # NEW — watermark, offer admission, stale report factory, queue purge, cross-epoch checks
  Runtime/KioskRuntime.cs                 # orchestration only: call gate at offer/dequeue/publish watermark update
tests/GameClub.Kiosk.Core.Tests/
  KioskRuntimeInternetMonotonicOfferTests.cs  # NEW — deterministic reds
  (optional) tighten PcInternet_command_offered_after_worker_exit… — offer stale v1 in test body
```

**Structure decision**: Single new domain type colocated with `Guard/` admission rules; reuse `InternetCommandAdmission.TryRejectBeforeApply` for cross-epoch / same-epoch stale **symmetry** where inputs align; kiosk-specific watermark state lives in the gate.

## Design

### Watermark state (Q1, Q5, Q7)

Per-epoch map (typically one active epoch): `HighestGuardDecidedVersion`, last guard-decided `InternetCommandPayload?` for cross-epoch `IssuedAtUtc` (Q6). Updated only from `PublishInternetReport(..., guardDecided: true)`. Transport errors do not advance (Q2).

Survives `StartAsync` on same `KioskRuntime` instance; **not** persisted across process dispose (Q5).

### Offer path (Q3, FR-001)

`InternetOfferMonotonicGate.TryOffer(...)` returns:

- **Enqueue** — normal path
- **RejectStale** — publish `KioskInternetAppliedReport` with `Error = "rejected_stale"` (match Guard), no guard call, no worker generation unless needed for other queue work

Keep existing same-version / in-flight dedupe in `KioskRuntime` or fold into gate without changing semantics.

### Queue purge (Q4-A)

When watermark advances (after guard-decided publish), remove queued commands with `(epoch matches) && version <= watermark`.

### Dequeue guard (Q4-C)

Before guard apply, re-check monotonic + admission; skip guard, publish `rejected_stale` if needed.

### Cross-epoch (Q6)

On offer (and dequeue): if epoch differs from watermark epoch, run admission stale rules using last applied payload + `IssuedAtUtc`. Missing/default invalid `IssuedAtUtc` → fail closed → `rejected_stale` + **audit hook** (test-visible callback or existing observability pattern — no new Server audit).

### Publish integration

`PublishInternetReport` after guard-decided outcomes calls gate to advance watermark and **purge queue**.

## Test strategy (TDD)

| Test | Intent |
|------|--------|
| `PcInternet_monotonic_stale_v1_after_v2_no_extra_guard_apply` | RED: offer v1 after v2; assert 2 guard calls, `rejected_stale` for v1, no extra worker gen for v1 |
| `PcInternet_monotonic_purges_stale_from_queue_when_v2_decides` | RED: v1 queued, v2 decides before v1 dequeued; v1 never reaches guard |
| `PcInternet_monotonic_dequeue_skips_stale_without_guard` | RED: defence in depth if purge missed |
| `PcInternet_monotonic_cross_epoch_issued_at_stale` | RED: mirror `PcInternetKioskCoreTests` admission cases at offer layer |
| `PcInternet_monotonic_invalid_issued_at_fail_closed` | RED: Q6 audit hook invoked |
| Regression | Full class `KioskRuntimeInternetVerdictTests`, apply tests, `PcInternet_command_offered_after_worker_exit…` |

Refactor existing failing apply test to offer stale v1 after v2 succeeds (if not already).

## Post-implementation expectation

| Suite | Expected |
|-------|----------|
| `GameClub.Kiosk.Core.Tests` | **228 + N** (N = new tests, estimate **5–7**) |
| Billing / Server | **unchanged** |

## Complexity Tracking

None — localized kiosk core change.