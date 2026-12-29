# Feature Specification: Hall grid row fields (operator `GET /api/operator/grid`)

**Feature Branch**: `cursor/hall-grid-row-fields` (git); SpecKit dir `specs/066-hall-grid-row-fields`

**Created**: 2026-12-29

**Status**: Stage 2 Spec Kit **r2** — **`specify` + `clarify` (resolved) + `plan` + `tasks`**. **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO implementation code**.

**Input**: Ui/Ux hall spec gap **G-10** — binding brief `/cursor/stores/bot/briefs/hall-grid-row-fields/01-hall.md` (sha256 **`cdffb13aa24af5f85d74970ae6b8455aa60b1aed5793512cdfa167cfe1b4aea1`**), line ~239 and § D-H4 (~306). Server-only additive JSON on the existing operator grid tile payload.

**Base commit (inspected)**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`).

**Classification (planned Stage 3, after `APPROVED: implement specs/066-hall-grid-row-fields`)**: Server **FULL gate** — TDD RED→GREEN, DDD helper (not controller logic). Additive grid JSON only. Zero migrations. `PackageRemoval*` untouched. Zero invented Persian copy. Zero operator `wwwroot` edits in this spec.

---

## Goal

The hall page row design needs per-tile **zone name**, **session start time**, **elapsed active time (`cur`)**, and **prepaid cap fields (`max` / budget)**. Today `GET /api/operator/grid` exposes `groupId`, `groupKind`, `linkedCustomer`, `amountToman`, and `status`, but not `groupName`, top-level `startedAtUtc`, `activeElapsedSeconds`, or prepaid snapshot fields (`prepaidKind`, `prepaidBookedActiveSeconds`, `prepaidAmountBudgetToman`).

Stage 3 adds **read-only** fields on **every** grid tile without renaming, removing, or changing semantics of any existing property.

---

## Parallel lane fences (MANDATORY)

| Fence | Rule |
| --- | --- |
| **PR-R1** | Branch `cursor/batch01-pr-r1-voidasync` edits `OperatorBillService.cs` (`VoidAsync` / C2C). **Implement only after PR-R1 merges** — rebase on `main`, then touch **only** `OperatorGridService` tile construction and **new** `OperatorGridTileRowFields.cs`. |
| **OpenAPI** | No requirement to edit `openapi.json`. |
| **SignalR** | `OperatorHub` pushes **`gridRefresh` only** (no tile bodies). No hub change. |
| **Migrations** | None. |
| **PackageRemoval*** | Untouched. |
| **Money / billing** | Do **not** change money calculations or persist new billing side effects for this feature. Amount-prepaid `max` on the grid uses existing planner/recalculator **math read-only** (see Q1). |

### Stage 2 (this push) — ONLY

- `specs/066-hall-grid-row-fields/**`

### Stage 3 allow-list (planned)

- `src/GameClub.Server/Operator/OperatorBillService.cs` — `OperatorGridService.GetGridAsync` tile objects only
- `src/GameClub.Server/Operator/OperatorGridTileRowFields.cs` (NEW)
- `tests/GameClub.Server.Tests/HallGridRowFieldsGridTests.cs` (NEW)
- `specs/066-hall-grid-row-fields/**`

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Binding brief sha256 | **PASS** — `cdffb13aa24af5f85d74970ae6b8455aa60b1aed5793512cdfa167cfe1b4aea1` |
| Clarify | **PASS** — **0 open**; Q1=A, Q2=B, Q3=A, Q4=A, Q5=A, Q6=A (2026-12-29 04:47 Tehran + develop) |

### Observed `main` ground truth (read-only)

| Claim | Location |
| --- | --- |
| Grid route | `OperatorControllers.cs:66–67` → `OperatorGridService.GetGridAsync` `OperatorBillService.cs:1233–1407` |
| Idle / occupied tile shapes | `OperatorBillService.cs:1284–1319`, `:1357–1390` |
| `PendingBill` clocks | `FrozenAtUtc`, `OpenedAtUtc` `Entities.cs:348–350` |
| Bill open sets clocks | Console open both `= frozenAt` `:593–594`; PC stop `FrozenAtUtc = endUtc`, `OpenedAtUtc = clock.UtcNow` `:896–897` |
| Charge at bill freeze | `billing.BuildChargeAsync(session, bill.FrozenAtUtc, …)` `DomainServices.cs:362` |
| Amount prepaid booked at purchase | `session.PrepaidBookedActiveSeconds = plan.GrantedActiveSeconds` `OperatorPrepaidService.cs:137–138` |
| Amount prepaid recalc (persisted) | `SessionPrepaidRecalculator.RecalcAmountPrepaid` assigns `:95`; called on game `:162`, internet `:168`, transfer, domain segment add `:1105` |
| Active seconds for live play | `BuildCharge(…).TotalActiveSeconds` `OperatorPrepaidService.cs:196–200` |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Playing row fields (P1)

**Acceptance**:

1. `groupName` = station group `Name`; `startedAtUtc` = session `StartedAtUtc`.
2. `activeElapsedSeconds` = `TotalActiveSeconds` from `BuildCharge` at grid `now` (**Q5=A**).
3. Legacy fields unchanged.

### User Story 2 — Paused, FreeUse, waiting, manual (P1)

**Acceptance**:

1. **Paused**: same charge semantics as Playing at `now` (**Q5=A**); pause intervals excluded.
2. **FreeUse**: wall seconds since `StartedAtUtc`, no no-contact cap (**Q4=A**).
3. **Idle Free / Broken / Reserved**: `activeElapsedSeconds` **null**.
4. **Waiting for payment** / **Manual settle** (**Q2=B**): `activeElapsedSeconds` **non-null**, **frozen** — does not increase when grid `now` advances (see § Clarifications Q2).
5. Behavioural tests required for Playing, Paused, FreeUse (Ben); plus frozen waiting/manual and amount-prepaid max cases below.

### User Story 3 — Prepaid snapshot (P2)

**Acceptance**:

1. **Duration** prepaid: entity `prepaidBookedActiveSeconds` on tile.
2. **Amount** prepaid (**Q1=A**): tile `prepaidBookedActiveSeconds` = granted active seconds equivalent to budget at current station rate (**read-only** compute; see Q1); UI `hh:mm` + U+200E is front-end only.
3. No prepaid session (**Q6=A**): `prepaidKind: "None"`, both numeric fields **null** (including buffet tile **Q3=A**).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001** – **FR-006**: As in r1 (additive six fields; DDD helper; PR-R1 gate).
- **FR-007**: Playing/Paused elapsed: `BuildCharge` at grid `now`, whole seconds (**Q5=A**).
- **FR-008**: Waiting/Manual frozen elapsed per **Q2=B** (see Clarifications).
- **FR-009**: Amount prepaid `prepaidBookedActiveSeconds` on grid = read-only grant recompute at grid `now` without new persistence or money-path changes (**Q1=A**).
- **FR-010**: FreeUse elapsed per **Q4=A**; buffet all new keys present, values null (**Q3=A**).

---

## Clarifications

### `/speckit.clarify` — 2026-12-29 (resolved)

#### Q1 = A — Amount-prepaid `max` in hall row `cur / max`

**Source**: Ui/Ux via Ben, **2026-12-29 04:47** (recorded in `01-hall.md` `cdffb13a`, § D-H4).

**Verbatim ruling**: For an amount prepaid session, `max` is the active time equivalent to the prepaid amount at that station's rate. If the rate changes mid-session, the server recomputes it. Display is hh:mm with U+200E (front-end concern; the server sends seconds).

**Code investigation (Amount `PrepaidBookedActiveSeconds`)**:

| When | Behaviour | File:line |
| --- | --- | --- |
| Initial amount prepaid book | Set once from `PrepaidPlanner.ForAmountFromSegments` → `plan.GrantedActiveSeconds` | `OperatorPrepaidService.cs:108–113`, `:137–138` |
| Mid-session rate/game/internet/transfer | **Persisted** recalc overwrites `session.PrepaidBookedActiveSeconds` | `SessionPrepaidRecalculator.RecalcAmountPrepaid` `:74–95`; callers `SessionGameSupport.cs:162`, `SessionInternetSupport.cs:168`, `DomainServices.cs:1105`, `SessionTransfer.cs:198–202` |

**Stage 3 plan**: Recomputing on rate change is **not new billing behaviour** (entity already updates on those paths). For **grid display only**, compute amount-prepaid **`prepaidBookedActiveSeconds`** with the **same planner/recalculator algorithm read-only** at grid `now` (no `SaveChanges`, no money calculation changes). Duration prepaid continues to emit stored booked seconds. **RED tests**: rate unchanged → stable max; mid-session game-rate change → max changes; budget partially used → `cur` < `max` with both seconds consistent with billing charge at `now`.

---

#### Q2 = B — Frozen elapsed on waiting / manual tiles

**Source**: Ui/Ux via Ben, **2026-12-29 04:47**.

**Verbatim ruling**: On Waiting-for-payment and Manual-settle tiles, `activeElapsedSeconds` is non-null and FROZEN at the moment the bill was opened (no max on the front end; colour `--cp-muted` is front-end only).

**Bill-open timestamp (file:line)**:

- `PendingBillEntity.OpenedAtUtc` — `Entities.cs:350`
- Set when bill created: e.g. `OpenedAtUtc = frozenAt` on console bill open `OperatorBillService.cs:593–594`; PC/machine stop `FrozenAtUtc = endUtc`, `OpenedAtUtc = clock.UtcNow.UtcDateTime` `OperatorBillService.cs:896–897`, `:925–926`

**Active-second freeze for billing** uses **`PendingBill.FrozenAtUtc`** (`Entities.cs:348`) with `BuildChargeAsync(session, bill.FrozenAtUtc, …)` `DomainServices.cs:362`.

**Stage 3 plan**:

- **`Waiting for payment`** / **`BillOpen`** with `PendingBill`: `activeElapsedSeconds` = `TotalActiveSeconds` from `BuildCharge(session, pendingBill.FrozenAtUtc, …)` — constant across grid polls as `now` advances.
- **`Manual settle`** primary **without** `PendingBill`: freeze at last operational checkpoint — `BuildCharge(session, session.LastCheckpointUtc ?? session.StartedAtUtc, …)` (session still live in queue; no bill-open clock yet). **RED test**: reject-checkpoint → `Manual settle` tile; advance `IClock`; elapsed unchanged.

---

#### Q3 = A — Buffet-only virtual tile

**Source**: Ben, **2026-12-29 04:47** (technical).

**Verbatim ruling**: The buffet-only tile has every new key present and null.

---

#### Q4 = A — FreeUse elapsed

**Source**: develop (technical).

**Verbatim ruling**: FreeUse uses whole seconds of wall time since `StartedAtUtc`, with no no-contact cap.

---

#### Q5 = A — Session elapsed unit

**Source**: develop.

**Verbatim ruling**: Whole seconds, exactly `TotalActiveSeconds` from `BuildCharge` at grid `now`.

---

#### Q6 = A — No prepaid shape

**Source**: develop.

**Verbatim ruling**: Always `prepaidKind: "None"` with both numeric fields null when there is no prepaid.

**Locked summary**: **Q1=A Q2=B Q3=A Q4=A Q5=A Q6=A**.

---

## Success Criteria

- RED → GREEN `HallGridRowFieldsGridTests` including frozen-elapsed, amount-max recompute, buffet nulls, `None` prepaid shape.
- Mutants in `plan.md` killed behaviourally.
- PR-R1 merged before product edits.
