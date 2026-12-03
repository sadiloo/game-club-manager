# Income month day-by-day table (income-11a)

**FR-001 (R1)** — `GET /api/operator/reports/income/monthly-days?year=<jalali>&month=<1..12>`, Manager and Owner only. Operator → **403 before month validation** when invalid (`IncomeMonthDayTable.EnsureAggregateReportAccess`); valid months still use existing `EnsureReportRole` inside `MonthlyIncomeAsync`. **`OperatorReportingService.MonthlyIncomeAsync` is invoked exactly once** in `IncomeMonthDayTable.BuildAsync`; the controller **only forwards** (parse query, call orchestrator, map status/body). Built with repeatable-read transaction around monthly + pending reads (F1).

**FR-002 (R2)** — Response shape: `daysInMonth`, `rows[]` (exactly `daysInMonth` entries, Jalali day order 1..N), `total`, and **`monthlyIncome`** — the same roll-up object as `GET …/income/monthly` for the requested Jalali year/month (eleven rollup amount fields plus breakdown arrays) so the panel can render summary + day table in one round-trip. Each row always includes `jalaliYear`, `jalaliMonth`, `jalaliDay`, `workingDay{year,month,day}` (Gregorian triple), eleven income amount fields aligned with monthly income, plus `pendingCardToCardToman` (invoice payment lines only, FR-005). **Zero-fill rows use the same shape:** `workingDay` is synthesized with `JalaliCalendar.ToGregorian(jalaliYear, jalaliMonth, jalaliDay)` (not null, not omitted).

**FR-003 (R3)** — `daysInMonth` from `JalaliCalendar` (months 1–6 → 31, 7–11 → 30, month 12 → 29 or 30 by `IsLeapYear`). Missing days in monthly `days[]` → zero-filled row with synthesized `workingDay` per FR-002.

**FR-004 (R4)** — Eleven income fields in `total` match the monthly roll-up; all twelve amount fields (eleven income + pending) equal the sum of `rows`.

**FR-005 (R5)** — `pendingCardToCardToman` comes from invoice payment lines (`ConfirmationStatus == Pending`, non-void, working day in month). `PendingWalletTopUps` are not included.

**FR-006 (R6)** — Invalid month → HTTP 400, code `invalid_month`, message `ماه نامعتبر است`.

**FR-007 (R7)** — After «درآمد ماهانه (شمسی)», the panel appends «درآمد روزبه‌روز ماه»: 13 columns (summary headers + «کارت‌به‌کارت در انتظار»), `جمع` row, Latin digit formatting with thousands commas, Jalali dates as `y/m/d` without zero padding, DOM built with `createElement` / `textContent`, horizontal scroll on narrow viewports.

**Tests**: `IncomeMonthDayTableProjectionTests`, `IncomeMonthDayTableApiTests`, `IncomeMonthDayTableUiSelftestTests`, `Scripts/income-month-table-selftest.mjs`.