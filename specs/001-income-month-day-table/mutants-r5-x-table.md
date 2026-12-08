# r5 mutants (`mutant-runs-r5.log`, r5c baseline)

| ID | Injection (summary) | Killer (`failed=`) | Notes |
|----|---------------------|-------------------|-------|
| m13 | Drop repeatable-read tx in `IncomeMonthDayTable.BuildAsync` | `im11a_t11_confirm_interleaved_between_reads_keeps_received_plus_pending_invariant` | |
| m14 | Disable `im11aMonthlyIncomeLoadSeq` stale guard | `jsdom:stale monthly-days response must be dropped; ...` | jsdom via `node income-month-table-selftest.mjs` |
| m15 | Skip last-day `ValidateJalaliMonth` | `im11a_t12_extreme_jalali_year_month_returns_400_not_500` | |
| m16 | Remove SQL working-day predicate in `BoundedMonthLines` | `im11a_t18_pending_query_sql_contains_working_day_bounds` | t18 asserts `@y1/@y2` + comparators in SQL |
| X3 | Include non-rejected C2C in pending SQL | `im11a_t15_pending_status_matrix_rp2_oracle` | |
| X4 | Drop in-memory Jalali filter in `QueryMonthAsync` | *(equivalent on VM fixtures)* | Layered proof below |
| X5 | Roll-up `total` from last Jalali day row | `im11a_t2_total_equals_sum_of_rows_and_matches_monthly_rollup` | |
| X6 | Same-day pending overwrite (`=` not `CheckedAdd`) | `im11a_t15_pending_status_matrix_rp2_oracle` | |
| X7 | Skip last Jalali day in pending aggregation | `im11a_t15_pending_status_matrix_rp2_oracle` | |
| X11 | Force `walletTopUpToman=0` on filled rows | `im11a_t17_rp7_wallet_and_gift_columns_match_shift_income_on_jalali_day_10` | |
| X13 | Force `giftIssuedToman=0` on filled rows | `im11a_t17_rp7_wallet_and_gift_columns_match_shift_income_on_jalali_day_10` | |
| X15 | Wrong pending month total (`+1`) | `im11a_t2_total_equals_sum_of_rows_and_matches_monthly_rollup` | |
| X16 | Drop pending column in UI row cells | `jsdom:…pending cell missing (X16)…` | |
| X17 | `innerHTML` for amount cells | `jsdom:xss: amount cell must not create img nodes (X17 innerHTML)` | XSS fixture + `querySelectorAll('img')` |
| X18 | Total row from last data row | `jsdom:…total row must use total.pending not last day (X18)…` | |
| X20 | `innerHTML` for day label cell | `jsdom:xss: day cell must not create img nodes (X20 innerHTML)` | XSS fixture on `jalaliYear` label |

## X4 layering (empirical + structural)

1. **SQL envelope** — `BoundedMonthLines` applies the gregorian working-day window from `WorkingDayBounds` (see `IncomeMonthDayPending.cs`). Stray invoice working days outside that window never enter the EF query; **`im11a_t18`** REDs if those predicates are removed (SQL loses bound parameters/comparators).
2. **In-memory Jalali guard** — `QueryMonthAsync` drops rows whose gregorian working day maps outside the requested Jalali month (`jalali.Year/Month` check). This is defence-in-depth for rows still inside the SQL envelope but mapping across Jalali boundaries.
3. **Empirical probe** — Injecting X4 (drop in-memory guard only) leaves **`im11a_t10b`**, **`im11a_t15`**, and RP2 fixtures unchanged on port **55432**: every out-of-month line in seeds sits outside the SQL envelope or fails status filters first. Re-running the X4 inject+`im11a_t10b` on r5c gives **ec=0** (equivalent on VM); a line *inside* the envelope with foreign Jalali mapping would be killed by t10b if present.