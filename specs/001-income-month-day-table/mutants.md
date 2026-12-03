# Mutant coverage (income-11a, AC-M)

| Mutant | Definition (spec/tasks) | Killing test(s) |
|--------|------------------------|-----------------|
| m1 | month length off-by-one | `im11a_t1_monthly_days_row_count_matches_jalali_month_length` |
| m2 | skip zero-fill | `im11a_t3_*`, `im11a_proj_zero_fill_produces_twelve_zero_amounts` |
| m3 | wrong leap rule | `im11a_t1_*`, `im11a_proj_esfand_*` |
| m4 | pending in received/C2C column | `im11a_t5_pending_c2c_invoice_column_lifecycle_and_wallet_exclusion` |
| m5 | total double/missing | `im11a_t2_*`, `im11a_proj_total_*` |
| m6 | calendar vs working day | `im11a_t7_*` |
| m7 | Operator check dropped | `im11a_t6_operator_token_returns_403` |
| m8 | innerHTML | `im11a_t9_income_month_day_table_jsdom_selftest_ok` |
| m9 | pending in income total | `im11a_t5_*`, `im11a_t2_*` |
| m10 | clock/void filter (split r4: m10a void, m10b clock, m10c bundle) | `im11a_t10a_*`, `im11a_t10b_*`, `im11a_t5_*` |
| m11 | wallet top-up in pending | `im11a_t5_pending_*` |
| m12 | duplicate close two rows | `im11a_t5c_*` |

## r3 measurement (`mutant-runs-r3.log`)

| Mutant | Injection (as defined) | Filter | RED ec | GREEN ec | Notes |
|--------|------------------------|--------|--------|----------|-------|
| m1 | `jalaliDay < daysInMonth` | `im11a_t1_monthly_days_row_count` | 1 | 0 | KILLED |
| m2 | skip `ZeroRow` else branch | `im11a_t3_missing_days_are_zero_rows` | 1 | 0 | KILLED |
| m3 | invert Esfand leap lengths | `im11a_proj_esfand_1403` | 1 | 0 | KILLED |
| m4 | `receivedCardToCardToman + pendingToman` on row | `im11a_t5_pending_c2c_invoice` | 1 | 0 | KILLED |
| m5 | double each monthly field in `total` | `im11a_proj_total_twelve_fields` | 1 | 0 | KILLED |
| m6 | map row by Gregorian day index | `im11a_t7_working_day_maps` | 1 | 0 | KILLED |
| m7 | remove `EnsureReportRole()` | `im11a_t6_operator_token_returns_403` | 1 | 0 | KILLED |
| m8 | `wrap.innerHTML = "<div>x</div>"` before table build (original r2 injection) | `im11a_t9` | 1 | 0 | KILLED after r3 selftest guard (innerHTML-only sibling count) |
| m9 | `receivedMoneyToman + pending` on row and in `total` | `im11a_t2_total_equals\|im11a_t5_pending` | 1 | 0 | KILLED |
| m10 | (r3 bundle; superseded by m10c) | — | — | — | see `mutant-runs-r3.log` |
| m10a | drop void exclusion only: `IncomeMonthDayPending` `Status != "void"` + disable `BuildIncomeForWorkingDayAsync` void skip | `im11a_t10a_voided` | 1 | 0 | KILLED (pending 31k vs 20k) |
| m10b | clock-only: remove Jalali month filter in `IncomeMonthDayPending.QueryMonthAsync` | `im11a_t10b_pending_outside` | 1 | 0 | KILLED (total 68k vs 18k) |
| m10c | combined: m10a void + drop `ConfirmationStatus==Pending` + reporting void skip | `im11a_t10a_\|im11a_t5_pending` | 1 | 0 | extra row; KILLED ec=1 |
| m11 | sum all `PendingWalletTopUps` into pending total | `im11a_t5_pending_c2c_invoice` | 1 | 0 | KILLED |
| m12 | duplicate `rows.Add` for filled day | `im11a_t5c_shifts_off_duplicate` | 1 | 0 | KILLED |

Logs: `mutant-runs-r3.log`, `mutant-runs-r4.log` (m10a/b/c; failed test names in log body).

## r5 / r5b (`mutant-runs-r5.log`)

See [mutants-r5-x-table.md](./mutants-r5-x-table.md) for the full X-row table, injector summaries, and **X4 equivalence** proof. Forbidden paths (money/billing/`ShiftIncomeMath`, `OperatorReportingService.cs`) were not mutated in r5b.