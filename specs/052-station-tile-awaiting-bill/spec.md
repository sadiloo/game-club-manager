# Feature Specification: Station tile awaiting-bill strip (Issue #24)

**Feature Branch**: `cursor/station-tile-awaiting-bill` (git); SpecKit dir `specs/052-station-tile-awaiting-bill`

**Created**: 2026-12-22

**Status**: Stage 1 Spec Kit — **`specify` + `clarify`**. **Open clarify questions remain.** **STOP.** Do **not** run `plan` / `tasks` / `analyze`. **NO implementation.** **NO PR**.

**Input**: Issue **#24** (`[PR5 r2] Station tile showing a new session hides an older bill waiting for payment`) — Lane A. Locked `@Ui/Ux` strip + `cpPick` design and Persian copy from the Stage 1 brief. Product panel rules: `docs/specs/S3-operator-panel.md` (station grid + bill screen). Spec Kit constitution on this repo is an unfilled template; this round follows the Stage 1 brief, KERNEL-SK / Checkpoint standing rules, and `AGENTS.md` except where those sources override PR handling.

**Base commit (Stage 1 branch root)**: `b39e40ce3a81ffae540abd689343bddbec568fa1` (`main`).

**Classification (planned Stage 3, after clarify + `APPROVED: implement specs/052-station-tile-awaiting-bill`)**: **FULL gate**. Behavioural tests. TDD RED→GREEN. DDD (waiting-bill selection in grid service; thin controller). Additive grid JSON only. Zero new `/api/operator/*` routes. Zero migrations. `PackageRemoval*` untouched. Zero invented Persian copy. Zero source-regex proofs.

**Parallel Lane Fence (MANDATORY)**:

- Keep this lane strictly **OFF** `src/GameClub.Server/openapi.json` and **OFF** `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs` (Lane B / PR #142).
- Backward-compatible API only: additive fields on the existing `GET /api/operator/grid` tile payload. Do **not** add any new `/api/operator/*` routes.
- Zero migrations. Zero edits to `PackageRemoval*`.
- Stage 1 (this push): touch **ONLY** `specs/052-station-tile-awaiting-bill/**`.

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/052-station-tile-awaiting-bill/**`

### Stage 3 allow-list (planned; **not implemented this Stage 1 push**; frozen only after clarify)

- `src/GameClub.Server/Operator/OperatorBillService.cs` — `OperatorGridService.GetGridAsync` / waiting-bill selection beside `PickTileSession`
- `src/GameClub.Server/wwwroot/operator/app.js` — `.tile` strip + `cpPick` + `openBillScreen`
- `src/GameClub.Server/wwwroot/operator/index.html` — `.tile-awaiting-bill-chip` warning styles (and phone `max-width` 767px touch target)
- `src/GameClub.Server/wwwroot/operator/cp-layer.js` — **only if** existing `cpPick` cannot host the locked dialog without a change
- New behavioural tests under `tests/GameClub.Server.Tests/**`
- `specs/052-station-tile-awaiting-bill/**`

### Strictly forbidden

- `src/GameClub.Server/openapi.json`, `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs`
- New `/api/operator/*` routes
- `Data/Migrations/**`, `AppDbContext` model changes
- `PackageRemoval*` (any path)
- Invented Persian UI copy; source-regex proofs; new `Skip=`; sleeps/retries; weakened asserts
- Opening / closing / merging a PR in Stage 1
- Implementation, `plan.md`, `tasks.md`, `analyze.md` while clarify questions remain open

---

## Goal

On live `main` (`b39e40ce`), `OperatorGridService.PickTileSession` returns **one** non-`Closed` session per station. Priority is `Open` (0) > `Paused` (1) > `BillOpen` (2) > `AwaitingPayment` (3) > `ManualSettle` (4), then newest `StartedAtUtc`. When a station has a newer live session **and** one or more older waiting bills, the `.tile` shows only the live session. The operator cannot open the hidden bill from the tile.

Issue **#24** expected behaviour: a station tile must not hide an older bill still waiting for payment when a newer session is shown; the waiting bill stays reachable from the station tile without depending only on the queue screen or on the new session ending.

Locked `@Ui/Ux` direction (copy frozen; remaining product/tech gaps in § Clarifications):

1. Active session stays primary on `.tile`. Tile-body click keeps today’s `onTileClick` path.
2. When the station also has waiting bill(s) that are **not** the primary displayed session, render a full-width warning `<button type="button" class="tile-awaiting-bill-chip">` at the **bottom** of `.tile`.
3. `count === 1`: strip click opens that waiting bill in `#bill` via existing `openBillScreen(sessionId)`.
4. `count >= 2`: strip click opens `cpPick` (same `cp-layer.js` pattern as F03 wallet-correct), oldest first; row select closes `cpPick` and opens that bill in `#bill`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `b39e40ce3a81ffae540abd689343bddbec568fa1` |
| Feature dir | **PASS** — `specs/052-station-tile-awaiting-bill` |
| Git branch | **PASS** — `cursor/station-tile-awaiting-bill` |
| Goal already met on base? | **NO** — tile renders only `PickTileSession`; no waiting-bill strip |
| Spec Kit installed | **PASS** — `.specify/` present (`integration: none`; KERNEL-SK manual gates) |
| Lane fence vs `openapi.json` / route-drift tests | **PASS** — Stage 1 writes only `specs/052-…/**` |
| Clarify | **OPEN** — see `clarify-questions.md`. Stage 2 **not** started |

### Observed `main` (`b39e40ce`) ground truth (read-only)

| Claim | Confirmed on `b39e40ce` |
| --- | --- |
| Grid route | `OperatorPanelController` `[HttpGet("grid")]` `OperatorControllers.cs:50–51` → `OperatorGridService.GetGridAsync` `OperatorBillService.cs:1227–1398`. Payload is an anonymous object list, not a named DTO type. `GET /api/operator/grid` is **absent** from live `openapi.json` (Lane B owns that file). |
| Session load | Non-`Closed` sessions, include `PendingBill` / `Customer` / `CurrentGameTitle` (`:1254–1258`). Group by `StationId`, keep **one** session via `PickTileSession` (`:1260–1262`). Other sessions on that station are dropped from the tile payload. |
| `PickTileSession` | `:1429–1450`. One session → return it. Else order by status priority then **`StartedAtUtc` descending**. |
| Status map | `Open`→`Playing`, `Paused`→`Paused`, `BillOpen` **or** `AwaitingPayment`→`Waiting for payment`, `ManualSettle`→`Manual settle` (`:1452–1458`). |
| Tile amount | `Playing`/`Paused`: live amount. Else if `PendingBill` present: **`PendingBill.CollectibleToman`** (`:1317–1330`). `ManualSettle` has no pending bill until resolve. |
| Start vs waiting bill | `SessionService.StartAsync` rejects start when the station has `Open` / `Paused` / `BillOpen` / **`AwaitingPayment`** (`DomainServices.cs:681–690`). **`ManualSettle` is not in that busy set.** Unique index `ux_sessions_station_active` covers only `Open`/`Paused` (`20261104135857_Step2Pr4Review1.cs:74–76`). |
| Live coexistence path | B2 test `b2_grid_returns_200_when_manual_settle_and_new_session_share_station` (`Pr5ReviewRound1BlockingTests.cs:43–56`): rejected checkpoint → `ManualSettle`, then `POST …/start` succeeds. `ResolveManualSettleAsync` then creates a PC pending bill, sets `AwaitingPayment`, and **clears** `ManualSettleReason` (`DomainServices.cs:1057–1103`). Queue lists `ManualSettle` **or** (`AwaitingPayment` **and** `ManualSettleReason != null`) (`OperatorBillService.cs:1713–1717`). After resolve, that waiting bill **leaves the queue**. If a newer `Open` session is still on the station, `PickTileSession` keeps the `Open` session and the waiting bill is hidden from **both** the tile and the queue. |
| Issue #24 text | I5 names `Open` + `AwaitingPayment`. B2 names `ManualSettle` + new session. Brief §2 names `Open` + older `AwaitingPayment`. |
| `#bill` open | `openBillScreen(sessionId)` (`app.js:1508–1522`) sets `selectedSessionId` and `GET /api/operator/sessions/{sessionId}/bill` (`OperatorControllers.cs:179–181`). There is no bill-id route. Tile `Waiting for payment` click already calls `openBillScreen(t.sessionId)` (`app.js:1549–1551`). `Manual settle` click goes to `refreshManualSettle()`, not `#bill` (`:1553–1555`). |
| Tile render | `refreshGrid` builds `div.tile` (`app.js:1132–1194`): station id, status, `amountToman` as Latin `String(...)`, game/internet chips, buffet icon with `stopPropagation`. `el.onclick = () => onTileClick(t)`. No strip today. |
| `cpPick` F03 | `walletCorrectTopUp` (`app.js:774–778`) uses `cpPick({ title, prompt, rows, cancelLabel: "انصراف" })`. `cpPick` / `renderPickContent` (`cp-layer.js:1549–1649`) reads `options.prompt` **or** `options.body`; rows use `title` / optional `subtitle` / `trailing`; cancel default `انصراف`. F03 trailing currently interpolates Latin `currentAmountToman`. |
| Time / money helpers already on panel | `fmtTehran` / `formatTehranHmFromUtc` (`app.js:236–244`, `:941–951`) use `fa-IR` + `Asia/Tehran`. `ss14FmtToman` uses `toLocaleString("fa-IR")` (`:4083–4088`). `pcInternetFormatToman` forces Persian digits + `٬` (`:4607–4612`). |
| Pending bill clocks | `PendingBillEntity`: `FrozenAtUtc`, `OpenedAtUtc`, `CollectibleToman`, `UnroundedPayableToman` (`Entities.cs:330–367`). Session: `StartedAtUtc`, `EndedAtUtc` (`:90–92`). Bill detail JSON exposes `frozenAtUtc` and recomputed `collectibleToman` (`OperatorBillService.cs:1030–1078`). Buffet line add/remove on a session with a pending bill refreshes stored pending amounts (`OperatorBuffetServices.cs:774–785`). |
| BillOpen | Console `OpenConsoleBillAsync` sets `BillOpen` + pending bill (`OperatorBillService.cs:565–609`). Start is blocked while `BillOpen`. Brief strip text names `AwaitingPayment` only. |
| Transfer | Target busy check includes `AwaitingPayment` / `BillOpen` (`SessionTransfer.cs:294–305`). |
| Existing grid tests | Several HTTP tests read `/api/operator/grid` (`S3OperatorPanelAcceptanceTests`, PC-internet grid tests, B2). **No** test asserts a waiting-bill strip or extra sessions on the tile payload. |
| `cp-layer.js` `cpPick` public options | Documented in shipped F03 usage; S51-04 contract listed `cpPick({ title, body?, items, emptyText })`. Live code uses `prompt` / `rows`. |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Open the hidden waiting bill from the station tile (Priority: P1)

An operator has a station whose tile shows a live session while an older bill on that same station is still waiting for payment. The operator uses a warning strip on the tile and opens that bill in `#bill` without using the queue screen and without waiting for the live session to end.

**Why this priority**: This is Issue #24.

**Independent Test**: Seed a station with a primary live session plus one older waiting bill; confirm the tile still shows the live session; click the strip; `#bill` shows that waiting bill’s session.

**Acceptance Scenarios**:

1. **Given** station `PC-E` has primary session status shown on the tile **and** exactly one older waiting bill that is not that primary session, **When** the operator clicks the strip, **Then** `#bill` opens for that waiting bill’s `sessionId` and the tile-body click path is not fired.
2. **Given** the same station, **When** the operator clicks the tile body (not the strip), **Then** today’s `onTileClick` behaviour for the primary session still runs.
3. **Given** a station with **zero** waiting bills besides the primary displayed session, **When** the grid renders, **Then** `.tile-awaiting-bill-chip` is absent.

---

### User Story 2 — Pick among several waiting bills (Priority: P1)

When more than one waiting bill is in the strip’s set, the operator opens a `cpPick` list (oldest first), chooses a row, and lands on that bill in `#bill`. Cancel leaves `#bill` unchanged.

**Why this priority**: Brief §3 locks the 1-vs-many split.

**Independent Test**: Seed two waiting bills in the strip set; click the strip; confirm `cpPick` lists both oldest first; select the older row; `#bill` opens that session.

**Acceptance Scenarios**:

1. **Given** strip count `>= 2`, **When** the operator activates the strip, **Then** `cpPick` opens with the locked title/body/cancel copy and rows oldest first.
2. **Given** that `cpPick` is open, **When** the operator selects a row, **Then** `cpPick` closes and `openBillScreen` runs for that row’s `sessionId`.
3. **Given** that `cpPick` is open, **When** the operator cancels, **Then** no bill is opened.

---

### User Story 3 — Primary tile stays the live session (Priority: P2)

The tile continues to show the primary session’s title, status, amount, game/internet chips, and buffet icon. The strip is warning-toned and does not replace Playing / Paused / Danger visuals.

**Why this priority**: Brief §3.1 locks primary-session display.

**Independent Test**: With a live `Playing` primary and one waiting bill, assert tile `status` / `sessionId` / `amountToman` still belong to the live session, and the strip is present.

**Acceptance Scenarios**:

1. **Given** primary `Playing` plus a waiting bill, **When** the grid renders, **Then** tile `status` remains `Playing` and `sessionId` remains the live session.
2. **Given** that tile, **When** the operator uses the buffet icon, **Then** buffet still opens and the strip click does not run.

---

### Edge Cases

- Station with **no** `Open` session and **`>= 2` `AwaitingPayment` bills**: `PickTileSession` currently shows one of them as primary. Whether the strip lists the remaining bill(s), all waiting bills, or stays hidden is **[NEEDS CLARIFICATION: Q2]**.
- Primary `Paused` (console) plus older waiting bill(s): brief text says “active `Open` session”. Whether the strip appears is **[NEEDS CLARIFICATION: Q3]**.
- `BillOpen` and unresolved `ManualSettle` beside a newer live session: brief names `AwaitingPayment`; live “Waiting for payment” includes `BillOpen`; Issue #24 B2 names `ManualSettle`. Membership of the strip set is **[NEEDS CLARIFICATION: Q1]**.
- Two waiting bills with the same ordering timestamp: tie-break is **[NEEDS CLARIFICATION: Q6]**.
- Waiting bill with no usable clock for `HH:mm`: locked fallback row title `صورتحساب ⁨{i}⁩`. Index origin is **[NEEDS CLARIFICATION: Q7]**.
- Strip click after the waiting bill was settled on another poll: operator-visible failure copy is **[NEEDS CLARIFICATION: Q8]**.
- Virtual buffet-only tile (`id` buffet station, `sessionId` null): no station sessions; strip stays hidden.
- Idle `Free` / `FreeUse` / `Broken` / `Reserved` tiles: live start/transfer rules keep `AwaitingPayment` from sharing a station with a new start; if a waiting bill is the only non-closed session, `PickTileSession` already surfaces it as primary `Waiting for payment`.
- Grid poll (`refreshGrid` → `replaceChildren`): strip must be re-created from the latest tile payload.
- `openapi.json` is off-limits; additive grid fields must not require a new route.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `GET /api/operator/grid` MUST keep every existing tile field and meaning. Waiting-bill data MUST be additive fields on that same tile payload. MUST NOT add a new `/api/operator/*` route.
- **FR-002**: `.tile` MUST keep showing the primary session chosen by today’s `PickTileSession` rules (title, status, amount, game/internet chips, buffet icon). Tile-body click MUST keep today’s `onTileClick` behaviour.
- **FR-003**: When the station has waiting bill(s) that belong in the strip set and are not the primary displayed session, the UI MUST render `<button type="button" class="tile-awaiting-bill-chip">` at the bottom of `.tile`. The strip MUST use warning (amber/gold) tone, distinct from Playing green and Danger red. Touch target MUST be ≥ 40px on desktop and ≥ 44px below 768px width.
- **FR-004**: Strip click / Enter / Space MUST call `stopPropagation` so the tile-body handler does not run.
- **FR-005**: Strip MUST be hidden when the strip-set count is `0`. Strip MUST NOT duplicate a primary tile whose own state is already the single waiting bill in that set.
- **FR-006**: Strip count `=== 1` MUST open that waiting bill in `#bill` through existing `openBillScreen(sessionId)` (`GET /api/operator/sessions/{sessionId}/bill`).
- **FR-007**: Strip count `>= 2` MUST open `cpPick` listing the strip-set bills **oldest first**. Selecting a row MUST close `cpPick` and open that bill in `#bill`. Cancel MUST use locked label `انصراف`.
- **FR-008**: Which session statuses belong in the strip set is **[NEEDS CLARIFICATION: Q1 — `AwaitingPayment` only vs also `BillOpen` vs also unresolved `ManualSettle`]**.
- **FR-009**: When the primary tile is itself a waiting bill and other waiting bills exist on the same station, strip visibility and count are **[NEEDS CLARIFICATION: Q2]**.
- **FR-010**: Whether a primary `Paused` session shows the strip is **[NEEDS CLARIFICATION: Q3]**.
- **FR-011**: The clock used for oldest-first order and for row title Tehran `HH:mm` is **[NEEDS CLARIFICATION: Q4]**.
- **FR-012**: The toman value shown as `{مبلغ}` on each `cpPick` row is **[NEEDS CLARIFICATION: Q5]**.
- **FR-013**: Ordering tie-break when the Q4 clock values are equal is **[NEEDS CLARIFICATION: Q6]**.
- **FR-014**: Locked Persian copy in § Locked `@Ui/Ux` copy MUST be used verbatim (Persian digits, `٬`, FSI/PDI `⁨...⁩` around LTR station ids). No other Persian operator copy may be invented.
- **FR-015**: Implementation MUST NOT edit `openapi.json`, `OpenApiOperatorRoutesDriftTests.cs`, migrations, or `PackageRemoval*`.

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

- **Station tile payload**: one JSON object per active station from `GET /api/operator/grid`, today keyed by `PickTileSession`.
- **Play session**: `Status`, `StartedAtUtc`, `EndedAtUtc`, `StationId`, optional `PendingBill`, optional `ManualSettleReason`.
- **Pending bill**: `FrozenAtUtc`, `OpenedAtUtc`, `CollectibleToman`, `UnroundedPayableToman`; 1:1 with a session when a bill is open / awaiting payment.
- **`#bill`**: operator panel section opened by `sessionId`, not by pending-bill id.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: With a primary live session and one strip-set waiting bill, the operator can open that bill from the station tile in one strip activation.
- **SC-002**: With two or more strip-set waiting bills, the operator can open any listed bill from the tile via `cpPick` without using the queue screen.
- **SC-003**: Tile-body click on a primary `Playing` / `Paused` session still opens session actions, not the waiting bill.
- **SC-004**: Stations with no strip-set waiting bill besides the primary session show no `.tile-awaiting-bill-chip`.
- **SC-005**: Existing `GET /api/operator/grid` consumers that ignore unknown fields still see the same primary `status` / `sessionId` / `amountToman` as today.
- **SC-006**: Zero new operator routes; zero migrations; `openapi.json` unchanged in this lane.

---

## Assumptions

- `#bill` continues to open by **session id** through `openBillScreen` / `GET /api/operator/sessions/{sessionId}/bill`.
- `PickTileSession` primary selection stays as on `b39e40ce` unless a clarify answer changes it.
- F03 `cpPick` is the dialog pattern; F03’s Latin amount digits are **not** a copy source — locked copy requires Persian digits + `٬`.
- Stage 3 tests will seed coexistence through live flows (ManualSettle → start → resolve) and/or direct DB rows; the exact seed path is a plan concern after clarify.
- Constitution file is unfilled; this spec does not invent constitution gates.

---

## Clarifications

### `/speckit.clarify` — 2026-12-22

**Open clarify questions: 8.** Answers must come from بن / صادق / `@Ui/Ux`. This Stage 1 round does **not** choose options.

| Group | Open count | IDs |
| --- | --- | --- |
| BUSINESS | **3** | Q1, Q2, Q3 |
| TECHNICAL | **3** | Q4, Q5, Q6 |
| PERSIAN UI COPY | **2** | Q7, Q8 |

See [`clarify-questions.md`](./clarify-questions.md).

**STOP.** Do not write `plan.md`, `tasks.md`, or `analyze.md`. Do not implement. Do not open a PR.
