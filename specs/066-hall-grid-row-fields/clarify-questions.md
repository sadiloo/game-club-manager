# /speckit.clarify — 066-hall-grid-row-fields (**RESOLVED**)

**Feature dir**: `specs/066-hall-grid-row-fields`  
**Spec**: `spec.md` § Clarifications — **answers locked**.  
**Round**: r4 — plan r3 NO-GO per REPORT-r3.md (`055e1968`). **2026-12-29 04:47 Tehran** + develop.  
**Brief**: `01-hall.md` sha256 `cdffb13aa24af5f85d74970ae6b8455aa60b1aed5793512cdfa167cfe1b4aea1`.

**0 open clarify questions.** **STOP before implement** (spec/plan only).

---

## BUSINESS

### Q1. For amount-budget prepaid (`prepaidKind == "Amount"`), what is `max` in the hall row `cur / max`? — **ANSWERED: A**

**Tag**: BUSINESS (Ui/Ux via Ben)

**Answer (2026-12-29 04:47, recorded in `01-hall.md` cdffb13a, § D-H4)**: **A** — `max` is the active time equivalent to the prepaid amount at that station's rate. If the rate changes mid-session, the server recomputes it. Display is hh:mm with U+200E (front-end); server sends seconds.

**Plan r3 (BL-1)**: Grid tile `prepaidBookedActiveSeconds` = **persisted** entity value (recomputed on rate-relevant **events** only). **No** GET-time planner/recalculator. Matches Ui/Ux intent and kiosk enforcement (`KioskServices.cs:228`).

**Options** (historical)

- **A)** Active-second equivalent at station rate; recompute on rate change. ← **SELECTED**
- **B)** Money cap in UI
- **C)** `cur` only

---

### Q2. Which tiles carry a non-null `activeElapsedSeconds` beyond Playing / Paused / FreeUse? — **ANSWERED: B**

**Tag**: BUSINESS (Ui/Ux via Ben)

**Answer (2026-12-29 04:47)**: **B** — On **Waiting-for-payment** and **Manual-settle** tiles, `activeElapsedSeconds` is non-null and **FROZEN** at bill open (no `max` on front end; `--cp-muted` is front-end only).

**Options** (historical)

- **A)** Only Playing, Paused, FreeUse
- **B)** Waiting + Manual frozen at bill open ← **SELECTED**
- **C)** Any tile with `sessionId`

---

### Q3. Buffet-only virtual tile — **ANSWERED: A**

**Tag**: BUSINESS / TECHNICAL (Ben)

**Answer (2026-12-29 04:47)**: **A** — Every new key present; all values null.

**Options** (historical)

- **A)** All keys, all null ← **SELECTED**
- **B)** Omit keys on buffet
- **C)** Name only via existing `name`

---

## TECHNICAL

### Q4. FreeUse `activeElapsedSeconds` — **ANSWERED: A**

**Tag**: TECHNICAL (develop)

**Answer**: **A** — Whole wall seconds since `StartedAtUtc`; no no-contact cap.

**Options** (historical): **A** ← **SELECTED** | B report duration | C freeze on noContact

---

### Q5. Playing / Paused unit — **ANSWERED: A**

**Tag**: TECHNICAL (develop)

**Answer**: **A** — Exactly `TotalActiveSeconds` from `BuildCharge` at grid `now`.

**Options** (historical): **A** ← **SELECTED** | B round up | C fractional

---

### Q6. No prepaid JSON — **ANSWERED: A**

**Tag**: TECHNICAL (develop)

**Answer**: **A** — Always `prepaidKind: "None"` with `prepaidBookedActiveSeconds` and `prepaidAmountBudgetToman` null.

**Options** (historical): **A** ← **SELECTED** | B null kind | C omit keys

---

## Summary

| ID | Answer |
| --- | --- |
| Q1 | A |
| Q2 | B |
| Q3 | A |
| Q4 | A |
| Q5 | A |
| Q6 | A |
