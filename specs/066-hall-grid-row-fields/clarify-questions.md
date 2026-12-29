# /speckit.clarify — 066-hall-grid-row-fields (**OPEN**)

**Feature dir**: `specs/066-hall-grid-row-fields`  
**Spec**: `spec.md` — Stage 2 draft. **Do not answer these questions in `spec.md` or `plan.md` without owner/develop input.**  
**Round**: 2026-12-29. Agent must **not** pick an option.

**Brief**: `01-hall.md` sha256 `bdbe3daaaba3fe4291c06790db50a62d552edbb802944f90bd9997dbbefef19d` (G-10 row: customer name, time `cur / max`, zone name).

**STOP after this push**: clarify roster only. Stage 2 continues with `plan.md` + `tasks.md` using conditional wording until answers land.

---

## BUSINESS

### Q1. For amount-budget prepaid (`prepaidKind == "Amount"`), what is `max` in the hall row `cur / max`?

**Tag**: BUSINESS (owner / `@Ui/Ux`)

**Context**: Duration prepaid naturally uses `prepaidBookedActiveSeconds` as `max`. Amount prepaid also stores `prepaidAmountBudgetToman` and a granted `prepaidBookedActiveSeconds` from billing (`Entities.cs:112–115`). Figma row shows a single `cur / max` time pair; it is unclear whether amount-prepaid `max` is active seconds, money, or something else.

**Options**

- **A)** `max` = `prepaidBookedActiveSeconds` (granted active seconds from the amount budget) — same field as duration prepaid.
- **B)** `max` is not a time field for amount prepaid — hall row uses money (`prepaidAmountBudgetToman` / `amountToman`) for the cap display; grid still exposes both prepaid fields but UI chooses non-time `max`.
- **C)** Server adds a **new** additive field later (out of scope here); until then amount prepaid rows show `cur` only with `max` omitted in UI.

---

### Q2. Which tiles carry a non-null `activeElapsedSeconds` beyond Playing / Paused / FreeUse?

**Tag**: BUSINESS (owner)

**Context**: Spec goal lists idle, playing, paused, pending, FreeUse. Explicit test ask covers Playing, Paused, FreeUse; idle `Free` / `Broken` / `Reserved` must be null. Unclear: `Waiting for payment`, `Manual settle`, buffet virtual tile.

**Options**

- **A)** **Only** `Playing`, `Paused`, and `FreeUse` — all other statuses including `Waiting for payment` and `Manual settle` get `null`.
- **B)** Waiting-primary tiles (`Waiting for payment`, `Manual settle`) show elapsed **frozen** at bill open (server sends non-null computed through `PendingBill.FrozenAtUtc` or similar).
- **C)** Any tile with a `sessionId` sends session active seconds; only non-session idle tiles are `null`.

---

### Q3. Buffet-only virtual tile (`id == buffet-only`): what are `groupName`, `startedAtUtc`, prepaid fields, and `activeElapsedSeconds`?

**Tag**: BUSINESS (owner / `@Ui/Ux`)

**Context**: Virtual tile today uses synthetic `groupId` and `status == "Buffet only"` (`OperatorBillService.cs:1393–1405`). Hall Figma may or may not list buffet as a row.

**Options**

- **A)** Same additive keys as physical tiles: `groupName` null, `startedAtUtc` null, prepaid nulls, `activeElapsedSeconds` null.
- **B)** Omit new keys on buffet tile only (exception to “every tile”) — **conflicts** with FR “every tile”; only if product accepts asymmetric JSON.
- **C)** Buffet tile gets a fixed Persian/technical label via existing `name` only; all new fields null.

---

## TECHNICAL

### Q4. `activeElapsedSeconds` for `FreeUse`: which clock definition?

**Tag**: TECHNICAL (develop / Ben)

**Context**: FreeUse has no session pauses. Grid already nests `freeUse.startedAtUtc`. Report code computes `durationSeconds` with no-contact / last-seen caps (`KioskFreeUseReadModel.ForReportRow`, `:38–39`). Hall row may need simpler wall time.

**Options**

- **A)** Whole seconds of wall time since `StartedAtUtc` until grid `now` (no pause subtraction; no no-contact cap).
- **B)** Same as report `durationSeconds` logic (includes `KioskFreeUsePresence` end/cap rules).
- **C)** Whole seconds since `StartedAtUtc` but **frozen** when `freeUse.noContact == true` (use last contact as end).

---

### Q5. `activeElapsedSeconds` unit and rounding for session tiles (Playing / Paused)?

**Tag**: TECHNICAL (develop / Ben)

**Context**: `TotalActiveSeconds` from billing is integral. Grid JSON should be stable for tests.

**Options**

- **A)** Non-negative `long` or `int` whole seconds; use exact `TotalActiveSeconds` from `BuildCharge` at grid `now` (floor already applied inside billing).
- **B)** Round up to next whole second for display generosity.
- **C)** Expose fractional seconds as decimal (breaks integer Figma copy).

---

### Q6. `prepaidKind` and related fields when there is no prepaid session (idle, FreeUse, non-prepaid play)?

**Tag**: TECHNICAL (develop / Ben)

**Context**: Entity default `PrepaidSessionKind.None`. Kiosk status APIs emit `prepaidKind` as string (`OperatorPrepaidService.cs:160`).

**Options**

- **A)** Always emit `prepaidKind: "None"` with `prepaidBookedActiveSeconds: null` and `prepaidAmountBudgetToman: null`.
- **B)** Emit `prepaidKind: null` and both numeric fields null.
- **C)** Omit prepaid keys on tiles without a session (conflicts with “every tile” unless Q3/Q2 amend).

---

## Summary

| ID | Tag | Topic |
| --- | --- | --- |
| Q1 | BUSINESS | Amount-prepaid `max` semantics |
| Q2 | BUSINESS | Elapsed on waiting / manual / session idle |
| Q3 | BUSINESS | Buffet virtual tile field values |
| Q4 | TECHNICAL | FreeUse elapsed definition |
| Q5 | TECHNICAL | Session elapsed unit/rounding |
| Q6 | TECHNICAL | Prepaid JSON shape for `None` |

**Await answers from صادق (BUSINESS) and develop/Ben (TECHNICAL).** Do not implement until recorded in `spec.md` § Clarifications.