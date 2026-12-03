# Per-test RED evidence (54 methods, r2)

**BASE_ABSENT** on `8c188639`: test types and `IncomeMonthDayTable*` production files do not exist; filter would match 0 tests / build missing symbols.

**RED (pre-green)**: same as BASE_ABSENT at first commit on feature branch before implementation (T020/T050/T062).

**GREEN**: head after implementation — see `red-green-log.md` / filter `IncomeMonthDayTable` 54/54.

| # | Test | BASE_ABSENT / RED reason |
|---|------|--------------------------|
| 1 | `im11a_proj_month_length_months_1_through_6_are_31` | type `IncomeMonthDayTableProjectionTests` absent on base |
| 2 | `im11a_proj_month_length_months_7_through_11_are_30` | same |
| 3 | `im11a_proj_esfand_1403_is_30_days` | same |
| 4 | `im11a_proj_esfand_1404_and_1405_are_29_days` | same |
| 5 | `im11a_proj_zero_fill_produces_twelve_zero_amounts` | same |
| 6 | `im11a_proj_rows_ordered_jalali_day_1_through_n` | same |
| 7 | `im11a_proj_total_rollup_copies_eleven_fields_from_monthly` | same |
| 8 | `im11a_proj_total_twelve_fields_equal_sum_of_rows` | same |
| 9 | `im11a_t1_monthly_days_row_count_matches_jalali_month_length` | `IncomeMonthDayTableApiTests` + endpoint absent |
| 10 | `im11a_t2_total_equals_sum_of_rows_and_matches_monthly_rollup` | same |
| 11 | `im11a_t3_missing_days_are_zero_rows` | same |
| 12 | `im11a_t3_empty_month_all_zero_rows_and_total` | same |
| 13 | `im11a_t4_day_1405_08_16_hand_oracle_cash_and_reader` | same |
| 14 | `im11a_t5_pending_c2c_invoice_column_lifecycle_and_wallet_exclusion` | same |
| 15 | `im11a_t5b_shifts_off_picked_working_day_and_open_income_absent` | same |
| 16 | `im11a_t5b_shifts_on_picked_working_day_and_open_income_absent` | same |
| 17 | `im11a_t5c_shifts_off_duplicate_close_merges_one_row` | same |
| 18 | `im11a_t5c_shifts_on_duplicate_close_merges_one_row` | same |
| 19 | `im11a_t6_operator_token_returns_403` | same |
| 20 | `im11a_t6_no_token_matches_income_monthly_status` | same |
| 21 | `im11a_t6_manager_and_owner_return_200` | same |
| 22 | `im11a_t6_invalid_month_returns_400_invalid_month` | same |
| 23 | `im11a_t7_working_day_maps_to_correct_jalali_row_in_month` | same |
| 24 | `im11a_t7_two_closes_same_picked_working_day_land_on_one_row` | same |
| 25 | `im11a_t8_row_matches_income_daily_per_seeded_day` | same |
| 26 | `im11a_t9_income_month_day_table_jsdom_selftest_ok` | UI test + `income-month-table-selftest.mjs` absent |

Rows 1–25 × theory cases = **54** executed cases at green (plan inventory).