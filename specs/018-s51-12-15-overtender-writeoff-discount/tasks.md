# Tasks: S51-12 + S51-15 Over-tender / write-off / O17 discount (Lane 1)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (+ [mutants.md](./mutants.md) once review locks M-01..M-NN)  
**Branch**: `cursor/s51-12-15-overtender-writeoff-discount`  
**Rule**: TDD — **RED tests first**, then green. DDD — money rules in Billing + Server services; **zero** business logic in controllers. Never weaken/skip tests. Zero migrations / wwwroot / Lane 2 / `.github`.

**Clarify locked**: Q1–Q6 = **A** (صادق BUSINESS + بن TECHNICAL, 2026-12-20).

**Base**: Stage-1 `ef8f2afcc05b5e3b3aee2f9dad1120a8c3728b3a` / main `0e4941e2cb08e14a3e29c423840c3a083423ae45`.

---

## Phase 0 — Pre-implement gate

- [ ] T000 Confirm **review** has locked concrete mutants (`mutants.md` / `/cursor/stores/bot/s51-12-15/mutants.md`) from [plan.md](./plan.md) § Verification & mutant-readiness
- [ ] T001 Confirm coordinator wrote `APPROVED: implement specs/018-s51-12-15-overtender-writeoff-discount`
- [ ] T002 Confirm branch tip still descends from `0e4941e2cb08e14a3e29c423840c3a083423ae45` / Stage-1 `ef8f2afc…` (rebase only if coordinator asks)

**Checkpoint**: Do not edit `src/**` or `tests/**` before T000–T001.

---

## Phase 1 — RED tests (failing behavioural coverage; no product green yet)

**Purpose**: Encode E1–E18 (+ E10b/E12b/E14b/E15b) and C1–C12 as failing tests first.

### T1 Billing unit suite (new)

File: `tests/GameClub.Billing.Tests/S51_12_OverTenderChangeTests.cs` (and/or `S51_15_WriteOffDiscountTests.cs`)

- [ ] T010 [P] [US1] RED E1 all-cash over: Split/Allocate ChangeToman=5_000; cash TenderResult.AmountToman=15_000
- [ ] T011 [P] [US1] RED E2 mixed Wallet+Cash over: Wallet 49_000 / Cash effective 1_000 / ChangeToman=4_000
- [ ] T012 [P] [US2] RED E3–E7 non-cash over / wallet-only over → invalid SumMismatch (or equivalent); IsValid=false
- [ ] T013 [P] [US2] RED E15b Q1: Wallet 50_000 + Cash 5_000 on payable 50_000 → invalid (no 0-cash accept)
- [ ] T014 [P] [US3] RED E8 PO-3: wallet-only 14_000 on 12_345→15_000 lifts LiftedTenderToman / effective wallet 15_000; ChangeToman=0
- [ ] T015 [P] [US5] RED E16 O17 Q3=A: gross 100_000 / balance 50_000 / 10% → MoneyConsumed 50_000, Discount 5_556, WriteOff 44_444; conservation
- [ ] T016 [P] [US5] RED E17 WriteOff=0 discount path unchanged vs pinned pre-S51-15 fixture

### T2 Server HTTP / integration suite (new)

File: `tests/GameClub.Server.Tests/S51_12_OverTenderWriteOffTests.cs` (optional `S51_15_*` split)

- [ ] T020 [P] [US1] RED E1 session preview+confirm Cash 20_000 → 200, changeToman=5_000, PaymentLine Cash 15_000, Invoice.Collectible=15_000
- [ ] T021 [P] [US1] RED E2 mixed over → lines + changeToman=4_000; sum(PaymentLines)==Collectible
- [ ] T022 [P] [US1] RED E18 buffet-only Cash over → preview+confirm expose changeToman; Cash line effective
- [ ] T023 [P] [US2] RED E3–E7 / E9 under / E15 Extras on 400; zero invoice/wallet writes
- [ ] T024 [P] [US2] RED E15b Q1 Wallet 50k+Cash 5k → 400 payment_invalid + Extras
- [ ] T025 [P] [US3] RED E8 PO-3 end-to-end line/ledger/GetInvoice; changeToman=0
- [ ] T026 [P] [US3] RED E9 Wallet+Cash under → 400; no lift
- [ ] T027 [P] [US4] RED E10/E11 write-off ApplyToWallet=true all-cash → collectible 20_000; Cash 25k → change 5_000
- [ ] T028 [P] [US4] RED E10b empty GET bill still 15_500 (align `KioskFixR4`)
- [ ] T029 [P] [US4] RED E12/E13 mixed exact + over change; E12b wallet-only exact 15_500 (Q4)
- [ ] T030 [P] [US4] RED E14/E14b ApplyToWallet=false exact; preview==confirm
- [ ] T031 [P] [US5] RED E16 surfaces: Settle + bill/preview/confirm/invoice/report same Discount/WriteOff/Unrounded

### T3 Intentional pre-O17 / pre-O35 oracle flips

- [ ] T040 [US5] RED update `PackageRemovalDeletedTestReplacements` discount/write-off asserts to Q3=A (no Skip/delete)
- [ ] T041 [US5] RED update `PcInternetBillOracleTests` L12 partial-wallet Discount/WriteOff to covered-gross oracle
- [ ] T042 Confirm `KioskFixR4AcceptanceTests.overshoot_pc_plus_buffet_totals_15500` remains **15_500** (Q2=A) — do not flip to 20_000

**Checkpoint**: Targeted filters on new S51_12/S51_15 (+ T040/T041) show **failures** for the right reasons before Phase 2.

---

## Phase 2 — GREEN Billing foundation (US1/US2/US5 core)

- [ ] T100 `PaymentSplitter.Split` in `src/GameClub.Billing/Payments.cs`: accept cash over with ChangeToman; reject non-cash over / Q1 / under; set effective cash on TenderResult
- [ ] T101 Unified `PaymentAllocator.Allocate` in `Payments.cs`: same O34/Q1/Q5 rules; AllocationResult.ChangeToman; cash TenderResult effective
- [ ] T102 Legacy Allocate overload: preserve behaviour or route consistently — **do not** silently allow card over
- [ ] T103 [US5] `AccountSettlement.ApplyMoney` / DiscountLedger in `src/GameClub.Billing/Accounts.cs`: O17 Q3=A covered-gross only; conservation intact
- [ ] T104 [P] Touch `CustomerAccounts.cs` only if required for Settle path; else skip

**Checkpoint**: Billing unit T010–T016 (+ T040 Billing parts) green; Server HTTP still red.

---

## Phase 3 — GREEN Server write-off matrix + validation (US4)

- [ ] T200 Replace `pcWriteOff ? Off` stub in `src/GameClub.Server/Operator/MemberBillComposer.cs` with plan matrix (Q2/Q4/O35/O36/O16)
- [ ] T201 Ensure empty-tender Compute/GetBillDetail stays 15_500 on write-off (E10b / KioskFixR4)
- [ ] T202 `ValidatePayments` in `OperatorBillService.cs`: accept valid cash/mixed over; reject Q1/non-cash over/under; keep Extras
- [ ] T203 Preview session emits `changeToman` (Q6)
- [ ] T204 Confirm session path exposes `changeToman` through controller projection (Q6)
- [ ] T205 Buffet preview/confirm `changeToman` parity in `OperatorBuffetServices.cs` (+ thin controller if needed)
- [ ] T206 `CounterPaymentRecording.cs`: persist allocation amounts as-is (Q5 — no double-trim); keep ≤0 reject

**Checkpoint**: E10–E14b, E1–E2, E18, E3–E9, E15b HTTP green.

---

## Phase 4 — GREEN thin controller / finalize (DDD)

- [ ] T300 `OperatorControllers.cs`: add `changeToman` to confirm JSON only — **no** allocation logic
- [ ] T301 `DomainServices.cs` finalize only if response plumbing requires ChangeToman pass-through; prefer bill service

**Checkpoint**: Untouched `app.js` `{ payments }` still works; extra JSON field ignored.

---

## Phase 5 — O17 Server consistency (US5)

- [ ] T350 Confirm bill/preview/confirm/GetInvoice/reporting read same Discount/WriteOff/Unrounded after Settle fix (E16/C11)
- [ ] T351 Complete T040/T041 oracle updates green

**Checkpoint**: E16–E17 green across Billing + Server.

---

## Phase 6 — Build, full test, newline, allow-list

- [ ] T400 `scripts/agent/build.sh src/GameClub.Billing/GameClub.Billing.csproj` — 0 warnings / 0 errors
- [ ] T401 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` — 0 warnings / 0 errors
- [ ] T402 `scripts/agent/test.sh tests/GameClub.Billing.Tests/GameClub.Billing.Tests.csproj --filter "FullyQualifiedName~S51_12|S51_15|PackageRemovalDeletedTestReplacements"` green
- [ ] T403 `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~S51_12|S51_15|KioskFixR4|PcInternetBillOracle"` green
- [ ] T404 `scripts/agent/test.sh all` (net10.0) green; zero new `Skip =`
- [ ] T405 `git diff --name-only` allow-list only (plan product/tests/specs); LF + trailing newline on touched files
- [ ] T406 Zero edits: `wwwroot/operator/**`, `OperatorMemberControllers.cs`, `OperatorMemberServices.cs`, Migrations, `.github/**`, Kiosk*

---

## Phase 7 — Mutant kill (after review lock)

- [ ] T500 Apply locked M-01..M-NN from mutants.md against allow-listed Billing/Server only
- [ ] T501 Record kill evidence (which test fails each mutant); all mutants killed
- [ ] T502 Re-run T402–T404 after mutant tooling restored

---

## Phase 8 — Stop / handoff

- [ ] T600 Diff summary + C1–C12 / E1–E18 checklist for PR description draft (local only until push approved)
- [ ] T601 **HARD STOP**: no push / no PR unless coordinator explicitly lifts Stage-3 stop
- [ ] T602 Ready for Lane 2 (`019-*` / S51-13+14) to consume `changeToman` in UI — **this PR does not touch panel**

---

## Dependencies & execution order

```text
T000–T002 (gate)
    → Phase 1 RED (T010–T042)
        → Phase 2 Billing (T100–T104)
            → Phase 3 Server matrix + DTOs (T200–T206)
                → Phase 4 controllers (T300–T301)
                    → Phase 5 O17 surfaces (T350–T351)
                        → Phase 6 verify (T400–T406)
                            → Phase 7 mutants (T500–T502)
                                → Phase 8 stop (T600–T602)
```

- Within Phase 1, **[P]** tasks may be authored in parallel.
- Do not start T100 before T010–T016 exist and fail.
- Do not start T200 before T020–T031 exist and fail.

---

## Explicit non-goals in these tasks

- `wwwroot/operator/**` / Lane 2 UI
- `OperatorMemberControllers.cs` / `OperatorMemberServices.cs`
- EF migrations / schema
- Rounding settings ownership files (except read live policy already wired by S51-11)
- Invented Persian
- Weakening/skipping tests
- Push / PR / implement before APPROVED + mutant lock
)
