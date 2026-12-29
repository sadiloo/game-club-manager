# /speckit.clarify — 067 PS5 online per-controller base rates (**RESOLVED**)

**Feature dir**: `specs/067-ps5-online-per-controller`  
**Spec**: `spec.md` § Clarifications  
**Round**: complete — answers locked by **بن (technical)**, 2026-12-29 ~04:57; **amendments** ~05:06. **None of Q1–Q5 is a business question** (Q3 = `04-rates.md` §3.9).

**0 open clarify questions.** Plan **r3** closes REPORT-r2 (`cf362d429…6899`).

---

## Q1. After migration copies PS5 online `PlayerCount = null` rows to counts 1–4, what happens to the original null row?

**Tag**: TECHNICAL

**Answer (locked ~04:57):** **A** — Delete the null row after the copy. Down restores it. Round-trip test (Up then Down identical rows/amounts).

**Amendment (~05:06 — Down / Up safety):** Up uses `WHERE NOT EXISTS`, keeps existing count rows, deletes null only when all 4 counts exist; idempotent. **Down:** always restore **exactly one** null row per band; use **count-1** amount when counts differ; skip if null already exists; idempotent; `rate_lines.Id` not preserved.

---

## Q2. Future `StationKind.Console` groups?

**Tag**: TECHNICAL

**Answer (locked ~04:57):** **A** — Decide by `StationKind.Console`. `table` keeps id path.

**Amendment (~05:06 — BL-3 option i):** **Billing** recognizes `ps5` **by group id** like `console`/`table` (`TariffKey`, `ForSegment`, resolver). **Admin** PUT/GET decides by `StationKind.Console`.

---

## Q3. Live rate edits vs open sessions?

**Tag**: TECHNICAL (`04-rates.md` §3.9)

**Answer (locked):** **A** — Snapshot only.

---

## Q4. Migration scope?

**Tag**: TECHNICAL

**Answer (locked):** **A** — `rate_lines` only (base + band).

---

## Q5. Null vs per-count precedence?

**Tag**: TECHNICAL

**Answer (locked ~04:57):** **A** — Fail-closed, exact `PlayerCount` match only (live / per-count cards).

**Amendment (~05:06 — legacy snapshots):** On cards with **no** PS5 online per-count rows **and** a **null** row, counts 1–4 use the **null** row (pre-067 price for every count). Per-count cards: strict Q5 — missing count → `tariff_not_found`, never 0 or another price.
