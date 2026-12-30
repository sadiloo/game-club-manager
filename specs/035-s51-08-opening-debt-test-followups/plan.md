# Implementation Plan: S51-08 opening-debt test follow-ups (Issue #99)

**Branch**: `cursor/s51-08-opening-debt-test-followups` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/035-s51-08-opening-debt-test-followups/spec.md` (AC-1..AC-7; mutants Q-01/Q-02/R-01/R-02; **0 open clarify questions**). Locked criteria sha256 `4fdbcdc069999cc55ca68de9fc1b9a25e5d83428dc2061cd25f90f51d7cc5205`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/035-s51-08-opening-debt-test-followups`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `dd02ccb8c32ade5fe7b4eb8d01f54c99ccae4c02`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

**TEST-ONLY (`t1566`)** follow-ups for Issue #99 after PR #98. Product `ResolveMoneyPlan` and OpeningBalance reporting exclusion are already correct; tests leave two survivors:

1. **Q-01 / Q-02**: no unit case with `real != 0` and explicit `debtToman == 0` → mutant `debt > 0` → `debt >= 0` (and else-if zeroing when debt non-null) survives current suite.
2. **R-01 / R-02**: reporting fact’s monthly-days check at `:79` is a `ValueKind` tautology; monthly-days never read before top-up → ghost-opening and post-close amount regressions can survive.

Stage 3: add AC-1/AC-2 pure cases; strengthen reporting fact with AC-4 (pre-top-up zeros) + AC-5 (post-close 25_000); keep all existing asserts (**AC-6**); prove via scratch RED-A/RED-B + mutants + exact-SHA 5/5 CI (**AC-7**). Fence: the two named test files + this specs dir only; **`0 src/**`**; **0** Lane 1 PR #125 overlap.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / xunit 2; TFM net10.0 on Linux CI |
| Math under test (read-only) | `src/GameClub.Server/Operator/OpeningBalanceMath.cs` — `ResolveMoneyPlan` `:56-100`; Q-01 site `:85` |
| Reporting under test (read-only) | `IncomeMonthDayTable` monthly-days payload; income builders exclude OpeningBalance via TopUpReal/Correction filters + null WorkingDayYear on openings |
| Primary tests | `S51_08_OpeningBalanceMathTests`, `S51_08_OpeningDebtReportingHttpTests.Opening_excluded_from_reports_then_topup_included_and_cu8_clamps` |
| Testing | `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter FullyQualifiedName~S51_08_OpeningBalanceMathTests` (local); reporting via PR CI or review-cluster prefixed DB |
| Gate profile | **`t1566` TEST-ONLY fast gate** — `0 src/**` + scratch RED→GREEN + exact-SHA 5/5 CI + Q/R mutants |
| Constraints | No src edits; no Skip/Delay/retries; no tautologies; no weaken existing asserts; no Lane 1 files |
| Scale | Small additive/strengthen edits in two test files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked |
| Classification | TEST-ONLY (`t1566`) | Stage 3 plans **`0 src/**`**; escalate if new assert fails on product |
| Fact vs Theory | Either OK (criteria AC-3) | Prefer smallest additive shape; do not alter existing Facts |
| Amount fields | Min `receivedMoneyToman` + wallet top-up / cash-received via `GetProperty` | Assert those on `total` + `jDay` row; missing property fails |
| Gate | t1566 + RED-A/RED-B + 5/5 CI | No committed product mutants |
| Lane 1 / PR #125 | Overlap 0 | Never touch Kiosk.Core.Tests / `034-*` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence two tests + specs; 0 src/installer/scripts/.github/Kiosk.Core | PASS |
| TDD / fail-capable; scratch RED→GREEN planned | PASS |
| TEST-ONLY → test strengthen (not product) | PASS |
| No fake-green / no tautology / no Skip / no weaken | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/035-s51-08-opening-debt-test-followups/
├── spec.md       # Feature spec + clarify (0 open Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Server.Tests/
├── S51_08_OpeningBalanceMathTests.cs          # EDIT — add AC-1/AC-2 cases (AC-3)
└── S51_08_OpeningDebtReportingHttpTests.cs    # EDIT — AC-4 pre-top-up zeros; AC-5 post-close 25_000

# READ-ONLY evidence / must NOT edit under TEST-ONLY:
src/GameClub.Server/Operator/OpeningBalanceMath.cs          # Q-01 site :85
src/GameClub.Server/Operator/IncomeMonthDayTable.cs         # monthly-days shape
src/GameClub.Server/Operator/ShiftIncomeMath.cs             # OpeningBalance excluded from received sums
src/GameClub.Server/Operator/OperatorReportingService.cs    # daily/monthly builders
```

**Forbidden**: `src/**`, `installer/**`, `scripts/**`, `.github/**`, `tests/GameClub.Kiosk.Core.Tests/**`, `specs/034-*/**`, other test files/helpers, committed scratch mutants.

**Structure decision**: Additive only inside the two allow-listed files. Prefer a new `[Theory]` with two `InlineData` rows **or** two new `[Fact]` methods adjacent to `ResolveMoneyPlan_positive_real_and_negative_real_alone` — whichever is smallest and keeps existing cases byte-stable. For reporting: compute `jDay` earlier (before top-up), GET monthly-days for AC-4, keep post-close flow, replace `:79` with AC-5 asserts.

---

## Detailed design

### 1. AC-1 / AC-2 / AC-3 — Zero-debt ResolveMoneyPlan cases

**Today** (`S51_08_OpeningBalanceMathTests.cs:121-131`):

```csharp
var pos = OpeningBalanceMath.ResolveMoneyPlan(50_000, null, null);
// …
var neg = OpeningBalanceMath.ResolveMoneyPlan(-40_000, null, null);
```

Also covers `(null,null,0)` WriteLedger false and `(null,5_000,0)` gift-only — **not** `(real, null, 0)`.

**Product** (`OpeningBalanceMath.cs:84-96`):

```csharp
if (debtToman is long debt && debt > 0)   // :85 Q-01 site
    realDelta = -debt;
else if (realToman is long real)
    realDelta = real;
else
    realDelta = 0;
```

With `debt == 0`, correct path is else-if → `realDelta = real`. Q-01 (`>=`) takes the debt branch and sets `realDelta = 0`.

**Target**:

```csharp
// New Fact or Theory — do not modify existing cases
var plan = OpeningBalanceMath.ResolveMoneyPlan(50_000, null, 0);
Assert.Equal(50_000, plan.RealDeltaToman);
Assert.Equal(0, plan.GiftDeltaToman);
Assert.True(plan.WriteLedger);
// similarly -40_000
```

Literals only; no HTTP/DB; no oracle that reimplements the branch.

### 2. AC-4 / AC-5 / AC-6 — Reporting monthly-days strengthen

**Today** (`S51_08_OpeningDebtReportingHttpTests.cs`):

1. Openings → preview zeros → cu8 → top-up 25_000 → close → daily/monthly 25_000
2. GET monthly-days **after** close → `:79` `Assert.True(ValueKind is Object or Array)` (tautology)
3. DB: OpeningBalance rows Method/ShiftId/WorkingDayYear null

**Target flow** (same fact; stronger):

1. After both opening posts (and existing preview/cu8 asserts), compute:

   ```csharp
   var jDay = JalaliDate.FromGregorian(new LocalDate(2026, 6, 3));
   ```

2. **AC-4** — BEFORE top-up:

   ```csharp
   var monthDaysBefore = await mgr.GetFromJsonAsync<JsonElement>(
       $"/api/operator/reports/income/monthly-days?year={jDay.Year}&month={jDay.Month}");
   // Locate jDay row (by jalaliDay / workingDay gregorian match — same convention as IncomeMonthDayTableApiTests helpers)
   // Assert total + jDay row: GetProperty("receivedMoneyToman")==0, GetProperty("walletTopUpToman")==0,
   // GetProperty("receivedCashToman")==0 (and any other amount fields asserted must be 0)
   ```

3. Keep top-up / previewAfter / close / daily / monthly asserts **verbatim**.

4. **AC-5** — AFTER close, replace ValueKind check:

   ```csharp
   var monthDays = await mgr.GetFromJsonAsync<JsonElement>(...); // may reuse post-close fetch
   // jDay row: walletTopUpToman == 25_000, receivedMoneyToman (and/or receivedCashToman) == 25_000
   // total: same 25_000; equals monthly.walletTopUpToman already asserted
   // every other day row: amount fields == 0
   ```

5. Keep DB OpeningBalance null checks (**AC-6**).

**Helper note**: Inline row lookup is fine (no new shared helper file — fence forbids other test helpers). Mirror patterns from `IncomeMonthDayTableApiTests` only as read-only reference.

### 3. Concrete TDD RED→GREEN (scratch only; never commit product mutants)

#### RED-A (Q-01) — math

| Step | Action | Expect |
| --- | --- | --- |
| Baseline | Current-main `S51_08_OpeningBalanceMathTests` on unfixed tests | All pass |
| Mutate | Scratch: `OpeningBalanceMath.cs:85` `debt > 0` → `debt >= 0` | Current tests still pass (survivor) |
| RED | Add AC-1/AC-2 cases; re-run math filter | AC-1 and AC-2 fail (`RealDeltaToman` actual `0`) |
| GREEN | Revert mutant; keep new cases | AC-1/AC-2 pass |
| Cleanup | Mutant never committed | — |

#### RED-B (reporting)

| Step | Action | Expect |
| --- | --- | --- |
| Baseline | Current reporting fact | Passes (tautology survives) |
| Mutate | Scratch: make monthly-days / income attribute OpeningBalance rows as received/top-up for opening’s day | Current `:79` still passes |
| RED | With AC-4 assert present | AC-4 fails (non-zero ghost amounts before top-up) |
| GREEN | Revert mutant; keep AC-4/AC-5 | Pass |
| Cleanup | Mutant never committed; run via CI scratch or review-cluster prefixed DB | Never `:55432`; never start Postgres in-lane |

### 4. Concrete mutant list (locked — Stage 2 ADJ-1 / ADJ-4)

| ID | File:line (`dd02ccb8`) | Original | Mutated | Killer asserts |
| --- | --- | --- | --- | --- |
| **Q-01** | `OpeningBalanceMath.cs:85` | `debt > 0` | `debt >= 0` | AC-1 **and** AC-2 independently (`RealDeltaToman`) |
| **Q-02** | `OpeningBalanceMath.cs:89` | `else if (realToman is long real)` | `else if (realToman is long real && debtToman is null)` | AC-1 / AC-2 |
| **R-01** | `OperatorReportingService.cs:264-268` | TopUpReal\|\|Correction && WorkingDay* match | also `\|\| OpeningBalance` and accept `WorkingDayYear == null` (ghost on every queried day) | AC-4 (`walletTopUpToman`/`receivedCashToman`/`receivedMoneyToman` == 0); also daily 25_000 |
| **R-02** | `IncomeMonthDayTable.cs:143` | `walletTopUpToman = ReadLong(...)` | `walletTopUpToman = 0L` | AC-5 jDay + total `walletTopUpToman == 25_000` |
| **R-02b** | `IncomeMonthDayTable.cs:145` | `receivedCashToman = ReadLong(...)` | `receivedCashToman = 0L` | AC-5 jDay + total `receivedCashToman == 25_000` |

Zero survivors required for all **5** locked mutants after Stage 3. R mutants proven only on temporary `agent/scratch/*` ubuntu net10 CI (ADJ-3); never commit mutants; never local `:55432`.

### 5. AC-7 / verification commands

```bash
# Local math only (no DB):
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj \
  --filter "FullyQualifiedName~S51_08_OpeningBalanceMathTests"

# Reporting: prefer exact-SHA pull_request CI (ubuntu net10).
# If local: GAMECLUB_TEST_DATABASE=gameclub_test_<lane>_* on review cluster only.
```

Fence check:

```bash
git diff --name-only main...HEAD
# ⊆ S51_08_OpeningBalanceMathTests.cs
#   S51_08_OpeningDebtReportingHttpTests.cs
#   specs/035-s51-08-opening-debt-test-followups/**
```

### 6. Risks / escalate

| Risk | Mitigation |
| --- | --- |
| New assert fails on unmodified product | **STOP-AND-ESCALATE** to بن; switch to full gate; do not change expected values |
| Temptation to “fix” Q-01 in src | Forbidden — TEST-ONLY |
| Editing other S51_08 HTTP files | Forbidden — fence |
| Lane 1 PR #125 collision | Allow-list excludes Kiosk.Core.Tests / `034-*` |
| Local Postgres on :55432 | Forbidden this lane |

---

## Complexity tracking

| Item | Why needed |
| --- | --- |
| Pre-top-up monthly-days GET | AC-4 requires ghost check before cash exists |
| Post-close amount + other-day zeros | AC-5 replaces tautology; kills R-02 |
| Two independent AC-1/AC-2 cases | Criteria: Q-01 must be killed by each independently |
)
