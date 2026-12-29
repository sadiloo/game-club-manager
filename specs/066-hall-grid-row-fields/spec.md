# Feature Specification: Hall grid row fields (operator `GET /api/operator/grid`)

**Feature Branch**: `cursor/hall-grid-row-fields` (git); SpecKit dir `specs/066-hall-grid-row-fields`

**Created**: 2026-12-29

**Status**: Stage 2 Spec Kit **r4** (PLAN r3 NO-GO → [REPORT-r3.md](/cursor/stores/bot/briefs/hall-grid-row-fields/REPORT-r3.md) sha256 `055e1968f93f0b0d0bf2d47db3191a2b92f7e92d9b379295ffc8603c1cd46a79`). **`specify` + `clarify` (resolved) + `plan` + `tasks`**. **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO implementation code**.

**Input**: Ui/Ux hall gap **G-10** — binding brief `/cursor/stores/bot/briefs/hall-grid-row-fields/01-hall.md` (sha256 **`cdffb13aa24af5f85d74970ae6b8455aa60b1aed5793512cdfa167cfe1b4aea1`**), line ~239, § D-H4 (~306), D-H5 (~307). Server-only additive JSON on `GET /api/operator/grid`.

**Base commit (inspected)**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`).

**Classification (Stage 3, after `APPROVED: implement specs/066-hall-grid-row-fields`)**: Server **FULL gate** — money-adjacent display; TDD with **hand-computed** oracles; DDD helper; no billing/money changes; no GET side effects on session rows.

---

## Goal

Add six read-only fields on every grid tile: `groupName`, `startedAtUtc`, `activeElapsedSeconds`, `prepaidKind`, `prepaidBookedActiveSeconds`, `prepaidAmountBudgetToman`. Legacy fields unchanged.

---

## Parallel lane fences (MANDATORY)

| Fence | Rule |
| --- | --- |
| **PR-R1** | Implement **only after** `cursor/batch01-pr-r1-voidasync` merges. Rebase; diff must touch **only** `OperatorGridService.GetGridAsync` tile construction + **new** `OperatorGridTileRowFields.cs` — **no** `VoidAsync`, C2C, pending-list, or other PR-R1 methods. |
| **Money** | **No** planner/recalculator at grid `now` for amount-prepaid **max**. Emit **stored** `PrepaidBookedActiveSeconds`. **No** `SaveChanges` from grid path; tests assert `RowVersion` / alert flags unchanged after GET. |
| **SignalR** | `gridRefresh` only — no hub payload change. |
| **Migrations** | None. **`PackageRemoval*`** untouched. |

### Stage 3 allow-list

- `src/GameClub.Server/Operator/OperatorBillService.cs` — `OperatorGridService` tile + batch load for occupied sessions only
- `src/GameClub.Server/Operator/OperatorGridTileRowFields.cs` (NEW)
- `tests/GameClub.Server.Tests/HallGridRowFieldsGridTests.cs` (NEW) — `GAMECLUB_TEST_DATABASE` with `gameclub_test_` prefix (**F-3**)
- `specs/066-hall-grid-row-fields/**`

---

## Preflight

| Check | Result |
| --- | --- |
| Binding brief | `cdffb13aa24af5f85d74970ae6b8455aa60b1aed5793512cdfa167cfe1b4aea1` |
| Clarify | **0 open** — Q1=A … Q6=A |
| Plan review r2 | **NO-GO** → r3 fixes BL-1..BL-4 |

### Ground truth (main)

| Topic | Location |
| --- | --- |
| Open session load (no Segments/Pauses today) | `OperatorBillService.cs:1260–1265` |
| Playing/Paused tracked reload + segments | `OperatorBillService.cs:1328–1332` |
| `ApplyPlayEnd` closes all segments | `OperatorBillService.cs:1087–1094` |
| PC amount book `ForAmount` | `KioskPcPrepaidService.cs:59–68` |
| Console/operator amount book `ForAmountFromSegments` | `OperatorPrepaidService.cs:108–113` |
| Persisted amount recalc (event-driven) | `SessionPrepaidRecalculator.cs:89–95` |
| PC stop bill clocks | `FrozenAtUtc = endUtc`; `OpenedAtUtc = now` `OperatorBillService.cs:896–897` |
| Manual resolve default `endUtc` | `LastCheckpointUtc ?? StartedAtUtc` `DomainServices.cs:1148–1152` |
| Discounts at settlement (not grant seconds) | `Accounts.cs` — gross grant via `PrepaidPlanner` / `SessionPricer` |

---

## Requirements

- **FR-001** – **FR-006**: Six additive fields; DDD helper; every tile including buffet (**Q3=A**).
- **FR-007**: Playing/Paused `activeElapsedSeconds`: whole seconds per **Q5=A** (product path uses `BuildCharge` at single grid `now`; **tests** use hand-computed literals — **BL-4**).
- **FR-008**: Waiting/manual frozen elapsed at **`PendingBill.FrozenAtUtc`** when bill exists; manual-without-bill at **`LastCheckpointUtc ?? StartedAtUtc`** (**Q2=B**, **BL-2**).
- **FR-009**: **`prepaidBookedActiveSeconds`** = persisted `session.PrepaidBookedActiveSeconds` for **Duration and Amount** (**BL-1**). Amount **max** on rate change comes from **event-driven** `SessionPrepaidRecalculator` persistence, not GET-time recompute.
- **FR-010**: FreeUse wall seconds (**Q4=A**). Buffet nulls (**Q3=A**). **`prepaidKind`** exact strings **`"Duration"`**, **`"Amount"`**, **`"None"`** (**F-4**).
- **FR-011**: **`startedAtUtc`**: session `StartedAtUtc` on waiting and manual tiles (same as playing); FreeUse = free-use start; idle/buffet `null` (**F-5**). JSON **null** members emitted for nullable fields (**F-5**).
- **FR-012**: Batch-load **`Segments` and `Pauses`** for all occupied sessions before field computation (**BL-3**). No open segment required on frozen tiles.

---

## Clarifications (resolved)

### Q1 = A — Amount-prepaid `max`

**Source**: Ui/Ux via Ben, **2026-12-29 04:47** (`01-hall.md` `cdffb13a`, § D-H4).

**Verbatim**: For an amount prepaid session, `max` is the active time equivalent to the prepaid amount at that station's rate. If the rate changes mid-session, the server recomputes it. Display is hh:mm with U+200E (front-end); server sends seconds.

**r3 interpretation (BL-1)**: D-H4 is satisfied by the **stored** `PrepaidBookedActiveSeconds`, which the server **already** recomputes and persists on rate-relevant events (`SessionGameSupport.cs:162`, `SessionInternetSupport.cs:168`, `SessionTransfer.cs`, `DomainServices.cs:1105`). **Do not** re-run `SessionPrepaidRecalculator` or any planner at grid `now` — that drifts with clock (`SessionPrepaidRecalculator.cs:89–92`; Ss14 fixture stored **1200** would show **1560/1860** at later `now` without events) and disagrees with kiosk lease (`KioskServices.cs:228`, `:319`). PC amount sessions are booked with **`PrepaidPlanner.ForAmount`** (`KioskPcPrepaidService.cs:59`), not `ForAmountFromSegments`.

**Grid**: tile `prepaidBookedActiveSeconds` = **read** entity column only. **Discounts** (row 64) apply at settlement in **`Accounts.cs`**; grant seconds stay **gross** — no discount test required.

---

### Q2 = B — Frozen `activeElapsedSeconds`

**Source**: Ui/Ux via Ben, **2026-12-29 04:47**.

**Verbatim**: On Waiting-for-payment and Manual-settle tiles, `activeElapsedSeconds` is non-null and FROZEN at the moment the bill was opened (no max on front end; `--cp-muted` front-end only).

**Anchors (BL-2)**:

| Tile | Anchor for active seconds | Notes |
| --- | --- | --- |
| Waiting / `BillOpen` + `PendingBill` | **`PendingBill.FrozenAtUtc`** | Not `OpenedAtUtc` when they differ (`OperatorBillService.cs:896–897`) |
| `Manual settle` without bill | **`LastCheckpointUtc ?? StartedAtUtc`** | Matches default `ResolveManualSettleAsync` `endUtc` (`DomainServices.cs:1148–1152`) |

---

### Q3 = A, Q4 = A, Q5 = A, Q6 = A

Unchanged from r2 (buffet all keys null; FreeUse wall seconds; whole seconds; `"None"` + null numerics).

**Locked**: **Q1=A Q2=B Q3=A Q4=A Q5=A Q6=A**.

---

## Success Criteria

- Fixture table in `plan.md` §Literal fixtures — every literal test asserts **hand-computed** numbers (BL-R3-2); T1.17/T1.19 assert literals, not only DB equality.
- Full mutant table **M1–M27** in `plan.md` with runtime killer tasks (BL-R3-1).
- PR-R1 merged; diff excludes PR-R1 methods. **F-1** batch directory is best-effort (outside allow-list).
