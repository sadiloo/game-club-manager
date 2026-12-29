# Implementation Plan: Hall grid row fields (G-10) — r2

**Branch**: `cursor/hall-grid-row-fields` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**: `spec.md` with **0 open clarify questions**. Locked **Q1=A Q2=B Q3=A Q4=A Q5=A Q6=A** (2026-12-29 04:47 Tehran + develop). Binding brief sha256 `cdffb13aa24af5f85d74970ae6b8455aa60b1aed5793512cdfa167cfe1b4aea1`.

**Stage 2 r2**: plan + tasks update only. **STOP before implement.** **NO PR.** **NO product code.**

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

**Merge gate**: Implement only after **PR-R1** merges; rebase; edits confined to `OperatorGridService` tile builders + **new** `OperatorGridTileRowFields.cs`.

---

## Summary

Additive fields on every `GET /api/operator/grid` tile:

| Field | Rule (locked) |
| --- | --- |
| `groupName` | `station.Group?.Name` |
| `startedAtUtc` | Session start, or FreeUse start, or null (idle/buffet) |
| `activeElapsedSeconds` | See table below |
| `prepaidKind` | `"Duration"` \| `"Amount"` \| `"None"` string (**Q6=A** on idle/FreeUse/non-prepaid/buffet) |
| `prepaidBookedActiveSeconds` | Duration: stored entity; **Amount: read-only recomputed grant at grid `now`** (**Q1=A**); else null |
| `prepaidAmountBudgetToman` | From session when Amount prepaid; else null |

### `activeElapsedSeconds` by tile status

| Status | Value |
| --- | --- |
| `Playing`, `Paused` | `BuildCharge(session, gridNow).TotalActiveSeconds` (**Q5=A**) |
| `FreeUse` | `(long)Math.Max(0, (gridNow - freeUseStarted).TotalSeconds)` wall clock (**Q4=A**) |
| `Waiting for payment`, `BillOpen` (with `PendingBill`) | `BuildCharge(session, pendingBill.FrozenAtUtc).TotalActiveSeconds` — **frozen** (**Q2=B**) |
| `Manual settle` (no `PendingBill`) | `BuildCharge(session, LastCheckpointUtc ?? StartedAtUtc).TotalActiveSeconds` — **frozen** (**Q2=B**) |
| `Manual settle` / waiting with bill | Prefer `FrozenAtUtc` when `PendingBill` present |
| `Free`, `Broken`, `Reserved` | `null` |
| Buffet-only | `null` (**Q3=A**) |

**SignalR**: `gridRefresh` event only — no tile payload (`OperatorHub.cs:7–18`). No hub change.

---

## Q1 / Q2 code findings (for implement)

### Q1 — Amount `PrepaidBookedActiveSeconds` today

| Event | Persists? | File:line |
| --- | --- | --- |
| Operator amount prepaid book | `PrepaidBookedActiveSeconds = plan.GrantedActiveSeconds` | `OperatorPrepaidService.cs:137–138` |
| Game / internet / transfer / segment recalc | Overwrites entity field | `SessionPrepaidRecalculator.cs:95`; `SessionGameSupport.cs:162`; `SessionInternetSupport.cs:168`; `DomainServices.cs:1105` |

**Implement**: Grid **does not** add new persistence. `OperatorGridTileRowFields` exposes amount-prepaid **`prepaidBookedActiveSeconds`** by running the same `PrepaidPlanner` / segment assembly as `SessionPrepaidRecalculator.RecalcAmountPrepaid` **without assigning** to the tracked entity (read-only helper or scratch `PlaySessionEntity` copy). **Do not** alter money calculators. If this cannot be done without billing changes, **STOP** and escalate.

**RED tests (amount max)**:

1. **Rate unchanged** — booked seconds stable across two grid calls at same `now`.
2. **Rate changed mid-session** — after game-rate segment change (pattern `Ss14FixR1ConsolePrepaidRecalculatorTests.cs`), grid `prepaidBookedActiveSeconds` reflects new grant, distinct from pre-change.
3. **Budget partially used** — partway through amount prepaid, `activeElapsedSeconds` < `prepaidBookedActiveSeconds`.

### Q2 — Bill-open clocks

| Field | Meaning | File:line |
| --- | --- | --- |
| `PendingBill.OpenedAtUtc` | Bill-open timestamp | `Entities.cs:350`; set `OperatorBillService.cs:594`, `:897`, `:926` |
| `PendingBill.FrozenAtUtc` | Play/bill freeze instant for charge lines | `Entities.cs:348`; `BuildChargeAsync(session, bill.FrozenAtUtc)` `DomainServices.cs:362` |

**Frozen elapsed** uses **`FrozenAtUtc`** for charge (active seconds at end of play). **RED test**: seed `AwaitingPayment`, read grid elapsed `t0`; advance test clock; elapsed at `t1` equals `t0`.

---

## Clarifications applied

| ID | Ruling | Consequence |
| --- | --- | --- |
| Q1=A | Amount `max` = active-second equivalent; recompute on rate change | Grid read-only planner output on tile; tests for unchanged / changed rate / partial use |
| Q2=B | Waiting + Manual frozen elapsed | `BuildCharge` at `FrozenAtUtc` or manual checkpoint anchor; clock-advance test |
| Q3=A | Buffet keys present, all null | Assert six keys on `buffet-only` tile |
| Q4=A | FreeUse wall seconds | No `KioskFreeUseReadModel` duration cap |
| Q5=A | `TotalActiveSeconds` at `now` | Match `OperatorPrepaidService` pattern |
| Q6=A | `"None"` + null numerics | Idle + buffet assert |

---

## Backend design (DDD)

`OperatorGridTileRowFields` (NEW):

- `ComputePrepaidBookedActiveSecondsForGrid(session, openSegment, snapshot, gridNow)` — Duration → entity value; Amount → read-only recalc grant; else null.
- `ComputeActiveElapsedSeconds(session, status, pendingBill, freeUseStarted, gridNow, snapshot)` — branches above.
- `PrepaidKindForGrid(session)` → `.ToString()` or `"None"` per Q6.

Wire into idle, occupied, buffet anonymous objects in `GetGridAsync` only (`OperatorBillService.cs:1284–1405`).

---

## FULL gate — TDD RED → GREEN

1. `HallGridRowFieldsGridTests.cs` first → RED on base.
2. Implement after PR-R1 merge.
3. `scripts/agent/test.sh … --filter "FullyQualifiedName~HallGridRowFields"` then `test.sh all`.

### App-code mutants (behavioural killers)

| ID | Mutant | Killer |
| --- | --- | --- |
| M1 | Omit `groupName` | Playing tile has key |
| M2 | `groupName` = `groupId` | Name ≠ id seed |
| M3 | Missing `activeElapsedSeconds` on Playing | Key present |
| M4 | Ignore pauses for Playing | Pause fixture wall > active |
| M5 | Elapsed non-null on Free idle | null |
| M6 | FreeUse elapsed null | non-null wall seconds |
| M7 | Playing elapsed null | non-null |
| M8 | Paused counts pause wall time | mid-pause vs wall |
| M9 | Missing `startedAtUtc` on Playing | matches session |
| M10 | FreeUse top-level `startedAtUtc` missing | equals free use start |
| M11 | Swap prepaid numeric fields | distinct values |
| M12 | Wrong `prepaidKind` string | `"Duration"` / `"Amount"` |
| M13 | Omit prepaid keys on idle | Q6 shape |
| M14 | Regress `amountToman` | legacy assert |
| M15 | Per-tile different `now` | deterministic multi-tile |
| **M16** | Waiting tile elapsed uses `gridNow` (grows) | Advance clock; unchanged |
| **M17** | Amount max not recomputed after game rate change | Mid-session rate test |
| **M18** | Amount max uses stale DB only after rate change | Grid ≠ old stored booked |
| **M19** | Buffet tile omits new keys | All six keys present |
| **M20** | Buffet non-null elapsed/prepaid | All null values |
| **M21** | `prepaidKind: null` instead of `"None"` | Idle asserts `"None"` |
| **M22** | FreeUse applies no-contact cap | noContact true still wall elapsed |

---

## Complexity tracking

None.
