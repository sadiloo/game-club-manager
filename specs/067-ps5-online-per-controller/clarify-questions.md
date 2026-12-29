# /speckit.clarify — 067 PS5 online per-controller base rates (**RESOLVED**)

**Feature dir**: `specs/067-ps5-online-per-controller`  
**Spec**: `spec.md` § Clarifications  
**Round**: complete — answers locked by **بن (technical)**, 2026-12-29 ~04:57. **None of Q1–Q5 is a business question** (Q3 already decided by binding UX `04-rates.md` §3.9).

**0 open clarify questions.** Plan r2 / tasks updated 2026-12-29.

---

## Q1. After migration copies PS5 online `PlayerCount = null` rows to counts 1–4, what happens to the original null row?

**Tag**: TECHNICAL (was filed BUSINESS — owner: not a business question)

**Answer (locked — بن technical, 2026-12-29 ~04:57):**

**A** — Delete the null row after the copy. Down restores it. Add a test for the round-trip of amounts (Up then Down gives identical rows and amounts).

**Options** (historical): **A** ← **LOCKED** | B | C

---

## Q2. Future `StationKind.Console` groups beyond `ps5` / `console`?

**Tag**: TECHNICAL

**Answer (locked):**

**A** — Decide by `StationKind.Console`. `table` (`TimedTable`) keeps its id path.

**Options**: **A** ← **LOCKED** | B | C

---

## Q3. Live rate edits vs open sessions?

**Tag**: TECHNICAL (binding UX `04-rates.md` §3.9)

**Answer (locked):**

**A** — Snapshot only, per `04-rates.md` §3.9.

**Options**: **A** ← **LOCKED** | B | C

---

## Q4. Migration scope for weekday / special-day?

**Tag**: TECHNICAL

**Answer (locked):**

**A** — `rate_lines` only (base + band).

**Options**: **A** ← **LOCKED** | B | C

---

## Q5. Null vs per-count coexistence precedence?

**Tag**: TECHNICAL

**Answer (locked):**

**A** — Fail-closed, exact `PlayerCount` match only.

**Options**: **A** ← **LOCKED** | B | C
