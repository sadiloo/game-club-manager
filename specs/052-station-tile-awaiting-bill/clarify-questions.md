# /speckit.clarify — 052-station-tile-awaiting-bill

**Feature dir**: `specs/052-station-tile-awaiting-bill`  
**Spec**: `spec.md` § Clarifications — **OPEN**  
**Round**: Stage 1 clarify. **Do not implement. Do not plan.**  
**Base inspected**: `main` `b39e40ce3a81ffae540abd689343bddbec568fa1`.

Issue #24: a station tile that shows a newer session must not hide an older bill still waiting for payment. Locked `@Ui/Ux` strip / `cpPick` / Persian copy live in `spec.md`. This file lists only unanswered gaps. **Agents must not pick answers.**

**Settled (do not re-ask)**

- Primary tile session stays `PickTileSession` as on `b39e40ce` unless a later answer says otherwise.
- `#bill` opens by **session id**: `openBillScreen(sessionId)` → `GET /api/operator/sessions/{sessionId}/bill`. No bill-id route.
- Additive fields on the existing grid tile payload only; no new `/api/operator/*` routes; `openapi.json` and `OpenApiOperatorRoutesDriftTests.cs` stay untouched.
- Zero migrations; `PackageRemoval*` untouched.
- Locked Persian strings in `spec.md` are frozen. F03 `cpPick` is the dialog pattern; F03 Latin amount digits are not the copy source.
- Strip chrome: `button.tile-awaiting-bill-chip`, bottom of `.tile`, warning tone, `stopPropagation`, ≥40px desktop / ≥44px `<768px`.
- Buffet-only virtual tile has no station sessions.

---

## BUSINESS

### Q1. Which hidden sessions belong on the waiting-bill strip?

**Tag**: BUSINESS (صادق)

**Context**: Brief §2–§3 names older `AwaitingPayment` bills beside an `Open` session. Live `MapStatus` treats **`BillOpen` and `AwaitingPayment`** both as `Waiting for payment`. Issue #24 B2 records `ManualSettle` + a new session on the same station; `StartAsync` still allows start while `ManualSettle` is present (`DomainServices.cs:681–690`). Unresolved `ManualSettle` has **no** `PendingBill`; tile click today goes to the manual-settle queue, and `GET …/bill` returns `no_bill`. After `ResolveManualSettleAsync`, status becomes `AwaitingPayment` and `ManualSettleReason` is cleared, so the row **leaves** `/api/operator/manual-settle-queue` (`OperatorBillService.cs:1713–1717`, `DomainServices.cs:1101`). If a newer `Open` session is still on the station, that waiting bill is then hidden from **both** the tile and the queue.

**Options**

- **A)** Strip set = other `AwaitingPayment` sessions on the station only (brief literal). `BillOpen` and unresolved `ManualSettle` stay on today’s tile/queue paths.
- **B)** Strip set = other `AwaitingPayment` **and** `BillOpen` sessions (both already map to `Waiting for payment` and both have a pending bill that `#bill` can open). Unresolved `ManualSettle` stays out.
- **C)** Strip set = other `AwaitingPayment` + `BillOpen` + unresolved `ManualSettle`. A `ManualSettle` row cannot open `#bill` until resolve; say whether that row opens the queue, is omitted from `cpPick`, or needs a different click path.

**Impact**: Changes which live B2 / I5 states show the strip, whether `#bill` can open every listed row, and which HTTP seeds Stage 3 tests must cover.

---

### Q2. No live `Open` session, but `>= 2` waiting bills: what does the strip show?

**Tag**: BUSINESS (صادق)

**Context**: Brief visibility: hide when `0` older waiting bills; do not duplicate when the tile’s own primary state is already `AwaitingPayment` with **only that 1** bill. Brief also asks what happens with **no** `Open` session and **`>= 2` `AwaitingPayment` bills**. Live `PickTileSession` then shows **one** waiting bill as primary (`AwaitingPayment` priority, newest `StartedAtUtc`). Tile-body click on `Waiting for payment` already opens that primary bill. Unique index does not prevent two `AwaitingPayment` rows; start is blocked while any `AwaitingPayment` exists, so this state is reachable if two bills are already waiting (for example two resolved manual-settles, or DB-seeded rows).

**Options**

- **A)** Strip lists **remaining** waiting bills that are **not** the primary displayed session. Count `n` = remaining. If remaining `=== 1`, strip uses the singular label and opens that other bill directly. If remaining `>= 2`, `cpPick`.
- **B)** Strip lists **all** waiting bills on the station, including the primary. Count `n` = total waiting bills. Primary tile-body click still opens the primary bill; strip is an extra path.
- **C)** When the primary tile is already `Waiting for payment`, hide the strip even if other waiting bills exist. Those other bills stay reachable only from the queue / another path named in the answer.

**Impact**: Changes strip count, singular vs `cpPick`, and whether a second waiting bill is reachable from the tile when the station is not in a live play session.

---

### Q3. Primary session is `Paused`: does the strip appear?

**Tag**: BUSINESS (صادق)

**Context**: Brief §3.1 says the active **`Open`** session stays primary. Consoles can be `Paused`; `PickTileSession` ranks `Paused` above waiting bills, same hide bug as `Open`. PC stations cannot pause.

**Options**

- **A)** Treat primary `Paused` like primary `Open`: show the strip when the strip set is non-empty.
- **B)** Show the strip only when the primary displayed status is `Playing` (`Open`). A `Paused` tile keeps today’s hide behaviour.
- **C)** Show the strip whenever the primary displayed session is **not** itself a member of the strip set (covers `Playing`, `Paused`, and any other primary the answer names).

**Impact**: Console pause + leftover waiting bill is either reachable from the tile or still hidden.

---

## TECHNICAL

### Q4. Which timestamp drives oldest-first order and row `HH:mm`?

**Tag**: TECHNICAL (بن)

**Context**: Brief locks oldest-first `cpPick` and row title `جلسهٔ ⁨{زمان}⁩` as Tehran `HH:mm` in Persian digits, without naming the field. Live candidates: `PlaySessionEntity.StartedAtUtc` (today’s `PickTileSession` tie-break and manual-settle queue order), `PlaySessionEntity.EndedAtUtc`, `PendingBillEntity.FrozenAtUtc` (bill freeze / play end; bill JSON `frozenAtUtc`), `PendingBillEntity.OpenedAtUtc`. Unresolved `ManualSettle` (if Q1 includes it) has **no** pending bill, so `FrozenAtUtc` / `OpenedAtUtc` may be missing.

**Options**

- **A)** `PendingBill.FrozenAtUtc` for order and `HH:mm`. If Q1 includes a row with no pending bill, that row uses the locked fallback title and sorts by `StartedAtUtc`.
- **B)** `PlaySession.StartedAtUtc` for order and `HH:mm` (same clock the queue and `PickTileSession` already use).
- **C)** `PendingBill.OpenedAtUtc` for order and `HH:mm`, with the same no-pending-bill fallback as **A** if needed.

**Impact**: Changes `cpPick` order, the `HH:mm` the operator sees, and which sessions hit the fallback title.

---

### Q5. Which amount is `{مبلغ}` on a `cpPick` row?

**Tag**: TECHNICAL (بن)

**Context**: Brief locks trailing copy `{مبلغ} تومان` (Persian digits + `٬`) and does not name the field. Live grid waiting tiles use stored `PendingBill.CollectibleToman` (`OperatorBillService.cs:1327–1330`). `GET …/bill` recomputes `collectibleToman` through the bill calculator (`:1051–1066`). Buffet line add/remove refreshes stored pending amounts (`OperatorBuffetServices.cs:774–785`). `UnroundedPayableToman` is a third stored figure. F03 currently shows Latin `currentAmountToman`; that is not a lock for this feature.

**Options**

- **A)** Stored `PendingBill.CollectibleToman` (same number the waiting tile uses today).
- **B)** Recomputed collectible, same path as `GET /api/operator/sessions/{sessionId}/bill` `collectibleToman`.
- **C)** Stored `PendingBill.UnroundedPayableToman`.

**Impact**: Row amount can disagree with `#bill` or with the tile if the wrong field is chosen; tests need one frozen field.

---

### Q6. Oldest-first tie-break when the Q4 timestamps are equal?

**Tag**: TECHNICAL (بن)

**Context**: Two waiting bills on one station can share a clock value (same Tehran minute, or identical UTC timestamps in tests). Brief requires oldest first and does not name a tie-break. `PickTileSession` today uses `StartedAtUtc` descending and does not define a further key.

**Options**

- **A)** After the Q4 timestamp ascending, `SessionId` ascending (stable GUID order).
- **B)** After the Q4 timestamp ascending, `StartedAtUtc` ascending, then `SessionId` ascending.
- **C)** After the Q4 timestamp ascending, `OpenedAtUtc` ascending (pending bill), then `SessionId` ascending. Rows with no pending bill sort after those that have one, then by `SessionId`.

**Impact**: Freezes `cpPick` row order and the fallback index `{i}` sequence.

---

## PERSIAN UI COPY

Locked strings in `spec.md` stay verbatim. Open items below are **missing decisions**, not invitations to invent new sentences.

### Q7. Fallback row title `صورتحساب ⁨{i}⁩`: what is `{i}`?

**Tag**: PERSIAN UI COPY (`@Ui/Ux`)

**Context**: Locked fallback when a row has no time: `صورتحساب ⁨{i}⁩`. Brief does not say whether `{i}` is 1-based or 0-based, nor whether it is the oldest-first position.

**Options**

- **A)** 1-based index in the oldest-first list (`۱` for the oldest row), Persian digits, wrapped in FSI/PDI as locked.
- **B)** 0-based index in the oldest-first list (`۰` for the oldest row), Persian digits, FSI/PDI.
- **C)** `@Ui/Ux` names a different `{i}` rule; implement that rule only.

**Impact**: Fallback row text and tests.

---

### Q8. Waiting bill disappeared between grid poll and strip / `cpPick` click: which operator copy?

**Tag**: PERSIAN UI COPY (`@Ui/Ux`)

**Context**: Grid poll rebuilds tiles about every 10 s (`docs/specs/S3-operator-panel.md` assumption 4). A bill can be confirmed on another action before the strip click. `openBillScreen` then surfaces the existing API error path (`no_bill` / not found). Brief locks strip and `cpPick` copy only; it does not lock a failure sentence. Inventing Persian is forbidden.

**Options**

- **A)** No new copy. Keep today’s `api()` / `#error` mapping for the failed `GET …/bill` (existing catalog Persian). Refresh the grid after the failure.
- **B)** No new copy. On failure, skip `#error` and only `refreshGrid()` so the strip updates.
- **C)** `@Ui/Ux` supplies one locked Persian sentence for this failure; implement that sentence only.

**Impact**: Operator-visible failure path; Stage 3 must not invent a toast/alert string.

---

## Stop condition

**8 open clarify questions.** Do **not** run `plan` / `tasks` / `analyze`. Do **not** edit app code. Do **not** open a PR.

Push this Stage 1 round: `specs/052-station-tile-awaiting-bill/**` only, branch `cursor/station-tile-awaiting-bill`.
