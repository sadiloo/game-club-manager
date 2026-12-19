# Tasks: S51-08 Member opening debt (server)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + locked mutants `M-01..M-24`  
**Branch**: `cursor/s51-08-opening-debt`  
**Rule**: TDD — red tests first, then green. Map every mutant to a behavioural killer. Zero migrations / wwwroot / kiosk / CI.

## Phase 1 — Red tests (no product green yet)

### T1 Pure domain — `OpeningBalanceMath` + pinned money math (M-01..M-17)

- [x] T1.1 `ValidateRequestShape` LifetimeHours &lt; 0 → `invalid_opening` (M-01, C2/Q6)
- [x] T1.2 Hours + LevelName → `invalid_opening` (M-02)
- [x] T1.3 Empty all-null → `invalid_opening`; `{realToman:0}` shape OK (M-03)
- [x] T1.4 `giftToman &lt; 0` → `invalid_gift` (M-04)
- [x] T1.5 `debtToman &lt; 0` → `invalid_opening` (M-05, E5, Defect A)
- [x] T1.6 Negative real + debt → `invalid_opening` (M-06, E6, Defect B)
- [x] T1.7 Positive real + debt → `invalid_opening` (M-07, E6)
- [x] T1.8 Debt → `RealDelta == -debt` incl. MaxToman (M-08, E2, E7)
- [x] T1.9 Q1=A debt+gift pockets separate (M-09)
- [x] T1.10 Zero opening `WriteLedger == false` (M-10, E4/U16)
- [x] T1.11 Gift-only opening `WriteLedger == true` (M-11)
- [x] T1.12 `ParseOptionalMoney(-MaxToman-1)` → `invalid_money`; `-MaxToman` OK (M-12, C3/E8)
- [x] T1.13 `ApplyRealTopUp` partial/exact/over (M-13, E9–E11)
- [x] T1.14 `ApplyGiftTopUp` does not pay debt (M-14, E14)
- [x] T1.15 Exact clearance allows gift (M-15, E13)
- [x] T1.16 Partial clearance blocks gift (M-16, E12)
- [x] T1.17 `SumWalletTopUpReceived` ignores OpeningBalance even with Method set (M-17, C6)

### T2 HTTP opening — C1/C2/C3 + Q3 order (M-18..M-21)

- [x] T2.1 E1–E4, E7 success + ledger null Method/Shift/WorkingDay (M-20)
- [x] T2.2 E5/E6/LifetimeHours/empty/gift&lt;0 → 400 + catalog Persian + flag false
- [x] T2.3 E8 `invalid_money` Persian
- [x] T2.4 Operator → 403 `forbidden` Persian (M-21)
- [x] T2.5 E15 second opening → 409 `opening_exists` Persian
- [x] T2.6 Already-opened + `{debtToman:-1}` → **400** not 409 (M-18, Q3=A)
- [x] T2.7 `{debtToman:0}` → 200, HasOpeningBalance, **0** ledger rows (M-19, E4)
- [x] T2.8 Q1=A debt+gift HTTP mirrors Round a6 (do not edit Round)

### T3 HTTP top-up + exemptions (M-22, M-23)

- [x] T3.1 E9–E11 debt clearance
- [x] T3.2 E12 gift blocked + catalog Persian
- [x] T3.3 E13 full clear + gift
- [x] T3.4 E14 manager gift with debt (M-22)
- [x] T3.5 ConfirmPending after opening debt still credits gift (M-23)
- [x] T3.6 CorrectTopUp giftDelta while indebted not blocked by debt rule

### T4 Reporting Gap E (M-20, M-24)

- [x] T4.1 Opening alone: close/preview + daily + monthly + monthly-days + cu8 exclude opening (M-20, M-24)
- [x] T4.2 Post-debt Cash top-up counted in preview/daily

### T5 Regression

- [x] T5.1 `PackageRemoval*` 59/59
- [x] T5.2 Round1/2/3 a6 untouched + green
- [x] T5.3 `S51_03_*` green

## Phase 2 — Green product (allow-list)

- [x] P2.1 `OpeningBalanceMath.cs` per plan contract
- [x] P2.2 Rewire `RecordOpeningBalanceAsync` (pre-lock validate → lock → apply plan)
- [x] P2.3 Expect **no** edits: gift-correction, reporting (unless leak), migrations, wwwroot

## Phase 3 — Mutant kill M-01..M-24

- [x] Empirically apply each mutant → killer RED → restore
- [x] Working tree clean before commit

## Mutant → killer map

| Mutant | Killer |
| --- | --- |
| M-01 | T1.1 |
| M-02 | T1.2 |
| M-03 | T1.3 |
| M-04 | T1.4 |
| M-05 | T1.5 |
| M-06 | T1.6 |
| M-07 | T1.7 |
| M-08 | T1.8 |
| M-09 | T1.9 |
| M-10 | T1.10 |
| M-11 | T1.11 |
| M-12 | T1.12 |
| M-13 | T1.13 |
| M-14 | T1.14 |
| M-15 | T1.15 |
| M-16 | T1.16 |
| M-17 | T1.17 |
| M-18 | T2.6 |
| M-19 | T2.7 |
| M-20 | T2.1 / T4.1 |
| M-21 | T2.4 |
| M-22 | T3.4 |
| M-23 | T3.5 |
| M-24 | T4.1 cu8 |
