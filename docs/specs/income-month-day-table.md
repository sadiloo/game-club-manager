# Income month day-by-day table (income-11a)

**FR-001** — `GET /api/operator/reports/income/monthly-days?year=<jalali>&month=<1..12>`  
Manager and Owner only (same role gate as `income/monthly` via `MonthlyIncomeAsync` inside the orchestrator). Operator → HTTP 403.

**FR-002** — Response: `{ daysInMonth, rows[], total }`. Each row includes `jalaliYear`, `jalaliMonth`, `jalaliDay`, `workingDay{year,month,day}` (Gregorian triple, synthesized with `JalaliCalendar.ToGregorian` even on zero rows), eleven income tomans aligned with monthly income, and `pendingCardToCardToman`.

**FR-003** — `daysInMonth` from `JalaliCalendar` (months 1–6 → 31, 7–11 → 30, month 12 → 29 or 30). Days missing from monthly `days[]` are zero-filled.

**FR-004** — Eleven income fields in `total` match the monthly roll-up; all twelve amount fields (eleven income + pending) equal the sum of `rows`.

**FR-005** — `pendingCardToCardToman` comes from invoice payment lines (`CardToCard`, `Pending`, non-void, working day in month). `PendingWalletTopUps` are not included.

**FR-006** — Invalid month → HTTP 400, code `invalid_month`, message `ماه نامعتبر است`.

**FR-007** — After «درآمد ماهانه (شمسی)», the panel appends «درآمد روزبه‌روز ماه»: 13 columns (summary headers + «کارت‌به‌کارت در انتظار»), `جمع` row, Latin digit formatting with thousands commas, Jalali dates as `y/m/d` without zero padding, DOM built with `createElement` / `textContent`, horizontal scroll on narrow viewports.

**Tests**: `IncomeMonthDayTableProjectionTests`, `IncomeMonthDayTableApiTests`, `IncomeMonthDayTableUiSelftestTests`, `Scripts/income-month-table-selftest.mjs`.