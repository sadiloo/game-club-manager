# Tasks: S51-08 opening-debt test follow-ups (Issue #99)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-08-opening-debt-test-followups`  
**Status**: Stage 1 — tasks written; **STOP before implement.** **NO PR** this stage.  
**Rule**: Test-only TDD — scratch **RED** mutants first (`t1566`), then GREEN test strengthens. Fence: ONLY  
`tests/GameClub.Server.Tests/S51_08_OpeningBalanceMathTests.cs`,  
`tests/GameClub.Server.Tests/S51_08_OpeningDebtReportingHttpTests.cs`,  
`specs/035-s51-08-opening-debt-test-followups/**`.  
**`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**, **`0 tests/GameClub.Kiosk.Core.Tests/**`**, **`0 specs/034-*/**`.  
No Skip/Trait exclusion; no retries/sleeps/`Task.Delay`/timeout bumps; no try/catch swallowing; no regex/source-text tests; no `Assert.True(x is …)` tautologies; no conditional asserts; no removed/loosened existing asserts. Cover **AC-1..AC-7** + **ADJ-1..ADJ-4** and mutants **Q-01, Q-02, R-01, R-02, R-02b**. Gate: **`t1566` TEST-ONLY fast gate** + scratch RED→GREEN + exact-SHA 5/5 CI.

---

## Phase 0 — Gate (before any test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/035-s51-08-opening-debt-test-followups` (or parent GO) before writing test code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` / installer / scripts / `.github` / Kiosk.Core.Tests edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** still holds; criteria sha256 `4fdbcdc069999cc55ca68de9fc1b9a25e5d83428dc2061cd25f90f51d7cc5205` unchanged
- [ ] T003 [P] Confirm base SHA `dd02ccb8c32ade5fe7b4eb8d01f54c99ccae4c02` ancestry; Q-01 site still `OpeningBalanceMath.cs:85`; reporting tautology still at `:79`; **0** planned overlap with Lane 1 PR #125

---

## Phase 1 — RED-A scratch demo (Q-01 math)

**Purpose**: Prove Q-01 survives current tests and is killed by AC-1/AC-2. Scratch-only / not committed.

- [ ] T1.1 [P] [US1] On scratch tree only: apply Q-01 (`OpeningBalanceMath.cs:85` `debt > 0` → `debt >= 0`)
- [ ] T1.2 [US1] Run existing `FullyQualifiedName~S51_08_OpeningBalanceMathTests` → all **PASS** (survivor); capture output
- [ ] T1.3 [P] Do **not** commit the mutant; leave applied only for Phase 2 RED proof or re-apply as needed

**Checkpoint**: Survivor recorded on current-main tests. No GREEN yet. No committed src edit.

---

## Phase 2 — GREEN math cases (AC-1..AC-3) + kill Q-01/Q-02

**Allow-list**: `S51_08_OpeningBalanceMathTests.cs` only for this phase.

- [ ] T2.1 [US1] Add new `[Fact]` or `[Theory]`/`InlineData` for `ResolveMoneyPlan(50_000, null, 0)` → Real 50_000, Gift 0, WriteLedger true; no throw (**AC-1**)
- [ ] T2.2 [US1] Add matching case `ResolveMoneyPlan(-40_000, null, 0)` → Real -40_000, Gift 0, WriteLedger true; no throw (**AC-2**)
- [ ] T2.3 [P] [US1] Ensure cases are direct pure `OpeningBalanceMath` calls with literals only; do **not** alter existing Facts/Theories (**AC-3**)
- [ ] T2.4 [US1] With Q-01 still applied → AC-1 **and** AC-2 fail independently (actual RealDelta `0`); capture RED (**RED-A**)
- [ ] T2.5 [US1] Revert Q-01 → math filter GREEN; keep new cases (**GREEN**)
- [ ] T2.6 [P] [US1] Scratch-apply Q-02 (else-if `realDelta = 0` when debt non-null) → AC-1/AC-2 RED; revert → GREEN
- [ ] T2.7 [P] If AC-1/AC-2 fail on unmodified product → **STOP-AND-ESCALATE** to بن; do not change expected values

**Checkpoint**: Math filter green; Q-01 and Q-02 killed; existing cases unchanged; `0 src/**`.

---

## Phase 3 — RED-B + GREEN reporting (AC-4..AC-6)

**Allow-list**: `S51_08_OpeningDebtReportingHttpTests.cs` only for this phase.

- [ ] T3.1 [US2] After both opening-balance posts (keep preview/cu8 asserts), compute `jDay` early; GET monthly-days **before** cash top-up
- [ ] T3.2 [US2] Assert `total` + `jDay` row `walletTopUpToman`/`receivedCashToman`/`receivedMoneyToman` == 0 via `GetProperty(...).GetInt64()` (**AC-4** / **ADJ-2**)
- [ ] T3.3 [US2] Keep top-up / previewAfter / close / daily 25_000 / monthly 25_000 asserts verbatim (**AC-6**)
- [ ] T3.4 [US2] Replace `:79` `Assert.True(ValueKind is Object or Array)` with post-close asserts: `jDay` + `total` three fields == 25_000; `total.walletTopUpToman == monthly.walletTopUpToman`; other day rows amounts == 0 (**AC-5** / **ADJ-2**)
- [ ] T3.5 [P] [US2] Keep DB OpeningBalance `Method` / `ShiftId` / `WorkingDayYear` null asserts (**AC-6**)
- [ ] T3.6 [US2] Scratch CI **R-01** (`OperatorReportingService.cs:264-268`): OpeningBalance + null WorkingDayYear → named assert RED; one mutant per commit (**ADJ-1** / **ADJ-3**)
- [ ] T3.7 [US2] Scratch CI **R-02** (`IncomeMonthDayTable.cs:143` `walletTopUpToman = 0L`) → AC-5 RED
- [ ] T3.7b [US2] Scratch CI **R-02b** (`IncomeMonthDayTable.cs:145` `receivedCashToman = 0L`) → AC-5 RED
- [ ] T3.8 [P] If AC-4/AC-5 fail on unmodified product → **STOP-AND-ESCALATE**; never touch `:55432`; never start Postgres in this lane; delete `agent/scratch/*` after capturing logs

**Checkpoint**: Reporting fact stronger; tautology gone; R-01/R-02/R-02b killed in scratch CI; existing asserts preserved.

---

## Phase 4 — Local + CI gate (AC-7) + fence

- [ ] T4.1 [US3] Run `scripts/agent/test.sh … --filter FullyQualifiedName~S51_08_OpeningBalanceMathTests` on net10 → all pass (**AC-7**)
- [ ] T4.2 [US3] Prove reporting via exact-SHA **5/5** `pull_request` CI; ubuntu net10 log shows both `S51_08_OpeningBalanceMathTests` and `S51_08_OpeningDebtReportingHttpTests` passed, 0 skipped (**AC-7**)
- [ ] V1 Q-01 killed (T2.4/T2.5 evidence)
- [ ] V2 Q-02 killed (T2.6 evidence)
- [ ] V3 R-01 killed (T3.6 scratch CI evidence)
- [ ] V4 R-02 killed (T3.7 scratch CI evidence)
- [ ] V5 R-02b killed (T3.7b scratch CI evidence)
- [ ] C1 Diff fence: only the two test files + `specs/035-*/**`; **0** `src/**` / installer / scripts / `.github` / Kiosk.Core.Tests / `034-*`
- [ ] C2 Grep: no Skip; no `Task.Delay`; no new ValueKind tautology; no weakened/removed asserts; no committed mutants
- [ ] C3 Trailing LF / `CRLF=0` on touched text files

**Checkpoint**: Mutants killed; fence clean; math local green; 5/5 CI with both classes executed.

---

## Phase 5 — Polish

- [ ] T5.1 [P] Reconfirm classification remains **TEST-ONLY (`t1566`)** — or document escalate if product disagreed
- [ ] T5.2 [P] Record RED-A / RED-B + mutant + CI evidence as parent requires (bot store)
- [ ] T5.3 No implement PR from Stage 1; Stage 3 coding agent waits for implement approval; parent owns PR policy

---

## Dependencies & execution order

- Phase 0 blocks all test work.
- Phase 1 RED-A (survivor) before Phase 2 GREEN math.
- Phase 2 math can proceed without DB; Phase 3 reporting needs CI or review-cluster DB.
- Phase 3 RED-B after AC-4 exists; R-02 after AC-5 exists.
- Phase 4 after GREEN; C1/C2/C3 before claiming done; T4.2 needs PR CI.
- **Q-01, Q-02, R-01, R-02, R-02b** are mandatory kills.

## Implementation strategy

1. Gate → scratch Q-01 survivor on current math tests (`t1566` evidence).
2. GREEN: AC-1/AC-2 cases; prove RED under Q-01 then GREEN; kill Q-02.
3. GREEN reporting: AC-4 before top-up; AC-5 after close; keep AC-6; kill R-01/R-02.
4. Math filter local + exact-SHA 5/5 CI + fence grep.
5. Never commit mutants; never touch src/Lane 1; escalate if product disagrees.

## Notes

- Prefer Theory with two InlineData rows if that is the smallest additive shape; Fact pair is equally valid per AC-3.
- Do not invent new shared helpers outside the allow-listed files.
- monthly-days amount property names: follow `IncomeMonthDayTable.AmountPropertyNames` / ApiTests `AmountNames` (read-only).
)
