# /speckit.clarify — 067 Console per-count default rates (**RESOLVED**)

**Feature dir**: `specs/067-ps5-online-per-controller`  
**Spec**: `spec.md` § Clarifications  
**Round**: complete — Q1–Q5 locked (بن technical, 2026-12-29 ~04:57; amendments ~05:06; **BL-3 (ii)** owner lock r4).

**0 open clarify questions.** Plan **r4** closes REPORT-r2, re-verifies under BL-3 **(ii)**, and closes REPORT-r3-partial P-1..P-9 (`24beae4f…c840`).

---

## Q1. After migration copies console online `PlayerCount = null` rows to counts 1–4, what happens to the original null row?

**Tag**: TECHNICAL

**Answer (locked ~04:57):** **A** — Delete the null row after the copy. Down restores it. Round-trip test when amounts still equal after Up (P-3 amends wording when counts differ).

**Amendment (~05:06 + r4 P-1/P-2/P-3):** Up uses `WHERE NOT EXISTS`; **fails** if duplicate null rows per slice; keeps existing count rows; deletes null only when all 4 counts exist. **Down:** one null per slice; count-1 amount when counts differ; **if count-1 missing**, use **lowest existing count** (P-1); skip if null exists; idempotent.

---

## Q2. Future `StationKind.Console` groups?

**Tag**: TECHNICAL

**Answer (locked ~04:57):** **A** — Decide by `StationKind.Console`. `table` keeps id path.

**Amendment (r4 owner lock — BL-3 option ii):** **Billing** uses **`OnlinePerCountConsoleGroupIds` on the built `RateCard`** (all Console group ids at build time). **Admin** PUT/GET uses `StationKind.Console`. No hard-coded `ps5` id gate in Billing.

---

## Q3. Live rate edits vs open sessions?

**Tag**: TECHNICAL (`04-rates.md` §3.9)

**Answer (locked):** **A** — Snapshot only.

---

## Q4. Migration scope?

**Tag**: TECHNICAL

**Answer (locked):** **A** — `rate_lines` only (base + band), all **Console** groups' **online** null rows.

---

## Q5. Null vs per-count precedence?

**Tag**: TECHNICAL

**Answer (locked ~04:57):** **A** — Fail-closed, exact `PlayerCount` match (live / per-count slices).

**Amendment (~05:06 + r4 P-4):** Per **slice** `(Online, IsSpecialBand)`: legacy-null when slice has no per-count rows and has null row; counts 1–4 use null for that slice; band lookup before base fall-through. Per-count slice: strict Q5.
