# Implementation Plan: Hall grid row fields (G-10)

**Branch**: `cursor/hall-grid-row-fields` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**: `specs/066-hall-grid-row-fields/spec.md`. **OPEN clarify** — see [clarify-questions.md](./clarify-questions.md); plan uses **conditional** branches until Q1–Q6 lock.

**Stage 2**: `plan` + `tasks` only. **STOP before implement.** **NO PR.** **NO product code this push.**

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

**Merge gate**: **Do not start implementation until PR-R1** (`cursor/batch01-pr-r1-voidasync`, `VoidAsync`/C2C edits in `OperatorBillService.cs`) **is merged to `main`**. Then rebase this branch and confine edits to `OperatorGridService.GetGridAsync` tile construction plus **new** `OperatorGridTileRowFields.cs` — no other methods in `OperatorBillService.cs`.

---

## Summary

Add six additive camelCase properties on **every** object returned from `GET /api/operator/grid`:

| Field | Source (intended) |
| --- | --- |
| `groupName` | `station.Group?.Name` |
| `startedAtUtc` | Session `StartedAtUtc`, or FreeUse `StartedAtUtc`, or null |
| `activeElapsedSeconds` | Server-computed at grid `now`; tested for Playing, Paused, FreeUse; null on idle Free/Broken/Reserved |
| `prepaidKind` | Session enum `.ToString()` or clarify Q6 |
| `prepaidBookedActiveSeconds` | Session nullable long |
| `prepaidAmountBudgetToman` | Session nullable long |

Logic in **`OperatorGridTileRowFields`** (NEW), invoked from `OperatorGridService` when building idle, occupied, and buffet anonymous objects.

**SignalR**: `OperatorHub` only emits `gridRefresh` with **no tile payload** (`OperatorHub.cs:7–18`). Clients already refetch the grid. **No hub change.**

---

## Technical context

| Item | Value |
| --- | --- |
| Language | C# Server net10.0 |
| Types | `OperatorGridService`, `PlaySessionEntity`, `StationGroupEntity`, `OpenFreeUseView` |
| API | Existing `GET /api/operator/grid` only — additive JSON |
| Storage | No migration |
| Testing | `tests/GameClub.Server.Tests/HallGridRowFieldsGridTests.cs` (NEW), `GameClubWebApplicationFactory`, injectable `IClock` where needed |
| Precedent | Active seconds: `billing.BuildCharge(session, atUtc, snapshot).TotalActiveSeconds` (`OperatorPrepaidService.cs:196–200`) |
| Constraints | PR-R1 merge first; tile-builder + helper file only in `OperatorBillService.cs` project |
| UI | **Out of scope** this spec — server fields only |

---

## Clarifications (conditional until lock)

| ID | If answer is … | Plan consequence |
| --- | --- | --- |
| **Q1** A | Amount `max` = booked active seconds | Document in spec; hall UI uses `activeElapsedSeconds` / `prepaidBookedActiveSeconds` |
| **Q1** B | Amount cap is money | Grid still returns both; UI uses `prepaidAmountBudgetToman` for `max` display |
| **Q2** A | Only Playing/Paused/FreeUse non-null | Waiting/Manual/buffet elapsed null — tests assert null |
| **Q2** B | Frozen waiting elapsed | Helper accepts `PendingBill.FrozenAtUtc` as `atUtc` for charge |
| **Q4** A | FreeUse wall seconds | `elapsed = (int)(now - started).TotalSeconds` capped at 0 |
| **Q4** B | Report duration | Delegate to shared helper with `KioskFreeUseReadModel` rules |
| **Q5** A | Billing integral seconds | `BuildCharge` at grid `now` |
| **Q6** A | `"None"` + null numerics | Assert exact JSON on free tile |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Stage 2 specs only | PASS |
| OPEN clarify documented | PASS |
| TDD + DDD planned | PASS |
| No migration; no controller logic | PASS |
| PR-R1 fence documented | PASS |
| NO PR / no implement | PASS |

---

## Project structure

### Documentation

```text
specs/066-hall-grid-row-fields/
├── spec.md
├── clarify-questions.md
├── plan.md
└── tasks.md
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Operator/OperatorGridTileRowFields.cs   # NEW
src/GameClub.Server/Operator/OperatorBillService.cs        # OperatorGridService tile objects only

tests/GameClub.Server.Tests/HallGridRowFieldsGridTests.cs # NEW
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `OperatorGridTileRowFields.cs` (new) | Other regions of `OperatorBillService.cs` (VoidAsync, C2C, bills, …) |
| `OperatorGridService.GetGridAsync` tile `new { … }` blocks | `OperatorControllers.cs`, `OperatorHub.cs` |
| `HallGridRowFieldsGridTests.cs` | `wwwroot/**`, migrations, `PackageRemoval*` |
| `specs/066-/**` | `openapi.json` (optional future lane) |

---

## Backend design (DDD)

`OperatorPanelController.Grid` unchanged.

### Helper: `OperatorGridTileRowFields` (static or small sealed type)

Responsibilities:

1. **`GroupName(StationEntity station)`** → `station.Group?.Name`
2. **`StartedAtUtcForTile(...)`** — branch on idle / FreeUse / session primary (pending clarify Q2/Q3)
3. **`ActiveElapsedSecondsForTile(...)`** — at `DateTime gridNowUtc`:
   - **Playing/Paused**: load segments/pauses if needed; `BuildCharge` → `TotalActiveSeconds` (Q5)
   - **FreeUse**: per Q4
   - **Free/Broken/Reserved**: `null`
   - **Waiting/Manual/buffet**: per Q2
4. **`PrepaidSnapshot(PlaySessionEntity? session)`** → `(prepaidKind, booked, budget)` per Q6

`GetGridAsync` already has `now = clock.UtcNow.UtcDateTime` (`:1235`). Pass **one** `now` into helper for all tiles in the response.

### Tile object changes

For **idle** block (`:1284–1319`), **occupied** block (`:1357–1390`), and **buffet** block (`:1393–1405`), add the six properties to the anonymous object.initializers without reordering or removing existing members.

**Do not** duplicate `freeUse.startedAtUtc` — top-level `startedAtUtc` is additive for hall row; nested `freeUse` stays as today.

### Performance note

Playing/Paused already reloads session with segments/pauses for live amount (`:1328–1333`). Reuse that loaded entity for elapsed when on that path; avoid duplicate DB round-trips.

---

## FULL gate verification plan

### TDD RED → GREEN

1. Add `HallGridRowFieldsGridTests.cs` on base → RED (properties missing).
2. Implement helper + tile fields after PR-R1 merge.
3. GREEN targeted filter, then `scripts/agent/test.sh all`.

Commands (Stage 3):

- `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj`
- `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~HallGridRowFields"`

### Behavioural proofs (no source-regex)

- Playing with known clock + pause: `activeElapsedSeconds` matches charge active seconds, not wall clock.
- Paused mid-pause: elapsed does not increase while pause open (relative to pre-pause baseline test).
- FreeUse: non-null elapsed per locked Q4.
- Free idle: `groupName` present; `activeElapsedSeconds` null; prepaid per Q6.
- `groupName` matches seeded group `Name`, not `groupId`.
- Occupied prepaid duration: three prepaid fields match DB entity.
- Legacy `linkedCustomer`, `groupId`, `status`, `amountToman` unchanged (snapshot assertions).
- Buffet tile: per Q3.

### App-code mutants (each killed by a behavioural test)

| ID | Mutant | Killer |
| --- | --- | --- |
| M1 | Omit `groupName` | HTTP asserts property present |
| M2 | Map `groupName` from `groupId` | Seed distinct name ≠ id |
| M3 | Omit `activeElapsedSeconds` key | JSON has key on Playing |
| M4 | Elapsed uses wall clock ignoring pauses | Pause fixture: wall > active |
| M5 | Elapsed non-null on Free tile | Idle station null |
| M6 | FreeUse elapsed always null | FreeUse status non-null |
| M7 | Playing elapsed null | Playing non-null |
| M8 | Paused uses wall clock through pause | Paused mid-pause vs wall |
| M9 | `startedAtUtc` missing on Playing | Matches session start |
| M10 | FreeUse `startedAtUtc` only nested, top-level null | Top-level equals free use start |
| M11 | Swap `prepaidBookedActiveSeconds` and `prepaidAmountBudgetToman` | Distinct seed values |
| M12 | `prepaidKind` wrong enum string | Duration session → `"Duration"` |
| M13 | Drop prepaid fields on idle | Keys present per Q6 |
| M14 | Change existing `amountToman` live calc | Unrelated amount assertion |
| M15 | Use different `now` per tile in one response | Two tiles with deterministic clock — equal `now` |

---

## Complexity tracking

None.