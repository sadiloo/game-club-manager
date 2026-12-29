# Feature Specification: Hall grid row fields (operator `GET /api/operator/grid`)

**Feature Branch**: `cursor/hall-grid-row-fields` (git); SpecKit dir `specs/066-hall-grid-row-fields`

**Created**: 2026-12-29

**Status**: Stage 2 Spec Kit — **`specify` + `clarify` (open questions) + `plan` + `tasks`**. **STOP before implement**. **NO PR**. **NO implementation code**.

**Input**: Ui/Ux hall spec gap **G-10** — brief `/cursor/stores/bot/briefs/hall-grid-row-fields/01-hall.md` (sha256 `bdbe3daaaba3fe4291c06790db50a62d552edbb802944f90bd9997dbbefef19d`), line ~239 and row anatomy (customer name, time `cur / max`, zone name). Server-only additive JSON on the existing operator grid tile payload.

**Base commit (inspected)**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`).

**Classification (planned Stage 3, after `APPROVED: implement specs/066-hall-grid-row-fields` and clarify answers merged)**: Server **FULL gate** for new behaviour — TDD RED→GREEN, DDD helper (not controller logic). Additive grid JSON only. Zero migrations. `PackageRemoval*` untouched. Zero invented Persian copy. Zero operator `wwwroot` edits in this spec (hall UI consumes API later).

---

## Goal

The hall page row design needs per-tile **zone name**, **session start time**, **elapsed active time (`cur`)**, and **prepaid cap fields (`max` / budget)**. Today `GET /api/operator/grid` exposes `groupId`, `groupKind`, `linkedCustomer`, `amountToman`, and `status`, but not `groupName`, top-level `startedAtUtc`, `activeElapsedSeconds`, or prepaid snapshot fields (`prepaidKind`, `prepaidBookedActiveSeconds`, `prepaidAmountBudgetToman`).

Stage 3 (after approval + clarify lock) adds **read-only** fields on **every** grid tile (idle `Free` / `Broken` / `Reserved`, `FreeUse`, `Playing`, `Paused`, `Waiting for payment`, `Manual settle`, buffet virtual tile) without renaming, removing, or changing semantics of any existing property.

---

## Parallel lane fences (MANDATORY)

| Fence | Rule |
| --- | --- |
| **PR-R1** | Branch `cursor/batch01-pr-r1-voidasync` edits `OperatorBillService.cs` (`VoidAsync` / C2C). **Implement this spec only after PR-R1 merges** — rebase on `main`, then touch **only** `OperatorGridService` tile object construction and a **new** helper file (see `plan.md`). |
| **OpenAPI** | No requirement to edit `openapi.json` (grid remains absent from live openapi today). Do not block on Lane B drift tests. |
| **SignalR** | `OperatorHub` pushes **`gridRefresh` only** (no tile bodies). Clients refetch `GET /api/operator/grid`; no hub payload change. |
| **Migrations** | None. |
| **PackageRemoval*** | Untouched. |

### Stage 2 (this push) — ONLY

- `specs/066-hall-grid-row-fields/**`

### Stage 3 allow-list (planned; not this push)

- `src/GameClub.Server/Operator/OperatorBillService.cs` — `OperatorGridService.GetGridAsync` tile anonymous objects only
- `src/GameClub.Server/Operator/OperatorGridTileRowFields.cs` (NEW) — pure helpers for row fields
- `tests/GameClub.Server.Tests/HallGridRowFieldsGridTests.cs` (NEW) — HTTP grid contract tests
- `specs/066-hall-grid-row-fields/**`

### Strictly forbidden (Stage 3)

- Edits outside allow-list (especially `VoidAsync`, C2C, unrelated `OperatorBillService` methods)
- `OperatorControllers.cs` (grid stays `Ok(await grid.GetGridAsync(ct))`)
- `OperatorHub.cs` tile payloads (N/A — event-only today)
- `Data/Migrations/**`, `wwwroot/**`
- `PackageRemoval*`
- Opening / closing / merging a PR without explicit approval

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Feature dir | **PASS** — `specs/066-hall-grid-row-fields` |
| Git branch | **PASS** — `cursor/hall-grid-row-fields` |
| Goal already met on base? | **NO** — tile builder omits `groupName`, `activeElapsedSeconds`, top-level prepaid fields |
| Spec Kit installed | **PASS** — `.specify/` present |
| Clarify | **OPEN** — see `clarify-questions.md` (agent did not answer) |

### Observed `main` (`8817b74f`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Grid route | `OperatorPanelController` `[HttpGet("grid")]` `OperatorControllers.cs:66–67` → `OperatorGridService.GetGridAsync` `OperatorBillService.cs:1233–1407` |
| Stations load | `Include(s => s.Group)` `OperatorBillService.cs:1239–1243` |
| Idle tile keys | `id`, `name`, `groupId`, `groupKind`, `status`, `freeUse.startedAtUtc` (nested), internet/kiosk fields, `awaitingBills` — **no** `groupName`, **no** top-level `startedAtUtc`, **no** prepaid fields, **no** `activeElapsedSeconds` (`:1284–1319`) |
| Occupied tile keys | Same group ids + `linkedCustomer`, `sessionId`, `amountToman`, `status`, `awaitingBills`, etc. — **no** row-field additions (`:1357–1390`) |
| FreeUse | Idle path with `status=="FreeUse"`; `freeUse` object carries `startedAtUtc` (`:1299–1306`) |
| Session start | `PlaySessionEntity.StartedAtUtc` `Entities.cs:90` |
| Prepaid entity | `PrepaidKind`, `PrepaidBookedActiveSeconds`, `PrepaidAmountBudgetToman` `Entities.cs:110–115` |
| Group name | `StationGroupEntity.Name` `Entities.cs:34` (navigation already loaded) |
| Active seconds precedent | `OperatorPrepaidService.ActivePlaySecondsAsync` uses `billing.BuildCharge(…).TotalActiveSeconds` (`OperatorPrepaidService.cs:196–200`) — pause-excluding active play time |
| SignalR | `OperatorHub.GridRefreshEvent = "gridRefresh"`; `NotifyGridRefreshAsync` sends **event name only** `OperatorHub.cs:5–18` |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Hall row shows zone and elapsed time for a playing PC (Priority: P1)

An operator opens the hall view (future UI). A `Playing` tile must expose the station group display name and how much **active** time has elapsed on the current session so the row can render `cur / max` without extra round-trips.

**Why this priority**: G-10 blocks hall row layout.

**Independent Test**: HTTP `GET /api/operator/grid` after seeding one `Open` session with known `StartedAtUtc`, pauses, and group name — assert additive fields on that tile.

**Acceptance Scenarios** (pending clarify for `max` on amount-prepaid):

1. **Given** a `Playing` tile, **When** grid is fetched, **Then** `groupName` equals the station group’s `Name`, `startedAtUtc` equals session `StartedAtUtc`, and `activeElapsedSeconds` is a non-null integer consistent with billing active seconds at grid `now` (see plan).
2. **Given** the same tile, **When** JSON is parsed, **Then** all legacy fields (`status`, `amountToman`, `linkedCustomer`, `groupId`, …) are unchanged in value and presence.

---

### User Story 2 — Paused and FreeUse tiles expose elapsed time (Priority: P1)

Ben’s explicit test ask: **`activeElapsedSeconds` must be behaviourally tested** for `Playing`, `Paused`, and `FreeUse`. Idle `Free` / `Broken` / `Reserved` must expose `activeElapsedSeconds: null` (see clarify for exact JSON shape).

**Independent Test**: Three grid fixtures or clock-controlled tests with injectable `IClock`.

**Acceptance Scenarios**:

1. **Given** `Paused` with an open pause interval, **When** grid is fetched, **Then** `activeElapsedSeconds` excludes time after pause start (same active-second definition as playing).
2. **Given** `FreeUse` on a station, **When** grid is fetched, **Then** `activeElapsedSeconds` is non-null (definition per locked clarify answer).
3. **Given** idle `Free`, **When** grid is fetched, **Then** `activeElapsedSeconds` is null.

---

### User Story 3 — Prepaid snapshot on session tiles (Priority: P2)

Hall row `cur / max` for prepaid sessions needs `prepaidKind`, `prepaidBookedActiveSeconds`, and `prepaidAmountBudgetToman` on the grid tile.

**Acceptance Scenarios**:

1. **Given** a duration prepaid `Playing` session, **When** grid is fetched, **Then** `prepaidKind` is `"Duration"`, `prepaidBookedActiveSeconds` matches the entity, and `prepaidAmountBudgetToman` is null unless set on entity.
2. **Given** a non-prepaid idle tile, **When** grid is fetched, **Then** prepaid fields follow the locked clarify serialization for `None`.

---

### Edge Cases

- Station with missing `Group` navigation (should not happen for active stations) — `groupName` per clarify.
- Buffet-only virtual tile — group/prepaid/elapsed defaults per clarify.
- Grid `now` comes from `IClock.UtcNow` already used in `GetGridAsync` (`OperatorBillService.cs:1235`) — elapsed must use the same instant for all tiles in one response.
- **Waiting for payment** / **Manual settle** primary tiles — elapsed null unless clarify overrides.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Add `groupName` (string or null) on every tile from `station.Group?.Name`.
- **FR-002**: Add `startedAtUtc` (ISO-8601 UTC or null) on every tile — session `StartedAtUtc` for occupied session tiles; FreeUse tile uses kiosk free-use `StartedAtUtc`; idle/buffet per clarify.
- **FR-003**: Add `activeElapsedSeconds` (nullable integer) on every tile — computed server-side at grid `now`; **must be tested** for `Playing`, `Paused`, `FreeUse`; **null** for `Free`, `Broken`, `Reserved` (and other statuses per clarify).
- **FR-004**: Add `prepaidKind`, `prepaidBookedActiveSeconds`, `prepaidAmountBudgetToman` on every tile — copied from the displayed session when present; idle/FreeUse/buffet per clarify.
- **FR-005**: No existing field renamed, removed, or changed in meaning or type.
- **FR-006**: Field computation lives in a dedicated helper (`OperatorGridTileRowFields` or equivalent), not in `OperatorPanelController`.
- **FR-007**: Reuse billing active-second semantics for session tiles where clarify selects charge-based elapsed (align with `OperatorPrepaidService.ActivePlaySecondsAsync` pattern).
- **FR-008**: Implement only after **PR-R1** merges; rebase before coding.

### Key Entities

- `StationEntity` + `StationGroupEntity` (group name)
- `PlaySessionEntity` (start, prepaid fields, pauses, segments)
- `KioskFreeUseEntity` / `OpenFreeUseView` (FreeUse start)

---

## Clarifications

### `/speckit.clarify` — 2026-12-29 (open)

**OPEN questions** are listed in `clarify-questions.md`. The agent **did not** select options. Stage 3 implement waits for BUSINESS answers (owner) and TECHNICAL answers (develop/Ben) to be recorded in this section and in `plan.md`.

---

## Success Criteria

- All clarify questions answered and copied into this file.
- RED grid tests fail on base for missing/wrong fields; GREEN after allow-list implementation.
- Mutants in `plan.md` killed by behavioural tests (no source-regex proofs).
- `scripts/agent/test.sh` filter for `HallGridRowFields` green; full `test.sh all` at Stage 3 completion.
- No hub change required (documented: refresh-only).