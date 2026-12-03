# Feature Specification: Income month day-by-day table (income-11a, Figma 11-ع)

**Feature Branch**: `001-income-month-day-table` (implementation targets git branch `cursor/income-11a-staging`)

**Created**: 2026-12-03

**Status**: Clarified (Spec Kit — tasks approved; awaiting implement token)

**Input**: income-11a-brief.md (coordinator input SHA256SUMS verified); design reference `11-reports.r8.js` (r8, not edited in this topic).

**Product rules source of truth**: `docs/specs/income-month-day-table.md` (standalone) plus a one-line link from `docs/specs/S3-operator-panel.md` (FR-008, same commit as code). This file records feature intent and traceability only; binding business rulings are in the approved brief (section 7 / 7A, all CLOSED).

**QA oracle**: catalog row RPT-05 — monthly API exposes `days[]`; manager panel does not yet render a per-day table.

---

## User Scenarios & Testing

### User Story 1 — Manager reviews daily income for one Jalali month (Priority: P1)

A Manager or Owner opens the reports panel, enters a Solar Hijri year and month, and presses «درآمد ماهانه (شمسی)». The existing monthly summary (unchanged from base `8c188639`) stays visible. Below it, a new section titled «درآمد روزبه‌روز ماه» shows one row per calendar day of that month (1..N), 13 columns (day + 11 income columns matching the summary headers + pending card-to-card last), and a final «جمع» row with a numeric total in every column (0 when the sum is zero).

**Why this priority**: Core MVP requirement (RPT-05); unblocks QA and daily operational visibility.

**Independent Test**: `IncomeMonthDayTableApiTests` (T1–T8, T5b, T5c, T6) and `income-month-table-selftest.mjs` (T9) with hand oracles; no values copied from implementation output.

**Acceptance Scenarios**:

1. **Given** a month with no closed income, **When** the Manager requests monthly-days for that Jalali month, **Then** the API returns `daysInMonth` rows of zeros and a zero total with HTTP 200 (AC-3).
2. **Given** day 1405/08/16 with cash 60,000 and card reader 40,000 on the chosen working day, **When** the Manager loads the table, **Then** row 16 shows received 100,000 and all other days are zero (AC-4).
3. **Given** an Operator session, **When** they call monthly-days, **Then** HTTP 403 matches the existing `income/monthly` role gate (AC-1).

---

### User Story 2 — Pending card-to-card shown separately (Priority: P1)

For each closed working day, pending card-to-card **invoice payment** amounts appear only in column 13 «کارت‌به‌کارت در انتظار»; they are not included in «دریافتی», «کارت‌به‌کارت», or any income total. Confirmed, rejected, and void cases behave per brief ruling 6 (AC-5, AC-6).

**Independent Test**: T5, T5b, T5c, T6; mutants m4, m9, m11.

**Acceptance Scenarios**:

1. **Given** 40,000 confirmed C2C and 20,000 pending C2C invoice lines on the same closed day, **When** monthly-days is fetched, **Then** that row shows C2C 40,000, pending 20,000, received excludes 20,000, and «جمع» pending total is 20,000 (AC-5).
2. **Given** a pending C2C wallet top-up, **When** monthly-days is fetched, **Then** it does not appear in column 13 or any income field (OI-3).

---

### User Story 3 — Invalid month handling (Priority: P2)

**When** year/month is not a valid Jalali month (month not 1..12 or impossible year), **Then** HTTP 400 with code `invalid_month` and message «ماه نامعتبر است» (AC-1).

---

### Edge Cases

- Two closes naming the same working day merge into one row (sums all amount fields including pending) — T5c.
- Income not yet stamped to a working day appears in no row and no total (T5b).
- Month boundaries: working day Gregorian triple maps to Jalali via `JalaliCalendar` only (T7).
- Days with only void invoices: full zero row (all 12 amount fields).
- Esfand length: 29 or 30 per `JalaliCalendar.IsLeapYear` (T1, T7).

---

## Requirements

### Functional Requirements

Product IDs from the task prompt; implement only after Spec Kit approval token.

- **FR-001 (R1)**: `GET /api/operator/reports/income/monthly-days?year=<jalali>&month=<1..12>`, Manager and Owner only. Operator → **403 before month validation** when invalid (`IncomeMonthDayTable.EnsureAggregateReportAccess`); valid months still use existing `EnsureReportRole` inside `MonthlyIncomeAsync`. **`OperatorReportingService.MonthlyIncomeAsync` is invoked exactly once** in `IncomeMonthDayTable.BuildAsync`; the controller **only forwards** (parse query, call orchestrator, map status/body). Built with repeatable-read transaction around monthly + pending reads (F1).
- **FR-002 (R2)**: Response shape: `daysInMonth`, `rows[]` (exactly `daysInMonth` entries, Jalali day order 1..N), `total`, and **`monthlyIncome`** — the same roll-up object as `GET …/income/monthly` for the requested Jalali year/month (eleven rollup amount fields plus breakdown arrays) so the panel can render summary + day table in one round-trip. Each row always includes `jalaliYear`, `jalaliMonth`, `jalaliDay`, `workingDay{year,month,day}` (Gregorian triple), eleven income amount fields aligned with monthly income, plus `pendingCardToCardToman` (invoice payment lines only, FR-005). **Zero-fill rows use the same shape:** `workingDay` is synthesized with `JalaliCalendar.ToGregorian(jalaliYear, jalaliMonth, jalaliDay)` (not null, not omitted).
- **FR-003 (R3)**: `daysInMonth` from `JalaliCalendar` (months 1–6 → 31, 7–11 → 30, month 12 → 29 or 30 by `IsLeapYear`). Missing days in monthly `days[]` → zero-filled row with synthesized `workingDay` per FR-002.
- **FR-004 (R4)**: Working day = operator-picked close date (shifts on/off). `total` for the eleven income fields equals monthly roll-up from existing monthly response; `total` equals sum of `rows` for all twelve amount fields (eleven income + pending).
- **FR-005 (R5)**: No new money math except `pendingCardToCardToman` from invoice payment lines (`ConfirmationStatus == Pending`, non-void, working day in month). Do not read `PendingWalletTopUps`. Do not edit `IsReceivedPaymentLine` or existing reporting services.
- **FR-006 (R6)**: Invalid month → HTTP 400, `invalid_month`, «ماه نامعتبر است».
- **FR-007 (R7)**: UI under existing monthly summary after «درآمد ماهانه (شمسی)»: title «درآمد روزبه‌روز ماه»; 13 columns (headers match `renderIncomeSummary` on base for columns 1–12; column 13 «کارت‌به‌کارت در انتظار» last); «جمع» row fills every column; Latin digits with thousands commas, no unit; dates `y/m/d` Latin without zero padding; DOM `createElement`/`textContent` only; horizontal scroll on narrow screens.
- **FR-008 (R8)**: Endpoint and table documented in `docs/specs/` in the same commit as code.

### Key Entities

- **IncomeMonthDayRow**: One Jalali calendar day in a month with working-day triple, twelve tomans.
- **IncomeMonthDayTable**: Projection composing monthly income JSON, zero-fill, totals, and pending map.
- **IncomeMonthDayPending**: Read-only query grouping pending C2C invoice payment lines by working day plus month total.

---

## Success Criteria (acceptance criteria traceability)

| ID | Criterion | Verification (brief) |
|----|-----------|------------------------|
| AC-1 | Route, roles, invalid month | T6 |
| AC-2 | Row count = month length | T1 |
| AC-3 | Zero-fill empty days/month | T3 |
| AC-4 | Hand-oracle day 1405/08/16 | T4 |
| AC-5 | Totals = row sums; cols 1–12 = monthly roll-up | T2, T8 |
| AC-6 | Pending C2C column isolation and lifecycle | T5 |
| AC-7 | Jalali/Gregorian boundaries (T7); UI shape, headers, formatting, text safety (T9) | T7, T9 |
| AC-8 | Allow-list: `git diff --stat` vs base; only allowed paths touched (**gate**) | T082 |
| AC-9 | Trial merge-tree vs PR51 staging; record `app.js` outcome (**informational only**; never blocking) | T081 |
| AC-10 | Docs in same commit | file list |
| AC-11 | Picked working day; open income absent | T5b |
| AC-12 | Duplicate-date close merges | T5c |
| AC-M | Mutants m1–m12 | killing tests named in brief |

---

## Implementation boundaries (Spec Kit — not product rules)

**Allowed paths after `APPROVED: implement specs/001-income-month-day-table`**: per task prompt block 4 (new server files, limited `app.js` block, new tests/scripts, `docs/specs/**`, this feature dir).

**Forbidden**: `OperatorReportingService.cs`, `ShiftIncomeMath.cs`, `OperatorShiftControllers.cs`, billing/money paths, `index.html`, PR51 files except allowed `app.js` hunks, etc.

**Architecture (Rule 2b)**: Month length, zero-fill (with synthesized `workingDay`), totals, pending projection, and the single `MonthlyIncomeAsync` call live in `IncomeMonthDayTable.cs` (orchestrator) and `IncomeMonthDayPending.cs`; `OperatorIncomeMonthDaysController` forwards only.

**Tests**: `GAMECLUB_TEST_DATABASE=Host=localhost;Port=55432;Database=gameclub_test_<unique>;Username=gameclub;Password=gameclub`. Hand oracles T1–T9, T5b, T5c; mutant table m1–m12. TDD evidence in `red-green-log.md` at handoff.

---

## Assumptions

1. Base commit `8c188639a340530af7aeb06aa47bce0a35dc2eed` on `main` remains the implementation parent until handoff.
2. PostgreSQL for server tests is available on port **55432** (never 5432) with user `gameclub` / password `gameclub`.
3. PR51 merge-tree uses `origin/cursor/pr51-r5-staging` for **AC-9 informational** recording only (not a gate).
4. FR-008 delivers `docs/specs/income-month-day-table.md` and a one-line link in `docs/specs/S3-operator-panel.md`.

---

## Clarifications

1. **Q1 (AC-8 / AC-9 split).** بن technical ruling 2026-12-03 04:55 Tehran (no business question). **Option C:** AC-8 = allow-list diffstat (**gate**); AC-9 = merge-tree with PR51 (**informational only**, never blocking). Success Criteria table updated accordingly.

2. **Q2 (docs placement).** بن technical ruling 2026-12-03 04:55 Tehran (no business question). **Option C:** Standalone `docs/specs/income-month-day-table.md` plus a one-line link from `docs/specs/S3-operator-panel.md` (FR-008).

3. **Q3 (`workingDay` on zero-fill rows).** بن technical ruling 2026-12-03 04:55 Tehran (no business question). **Option A:** Every row including zero-fill carries the full date triple; `workingDay` = `JalaliCalendar.ToGregorian(jalaliYear, jalaliMonth, jalaliDay)`; one contract shape.

4. **Q4 (FR-001 role / `MonthlyIncomeAsync`).** بن technical ruling 2026-12-03 04:55 Tehran (no business question). **Option C:** `MonthlyIncomeAsync` called **once** inside the application orchestrator; controller **forwards only** (DDD).

5. **Q5 (AC ID source).** بن technical ruling 2026-12-03 04:55 Tehran (no business question). **Option A:** This spec’s Success Criteria table is the **only** AC ID source for tests and handoff.

---

## Open Questions

None. Brief section 7, 7A, OI-1–OI-4, and duplicate-date close are CLOSED per launch authorization.

---

## Constitution Check

`.specify/memory/constitution.md` is still the placeholder template (not project-ratified). No conflict with this feature. Project conventions: root `AGENTS.md`, `src/GameClub.Server/AGENTS.md`, `.cursor/rules/dotnet-tests.mdc`, `.cursor/rules/specs.mdc`.