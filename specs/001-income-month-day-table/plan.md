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

Use **measured base** counts above. After implementation, require **Release == Debug** for `GameClub.Server.Tests` and:

- **Declared delta**: `+N` new tests in `IncomeMonthDayTable*` and UI selftest runner (exact `N` recorded when red tests are first run in tasks).
- **Regression**: same pass/fail counts as base for the full Server suite, PackageRemoval* **59/59**, Billing **222**, Kiosk.Core **228** (no decrease in passed count, 0 failed).

Do **not** hard-code suite totals from another branch or PR report; remeasure on the implementation tree if the base SHA changes.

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
└── income-month-day-table.md   # FR-008, same commit as code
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
- Controller: parse query, invoke services, map `EnsureReportRole` outcome via existing monthly income call pattern (R1).
- Invalid month/year: 400, body `invalid_month`, message «ماه نامعتبر است».

### Domain (`IncomeMonthDayTable.cs`)

1. Validate Jalali month via `JalaliCalendar.EnsureExists` / month range.
2. Call `MonthlyIncomeAsync` → parse `daysInMonth` from calendar; build map keyed by Jalali day from `days[]`.
3. Call `IncomeMonthDayPending` for per-working-day pending sums + month grouped total.
4. Emit `rows[1..N]` zero-filled; attach pending per row; set `total` — eleven fields from monthly roll-up, pending from pending service (not summed into income).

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

- New `docs/specs/income-month-day-table.md` (or designated section): request/response JSON shape, role rules, UI behavior — references FR IDs, does not duplicate brief rulings.

## Phase 0 — Research (complete)

| Topic | Decision | Source |
|--------|----------|--------|
| Month length | `JalaliCalendar` / `PersianCalendar.IsLeapYear` | Brief R3, preflight |
| Income fields | Reuse monthly JSON; no change to `BuildIncomeForWorkingDayAsync` | Brief §4 |
| Pending scope | Invoice payment lines only | Brief R5, OI-3 |
| Working day | Stored triple at close; merge duplicate closes | Brief R4, T5c |
| UI headers | `app.js:1761` on base `8c188639` | Brief 5b |
| PR51 | Disjoint `app.js` hunks; merge order this PR first | Brief AC-9 |

No unresolved research items.

## Phase 1 — Design

### Data model (API)

- **Response**: `{ daysInMonth, rows[], total }` — see FR-002 in spec.md.
- **Row**: jalali triple, `workingDay`, 11 income tomans, `pendingCardToCardToman`.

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
6. **Gate**: full suite per measured base + delta; AC-9 merge-tree check; allow-list diffstat.

## Complexity Tracking

No constitution violations. No extra abstractions beyond two small Operator classes and one controller.

## Risks and mitigations

| Risk | Mitigation |
|------|------------|
| PR51 `app.js` conflict | Marked block after yearly handler; AC-9 `git merge-tree` before handoff |
| Pending double-count | T5, m4, m9; separate column total |
| Logic in controller | Rule 2b review in handoff |
| `ListWorkingDaysInJalaliMonthAsync` perf | Report only; out of scope |

## Open Questions

None.