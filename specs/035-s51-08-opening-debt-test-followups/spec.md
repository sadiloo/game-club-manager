# Feature Specification: S51-08 opening-debt test follow-ups (Issue #99)

**Feature Branch**: `cursor/s51-08-opening-debt-test-followups` (git); SpecKit dir `specs/035-s51-08-opening-debt-test-followups`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-08-opening-debt-test-followups/criteria.md`, sha256 `4fdbcdc069999cc55ca68de9fc1b9a25e5d83428dc2061cd25f90f51d7cc5205`) — Issue #99 QA FU-1 + review minor note from PR #98; TEST-ONLY (`t1566` fast gate).

**Base commit (Stage 1 branch root)**: `dd02ccb8c32ade5fe7b4eb8d01f54c99ccae4c02` (`main`).

**Classification (Stage 3)**: **TEST-ONLY (`t1566` fast gate, `0 src/**`)**. Product `OpeningBalanceMath.ResolveMoneyPlan` and reporting exclusion of `OpeningBalance` are already correct on base; this lane only strengthens tests. If any new assertion fails on unmodified `dd02ccb8` product code → **STOP-AND-ESCALATE** to بن / full gate; do **not** change expected values or patch `src/**`.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `tests/GameClub.Server.Tests/S51_08_OpeningBalanceMathTests.cs`
  - `tests/GameClub.Server.Tests/S51_08_OpeningDebtReportingHttpTests.cs`
  - `specs/035-s51-08-opening-debt-test-followups/**`
- **Forbidden**:
  - **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**
  - **`0 tests/GameClub.Kiosk.Core.Tests/**`** (Lane 1 PR #125 overlap must stay **0**)
  - **`0 specs/034-*/**`**, no other test files/helpers
  - No Skip/Trait exclusion; no retries/sleeps/`Task.Delay`/timeout bumps; no try/catch swallowing; no regex/source-text tests; no `Assert.True(x is …)` tautologies; no conditional asserts; no removed/loosened existing asserts

**Product / UX**: No operator-facing change. No new Persian UI copy. No API contract change.

**Stage 3 Gate Profile (`t1566`)**:
- Non-DB math filter green locally on net10 (**AC-7**)
- Exact-SHA **5/5 `pull_request` CI green**; ubuntu net10 log shows both classes passed, 0 skipped (**AC-7**)
- Scratch-only RED→GREEN for RED-A (Q-01) and RED-B (reporting) — not committed
- Locked product mutants **Q-01, Q-02, R-01, R-02, R-02b** killed (scratch only; never committed)
- Fence clean vs §2 allow-list

---

## Goal

Close Issue #99 non-blocking follow-ups from PR #98: (1) add pure unit cases proving `ResolveMoneyPlan(real, null, 0)` keeps `real` when debt is explicitly **0** (kills Q-01 / Q-02 survivors); (2) replace the tautological monthly-days `ValueKind` check with real pre-top-up ghost-exclusion and post-close 25_000 cash assertions — without touching product code.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `dd02ccb8c32ade5fe7b4eb8d01f54c99ccae4c02` |
| Criteria hash | **PASS** — sha256 `4fdbcdc069999cc55ca68de9fc1b9a25e5d83428dc2061cd25f90f51d7cc5205` |
| Feature dir | **PASS** — `specs/035-s51-08-opening-debt-test-followups` |
| Git branch | **PASS** — `cursor/s51-08-opening-debt-test-followups` |
| Goal already met on base? | **NO** — math tests lack `(50_000,null,0)` / `(-40_000,null,0)`; reporting still has tautological `ValueKind` at `:79` and never reads monthly-days before top-up |
| Lane 1 overlap | **PASS** — Stage 3 allow-list has **0** `tests/GameClub.Kiosk.Core.Tests/**` / `specs/034-*` |
| Business clarify | **PASS** — **0** open (criteria §1: no PO/business decision needed) |

### Observed `main` (`dd02ccb8`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **TEST-ONLY (`t1566`)** — product correct; 24/24 locked app mutants already killed per Issue #99 |
| Q-01 site | `OpeningBalanceMath.cs:85` — `if (debtToman is long debt && debt > 0)`; `:87` `realDelta = -debt` (issue text `:88` = line drift only) |
| Validation | `:76` rejects `debt > 0 && real != null && real != 0`; debt `0` + non-zero real is **allowed** |
| Existing math coverage | `(50_000,null,null)` / `(-40_000,null,null)` at `S51_08_OpeningBalanceMathTests.cs:121-131`; `(null,null,0)` / `(null,5_000,0)` — **no** `real != 0` with `debt == 0` |
| Q-01 survivor | Mutant `debt > 0` → `debt >= 0` sets `realDelta = -0 = 0` for `(50_000,null,0)` / `(-40_000,null,0)`; current tests all pass |
| Reporting tautology | `S51_08_OpeningDebtReportingHttpTests.cs:79` — `Assert.True(monthDays.ValueKind is Object or Array)` after close; monthly-days never fetched before top-up |
| monthly-days shape | `IncomeMonthDayTable` → `{ daysInMonth, rows[] (workingDay + amount fields), total{…}, monthlyIncome }` — amount fields include `walletTopUpToman`, `receivedMoneyToman`, `receivedCashToman`, … |
| Opening exclusion | OpeningBalance ledger rows keep `WorkingDayYear` / `Method` / `ShiftId` null (`:86-91`); income builders filter TopUpReal/Correction only (`ShiftIncomeMath`) |
| Scenario amounts | Debt opening 40_000 + gift 5_000; credit opening 50_000; cash top-up 25_000; clock Tehran 2026-06-03; `jDay = JalaliDate.FromGregorian(LocalDate(2026,6,3))` |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open clarify questions.**

Rationale: Locked `criteria.md` §1 Product verdict states **0 product defects** and **No PO/business decision needed**. AC-1..AC-7, mutant intents Q-01/Q-02/R-01/R-02, TEST-ONLY/`t1566` classification, file fence, RED→GREEN shape, and forbidden tactics are fully specified. Fact vs Theory for AC-1/AC-2 is explicitly allowed either way. Amount fields to assert are named (at minimum `receivedMoneyToman` and wallet top-up / cash-received fields via `GetProperty`). No operator-facing Persian copy, UX, pricing, or policy choice is introduced. No non-obvious technical ambiguity remains that would change Stage 3 behaviour.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-Q01** | Explicit `debtToman == 0` with non-zero real not unit-tested; Q-01 survives | **AC-1**, **AC-2**, **AC-3** |
| **G-Q02** | Else-if `realDelta = real` not forced when debt is non-null zero | **AC-1**, **AC-2** (kill Q-02) |
| **G-TAUT** | monthly-days `ValueKind` Object-or-Array is tautological | **AC-5** replace with real post-close amounts |
| **G-GHOST** | No pre-top-up monthly-days proof that openings create no ghost day amounts | **AC-4** |
| **G-WEAK** | Temptation to loosen existing asserts / Skip / Delay | **AC-6** + Non-goals |
| **G-DEMO** | Need deterministic RED before GREEN | RED-A / RED-B (§ criteria §5) |
| **G-CI** | DB reporting + math must prove on exact SHA | **AC-7** |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Zero-debt ResolveMoneyPlan keeps real (Priority: P1)

As CI / QA, pure unit calls `ResolveMoneyPlan(50_000, null, 0)` and `ResolveMoneyPlan(-40_000, null, 0)` MUST return the real delta unchanged, gift 0, `WriteLedger == true`, and must not throw — killing Q-01 and Q-02 without HTTP/DB.

**Why this priority**: Direct Issue #99 item 1 / QA FU-1; independent of reporting.

**Independent Test**: New `[Fact]` or `[Theory]` with `InlineData` on `S51_08_OpeningBalanceMathTests` — direct pure calls; literals only; no oracle mirroring the engine (**AC-3**).

**Acceptance Scenarios**:

1. **Given** `ResolveMoneyPlan(50_000, null, 0)`, **When** the plan returns, **Then** `RealDeltaToman == 50_000`, `GiftDeltaToman == 0`, `WriteLedger == true`, no throw (**AC-1**).
2. **Given** `ResolveMoneyPlan(-40_000, null, 0)`, **When** the plan returns, **Then** `RealDeltaToman == -40_000`, `GiftDeltaToman == 0`, `WriteLedger == true`, no throw (**AC-2**).
3. **Given** existing cases in the file, **When** AC-1/AC-2 are added, **Then** no existing case is altered and all prior asserts remain verbatim or stronger (**AC-3**, **AC-6**).

---

### User Story 2 — monthly-days proves opening exclusion then cash inclusion (Priority: P1)

As a reviewer, `Opening_excluded_from_reports_then_topup_included_and_cu8_clamps` MUST prove (before cash top-up) that monthly-days shows **zero** amounts for `jDay` row and `total` (no ghost opening day), and (after close) that `jDay` / `total` show exactly the 25_000 cash top-up — replacing the tautological `ValueKind` check.

**Why this priority**: Issue #99 item 2 / review minor note; kills R-01 / R-02.

**Independent Test**: Edit only `S51_08_OpeningDebtReportingHttpTests.cs` inside the existing fact; use `GetProperty` so missing fields fail.

**Acceptance Scenarios**:

1. **Given** both opening-balance posts completed and **before** the 25_000 cash top-up, **When** manager GETs `/api/operator/reports/income/monthly-days?year={jDay.Year}&month={jDay.Month}`, **Then** `total` and the `jDay` row have every asserted amount field `== 0` (at minimum `receivedMoneyToman`, `walletTopUpToman`, and cash-received field(s) present via `GetProperty`) (**AC-4**).
2. **Given** top-up + shift close completed, **When** monthly-days is fetched again (or the post-close fetch), **Then** `jDay` row and `total` show received/top-up field `== 25_000`, `total.walletTopUpToman` equals the monthly rollup already asserted (`25_000`), and every other day row stays `0` for amounts; the old `ValueKind` tautology is gone (**AC-5**).
3. **Given** existing preview / cu8 / daily / monthly / DB null checks, **When** the fact is updated, **Then** all prior asserts stay verbatim or stronger (**AC-6**).

---

### User Story 3 — Gate proof without product edits (Priority: P1)

As the coordinator, Stage 3 must remain TEST-ONLY: local math filter green; exact-SHA 5/5 CI with both classes executed; fence clean; scratch RED-A/RED-B + mutants killed; escalate if product disagrees.

**Why this priority**: `t1566` gate + STOP-AND-ESCALATE rule.

**Independent Test**: Filter + PR CI logs; `git diff --name-only main...HEAD` ⊆ allow-list.

**Acceptance Scenarios**:

1. **Given** Stage 3 HEAD, **When** `dotnet test --filter FullyQualifiedName~S51_08_OpeningBalanceMathTests` runs on net10, **Then** all pass (**AC-7**).
2. **Given** the same HEAD on `pull_request` CI, **When** ubuntu net10 completes, **Then** both S51_08 classes pass with 0 skipped and overall 5/5 green (**AC-7**).
3. **Given** a new assert failing on unmodified product, **When** implement discovers it, **Then** STOP and escalate — do not change expected values (**Non-weakening**).

---

## Requirements *(mandatory)*

### Functional requirements

- **FR-001 (AC-1)**: Add pure case `ResolveMoneyPlan(50_000, null, 0)` → Real 50_000, Gift 0, WriteLedger true; no throw.
- **FR-002 (AC-2)**: Add pure case `ResolveMoneyPlan(-40_000, null, 0)` → Real -40_000, Gift 0, WriteLedger true; no throw.
- **FR-003 (AC-3)**: Cases are direct `OpeningBalanceMath` calls; literals only; Fact or Theory; existing cases untouched.
- **FR-004 (AC-4 / ADJ-2)**: Before cash top-up, GET monthly-days; assert `total` + `jDay` row `walletTopUpToman`, `receivedCashToman`, `receivedMoneyToman` == 0 via `GetProperty(...).GetInt64()`.
- **FR-005 (AC-5 / ADJ-2)**: After close, replace `:79` ValueKind tautology with real 25_000 assertions on those three fields for `jDay` + `total`; `total.walletTopUpToman == monthly.walletTopUpToman`; other day rows stay 0 for amounts.
- **FR-006 (AC-6)**: Keep all existing asserts verbatim or stronger (preview zeros, cu8, daily 25_000, monthly 25_000, DB Method/ShiftId/WorkingDayYear null).
- **FR-007 (AC-7)**: Math filter green locally; DB reporting proven by exact-SHA 5/5 CI (both classes in ubuntu net10 log).
- **FR-008**: Scratch RED-A (Q-01) and RED-B (reporting) recorded; mutants Q-01, Q-02, R-01, R-02, R-02b killed; never commit mutants or scratch product edits.
- **FR-009**: Fence: only the two allow-listed test files + this specs dir; **`0 src/**`**; **0** Lane 1 overlap.

### Non-goals / forbidden

- Any `src/**` edit (including “tiny” Q-01 “fix”)
- Changing expected values when product disagrees (escalate instead)
- Skip / Trait exclusion / retries / sleeps / `Task.Delay` / timeout bumps
- try/catch swallowing; regex/source-text tests; conditional asserts
- New `Assert.True(x is …)` tautologies
- Editing other S51_08 HTTP files (`S51_08_OpeningDebtHttpTests`, `S51_08_OpeningDebtTopUpHttpTests`) or helpers
- Opening a PR in Stage 1

### Locked mutants (Stage 2 ADJ-1 / ADJ-4 — scratch only)

| ID | File:line (`dd02ccb8`) | Mutant | Killed by |
| --- | --- | --- | --- |
| **Q-01** | `OpeningBalanceMath.cs:85` | `debt > 0` → `debt >= 0` | AC-1 and AC-2 independently |
| **Q-02** | `OpeningBalanceMath.cs:89` | `else if (realToman is long real)` → `… && debtToman is null` | AC-1 / AC-2 |
| **R-01** | `OperatorReportingService.cs:264-268` | include `OpeningBalance` + accept `WorkingDayYear == null` | AC-4 (three amount fields == 0); also daily 25_000 |
| **R-02** | `IncomeMonthDayTable.cs:143` | `walletTopUpToman = 0L` | AC-5 `walletTopUpToman == 25_000` |
| **R-02b** | `IncomeMonthDayTable.cs:145` | `receivedCashToman = 0L` | AC-5 `receivedCashToman == 25_000` |

**ADJ-2**: AC-4/AC-5 assert via `GetProperty(...).GetInt64()` on both jDay row and `total`: `walletTopUpToman`, `receivedCashToman`, `receivedMoneyToman`. AC-5 also `total.walletTopUpToman == monthly.walletTopUpToman`; other day rows’ amounts == 0.

**ADJ-3**: Required local RED demo = Q-01 (survivor on base math tests; killed by new cases). R-01/R-02/R-02b kills only on temporary `agent/scratch/*` ubuntu net10 CI (one mutant per commit); delete scratch branch after.

---

## Success criteria

- SC-001: AC-1..AC-7 met on Stage 3 HEAD
- SC-002: `git diff --name-only main...HEAD` ⊆ fence §2
- SC-003: RED-A + RED-B evidence recorded; Q-01/Q-02/R-01/R-02 killed
- SC-004: Exact-SHA 5/5 `pull_request` CI green; both classes in ubuntu net10 log
- SC-005: Classification remains TEST-ONLY (`t1566`); no product defect introduced or papered over

---

## Assumptions

- Product behaviour on `dd02ccb8` already matches AC-1/AC-2/AC-4/AC-5 expected values (criteria §1).
- monthly-days JSON always exposes the named amount properties on rows and `total` (proven by `IncomeMonthDayTable` / `IncomeMonthDayTableApiTests`).
- `jDay` for clock 2026-06-03 is obtained the same way as today’s test (`JalaliDate.FromGregorian`).
- Stage 3 local DB (if used) only via fresh `GAMECLUB_TEST_DATABASE=gameclub_test_<lane>_*` on review cluster; never `:55432`; never start Postgres in this lane.
)
