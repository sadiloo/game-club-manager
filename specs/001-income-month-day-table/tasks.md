# Tasks: Income month day-by-day table (income-11a)

**Input**: [spec.md](./spec.md), [plan.md](./plan.md)  
**Branch**: `cursor/income-11a-staging` · **Base**: `8c188639a340530af7aeb06aa47bce0a35dc2eed`  
**Handoff test target**: `GameClub.Server.Tests` **756** / **757** Release (parent gate 756 + r5b `t17`/`t18` − one `t12` case); topic **65** `im11a_*`; PackageRemoval **59**; Billing **222**; Kiosk.Core **228**

**TDD log**: `specs/001-income-month-day-table/red-green-log.md` (every RED/CHARACTERIZATION/BASE_ABSENT entry before GREEN).

**Legend**: **RED** = must fail before implementation (on base: test file **BASE_ABSENT** until added; after add, must fail until GREEN). **CHARACTERIZATION** = must pass on base `8c188639` (log pass honestly). **GREEN** = production/UI/docs code (only after implement token; not in this gate).

**DDD**: Domain/projection in `src/GameClub.Server/Operator/IncomeMonthDayTable.cs` and `IncomeMonthDayPending.cs`; `OperatorIncomeMonthDaysController.cs` maps HTTP only (query parse, service call, status/body).

---

## Phase 1: Setup and baseline

- [ ] **T001** Create `specs/001-income-month-day-table/red-green-log.md` (table: task id, test filter, RED|CHARACTERIZATION|BASE_ABSENT, command summary, outcome).
- [ ] **T002** **[CHARACTERIZATION]** On base `8c188639`, run full `GameClub.Server.Tests` Release + Debug with `GAMECLUB_TEST_DATABASE=Host=localhost;Port=55432;Database=gameclub_test_<unique>;Username=gameclub;Password=gameclub`; log **692/692** each in `red-green-log.md` (parity check before any new tests).

---

## Phase 2: User Story 1 — Projection (P1) · `IncomeMonthDayTableProjectionTests` (18 cases)

> All methods **RED** (BASE_ABSENT on base until file exists). Test file: `tests/GameClub.Server.Tests/IncomeMonthDayTableProjectionTests.cs`.

- [ ] **T010** **[RED]** Add `im11a_proj_month_length_months_1_through_6_are_31` — `[Theory]` × **6** `InlineData` (months 1–6). Run filter; log **BASE_ABSENT** then **RED** before T020.
- [ ] **T011** **[RED]** Add `im11a_proj_month_length_months_7_through_11_are_30` — `[Theory]` × **5** `InlineData` (months 7–11). Log **RED** before T020.
- [ ] **T012** **[RED]** Add `im11a_proj_esfand_1403_is_30_days` — `[Fact]` × 1. Log **RED** before T020.
- [ ] **T013** **[RED]** Add `im11a_proj_esfand_1404_and_1405_are_29_days` — `[Theory]` × **2** `InlineData` (1404; 1405). Log **RED** before T020.
- [ ] **T014** **[RED]** Add `im11a_proj_zero_fill_produces_twelve_zero_amounts` — `[Fact]` × 1; assert zero amounts **and** `workingDay` = `JalaliCalendar.ToGregorian` for that Jalali day (Q3). Log **RED** before T020.
- [ ] **T015** **[RED]** Add `im11a_proj_rows_ordered_jalali_day_1_through_n` — `[Fact]` × 1. Log **RED** before T020.
- [ ] **T016** **[RED]** Add `im11a_proj_total_rollup_copies_eleven_fields_from_monthly` — `[Fact]` × 1. Log **RED** before T020.
- [ ] **T017** **[RED]** Add `im11a_proj_total_twelve_fields_equal_sum_of_rows` — `[Fact]` × 1. Log **RED** before T020.

### Implementation (after RED log for T010–T017)

- [ ] **T020** **[GREEN]** Implement `src/GameClub.Server/Operator/IncomeMonthDayTable.cs` (month length, zero-fill, roll-up totals, row ordering, twelve-field total sum; no HTTP). Re-run projection filter; log **GREEN**.

---

## Phase 3: User Story 1 — API + pending (P1) · `IncomeMonthDayTableApiTests` (35 cases)

> Test file: `tests/GameClub.Server.Tests/IncomeMonthDayTableApiTests.cs`. All **RED** / **BASE_ABSENT** until controller + pending exist.

- [ ] **T030** **[RED]** Add `im11a_t1_monthly_days_row_count_matches_jalali_month_length` — `[Theory]` × **8** `InlineData` (1405/01→31; 1405/06→31; 1405/07→30; 1405/08→30; 1405/11→30; 1403/12→30; 1404/12→29; 1405/12→29). Log **RED** before T050–T052.
- [ ] **T031** **[RED]** Add `im11a_t2_total_equals_sum_of_rows_and_matches_monthly_rollup` — `[Fact]` × 1. Log **RED**.
- [ ] **T032** **[RED]** Add `im11a_t3_missing_days_are_zero_rows` — `[Fact]` × 1; every row includes synthesized `workingDay` triple (Q3). Log **RED**.
- [ ] **T033** **[RED]** Add `im11a_t3_empty_month_all_zero_rows_and_total` — `[Fact]` × 1; same full row shape on all days (Q3). Log **RED**.
- [ ] **T034** **[RED]** Add `im11a_t4_day_1405_08_16_hand_oracle_cash_and_reader` — `[Fact]` × 1. Log **RED**.
- [ ] **T035** **[RED]** Add `im11a_t5_pending_c2c_invoice_column_lifecycle_and_wallet_exclusion` — `[Fact]` × 1. Log **RED**.
- [ ] **T036** **[RED]** Add `im11a_t5b_shifts_off_picked_working_day_and_open_income_absent` — `[Fact]` × 1. Log **RED**.
- [ ] **T037** **[RED]** Add `im11a_t5b_shifts_on_picked_working_day_and_open_income_absent` — `[Fact]` × 1. Log **RED**.
- [ ] **T038** **[RED]** Add `im11a_t5c_shifts_off_duplicate_close_merges_one_row` — `[Fact]` × 1. Log **RED**.
- [ ] **T039** **[RED]** Add `im11a_t5c_shifts_on_duplicate_close_merges_one_row` — `[Fact]` × 1. Log **RED**.
- [ ] **T040** **[RED]** Add `im11a_t6_operator_token_returns_403` — `[Fact]` × 1. Log **RED**.
- [ ] **T041** **[RED]** Add `im11a_t6_no_token_matches_income_monthly_status` — `[Fact]` × 1. Log **RED**.
- [ ] **T042** **[RED]** Add `im11a_t6_manager_and_owner_return_200` — `[Theory]` × **2** `InlineData` (Manager; Owner). Log **RED**.
- [ ] **T043** **[RED]** Add `im11a_t6_invalid_month_returns_400_invalid_month` — `[Theory]` × **3** `InlineData` (month 0; month 13; impossible Jalali year). Log **RED**.
- [ ] **T044** **[RED]** Add `im11a_t7_working_day_maps_to_correct_jalali_row_in_month` — `[Theory]` × **9** `InlineData` (boundaries per plan). Log **RED**.
- [ ] **T045** **[RED]** Add `im11a_t7_two_closes_same_picked_working_day_land_on_one_row` — `[Fact]` × 1. Log **RED**.
- [ ] **T046** **[RED]** Add `im11a_t8_row_matches_income_daily_per_seeded_day` — `[Fact]` × 1. Log **RED**.

### Implementation (order: pending service → orchestration → HTTP mapper)

- [ ] **T050** **[GREEN]** Implement `src/GameClub.Server/Operator/IncomeMonthDayPending.cs` (invoice payment lines only; per-day + grouped total; no `PendingWalletTopUps`). Re-run API tests that need pending (T035+); log **GREEN** steps.
- [ ] **T051** **[GREEN]** Extend `IncomeMonthDayTable.cs` orchestrator: call **`MonthlyIncomeAsync` exactly once** (role + monthly JSON), compose pending map, invalid month validation, zero-fill with synthesized `workingDay` (Q3–Q4). Re-run API filter; log **GREEN**.
- [ ] **T052** **[GREEN]** Implement `src/GameClub.Server/Controllers/OperatorIncomeMonthDaysController.cs` — HTTP only: parse `year`/`month`, **forward to orchestrator only**; map status/body. Explicit: **`MonthlyIncomeAsync` is not called in the controller** (role via orchestrator’s single monthly call). No month/day/total logic in controller. Re-run full `IncomeMonthDayTableApiTests`; log **GREEN** for T030–T046.

---

## Phase 4: User Story 1 — UI (P1) · T9

- [ ] **T060** **[RED]** Add `tests/GameClub.Server.Tests/IncomeMonthDayTableUiSelftestTests.cs` with `im11a_t9_income_month_day_table_jsdom_selftest_ok` — `[Fact]` × 1. Add stub `tests/GameClub.Server.Tests/Scripts/income-month-table-selftest.mjs` (fails until block exists). Log **BASE_ABSENT** then **RED** before T062–T063.
- [ ] **T062** **[GREEN]** Implement marked block in `src/GameClub.Server/wwwroot/operator/app.js` (`// --- income month day table ---` … `// --- end income month day table ---`) and extend monthly handler per FR-007 (DOM only).
- [ ] **T063** **[GREEN]** Complete `income-month-table-selftest.mjs` (30/31/29 fixtures, 13 headers, formatting, overflow, error path). Re-run T060; log **GREEN**.

---

## Phase 5: Documentation (FR-008, AC-10)

- [ ] **T070** **[GREEN]** Add `docs/specs/income-month-day-table.md` (endpoint, response shape, synthesized `workingDay`, UI behavior; FR IDs). Add **one-line link** in `docs/specs/S3-operator-panel.md` (Q2). Same commit as code (implementation phase).

---

## Phase 6: Handoff verification (no product code)

- [ ] **T080** **[CHARACTERIZATION]** Full `GameClub.Server.Tests` Release + Debug → **746/746**, 0 failed; PackageRemoval* **59**; Billing **222**; Kiosk.Core **228**; log in `red-green-log.md`.
- [ ] **T081** **Informational (AC-9)** Run `git merge-tree` (or equivalent) vs `origin/cursor/pr51-r5-staging` and record `app.js` hunk outcome in handoff report — **not** a merge gate; do not fix PR51 conflicts.
- [ ] **T082** **Allow-list (AC-8)** Record `git diff --stat` against base `8c188639`; confirm only allowed paths touched.

---

## Task inventory cross-check (54 xUnit cases)

| File | Methods | Expanded cases |
|------|---------|----------------|
| `IncomeMonthDayTableProjectionTests` | 8 | 6+5+1+2+1+1+1+1 = **18** |
| `IncomeMonthDayTableApiTests` | 17 | 8+1+1+1+1+1+1+1+1+1+1+1+2+3+9+1+1 = **35** |
| `IncomeMonthDayTableUiSelftestTests` | 1 | **1** |
| **Total** | **26 methods** | **54 cases** |

## Dependencies (summary)

```text
T001 → T002 → T010–T017 (RED) → T020 (GREEN)
→ T030–T046 (RED) → T050 → T051 → T052
→ T060 (RED) → T062 → T063
→ T070 → T080–T082
```

## Notes

- **No CHARACTERIZATION** among the 54 new tests (all **RED** / **BASE_ABSENT** on `8c188639`).
- Mutants **m1–m12** (AC-M): covered by tests named in plan; no extra xUnit methods.
- Implementation tasks **T020+** run only after coordinator issues `APPROVED: implement specs/001-income-month-day-table`.

---

## Phase r8 (tests + docs only, base `eac6bfa`)

- [ ] **Tr8-1** **[RED→GREEN]** `im11a_t16_*`: seed settled C2C via `PaymentConfirmationStatus.Settled` (not `Confirmed` from `/confirm`); assert received not pending. Mutant **X3** (Settled counted as pending) RED on `t16` filter; GREEN after revert. Log in `red-green-log.md`.
- [ ] **Tr8-2** **[GREEN]** Publish FR-001/FR-002 (`monthlyIncome`, role gate) in `docs/specs/income-month-day-table.md` matching topic `spec.md` exactly.
- [ ] **Tr8-3** **[RED→GREEN]** Jsdom **J6/N1b**: `byOperator` amounts comma-formatted in monthly summary; mutant **J6-byOperator** removes formatting → RED; GREEN after revert.
- [ ] **Tr8-4** `follow-ups.md` Known items: **N1b**, **Ds13** checkpoint pollution (main `8c18863`).
- [ ] **Tr8-5** Self-gate: Server.Tests R+D on pinned `GAMECLUB_TEST_DATABASE` port **55432**; `IncomeMonthDay*`; PackageRemoval **59**; selftest; handoff `income11a-r8/`.