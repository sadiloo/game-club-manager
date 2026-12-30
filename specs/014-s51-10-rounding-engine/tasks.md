# Tasks: S51-10 One rounding engine (pure GameClub.Billing)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + locked mutants [mutants.md](./mutants.md) (M-01..M-29)  
**Branch**: `cursor/s51-10-rounding-engine`  
**Rule**: TDD — red tests first, then green. Never edit `src/GameClub.Server/**` or `tests/GameClub.Server.Tests/**`. Never weaken/skip tests. Zero migrations / wwwroot / kiosk / CI.

**Clarify locked**: Q1–Q8 = A (`ask-h2aypt`, 2026-12-19 12:25 Tehran).

**Stage-3 pipeline fixes (mandatory):** **B1** balance draw up to RoundedPayable / Down cap; **B2** short draw full S; **N1** empty tenders → CounterOnly; **N2** rawBill/WalletMin guards even when Off.

---

## Phase 0 — Pre-implement gate

- [x] P0.1 Confirm **review** has locked concrete mutants (`mutants.md` / briefs) from `plan.md`
- [x] P0.2 Confirm coordinator wrote `APPROVED: implement specs/014-s51-10-rounding-engine`
- [x] P0.3 Branch tip still based on `f96dfd00…`

---

## Phase 1 — Red tests (no product green yet)

### T1 Pure engine — `PaymentRounding` (C1–C6, C10, C2/C3, Q2/Q3)

File: `tests/GameClub.Billing.Tests/S51_10_PaymentRoundingTests.cs`

- [x] T1.1–T1.13 (engine + C2/C3/C4/C5/C6/C10 + N1/N2 + M-01..M-19 killers)

### T2 Unified Allocate / Collect — lift, short remainder, C9 (C7–C9, Q4/Q6/Q8)

File: `tests/GameClub.Billing.Tests/S51_10_UnifiedAllocationTests.cs`

- [x] T2.1–T2.12 (E1–E28 outcomes + B1/B2 + M-20..M-29 killers)

### T3 Legacy PA-8 regression (Q5=A) — do **not** edit existing test bodies

- [x] T3.1–T3.3 / T3.5 Full Billing.Tests **263/263** green (includes `wl_scenario_03/04`, `ReReview2Tests`)

---

## Phase 2 — Green product (allow-list only)

- [x] P2.1–P2.5 `PaymentRoundingPolicy` / `PaymentRounding` / `AllocationResult` trailing fields / unified Allocate+Collect (B1/B2/N1/N2)
- [x] P2.6 `MoneyMath.Round(long, RoundingPolicy)` untouched
- [x] P2.7 Zero Server / EF / wwwroot / kiosk / CI edits

---

## Phase 3 — Build & multi-target (C11/C12)

- [x] P3.1 Release build both TFMs: **0 Warning(s), 0 Error(s)**
- [x] P3.2 S51_10_* **41/41**
- [x] P3.3 Full Billing.Tests **263/263**
- [x] P3.4 `test.sh all` — Billing green; Server/Kiosk/Shell failures are env (no `GAMECLUB_TEST_DATABASE` / no `pwsh`), not this diff

---

## Phase 4 — Mutant kill (M-01..M-29)

- [x] P4.1–P4.4 Empirical **29/29 KILLED** — see [mutants.md](./mutants.md)

### Mutant → killer map

See [mutants.md](./mutants.md) full table (M-01..M-29).

---

## Phase 5 — Stop conditions / handoff

- [x] P5.1 Diff allow-list only (Billing + Billing.Tests + specs)
- [x] P5.2 **No push / no PR** (Stage-3 HARD STOP)
- [x] P5.3 Ready for S51-11: unified overload + `ShortRemainderToman` / `LiftedTenderToman`

---

## Explicit non-goals in these tasks

- Server wiring / preview token / short-remainder cash-vs-debt choice → **S51-11**
- Over-tender / write-off → **S51-12**
- Editing `wl_scenario_03/04` or `ReReview2Tests:125–147` bodies → **forbidden in S51-10** (Q5)
- `Calculate` overload for `PaymentRoundingPolicy` → **forbidden** (Q7)
- PO-3 lift for PcBalance-only or Wallet+PcBalance → **forbidden** (Q6)
