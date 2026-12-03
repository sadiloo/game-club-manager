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