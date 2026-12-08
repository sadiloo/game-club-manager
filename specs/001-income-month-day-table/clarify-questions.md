# Spec Kit Clarify: income-month-day-table

**Artifact**: `spec.md` sha256 `0d6ba7d2b688ca7f86ccd72d98a49e538a013cf89a0325bdd274b2e1384f484c` (135 lines)  
**Run**: 2026-12-03 (read-only; no spec/plan/tasks edits; agent does **not** answer below)

---

## 1. AC-9 vs informational merge-tree

**Spec line**: 99 (`AC-9` row in Success Criteria table)

**Context**: `plan.md` and `tasks.md` T081 treat AC-9 merge-tree with PR51 as **informational only**; `spec.md` still lists «trial merge … **no `app.js` conflict**» as acceptance criteria alongside allow-list diffstat.

**Options** (owner/coordinator picks one):

- **A.** Treat **spec.md AC-9** as authoritative for handoff: merge must show **no `app.js` conflict** or the topic does not pass AC-9.
- **B.** Treat **plan.md / T081** as authoritative: run merge-tree, **record** `app.js` outcome; **never** block or spend work fixing PR51 conflicts.
- **C.** Split AC-9 in a future **spec** edit only: AC-8 = allow-list diffstat (gate); AC-9 = merge-tree (informational); leave implementation on plan until spec is amended.

---

## 2. Product docs path (FR-008)

**Spec lines**: 11, 77 (`FR-008`), 124 (Assumption 4)

**Context**: FR-008 requires docs in the same commit; assumption allows «`income-month-day-table.md` **or** append section in operator reports doc».

**Options**:

- **A.** New file only: `docs/specs/income-month-day-table.md` (standalone section for this endpoint/UI).
- **B.** Append only: add a numbered section to `docs/specs/S3-operator-panel.md` (or successor operator panel spec).
- **C.** Both: short standalone file that **links** to the operator panel spec for panel placement (FR-007).

---

## 3. `workingDay` on zero-fill rows (FR-002)

**Spec line**: 71 (`FR-002` — each row includes `workingDay{year,month,day}`)

**Context**: Zero-fill rows have no closed working-day stamp in DB; unclear whether `workingDay` is synthesized from the Jalali calendar day, null, or omitted in JSON.

**Options**:

- **A.** **Synthetic Gregorian** date: `workingDay` = `JalaliCalendar.ToGregorian(jalaliYear, jalaliMonth, jalaliDay)` for every row (including zeros).
- **B.** **Null** `workingDay` (or absent property) when no income/pending data exists for that Jalali day.
- **C.** **Omitted** only for zero rows; non-zero rows always carry the stamped triple from monthly `days[]`.

---

## 4. How FR-001 reuses `MonthlyIncomeAsync` for roles

**Spec line**: 70 (`FR-001`)

**Context**: «Call registered `OperatorReportingService.MonthlyIncomeAsync` for role; do not duplicate role check logic in the controller.» Unclear how heavy that call should be on the hot path.

**Options**:

- **A.** Controller/service calls **`MonthlyIncomeAsync`** for the same year/month first; on success, reuse its JSON for projection (single round-trip semantics; role implicit in monthly call).
- **B.** Extract or invoke the **same `EnsureReportRole` path** monthly uses **without** requiring a full monthly body fetch (e.g. shared internal check), then fetch only what projection needs.
- **C.** **`MonthlyIncomeAsync` once** per request inside `IncomeMonthDayTable` orchestration (not in controller body logic); controller only forwards to that orchestrator.

---

## 5. Success-criteria ID alignment (traceability)

**Spec lines**: 89–103 (Success Criteria table)

**Context**: Launch brief AC numbering maps e.g. AC-6 → month boundaries (T7), AC-7 → UI (T9), AC-8 → allow-list diffstat, AC-9 → merge-tree. This spec table maps AC-6 → pending (T5), AC-7 → boundaries (T7), AC-8 → UI (T9), AC-9 → diffstat **and** merge. Handoff reports must cite one scheme.

**Options**:

- **A.** Handoff and tests cite **this spec table** (lines 89–103) as the AC IDs.
- **B.** Handoff cites **launch brief AC-1…AC-12 / AC-M** and maps rows in an appendix (spec table treated as draft mis-numbering until amended).
- **C.** Coordinator publishes a **one-line mapping table** (brief AC ↔ spec AC) before implement token; implementation follows brief AC IDs only.