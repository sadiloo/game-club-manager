# Implementation Plan: Station tile awaiting-bill strip (Issue #24)

**Branch**: `cursor/station-tile-awaiting-bill` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/052-station-tile-awaiting-bill/spec.md`. **0 open clarify questions**. Locked **Q1=B Q2=A Q3=C Q4=B Q5=A Q6=A Q7=A Q8=A** (2026-12-22 18:33 Tehran). Issue **#24** Lane A; **FULL gate**.

**Stage 2**: `plan` + `tasks` + `analyze` only. **STOP before implement.** **NO PR**. **NO product code this push.**

**Base**: `main` `b39e40ce3a81ffae540abd689343bddbec568fa1`. Stage 2 parent `51c94ce7b2d76f651a18a1d5bd19b6b36d31bd0f`.

## Summary

On base `b39e40ce`, `GET /api/operator/grid` keeps one session per station via `PickTileSession`. A newer `Open`/`Paused` session hides older `AwaitingPayment` / `BillOpen` bills. After a manual-settle resolve, that hidden `AwaitingPayment` bill also leaves the queue.

Stage 3 (after explicit implement approval) will:

1. Keep `PickTileSession` and every existing tile field unchanged.
2. Add remaining waiting bills as additive `awaitingBills` on every grid tile (DDD in `OperatorGridService`).
3. Render `button.tile-awaiting-bill-chip` at the bottom of `.tile` when `awaitingBills.length >= 1`.
4. Count `1` → `openBillScreen`; count `>= 2` → existing `cpPick` oldest-first.
5. Prove with HTTP grid tests + jsdom selftest; kill listed mutants behaviourally; Release `-warnaserror` 0W/0E.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# Server net10.0; operator `wwwroot` HTML/JS |
| Primary types | `OperatorGridService`, `PlaySessionEntity`, `PendingBillEntity` |
| API | Existing `GET /api/operator/grid` only; additive `awaitingBills` |
| Storage | Existing `sessions` + `pending_bills` — **no migration** |
| Testing | xUnit HTTP/`GameClubWebApplicationFactory`; jsdom selftest via `NodeScriptRunner` |
| Target | Linux ubuntu net10 CI |
| Gate | **FULL** — TDD RED→GREEN; behavioural mutants; zero regex proofs |
| Constraints | Stage 2 = specs only; Stage 3 allow-list; off `openapi.json`, route-drift tests, controllers, `cp-layer.js`, migrations, `PackageRemoval*` |
| Scale | One service helper; two wwwroot files; 3 new test files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **Q1=B** | `AwaitingPayment` + `BillOpen` with pending bill; `ManualSettle` out | Filter statuses; require `PendingBill`; HTTP seed ManualSettle must **not** appear on strip until resolve |
| **Q2=A** | Remaining = waiting set minus primary | Server excludes primary `sessionId`; UI count = `awaitingBills.length` |
| **Q3=C** | Strip iff remaining non-empty | `Paused` / `Manual settle` / `Waiting for payment` primaries all use the same remaining rule |
| **Q4=B** | Order + `HH:mm` from `StartedAtUtc`; fallback `FrozenAtUtc` then `صورتحساب ⁨{i}⁩` | Payload carries both clocks; UI formats Tehran `HH:mm` |
| **Q5=A** | Stored `CollectibleToman` | Do not recompute in grid |
| **Q6=A** | `SessionId` ascending on equal `StartedAtUtc` | `OrderBy(StartedAtUtc).ThenBy(Id)` |
| **Q7=A** | 1-based Persian `{i}` | Oldest remaining row is `۱` |
| **Q8=A** | Existing `#error` + `refreshGrid()` | try/catch around strip/`cpPick` bill open; no new copy |
| Fence | Off openapi / drift tests / new routes | Additive JSON only; `openapi.json` untouched even though grid is absent there today |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/052-*/**` only | PASS |
| Planned Stage 3 fence = allow-list | PASS |
| FULL gate + TDD + DDD | PASS |
| Zero regex/source-text proofs; zero invented Persian | PASS |
| No migration; no new routes | PASS |
| **NO PR** / no implement token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/052-station-tile-awaiting-bill/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Operator/OperatorBillService.cs
└── OperatorGridService
    ├── keep PickTileSession / MapStatus unchanged
    ├── SelectAwaitingBills(onStation, primarySessionId) → remaining waiting bills
    └── add awaitingBills on idle, occupied, and buffet-only tile objects

src/GameClub.Server/wwwroot/operator/app.js
└── refreshGrid tile loop: append chip; click/keydown stopPropagation; cpPick; Q8 catch

src/GameClub.Server/wwwroot/operator/index.html
└── .tile-awaiting-bill-chip warning CSS; min-height 40px; @media (max-width: 767px) 44px

tests/GameClub.Server.Tests/
├── StationTileAwaitingBillGridTests.cs          # NEW HTTP + Postgres
├── Scripts/station-tile-awaiting-bill-selftest.mjs  # NEW jsdom
└── StationTileAwaitingBillUiTests.cs            # NEW NodeScriptRunner wrapper
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `OperatorBillService.cs` (`OperatorGridService` only) | `openapi.json` |
| `wwwroot/operator/app.js`, `wwwroot/operator/index.html` | `OpenApiOperatorRoutesDriftTests.cs` |
| New tests listed above + `specs/052-…/**` | `OperatorControllers.cs` |
| | `cp-layer.js` |
| | `Data/Migrations/**`, `AppDbContext` |
| | `PackageRemoval*` |
| | `.github/**`, `.cursor/**`, `scripts/**`, Kiosk/Guard/Shell/installer |

---

## Backend design (DDD)

`OperatorPanelController.Grid` stays `Ok(await grid.GetGridAsync(ct))`.

`GetGridAsync` already loads all non-`Closed` sessions with `PendingBill`. Today it collapses each group to one `PickTileSession`. Change the grouping to keep the full station list:

```csharp
var sessionsByStation = openSessions
    .GroupBy(s => s.StationId)
    .ToDictionary(g => g.Key, g => g.ToList());
```

For each active station:

1. If the station has no non-closed sessions → idle tile as today, plus `awaitingBills = Array.Empty<object>()` (serialize `[]`).
2. Else `primary = PickTileSession(list)` unchanged; build today’s occupied tile; set  
   `awaitingBills = SelectAwaitingBills(list, primary.Id)`.
3. Buffet-only virtual tile: `awaitingBills = []`.

`SelectAwaitingBills` (private static, same service):

```csharp
static bool IsWaitingBill(PlaySessionEntity s) =>
    (s.Status is SessionStatus.AwaitingPayment or SessionStatus.BillOpen)
    && s.PendingBill is not null;

// remaining, oldest first
onStation
  .Where(s => IsWaitingBill(s) && s.Id != primarySessionId)
  .OrderBy(s => s.StartedAtUtc)
  .ThenBy(s => s.Id)
  .Select(s => new {
      sessionId = s.Id,
      startedAtUtc = s.StartedAtUtc,
      frozenAtUtc = s.PendingBill!.FrozenAtUtc,
      collectibleToman = s.PendingBill!.CollectibleToman,
  });
```

**Exact additive DTO (every tile)**:

```json
"awaitingBills": [
  {
    "sessionId": "guid",
    "startedAtUtc": "2026-06-03T10:30:00Z",
    "frozenAtUtc": "2026-06-03T11:30:00Z",
    "collectibleToman": 80000
  }
]
```

- camelCase names above are frozen.
- `collectibleToman` is stored pending-bill collectible, **not** live Playing amount and **not** recomputed bill-detail collectible.
- Empty array, never `null`, never omitted.
- Do **not** add a named public DTO type unless needed; anonymous objects match today’s grid.
- Do **not** change primary `status` / `sessionId` / `amountToman`.

Worked examples (Tehran, pilot PC normal 80,000/h):

| Station state | Primary tile | `awaitingBills` |
| --- | --- | --- |
| `PC-E` `Open` started 15:01 + resolved manual-settle `AwaitingPayment` started 14:00 collectible 80,000 | `Playing`, live session id | one element, 14:00 session, `80000` |
| Same plus unresolved second `ManualSettle` | `Playing` | still only the `AwaitingPayment` row |
| Two `AwaitingPayment`, no `Open`; primary = newer `StartedAtUtc` | `Waiting for payment` for newer bill | one remaining older bill |
| Three `AwaitingPayment` | primary = newest waiting bill | two remaining, oldest first |
| Console `Paused` + one `BillOpen` sibling (DB seed) | `Paused` | one `BillOpen` row |
| Only one `AwaitingPayment` | `Waiting for payment` | `[]` |
| Unresolved `ManualSettle` + `Open` | `Playing` | `[]` |

Live HTTP seed for the Issue #24 path: start PC → checkpoint → rejected checkpoint (`ManualSettle`) → start again → resolve manual-settle → `GET /grid` primary `Playing` and `awaitingBills.length === 1`. Direct EF inserts are allowed for `BillOpen` siblings and multi-`AwaitingPayment` because `StartAsync` blocks those statuses.

---

## Frontend design

In `refreshGrid`, after existing tile content (status, amount, chips, buffet icon) and **before** `grid.appendChild(el)`:

1. Read `const bills = Array.isArray(t.awaitingBills) ? t.awaitingBills : [];`
2. If `bills.length === 0`, append no chip.
3. Else create `button.tile-awaiting-bill-chip` (`type="button"`), full width, at the bottom of `.tile`.
4. Label / `title` / `aria-label` from locked copy; `{n}` and `{stationId}` via existing `wrapFsi`; Persian digits for `{n}`.
5. `click` and `keydown` (Enter / Space): `ev.stopPropagation()`; then open flow. `preventDefault` on Space so the page does not scroll.
6. Count `1`: `openBillScreen(bills[0].sessionId)`.
7. Count `>= 2`:  
   `cpPick({ title, prompt: locked body, cancelLabel: "انصراف", rows })`  
   Row `title` = `جلسهٔ ⁨{زمان}⁩` using `formatTehranHmFromUtc(startedAtUtc)` when usable, else `frozenAtUtc`, else `صورتحساب ⁨{i}⁩` with 1-based Persian index.  
   Row `trailing` = Persian-digit + `٬` amount + ` تومان` (reuse `pcInternetFormatToman` or equivalent; **not** Latin `String(n)`).  
   On picked row → `openBillScreen(row.data.sessionId)`. Cancel → no-op.
8. **Q8=A**: wrap bill open in try/catch; on failure `api()` has already painted `#error`; `await refreshGrid()`.

CSS in `index.html` (no new Persian):

- `.tile-awaiting-bill-chip { display:block; width:100%; box-sizing:border-box; margin-top:0.5rem; min-height:40px; background:#ffe082; border:2px solid #f57f17; color:#3e2723; font-weight:600; border-radius:6px; cursor:pointer; }`
- `@media (max-width: 767px) { .tile-awaiting-bill-chip { min-height:44px; } }`
- Warning gold, not Playing `#e8f5e9`, not Broken `#ffcdd2`.

Do **not** edit `cp-layer.js`. Pass locked body as `prompt` (F03) — live `renderPickContent` uses `options.prompt != null ? options.prompt : options.body`.

Usable clock on the client: non-empty ISO string whose `Date` year is `>= 2000`.

---

## FULL gate verification plan

### TDD RED → GREEN

1. Write HTTP tests first. On base, `awaitingBills` is absent → RED.
2. Write jsdom selftest first. On base, `.tile-awaiting-bill-chip` is absent → RED.
3. Implement grid helper + payload.
4. Implement UI + CSS.
5. GREEN targeted filters, then `scripts/agent/test.sh all`.
6. Release build `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` with `-warnaserror` → 0 warnings / 0 errors.

Commands (Stage 3):

- `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj`
- `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~StationTileAwaitingBill"`
- `scripts/agent/test.sh all`

### Behavioural proofs (no source-regex)

HTTP (`StationTileAwaitingBillGridTests`):

- Existing primary fields unchanged on Playing + waiting bill.
- Live ManualSettle → start → resolve path yields one `awaitingBills` row with stored `collectibleToman`.
- Unresolved ManualSettle + Open → `awaitingBills` empty.
- `BillOpen` sibling included (DB seed).
- Two/three waiting bills: primary excluded; order `startedAtUtc` then `sessionId`.
- Equal `startedAtUtc`: lower `sessionId` first.
- Idle / buffet-only tiles: `awaitingBills` is `[]`.
- `GET /api/operator/grid` still 200; no new route required.

jsdom (`station-tile-awaiting-bill-selftest.mjs`):

- Count 0: no chip.
- Count 1: locked singular label + aria; click opens mocked `GET …/sessions/{id}/bill`; tile `onTileClick` start/actions not fired.
- Count 2: locked plural label with Persian `۲`; `cpPick` title/body/cancel; rows oldest first; select opens that bill; cancel opens none.
- Fallback clocks and 1-based `صورتحساب ⁨۱⁩`.
- Amount trailing uses Persian digits + `٬`.
- FSI/PDI present around station id / time / index (assert `\u2068`/`\u2069` in accessible name / row text).
- Enter on chip does not fire tile body handler.
- Failed bill GET: `#error` non-empty with existing mapped message; grid GET called again.
- Chip `min-height` computed ≥ 40px at desktop width; ≥ 44px at 767px viewport if jsdom applies the media rule, else assert the CSS rule exists by rendering at both widths in Playwright **only if** jsdom cannot compute it. Prefer jsdom `getComputedStyle` after setting viewport.

### App-code mutants (each killed by a behavioural test)

| ID | Mutant | Killer |
| --- | --- | --- |
| M1 | Omit `awaitingBills` | HTTP Playing+waiting expects array length 1 |
| M2 | Include primary session in `awaitingBills` | Two waiting bills: length `1` not `2`; primary id absent |
| M3 | Include unresolved `ManualSettle` | ManualSettle+Open: length 0 |
| M4 | Drop `BillOpen` from filter | DB-seeded BillOpen sibling length 1 |
| M5 | Drop `AwaitingPayment` from filter | Resolve path length 1 |
| M6 | Newest-first order | Two remaining bills: first `startedAtUtc` is older |
| M7 | Skip `SessionId` tie-break | Equal timestamps: first id is ordinal-smaller GUID |
| M8 | Emit `UnroundedPayableToman` | Distinct stored collectible vs unrounded; assert collectible |
| M9 | Recompute collectible in grid | Stored collectible differs from a forced pending value; grid returns stored |
| M10 | Change `PickTileSession` to prefer waiting bill | Primary `status` still `Playing` |
| M11 | Change primary `amountToman` to waiting collectible | Playing tile amount stays live amount |
| M12 | UI never renders chip | jsdom count 1 finds `.tile-awaiting-bill-chip` |
| M13 | Chip click bubbles to tile | Playing tile: bill GET for waiting id; session-actions stay hidden |
| M14 | Count `>= 2` opens first bill, skips `cpPick` | Two bills: `.cp-pick-row` visible; bill GET not yet called |
| M15 | `cpPick` newest first | First `.cp-pick-title` matches older `HH:mm` |
| M16 | Latin digits / no `٬` | Trailing text matches Persian `۸۰٬۰۰۰ تومان` for 80000 |
| M17 | Omit FSI/PDI | `aria-label` contains `\u2068` + station id + `\u2069` |
| M18 | Wrong locked strip label | Count 1 text equals `صورتحساب در انتظار پرداخت` |
| M19 | Use `FrozenAtUtc` when `StartedAtUtc` usable | Row title `HH:mm` matches start, not freeze |
| M20 | Fallback `{i}` 0-based | Unusable clocks: oldest row `صورتحساب ⁨۱⁩` |
| M21 | Q8 skip `refreshGrid` | After failed bill GET, grid fetch count increases |
| M22 | Q8 invents a new `#error` string | `#error` equals the mocked API `message`, not a new sentence |
| M23 | Chip not full-width / not min-height 40 | computed width equals tile content width; min-height ≥ 40 |
| M24 | Idle tile omits `awaitingBills` | Free tile JSON has `awaitingBills` `[]` |
| M25 | `PendingBill` null still listed | DB row AwaitingPayment without pending bill: not listed |

Zero source-regex / source-text proofs. Mutant diffs stay local; do not commit weakened product code.

### Fence checks (Stage 3)

- `git diff --name-only` ⊆ allow-list.
- `openapi.json` and `OpenApiOperatorRoutesDriftTests.cs` unchanged.
- No new controller routes; `OperatorControllers.cs` unchanged.
- `cp-layer.js` unchanged.
- No migration files; `PackageRemoval*` untouched.
- LF-only; no new `Skip=`.

---

## Complexity tracking

None. Constitution unfilled; no violations to justify.
