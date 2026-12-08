# Implementation Plan: Income month day-by-day table (income-11a)

**Branch**: `cursor/income-11a-staging` | **Date**: 2026-12-03 | **Spec**: [spec.md](./spec.md)

**Base commit**: `8c188639a340530af7aeb06aa47bce0a35dc2eed` (`main`)

## Summary

Add a read-only endpoint `GET /api/operator/reports/income/monthly-days` and a manager-panel table «درآمد روزبه‌روز ماه» (13 columns) under the existing monthly summary. Server-side projection zero-fills every Jalali day in the month, reuses monthly income roll-up totals, and adds per-day pending card-to-card from a new query service. UI uses a marked `app.js` block and existing monthly button flow. All money rules remain in existing reporting code (unchanged).

## Technical Context

**Language/Version**: C# / .NET 10 (server), JavaScript (operator PWA static `app.js`), xUnit + jsdom selftest

**Primary Dependencies**: ASP.NET Core, EF Core + Npgsql, `GameClub.Billing.JalaliCalendar`, existing `OperatorReportingService.MonthlyIncomeAsync`

**Storage**: PostgreSQL (tests via `GAMECLUB_TEST_DATABASE` on port 55432)

**Testing**: `scripts/agent/test.sh`; hand-oracle tests T1–T9, T5b, T5c; mutant m1–m12; TDD with `red-green-log.md` at handoff

**Target Platform**: Linux agent (net10.0 tests + builds); net48 compile-only per AGENTS.md

**Constraints**: No edits to forbidden paths in spec; Rule 2b (logic in `IncomeMonthDayTable.cs` / `IncomeMonthDayPending.cs`); one squash commit; docs in same commit as code

## Base quality gate (measured on this VM, 2026-12-03)

**Parent**: `8c188639a340530af7aeb06aa47bce0a35dc2eed`

**PowerShell (required for `RestoreOldDumpOntoNewerSchemaTests`)**:

```text
$ pwsh --version
PowerShell 7.7.0
```

**PostgreSQL**: `Host=localhost;Port=55432;Username=gameclub;Password=gameclub` (unique `Database=gameclub_test_<unique>` per run; env never unset).

| Suite | Configuration | Measured result |
|--------|----------------|-----------------|
| `GameClub.Server.Tests` | Release, net10.0 | **692 passed, 0 failed, 692 total** |
| `GameClub.Server.Tests` | Debug, net10.0 | **692 passed, 0 failed, 692 total** |
| `PackageRemoval*` (filter) | Release | **59 passed, 0 failed, 59 total** |
| `GameClub.Billing.Tests` | Release | **222 passed, 0 failed, 222 total** |
| `GameClub.Kiosk.Core.Tests` | Release | **228 passed, 0 failed, 228 total** |

Full logs: `/tmp/agent-test-DR0e.log` (Release), `/tmp/agent-test-SuX9.log` (Debug).

### Test target for this feature (measured base + declared delta)

**Measured base** (parent `8c188639`, this VM): `GameClub.Server.Tests` **692** passed, **0** failed, **692** total (Release and Debug equal).

**Declared delta: N = 54** new xUnit cases in `GameClub.Server.Tests` (Theory expansions counted per `InlineData` row below). Handoff target:

| Suite | Target (exact) |
|--------|----------------|
| `GameClub.Server.Tests` | **746** passed, **0** failed, **746** total (= **692 + 54**); Release **==** Debug |
| `PackageRemoval*` (filter) | **59** passed, **0** failed |
| `GameClub.Billing.Tests` | **222** passed, **0** failed |
| `GameClub.Kiosk.Core.Tests` | **228** passed, **0** failed |

If the base SHA changes, **re-measure** the base on that parent and keep **base + 54** for Server.Tests. Do not copy totals from another branch report.

#### `IncomeMonthDayTableApiTests` (35 cases) — T1–T8, T5b, T5c, T6

| # | Method | Kind | Expanded cases | Maps |
|---|--------|------|----------------|------|
| 1 | `im11a_t1_monthly_days_row_count_matches_jalali_month_length` | `[Theory]` × **8** `InlineData` | 1405/01→31; 1405/06→31; 1405/07→30; 1405/08→30; 1405/11→30; 1403/12→30; 1404/12→29; 1405/12→29 | T1 |
| 2 | `im11a_t2_total_equals_sum_of_rows_and_matches_monthly_rollup` | `[Fact]` × 1 | — | T2 |
| 3 | `im11a_t3_missing_days_are_zero_rows` | `[Fact]` × 1 | — | T3 |
| 4 | `im11a_t3_empty_month_all_zero_rows_and_total` | `[Fact]` × 1 | — | T3 |
| 5 | `im11a_t4_day_1405_08_16_hand_oracle_cash_and_reader` | `[Fact]` × 1 | — | T4 |
| 6 | `im11a_t5_pending_c2c_invoice_column_lifecycle_and_wallet_exclusion` | `[Fact]` × 1 | — | T5 / AC-5 |
| 7 | `im11a_t5b_shifts_off_picked_working_day_and_open_income_absent` | `[Fact]` × 1 | — | T5b / AC-11 |
| 8 | `im11a_t5b_shifts_on_picked_working_day_and_open_income_absent` | `[Fact]` × 1 | — | T5b / AC-11 |
| 9 | `im11a_t5c_shifts_off_duplicate_close_merges_one_row` | `[Fact]` × 1 | — | T5c / AC-12 |
| 10 | `im11a_t5c_shifts_on_duplicate_close_merges_one_row` | `[Fact]` × 1 | — | T5c / AC-12 |
| 11 | `im11a_t6_operator_token_returns_403` | `[Fact]` × 1 | — | T6 |
| 12 | `im11a_t6_no_token_matches_income_monthly_status` | `[Fact]` × 1 | — | T6 |
| 13 | `im11a_t6_manager_and_owner_return_200` | `[Theory]` × **2** `InlineData` | Manager; Owner | T6 |
| 14 | `im11a_t6_invalid_month_returns_400_invalid_month` | `[Theory]` × **3** `InlineData` | month 0; month 13; impossible Jalali year | T6 / AC-1 |
| 15 | `im11a_t7_working_day_maps_to_correct_jalali_row_in_month` | `[Theory]` × **9** `InlineData` | 2026-10-22→1405/07/30; 2026-10-23→1405/08/01; 2026-11-21→1405/08/30; 2026-11-22→1405/09/01; 2026-03-20→1404/12/29; 2026-03-21→1405/01/01; 2025-03-20→1403/12/30; 2027-03-20→1405/12/29; 2027-03-21→1406/01/01 | T7 / AC-6 |
| 16 | `im11a_t7_two_closes_same_picked_working_day_land_on_one_row` | `[Fact]` × 1 | 23:50 and 00:10 Tehran, same picked day | T7 |
| 17 | `im11a_t8_row_matches_income_daily_per_seeded_day` | `[Fact]` × 1 | — | T8 |

**Api subtotal: 8 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 2 + 3 + 9 + 1 + 1 = 35**

#### `IncomeMonthDayTableProjectionTests` (18 cases)

| # | Method | Kind | Expanded cases |
|---|--------|------|----------------|
| 1 | `im11a_proj_month_length_months_1_through_6_are_31` | `[Theory]` × **6** `InlineData` | months 1–6 |
| 2 | `im11a_proj_month_length_months_7_through_11_are_30` | `[Theory]` × **5** `InlineData` | months 7–11 |
| 3 | `im11a_proj_esfand_1403_is_30_days` | `[Fact]` × 1 | leap Esfand |
| 4 | `im11a_proj_esfand_1404_and_1405_are_29_days` | `[Theory]` × **2** `InlineData` | 1404; 1405 |
| 5 | `im11a_proj_zero_fill_produces_twelve_zero_amounts` | `[Fact]` × 1 | m2 |
| 6 | `im11a_proj_rows_ordered_jalali_day_1_through_n` | `[Fact]` × 1 | |
| 7 | `im11a_proj_total_rollup_copies_eleven_fields_from_monthly` | `[Fact]` × 1 | |
| 8 | `im11a_proj_total_twelve_fields_equal_sum_of_rows` | `[Fact]` × 1 | m5 |

**Projection subtotal: 6 + 5 + 1 + 2 + 1 + 1 + 1 + 1 = 18**

#### `IncomeMonthDayTableUiSelftestTests` (1 case) — T9 wrapper

| # | Method | Kind | Expanded cases | Maps |
|---|--------|------|----------------|------|
| 1 | `im11a_t9_income_month_day_table_jsdom_selftest_ok` | `[Fact]` × 1 | runs `Scripts/income-month-table-selftest.mjs` (30/31/29 fixtures, headers, formatting, text safety, error path — asserted inside mjs) | T9 / AC-7 |

**Ui subtotal: 1**

**Grand total N = 35 + 18 + 1 = 54.** Mutants m1–m12 map to the rows above (per brief T10); no extra xUnit cases beyond this inventory.

### r4 + r5 reconciliation (measured Release R==D, parent `9caeffe`)

| Milestone | Server.Tests total | `IncomeMonthDay*` topic |
|-----------|-------------------|-------------------------|
| Gate (plan above) | 746 | 54 |
| r4 (`plan-delta-note.md`) | **748** (+2: `im11a_t10a_*`, `im11a_t10b_*`) | **56** |
| r5 (QA display + review steer) | **756** (+8) | **64** |
| r5b (box gate + rulings) | **757** total, **756** pass (VM); **+`im11a_t17`,`im11a_t18`** | **65** `im11a_*` |

**r5 +8 rows:** `im11a_t11_*` (F1 race); `im11a_t6_operator_invalid_month_*` ×2 (F6); `im11a_t12_*` ×2 (F3); `im11a_t13_*` (`monthlyIncome`, F8); `im11a_t14_*` / `im11a_t15_*` (F4 + RP2). Jsdom selftest extended (stale generation, pending header, total row, summary commas) under existing `im11a_t9_*` wrapper — no extra xUnit case.

PackageRemoval **59**, Billing **222**, KC **228** unchanged.

## Constitution Check

`.specify/memory/constitution.md` is an unfilled template — no ratified gates. This plan follows root `AGENTS.md`, `src/GameClub.Server/AGENTS.md`, and KERNEL-SK v2.2 Rules 1–2b from the task prompt.

**Pre-implementation gate**: pass  
**Post-design gate**: re-check that no business logic landed in controllers (Rule 2b).

## Project Structure

### Documentation (this feature)

```text
specs/001-income-month-day-table/
├── spec.md
├── plan.md              # this file
└── tasks.md             # Phase P5 (next gate, not yet written)

docs/specs/
├── income-month-day-table.md   # FR-008, standalone
└── S3-operator-panel.md        # one-line link only (FR-008)
```

### Source Code (this feature)

```text
src/GameClub.Server/
├── Operator/
│   ├── IncomeMonthDayTable.cs          # NEW: projection, zero-fill, totals
│   └── IncomeMonthDayPending.cs        # NEW: pending C2C invoice lines only
├── Controllers/
│   └── OperatorIncomeMonthDaysController.cs  # NEW: HTTP mapping only
└── wwwroot/operator/app.js             # EDIT: monthly handler + marked block only

tests/GameClub.Server.Tests/
├── IncomeMonthDayTableProjectionTests.cs
├── IncomeMonthDayTableApiTests.cs
├── IncomeMonthDayTableUiSelftestTests.cs
└── Scripts/income-month-table-selftest.mjs
```

**Structure decision**: Single ASP.NET Core service extension; no new projects; reuse `S3TestHelpers` and existing auth patterns.

## Architecture

### HTTP

- Route: `GET /api/operator/reports/income/monthly-days?year=&month=`
- **Orchestrator** (`IncomeMonthDayTable.cs`): calls `MonthlyIncomeAsync` **once** (role + monthly JSON); invalid month/year → 400, `invalid_month`, «ماه نامعتبر است».
- **Controller**: parse query, forward to orchestrator, map status/body only (no role/month/day/total logic).

### Domain (`IncomeMonthDayTable.cs`)

1. Validate Jalali month via `JalaliCalendar.EnsureExists` / month range.
2. Call `MonthlyIncomeAsync` → parse `daysInMonth` from calendar; build map keyed by Jalali day from `days[]`.
3. Call `IncomeMonthDayPending` for per-working-day pending sums + month grouped total.
4. Emit `rows[1..N]` zero-filled; each row’s `workingDay` = `JalaliCalendar.ToGregorian(jalaliYear, jalaliMonth, jalaliDay)` even when amounts are zero; attach pending per row; set `total` — eleven fields from monthly roll-up, pending from pending service (not summed into income).

### Pending (`IncomeMonthDayPending.cs`)

- EF query: `PaymentLines` + invoices, `Method == CardToCard`, `ConfirmationStatus == Pending`, invoice not void, working-day triple in requested Jalali month.
- Group by working-day triple; return dictionary + total.
- **Must not** reference `PendingWalletTopUps`.

### UI (`app.js`)

- On successful monthly income fetch, also fetch `monthly-days`.
- Append section after yearly handler block location (marked `// --- income month day table ---`).
- Headers from same array as `renderIncomeSummary` (lines 1761 area on base) + «کارت‌به‌کارت در انتظار».
- `createElement` / `textContent`; container `overflow-x: auto`.

### Docs

- `docs/specs/income-month-day-table.md` (standalone): request/response JSON shape, synthesized `workingDay` on zero rows, role rules, UI behavior — references FR IDs.
- One-line link from `docs/specs/S3-operator-panel.md` to that file (FR-008; same commit).

## Phase 0 — Research (complete)

| Topic | Decision | Source |
|--------|----------|--------|
| Month length | `JalaliCalendar` / `PersianCalendar.IsLeapYear` | Brief R3, preflight |
| Income fields | Reuse monthly JSON; no change to `BuildIncomeForWorkingDayAsync` | Brief §4 |
| Pending scope | Invoice payment lines only | Brief R5, OI-3 |
| Working day | Stored triple at close; merge duplicate closes | Brief R4, T5c |
| UI headers | `app.js:1761` on base `8c188639` | Brief 5b |
| PR51 / `app.js` | Disjoint hunks on base; run `git merge-tree` vs `origin/cursor/pr51-r5-staging` and record in handoff (**AC-9 informational only**, not a merge gate) | Brief AC-9 (binding per coordinator 2026-12-03) |

No unresolved research items.

## Phase 1 — Design

### Data model (API)

- **Response**: `{ daysInMonth, rows[], total }` — see FR-002 in spec.md.
- **Row**: jalali triple; `workingDay` Gregorian triple (synthesized for zero-fill rows); 11 income tomans; `pendingCardToCardToman`.

### Contracts

- OpenAPI not used today; contract documented in `docs/specs/` and asserted by `IncomeMonthDayTableApiTests`.

### Test layout

| File | Scope |
|------|--------|
| `IncomeMonthDayTableProjectionTests.cs` | Pure projection unit tests (month length, zero-fill, total arithmetic) |
| `IncomeMonthDayTableApiTests.cs` | T1–T8, T5b, T5c, T6 (HTTP + DB) |
| `IncomeMonthDayTableUiSelftestTests.cs` | Host for `income-month-table-selftest.mjs` (T9) |
| `income-month-table-selftest.mjs` | jsdom: headers, 29/30/31 rows, formatting, no innerHTML |

Registration: new controller discovered by `MapControllers` (no `ServerApplication.cs` edit per brief).

## Implementation phases (for tasks.md)

1. **T-API contract tests** (red) → endpoint + projection (green).
2. **T-Pending tests** (red) → `IncomeMonthDayPending` (green).
3. **T-Projection unit tests** (red) → `IncomeMonthDayTable` edge cases (green).
4. **T-UI selftest** (red) → `app.js` marked block + runner (green).
5. **T-Docs** → `docs/specs/income-month-day-table.md` with code.
6. **Gate**: full suite **746/746** Server (Release == Debug), PackageRemoval **59**, Billing **222**, Kiosk.Core **228**; allow-list `git diff --stat`. Run AC-9 `git merge-tree` and record output (informational; do not block or spend work on PR51 conflicts).

## Complexity Tracking

No constitution violations. No extra abstractions beyond two small Operator classes and one controller.

## Risks and mitigations

| Risk | Mitigation |
|------|------------|
| PR51 `app.js` overlap | Marked block after yearly handler; AC-9 merge-tree recorded in handoff only (informational) |
| Pending double-count | T5, m4, m9; separate column total |
| Logic in controller | Rule 2b review in handoff |
| `ListWorkingDaysInJalaliMonthAsync` perf | Report only; out of scope |

## Open Questions

None.