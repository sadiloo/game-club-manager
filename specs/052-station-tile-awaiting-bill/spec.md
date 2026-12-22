# Feature Specification: Station tile awaiting-bill strip (Issue #24)

**Feature Branch**: `cursor/station-tile-awaiting-bill` (git); SpecKit dir `specs/052-station-tile-awaiting-bill`

**Created**: 2026-12-22

**Status**: Stage 2 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO implementation code**.

**Input**: Issue **#24** (`[PR5 r2] Station tile showing a new session hides an older bill waiting for payment`) — Lane A. Locked `@Ui/Ux` strip + `cpPick` design and Persian copy. Product panel rules: `docs/specs/S3-operator-panel.md` (station grid + bill screen). Spec Kit constitution on this repo is an unfilled template; this round follows the Stage 1/2 briefs, KERNEL-SK / Checkpoint standing rules, and `AGENTS.md` except where those sources override PR handling.

**Base commit (Stage 1/2 branch root)**: `b39e40ce3a81ffae540abd689343bddbec568fa1` (`main`). Stage 2 parent: `51c94ce7b2d76f651a18a1d5bd19b6b36d31bd0f`.

**Classification (planned Stage 3, after `APPROVED: implement specs/052-station-tile-awaiting-bill`)**: **FULL gate**. Behavioural tests. TDD RED→GREEN. DDD (waiting-bill selection in `OperatorGridService`; thin controller). Additive grid JSON only. Zero new `/api/operator/*` routes. Zero migrations. `PackageRemoval*` untouched. Zero invented Persian copy. Zero source-regex proofs.

**Parallel Lane Fence (MANDATORY)**:

- Keep this lane strictly **OFF** `src/GameClub.Server/openapi.json` and **OFF** `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs` (Lane B / PR #142).
- Backward-compatible API only: additive fields on the existing `GET /api/operator/grid` tile payload. Do **not** add any new `/api/operator/*` routes.
- Zero migrations. Zero edits to `PackageRemoval*`.
- Stage 2 (this push): touch **ONLY** `specs/052-station-tile-awaiting-bill/**`.

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/052-station-tile-awaiting-bill/**`

### Stage 3 allow-list (planned; **not implemented this Stage 2 push**)

- `src/GameClub.Server/Operator/OperatorBillService.cs` — `OperatorGridService.GetGridAsync` / waiting-bill selection beside `PickTileSession`
- `src/GameClub.Server/wwwroot/operator/app.js` — `.tile` strip + `cpPick` + `openBillScreen` error/`refreshGrid`
- `src/GameClub.Server/wwwroot/operator/index.html` — `.tile-awaiting-bill-chip` warning styles (phone `max-width: 767px` touch target)
- New behavioural tests under `tests/GameClub.Server.Tests/**` (HTTP grid + jsdom selftest + xUnit wrapper)
- `specs/052-station-tile-awaiting-bill/**`

### Strictly forbidden

- `src/GameClub.Server/openapi.json`, `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs`
- `src/GameClub.Server/Controllers/OperatorControllers.cs` (grid action stays a thin `GetGridAsync` delegate; no new routes)
- `src/GameClub.Server/wwwroot/operator/cp-layer.js` (existing `cpPick` already accepts `title` / `prompt`|`body` / `rows` / `cancelLabel`)
- New `/api/operator/*` routes
- `Data/Migrations/**`, `AppDbContext` model changes
- `PackageRemoval*` (any path)
- Invented Persian UI copy; source-regex proofs; new `Skip=`; sleeps/retries; weakened asserts
- Opening / closing / merging a PR in Stage 2
- Implementation in Stage 2

---

## Goal

On live `main` (`b39e40ce`), `OperatorGridService.PickTileSession` returns **one** non-`Closed` session per station. Priority is `Open` (0) > `Paused` (1) > `BillOpen` (2) > `AwaitingPayment` (3) > `ManualSettle` (4), then newest `StartedAtUtc`. When a station has a newer live session **and** one or more older waiting bills, the `.tile` shows only the live session.

Issue **#24**: a station tile must not hide an older bill still waiting for payment when a newer session is shown; the waiting bill stays reachable from the station tile without depending only on the queue screen or on the new session ending.

Locked behaviour after clarify **2026-12-22 18:33 Tehran**:

1. Active/primary session stays on `.tile`. Tile-body click keeps today’s `onTileClick` path. `PickTileSession` is unchanged.
2. Waiting-bill set (**Q1=B**) = station sessions whose status is `AwaitingPayment` **or** `BillOpen` **and** that have a `PendingBill`. Unresolved `ManualSettle` stays out.
3. Strip set (**Q2=A**, **Q3=C**) = waiting-bill set **minus** the primary displayed session. Show `.tile-awaiting-bill-chip` iff that remaining set is non-empty.
4. Remaining count `=== 1`: strip click opens that bill in `#bill` via `openBillScreen(sessionId)`.
5. Remaining count `>= 2`: strip click opens `cpPick` oldest-first (`StartedAtUtc` asc, `SessionId` asc); row select closes `cpPick` and opens that bill in `#bill`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `b39e40ce3a81ffae540abd689343bddbec568fa1` |
| Feature dir | **PASS** — `specs/052-station-tile-awaiting-bill` |
| Git branch | **PASS** — `cursor/station-tile-awaiting-bill` |
| Goal already met on base? | **NO** — tile renders only `PickTileSession`; no waiting-bill strip |
| Spec Kit installed | **PASS** — `.specify/` present |
| Lane fence vs `openapi.json` / route-drift tests | **PASS** — Stage 2 writes only `specs/052-…/**` |
| Clarify | **PASS** — **0 open**; Q1=B Q2=A Q3=C Q4=B Q5=A Q6=A Q7=A Q8=A locked **2026-12-22 18:33 Tehran** |

### Observed `main` (`b39e40ce`) ground truth (read-only)

| Claim | Confirmed on `b39e40ce` |
| --- | --- |
| Grid route | `OperatorPanelController` `[HttpGet("grid")]` `OperatorControllers.cs:50–51` → `OperatorGridService.GetGridAsync` `OperatorBillService.cs:1227–1398`. Anonymous object list. `GET /api/operator/grid` is **absent** from live `openapi.json`. |
| Session load | Non-`Closed` sessions, include `PendingBill` (`:1254–1258`). Group by `StationId`, keep one session via `PickTileSession` (`:1260–1262`). |
| `PickTileSession` | `:1429–1450`. Status priority then **`StartedAtUtc` descending**. **Unchanged by this feature.** |
| Status map | `Open`→`Playing`, `Paused`→`Paused`, `BillOpen` **or** `AwaitingPayment`→`Waiting for payment`, `ManualSettle`→`Manual settle` (`:1452–1458`). |
| Tile amount | `Playing`/`Paused`: live amount. Else if `PendingBill`: **`PendingBill.CollectibleToman`** (`:1317–1330`). |
| Start vs waiting bill | `StartAsync` blocks `Open`/`Paused`/`BillOpen`/`AwaitingPayment` (`DomainServices.cs:681–690`). **`ManualSettle` is not busy.** Unique index covers only `Open`/`Paused`. |
| Live coexistence | B2: `ManualSettle` + new start (`Pr5ReviewRound1BlockingTests.cs:43–56`). After `ResolveManualSettleAsync`, status `AwaitingPayment`, `ManualSettleReason` cleared (`DomainServices.cs:1057–1103`) so the row leaves the queue (`OperatorBillService.cs:1713–1717`). Newer `Open` then hides that bill on the tile **and** the queue. |
| `#bill` open | `openBillScreen(sessionId)` (`app.js:1508–1522`) → `GET /api/operator/sessions/{sessionId}/bill`. `api()` paints `#error` on failure (`app.js:296–344`). |
| Tile render | `refreshGrid` (`app.js:1126–1195`): `div.tile`, buffet icon `stopPropagation`, `el.onclick = onTileClick`. |
| FSI/PDI helper | `wrapFsi` (`app.js:192–194`) wraps `\u2068` … `\u2069`. |
| `cpPick` F03 | `app.js:774–778`; `renderPickContent` accepts `prompt` **or** `body` (`cp-layer.js:1549–1597`). |
| Persian format helpers | `formatTehranHmFromUtc` (`app.js:941–951`); `pcInternetFormatToman` Persian digits + `٬` (`:4607–4612`). |
| Pending bill | `FrozenAtUtc`, `CollectibleToman` (`Entities.cs:330–367`). Session `StartedAtUtc` (`:90`). |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Open the hidden waiting bill from the station tile (Priority: P1)

An operator has a station whose tile shows a primary session while one remaining `AwaitingPayment` or `BillOpen` bill is hidden. The operator uses the warning strip and opens that bill in `#bill`.

**Why this priority**: Issue #24.

**Independent Test**: Seed primary `Playing` plus one `AwaitingPayment` with pending bill; tile `sessionId` stays the live session; strip click opens the waiting bill; tile-body click still opens session actions.

**Acceptance Scenarios**:

1. **Given** remaining strip count `=== 1`, **When** the operator clicks the strip, **Then** `#bill` opens for that remaining bill’s `sessionId` and `onTileClick` does not run.
2. **Given** the same station, **When** the operator clicks the tile body, **Then** today’s `onTileClick` for the primary session still runs.
3. **Given** remaining strip count `=== 0` (including a primary that is the only waiting bill), **When** the grid renders, **Then** `.tile-awaiting-bill-chip` is absent.

---

### User Story 2 — Pick among several remaining waiting bills (Priority: P1)

When remaining count `>= 2`, the operator opens `cpPick` oldest first, chooses a row, and lands on that bill in `#bill`. Cancel leaves `#bill` unchanged.

**Independent Test**: Seed remaining two waiting bills; strip opens `cpPick` with locked copy; oldest row first; select opens that `sessionId`.

**Acceptance Scenarios**:

1. **Given** remaining count `>= 2`, **When** the operator activates the strip, **Then** `cpPick` opens with locked title/body/cancel and rows ordered by `StartedAtUtc` ascending, then `SessionId` ascending.
2. **Given** that `cpPick` is open, **When** the operator selects a row, **Then** `cpPick` closes and `openBillScreen` runs for that row’s `sessionId`.
3. **Given** that `cpPick` is open, **When** the operator cancels, **Then** no bill is opened.

---

### User Story 3 — Primary tile stays the live session (Priority: P2)

The tile continues to show the primary session’s title, status, amount, game/internet chips, and buffet icon.

**Acceptance Scenarios**:

1. **Given** primary `Playing` plus a waiting bill, **When** the grid renders, **Then** tile `status` remains `Playing` and `sessionId` remains the live session.
2. **Given** primary `Paused` plus a waiting bill, **When** the grid renders, **Then** the strip is present (**Q3=C**) and tile `status` remains `Paused`.
3. **Given** that tile, **When** the operator uses the buffet icon, **Then** buffet still opens and the strip click does not run.

---

### Edge Cases

- **No `Open` session, `>= 2` waiting bills** (**Q2=A**): `PickTileSession` shows one waiting bill as primary. Strip lists **remaining** bills only (`remaining = total - 1`). Remaining `=== 1` → singular strip, direct `#bill`. Remaining `>= 2` → `cpPick` of remaining bills.
- **Primary `Paused`** (**Q3=C**): strip shows when remaining set is non-empty.
- **`BillOpen`** (**Q1=B**): included when it has a `PendingBill` and is not the primary session.
- **Unresolved `ManualSettle`** (**Q1=B**): excluded. After resolve it becomes `AwaitingPayment` and enters the strip set if hidden.
- **Equal `StartedAtUtc`** (**Q6=A**): `SessionId` ascending.
- **Unusable `StartedAtUtc`** (**Q4=B** fallback): use `FrozenAtUtc` for `HH:mm`; if that is also unusable, row title `صورتحساب ⁨{i}⁩` with 1-based oldest-first `{i}` (**Q7=A**). Ordering still uses `StartedAtUtc` then `SessionId`.
- **`GET …/bill` fails after strip/`cpPick`** (**Q8=A**): existing `api()` / `#error` mapping; then `refreshGrid()`. No new Persian.
- Virtual buffet-only tile: `awaitingBills` is `[]`; no strip.
- Idle `Free` / `FreeUse` / `Broken` / `Reserved`: no non-closed sessions ⇒ `awaitingBills` is `[]`.
- Grid poll rebuilds tiles from the latest payload.
- `openapi.json` stays untouched; no new route.

**Usable clock**: a timestamp is usable when it is not `default(DateTime)` / year `< 2000`. `StartedAtUtc` is required on the entity and is usable in normal data.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `GET /api/operator/grid` MUST keep every existing tile field and meaning. MUST add `awaitingBills` (array) on **every** tile object, including idle and buffet-only tiles. MUST NOT add a new `/api/operator/*` route. MUST NOT change `PickTileSession` primary selection.
- **FR-002**: Each `awaitingBills` element MUST be `{ sessionId, startedAtUtc, frozenAtUtc, collectibleToman }` where `collectibleToman` is stored `PendingBill.CollectibleToman` (**Q5=A**), `startedAtUtc` is `PlaySession.StartedAtUtc`, and `frozenAtUtc` is `PendingBill.FrozenAtUtc`.
- **FR-003**: `awaitingBills` MUST contain exactly the remaining strip set: station sessions with status `AwaitingPayment` or `BillOpen`, with a `PendingBill`, excluding the primary displayed session (**Q1=B**, **Q2=A**, **Q3=C**). Unresolved `ManualSettle` MUST NOT appear. Array order MUST be `startedAtUtc` ascending, then `sessionId` ascending (**Q4=B**, **Q6=A**).
- **FR-004**: `.tile` MUST keep showing the primary session (title, status, amount, game/internet chips, buffet icon). Tile-body click MUST keep today’s `onTileClick`.
- **FR-005**: When `awaitingBills.length >= 1`, the UI MUST render `<button type="button" class="tile-awaiting-bill-chip">` at the **bottom** of `.tile`. Warning amber/gold surface, strong warning border, high-contrast text; distinct from Playing green and Danger red. Touch target ≥ 40px desktop and ≥ 44px when viewport width `< 768px`.
- **FR-006**: Strip click / Enter / Space MUST `stopPropagation` so the tile-body handler does not run.
- **FR-007**: Strip MUST be hidden when `awaitingBills.length === 0`.
- **FR-008**: `awaitingBills.length === 1` MUST open that `sessionId` in `#bill` via `openBillScreen`.
- **FR-009**: `awaitingBills.length >= 2` MUST open `cpPick` listing those bills in array order. Selecting a row MUST close `cpPick` and open that bill. Cancel label `انصراف`. `cpPick` body MUST use the locked sentence (pass as `prompt` or `body`; live `cpPick` accepts both).
- **FR-010**: Row title MUST be `جلسهٔ ⁨{زمان}⁩` with Tehran `HH:mm` Persian digits from `startedAtUtc` when usable, else from `frozenAtUtc` when usable, else `صورتحساب ⁨{i}⁩` with 1-based Persian `{i}` (**Q4=B**, **Q7=A**). Trailing MUST be `{مبلغ} تومان` with Persian digits + `٬` from `collectibleToman`.
- **FR-011**: Locked Persian copy MUST be used verbatim, including FSI/PDI around LTR `stationId`, `{n}`, `{زمان}`, and `{i}`. `{n}` is `awaitingBills.length` in Persian digits. No other Persian operator copy may be invented.
- **FR-012**: If `openBillScreen` fails after strip or `cpPick` select, keep existing `api()` / `#error` mapping and immediately `refreshGrid()` (**Q8=A**).
- **FR-013**: Implementation MUST NOT edit `openapi.json`, `OpenApiOperatorRoutesDriftTests.cs`, `OperatorControllers.cs`, `cp-layer.js`, migrations, or `PackageRemoval*`.

### Locked `@Ui/Ux` copy (verbatim)

| Use | Copy |
| --- | --- |
| Strip label, count `=== 1` | `صورتحساب در انتظار پرداخت` |
| Strip label, count `>= 2` | `⁨{n}⁩ صورتحساب در انتظار پرداخت` (example: `۲ صورتحساب در انتظار پرداخت`) |
| Strip `title` & `aria-label`, count `=== 1` | `باز کردن صورتحساب در انتظار پرداخت ایستگاه ⁨{stationId}⁩` |
| Strip `title` & `aria-label`, count `>= 2` | `نمایش ⁨{n}⁩ صورتحساب در انتظار پرداخت ایستگاه ⁨{stationId}⁩` |
| `cpPick` title | `صورتحساب‌های در انتظار پرداخت — ⁨{stationId}⁩` |
| `cpPick` body | `صورتحسابی را که می‌خواهید تسویه کنید انتخاب کنید.` |
| `cpPick` row title | `جلسهٔ ⁨{زمان}⁩` (Tehran `HH:mm`, Persian digits) |
| `cpPick` row title fallback (no time) | `صورتحساب ⁨{i}⁩` |
| `cpPick` row trailing | `{مبلغ} تومان` (Persian digits + `٬`) |
| `cpPick` cancel | `انصراف` |

### Key Entities

- **Station tile payload**: one JSON object per active station from `GET /api/operator/grid`, plus buffet-only virtual tile.
- **`awaitingBills`**: remaining waiting bills for that station, oldest first.
- **Play session**: `Status`, `StartedAtUtc`, `StationId`, optional `PendingBill`.
- **Pending bill**: `FrozenAtUtc`, `CollectibleToman`.
- **`#bill`**: opened by `sessionId`.

---

## Success Criteria *(mandatory)*

- **SC-001**: Primary live session + one remaining waiting bill → one strip activation opens that bill in `#bill`.
- **SC-002**: Remaining count `>= 2` → `cpPick` oldest first; any listed bill opens from the tile.
- **SC-003**: Tile-body click on primary `Playing` / `Paused` still opens session actions.
- **SC-004**: Remaining count `0` → no `.tile-awaiting-bill-chip`.
- **SC-005**: Existing grid consumers still see the same primary `status` / `sessionId` / `amountToman`.
- **SC-006**: Zero new operator routes; zero migrations; `openapi.json` unchanged in this lane.
- **SC-007**: After a failed bill open from the strip, `#error` uses existing mapping and the grid refreshes.

---

## Assumptions

- `#bill` continues to open by session id.
- `PickTileSession` stays as on `b39e40ce`.
- F03 `cpPick` is the dialog pattern; F03 Latin amount digits are not the copy source.
- Stage 3 seeds live ManualSettle → start → resolve for `Open` + `AwaitingPayment`, and DB-inserts `BillOpen` / multi-`AwaitingPayment` rows the start gate would otherwise block.
- Constitution file is unfilled.

---

## Clarifications

### Locked clarify rulings (verbatim) — 2026-12-22 18:33 Tehran

- **Q1 = B (صادق):** Strip set = other `AwaitingPayment` **and** `BillOpen` sessions on the station (both map to `Waiting for payment` and have a pending bill `#bill` can open). Unresolved `ManualSettle` stays out (remains in the manual-settle queue until resolved, after which it becomes `AwaitingPayment` and appears on the strip if hidden).
- **Q2 = A (صادق + @Ui/Ux):** Strip lists only **remaining** waiting bills that are **not** the primary displayed session (`remaining = total - 1`, no duplicate). If `remaining === 1`, singular label and direct `#bill` open; if `remaining >= 2`, `cpPick` listing those remaining bills.
- **Q3 = C (صادق):** Show the strip whenever the waiting-bill set (`Q1=B`) minus the primary displayed session is non-empty (covers `Playing`, `Paused`, and any other non-waiting primary, plus Q2=A when primary is itself one waiting bill and another exists).
- **Q4 = B (بن + @Ui/Ux):** `PlaySession.StartedAtUtc` drives oldest-first ordering and row `HH:mm` (Tehran time, Persian digits) in `جلسهٔ ⁨{زمان}⁩`. Fallback chain: `StartedAtUtc` → `FrozenAtUtc` → `صورتحساب ⁨{i}⁩` (Q7 A).
- **Q5 = A (بن):** Stored `PendingBill.CollectibleToman` for `{مبلغ}` (`{مبلغ} تومان`, Persian digits + `٬`), matching the waiting tile on the grid.
- **Q6 = A (بن):** Tie-break when `StartedAtUtc` timestamps are equal: `SessionId` ascending (stable GUID order).
- **Q7 = A (@Ui/Ux):** `{i}` in fallback `صورتحساب ⁨{i}⁩` is 1-based index in the oldest-first list (`۱` for oldest row, `۲`, …), Persian digits, wrapped in FSI/PDI.
- **Q8 = A (@Ui/Ux):** No new copy. Keep existing `api()` / `#error` mapping on failed `GET …/bill`, then immediately call `refreshGrid()` so the strip updates.

### `/speckit.clarify` — 2026-12-22 (resolved)

**0 open clarify questions.**

| Group | Open count |
| --- | --- |
| BUSINESS | **0** (Q1=B, Q2=A, Q3=C) |
| TECHNICAL | **0** (Q4=B, Q5=A, Q6=A) |
| PERSIAN UI COPY | **0** (Q7=A, Q8=A) |

See [`clarify-questions.md`](./clarify-questions.md). Proceed through `plan.md` → `tasks.md` → `analyze.md`. **STOP before implement.** Do **not** write `APPROVED: implement specs/052-station-tile-awaiting-bill`.
