# plan delta (income-11a r5/r5b)

## `monthlyIncome` on `GET /api/operator/reports/income/monthly-days`

The monthly-days JSON now includes a top-level `monthlyIncome` object alongside `rows`, `total`, and `daysInMonth`. It is the same shape as `GET /api/operator/reports/income/monthly` for the requested Jalali year/month (eleven rollup amount fields plus breakdown arrays). The operator panel monthly button uses this field so a single HTTP round-trip can render the existing income summary and the day table without a second `monthly` request. Covered by `im11a_t13_monthly_days_response_includes_monthly_income_rollup` and the jsdom stale-response selftest.