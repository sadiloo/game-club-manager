# Tasks: S51-10 One rounding engine (pure GameClub.Billing)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + mutants locked by **review** before Stage 3  
**Branch**: `cursor/s51-10-rounding-engine`  
**Rule**: TDD — red tests first, then green. Never edit `src/GameClub.Server/**` or `tests/GameClub.Server.Tests/**`. Never weaken/skip tests. Zero migrations / wwwroot / kiosk / CI.

**Stage-2 stop**: This file is the task list only. Do **not** execute implement steps until `APPROVED: implement specs/014-s51-10-rounding-engine`.

**Clarify locked**: Q1–Q8 = A (`ask-h2aypt`, 2026-12-19 12:25 Tehran).

---

## Phase 0 — Pre-implement gate

- [ ] P0.1 Confirm **review** has locked concrete mutants (`mutants.md` / briefs) from `plan.md`
- [ ] P0.2 Confirm coordinator wrote `APPROVED: implement specs/014-s51-10-rounding-engine`
- [ ] P0.3 Branch tip still based on `f96dfd00…`; working tree clean of accidental `src/**` edits

---

## Phase 1 — Red tests (no product green yet)

### T1 Pure engine — `PaymentRounding` (C1–C6, C10, C2/C3, Q2/Q3)

File: `tests/GameClub.Billing.Tests/S51_10_PaymentRoundingTests.cs`

- [ ] T1.1 `PaymentRoundingPolicy.Default` matches BranchRoundingEntity defaults; `Off.Enabled == false` (C1)
- [ ] T1.2 `ClassifyMode`: counter-only / balance-only / mixed from positive tenders; `AmountToman == 0` ignored (C10)
- [ ] T1.3 C2: `rawBill < 0` → `InvalidMoney`; `Enabled && Step <= 0` → `InvalidPolicy`; `WalletMin < 0` → `InvalidPolicy`; unknown Direction → `InvalidPolicy`
- [ ] T1.4 C2: `Enabled == false` → exact for CounterOnly / BalanceOnly / Mixed (E26)
- [ ] T1.5 C2/E27: `rawBill == 0` → `0` / delta `0` (never Step)
- [ ] T1.6 C3: exact multiple of Step → delta `0`; StepToman == 1 → exact for sample amounts
- [ ] T1.7 C3/E28: Up / Down / Nearest (even-step half-up + odd-step midpoint) match MoneyMath semantics
- [ ] T1.8 C3: round-once idempotency — `Round(RoundedPayable)` → delta `0`
- [ ] T1.9 C4/E1–E3: CounterOnly rounds below WalletMin; ignores ApplyToWallet
- [ ] T1.10 C5/E4–E14: BalanceOnly ApplyToWallet true/false; strict `<` exact; `==` rounds; dynamic WalletMin (E11/E12); PcBalance same as Wallet for round/exact
- [ ] T1.11 C6/E15–E21: Mixed whole-bill once; under WalletMin exact; ApplyToWallet=false still rounds when ≥ WalletMin (E16); PcBalance+Cash under custom WalletMin (E21)
- [ ] T1.12 Q2=A: Mixed/BalanceOnly rawBill=4_000, WalletMin=5_000, Direction=Down (and Nearest-down case) stay **exact 4_000** (never 0)
- [ ] T1.13 C13 footer: WalletMinBillToman == 0 → positive bills round when mode/policy would; overflow Up near `long.MaxValue` → `InvalidMoney`

### T2 Unified Allocate / Collect — lift, short remainder, C9 (C7–C9, Q4/Q6/Q8)

File: `tests/GameClub.Billing.Tests/S51_10_UnifiedAllocationTests.cs`

- [ ] T2.1 E1–E3 counter-only Collect/Allocate: Payable / RoundingDelta / IsValid; `ShortRemainderToman=0`, `LiftedTenderToman=0`
- [ ] T2.2 E4–E6 / E7–E14 balance-only outcomes via unified overload
- [ ] T2.3 E15: mixed 149_850 → **150_000**, cash due 99_999 (not 150_001); E16 cash 14_000
- [ ] T2.4 E17–E21 under-threshold / == WalletMin mixed
- [ ] T2.5 E22–E23 PO-3 wallet-only lift: tender/debit/Payable = RoundedPayable; `LiftedTenderToman = RoundedPayable`
- [ ] T2.6 E24: tender &lt; rawBill → IsValid=false; **not** lifted; PayableToman=50_000, RoundingToman=+500 (C9)
- [ ] T2.7 E25: short balance no debt → drawn 49_700, `ShortRemainderToman=300`, IsValid=false, PayableToman=50_000
- [ ] T2.8 Q8=A: wallet-only tender in PO-3 band + spendable (balance+DebtPolicy room) ≥ RoundedPayable → **lift**; spendable &lt; RoundedPayable → short-remainder path
- [ ] T2.9 Q6=A: PcBalance-only tender in `[rawBill, RoundedPayable)` does **not** set `LiftedTenderToman`; Wallet+PcBalance no counter does **not** lift
- [ ] T2.10 C9: counter sum mismatch / missing member → IsValid=false but PayableToman=RoundedPayable, RoundingToman=delta
- [ ] T2.11 Unified Collect invalid path uses allocation PayableToman (RoundedPayable), not unrounded net fallback
- [ ] T2.12 E26–E28 + zero tenders / C10 through Allocate

### T3 Legacy PA-8 regression (Q5=A) — do **not** edit existing test bodies

- [ ] T3.1 Run `WalletLoyaltyBillingAcceptanceTests.wl_scenario_03` → still 91_667 / Rounding 0
- [ ] T3.2 Run `wl_scenario_04` → still 150_001 / Rounding 151
- [ ] T3.3 Run `ReReview2Tests.R2_4_collect_rounds_only_the_counter_remainder` → still 150_001
- [ ] T3.4 Optional: `S51_10_LegacyCompatTests` characterization calling **legacy** overload only (duplicate numbers) — must not replace T3.1–T3.3
- [ ] T3.5 Full `scripts/agent/test.sh tests/GameClub.Billing.Tests/GameClub.Billing.Tests.csproj` green

---

## Phase 2 — Green product (allow-list only)

- [ ] P2.1 Add `PaymentRoundingPolicy` (Default / Off) per plan — no Scope (Q3)
- [ ] P2.2 Add `PaymentRounding.cs` (`PaymentRoundingMode`, `PaymentRoundingResult`, `ClassifyMode`, `Round`)
- [ ] P2.3 Extend `AllocationResult` with `ShortRemainderToman` / `LiftedTenderToman` defaults `0`; legacy Allocate returns `0,0`
- [ ] P2.4 Implement unified `PaymentAllocator.Allocate(..., PaymentRoundingPolicy, ...)` (whole-bill, PO-3 wallet-only, short remainder, C9)
- [ ] P2.5 Implement unified `InvoiceCalculator.Collect(..., PaymentRoundingPolicy, ...)` (Q7: no Calculate overload)
- [ ] P2.6 Touch `MoneyMath.cs` **only if** shared helper needed; never change `MoneyMath.Round(long, RoundingPolicy)` behaviour
- [ ] P2.7 Expect **zero** edits under Server / Server.Tests / EF / wwwroot / kiosk / CI / `package*.json`

---

## Phase 3 — Build & multi-target (C11/C12)

- [ ] P3.1 `scripts/agent/build.sh src/GameClub.Billing/GameClub.Billing.csproj` — both `netstandard2.0` and `net10.0`, 0 errors / 0 warnings attributable to this change
- [ ] P3.2 Targeted filters for S51_10_* green
- [ ] P3.3 Full Billing.Tests green (includes legacy PA-8)
- [ ] P3.4 Once at end of Stage 3: `scripts/agent/test.sh all` (Linux net10.0)

---

## Phase 4 — Mutant kill (after review lock)

- [ ] P4.1 Load locked mutant list (M-01..M-NN) from review artifact
- [ ] P4.2 For each mutant: apply → assert mapped killer RED → restore → assert green
- [ ] P4.3 Working tree clean (no leftover mutant edits) before commit
- [ ] P4.4 Record kill evidence in `mutants.md` / red-green log if required by KERNEL-SK

### Mutant → killer map (placeholder — fill after review lock)

| Mutant | Killer task(s) |
| --- | --- |
| *(review locks)* | *(map to T1.* / T2.* / T3.*)* |

---

## Phase 5 — Stop conditions / handoff

- [ ] P5.1 Diff allow-list only (Billing + Billing.Tests + specs)
- [ ] P5.2 No push / no PR until develop’s Stage-3 process says so (this Stage-2 commit: local only)
- [ ] P5.3 Ready for S51-11: unified overload + `ShortRemainderToman` / `LiftedTenderToman` documented in plan

---

## Explicit non-goals in these tasks

- Server wiring / preview token / short-remainder cash-vs-debt choice → **S51-11**
- Over-tender / write-off → **S51-12**
- Editing `wl_scenario_03/04` or `ReReview2Tests:125–147` bodies → **forbidden in S51-10** (Q5)
- `Calculate` overload for `PaymentRoundingPolicy` → **forbidden** (Q7)
- PO-3 lift for PcBalance-only or Wallet+PcBalance → **forbidden** (Q6)
