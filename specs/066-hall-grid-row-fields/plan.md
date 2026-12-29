# Implementation Plan: Hall grid row fields — r3

**Branch**: `cursor/hall-grid-row-fields` | **Spec**: [spec.md](./spec.md)  
**Review**: PLAN r2 **NO-GO** → REPORT-r2.md sha256 `413ce7aaec21b902298fcc844cdf58eafdd6ac4fea20a0a55366f0781c2d2843` (BL-1..BL-4).

**Status**: Stage 2 **r3**. **STOP before implement.** **NO PR.** **Base**: `main` `8817b74f`.

**PR-R1 gate**: Merge `cursor/batch01-pr-r1-voidasync` first. Rebase. Diff must not touch `VoidAsync`, C2C, or other PR-R1 methods — only `OperatorGridService` tile path + `OperatorGridTileRowFields.cs`.

---

## Summary — six additive fields

| Field | Rule |
| --- | --- |
| `groupName` | `station.Group?.Name` |
| `startedAtUtc` | Session `StartedAtUtc` on **waiting** and **manual** tiles too; FreeUse start; idle/buffet `null` (**F-5**) |
| `activeElapsedSeconds` | §Elapsed |
| `prepaidKind` | Exact `"Duration"` \| `"Amount"` \| `"None"` (**F-4**) |
| `prepaidBookedActiveSeconds` | **Stored** `session.PrepaidBookedActiveSeconds` (Duration + Amount) — **BL-1** |
| `prepaidAmountBudgetToman` | Stored when Amount; else `null` |

Nullable JSON members serialize as `null` (**F-5**).

### `activeElapsedSeconds` (product path)

| Status | Rule |
| --- | --- |
| Playing / Paused | `BuildCharge(session, gridNow).TotalActiveSeconds` — one `now` per GET (`:1235`) |
| FreeUse | Wall seconds since start (**Q4=A**) |
| Waiting + `PendingBill` | `BuildCharge(session, pending.FrozenAtUtc)` — **not** `OpenedAtUtc` (**BL-2**) |
| Manual settle, no bill | `BuildCharge(session, LastCheckpointUtc ?? StartedAtUtc)` |
| Free / Broken / Reserved / buffet | `null` |

**Tests**: literals hand-computed — never assert via `BuildCharge`/`PrepaidPlanner` in test code (**BL-4**).

**Discounts**: settlement discounts in `Accounts.cs` do not alter prepaid grant seconds (gross grant). No discount test.

---

## BL-1 — Stored amount max only (no GET recompute)

**Forbidden**: `SessionPrepaidRecalculator`, `PrepaidPlanner`, or any planner at grid `now` for `prepaidBookedActiveSeconds`.

| Why | File:line |
| --- | --- |
| Recalc persists on events | `SessionPrepaidRecalculator.cs:95`; `SessionGameSupport.cs:162`; `SessionInternetSupport.cs:168` |
| +60 drift with `now` | `SessionPrepaidRecalculator.cs:89–92` |
| Ss14 stored **1200**; recompute at 14:25 → **1560** | `Ss14FixR1ConsolePrepaidRecalculatorTests.cs:13–65` |
| PC books with **`ForAmount`** | `KioskPcPrepaidService.cs:59–68` |
| Kiosk enforces stored `booked` | `KioskServices.cs:228`, `:319` |

**D-H4 / Q1**: Ui/Ux “recompute on rate change” = **persisted** event recalc, not per GET.

**RED tests + DB guard (e)**: (a)–(d) in `tasks.md`. **Mutants**: M17 recompute at GET; M18 pre-rate stored max; M23 `ForAmountFromSegments` on PC.

---

## BL-2 — Frozen anchors

| Case | Anchor |
| --- | --- |
| PC waiting `FrozenAtUtc ≠ OpenedAtUtc` | Elapsed literal to **`FrozenAtUtc`** (`OperatorBillService.cs:896–897`) |
| Console bill | `FrozenAtUtc == OpenedAtUtc` (`:593–594`) |
| Manual no bill | **`LastCheckpointUtc ?? StartedAtUtc`** (`DomainServices.cs:1148–1152`) |
| Resolve manual, no `endAt` | Bill `FrozenAtUtc` equals anchor (`:1178`) |

**Mutants**: M24 `OpenedAtUtc`; M25 manual always `StartedAtUtc`; M26 rejection/gridNow.

---

## BL-3 — Batch Segments + Pauses

`GetGridAsync` today: open sessions without segments/pauses (`OperatorBillService.cs:1260–1265`). **Batch-load** both for **every** occupied tile session before `BuildCharge`. **No** open segment on frozen tiles (`ApplyPlayEnd` `:1087–1094`). Do not call `RecalcAmountPrepaid` on tracked entities from grid.

**Test**: waiting tile + pause → hand-computed non-zero elapsed. **M27** unloaded session.

**F-1**: Batch groups/stations (and snapshots) once per GET — `DomainServices.cs:322–327`.

---

## BL-4 — Hand-computed test oracle

Playing+pause; Paused+open pause; **90s**, **61s**; `cur==max`; `cur==max+1`; amount prepaid day/night band (active seconds, not wall).

---

## Follow-ups

| ID | Item |
| --- | --- |
| F-1 | Batch directory + snapshots per GET |
| F-2 | M15: clock advances each `UtcNow` read; ≥2 live tiles |
| F-3 | `gameclub_test_` DB name |
| F-4 | Exact `prepaidKind` strings |
| F-5 | `startedAtUtc` on waiting/manual; null JSON |

---

## Mutants M1–M16, M19–M22

As r2 where applicable; M15 per F-2; M17–M18/M23 replace stale r2 amount killers.

---

## TDD (Stage 3)

`scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~HallGridRowFields"` then `test.sh all`.
