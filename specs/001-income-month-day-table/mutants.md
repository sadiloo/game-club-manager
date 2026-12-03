# Mutant coverage (income-11a, AC-M)

| Mutant | Killing test(s) |
|--------|-----------------|
| m1 month length off-by-one | `im11a_t1_monthly_days_row_count_matches_jalali_month_length` |
| m2 skip zero-fill | `im11a_t3_*`, `im11a_proj_zero_fill_produces_twelve_zero_amounts` |
| m3 wrong leap rule | `im11a_t1_*`, `im11a_proj_esfand_*` |
| m4 pending in received/C2C | `im11a_t5_pending_c2c_invoice_column_lifecycle_and_wallet_exclusion` |
| m5 total double/missing | `im11a_t2_*`, `im11a_proj_total_*` |
| m6 calendar vs working day | `im11a_t7_*` |
| m7 Operator check dropped | `im11a_t6_operator_token_returns_403` |
| m8 innerHTML | `im11a_t9_income_month_day_table_jsdom_selftest_ok` |
| m9 pending in income total | `im11a_t5_*`, `im11a_t2_*` |
| m10 clock/void filter | `im11a_t5b_*`, `im11a_t5_*` |
| m11 wallet top-up in pending | `im11a_t5_pending_*` |
| m12 duplicate close two rows | `im11a_t5c_*` |

## r2 measurement (evidence: `handoff/income-11a-r2/mutant-runs.log`)

| Mutant | Injected change (summary) | Killing filter | RED | GREEN |
|--------|---------------------------|----------------|-----|-------|
| m1 | `jalaliDay < daysInMonth` loop | `im11a_t1_monthly_days_row_count` | FAIL | PASS |
| m2 | remove `ZeroRow` append | `im11a_t3_missing_days_are_zero_rows` | FAIL | PASS |
| m3 | invert Esfand leap lengths | `im11a_proj_esfand_1403` | FAIL | PASS |
| m4 | pending added to `receivedCardToCardToman` | `im11a_t5_pending_c2c_invoice` | FAIL | PASS |
| m5 | double monthly field in `total` | `im11a_proj_total_twelve_fields` | FAIL | PASS |
| m6 | map by Gregorian day index | `im11a_t7_working_day_maps` | FAIL | PASS |
| m7 | comment `EnsureReportRole()` | `im11a_t6_operator_token_returns_403` | FAIL | PASS |
| m8 | `td.innerHTML` on amount cells | `im11a_t9` | FAIL (retry2) | PASS |
| m9 | inflate `playToman` in total | `im11a_t2_total_equals` | FAIL | PASS |
| m10 | `+1` on `total.receivedMoneyToman` | `im11a_t5b_shifts_off_picked` | FAIL (retry) | PASS |
| m11 | sum all `PendingWalletTopUps` into pending total | `im11a_t5_pending_c2c_invoice_column` | FAIL (retry) | PASS |
| m12 | duplicate `rows.Add` for filled day | `im11a_t5c_shifts_off_duplicate` | FAIL (retry) | PASS |