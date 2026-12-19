# Implementation Plan: S51-12 + S51-15 Over-tender / write-off rounding / O17 discount (Lane 1 — Money)

**Branch**: `cursor/s51-12-15-overtender-writeoff-discount` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/018-s51-12-15-overtender-writeoff-discount/spec.md` (LOCKED C1–C12 + E1–E18 + Q1–Q6 = **A**).

**Plan + tasks + analyze stage.** Do **not** run `/speckit.implement` or edit `src/**` / `tests/**` until review locks concrete mutants **and** the coordinator writes `APPROVED: implement specs/018-s51-12-15-overtender-writeoff-discount`.

**Base**: `main` `0e4941e2cb08e14a3e29c423840c3a083423ae45`; Stage 1 commit `ef8f2afcc05b5e3b3aee2f9dad1120a8c3728b3a`. File:line citations are for that main tree unless noted.

**Clarify answers**: صادق BUSINESS Q1–Q4 = **A**; بن TECHNICAL Q5–Q6 = **A**; **2026-12-20**; source `/cursor/stores/bot/s51-12-15/stage2-plan-tasks.md` sha256 `e50b861019cf35773e30531f385c97fe320e8963bf0914695dfdb23a16cbcac4`.

**Mutants**: **review** locks concrete app-code mutants from § Verification below into `/cursor/stores/bot/s51-12-15/mutants.md` or `specs/018-s51-12-15-overtender-writeoff-discount/mutants.md` **before** Stage 3. Nothing new after that lock.

## Summary

Close S51-11 deferrals for cash over-tender / change (`O34`), keep non-cash over-tender rejected, keep PO-3 wallet lift consistent (`O33`), replace the write-off `PaymentRoundingPolicy.Off` stub with tender-aware O35/O36/O16/Q2/Q4 rules, and fix PC overshoot discount base to covered-gross only (`O17` / Q3=A). Billing owns `ChangeToman` + effective cash on `TenderResult` (Q5=A). Server exposes top-level `changeToman` on session + buffet preview/confirm (Q6=A) and persists allocation tender amounts without double-trim. **Zero** EF migrations, **zero** `wwwroot/operator/**`, **zero** Lane 2 member/discount-cap files.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — `GameClub.Billing` (netstandard2.0 + net10.0) + ASP.NET Core Server (.NET 10) |
| Projects | `src/GameClub.Billing`, `src/GameClub.Server`, `tests/GameClub.Billing.Tests`, `tests/GameClub.Server.Tests` |
| Testing | xUnit via `scripts/agent/test.sh`; HTTP integration with isolated `gameclub_test_*` |
| Stack | Existing DI; PostgreSQL; no new NuGet |
| Migration | **NONE** (`changeToman` response-only; effective cash on existing `PaymentLineEntity.AmountToman`) |
| Persian | **Zero** new / invented strings; reuse `payment_invalid` / existing Extras |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A | `nonCash == payable` + Cash > 0 → `400 payment_invalid` | ValidatePayments / Allocator reject before persist; E15b |
| Q2 A | Empty-tender GET/open write-off stays `15,500` | Composer: empty/null tenders on `pcWriteOff` keep exact; O35 only when counter-only tenders present |
| Q3 A | Covered-gross O17 formula | `AccountSettlement.ApplyMoney` / DiscountLedger: no discount commit on written-off minutes; E16 oracles |
| Q4 A | Write-off + any Wallet → exact | Composer write-off matrix: CounterOnly(+ApplyToWallet path per O35) rounds; BalanceOnly/Mixed stay Off/exact |
| Q5 A | Effective cash in Billing `TenderResult` | Split/Allocate set cash amount = tender − change; CounterPaymentRecording unchanged copy |
| Q6 A | Top-level `changeToman` preview+confirm | Session + buffet preview objects + confirm JSON projections |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec C1–C12 / E1–E18 unchanged in intent | PASS — plan does not rewrite criteria |
| Clarify Q1–Q6 locked A | PASS — applied above |
| DDD / TDD (C12) | PASS — Billing + Server services; thin controllers; red→green E-table |
| Scope / Lane 1 fence | PASS — allow-list + hard forbids below |
| Zero EF / wwwroot / Lane 2 | PASS |
| Invented Persian | PASS — none |
| Complexity | Split/Allocate change + composer write-off matrix + ValidatePayments + DTO `changeToman` + O17 Settle + Billing/Server tests |

---

## Exact file allow-list — later implement

### Product (allowed)

| Path | Change |
| --- | --- |
| `src/GameClub.Billing/Payments.cs` | `PaymentSplitter.Split`: accept cash over-tender; expose `ChangeToman` (and/or valid positive `DifferenceToman` semantics); reject non-cash over; reject Q1. `PaymentAllocator.Allocate` (unified): same; set cash `TenderResult.AmountToman` to **effective** cash; populate `ChangeToman` on `AllocationResult` / `SplitPayment`. |
| `src/GameClub.Billing/Accounts.cs` | `AccountSettlement.Settle` / `ApplyMoney`: O17 Q3=A — do not commit discount on written-off gross; conservation still throws if parts ≠ gross. |
| `src/GameClub.Billing/CustomerAccounts.cs` | Only if `CustomerPlay.Settle` needs a thin pass-through for O17 (prefer Settle fix alone). |
| `src/GameClub.Billing/Invoicing.cs` | Only if Collect path must surface change / write-off composition (prefer Payments). |
| `src/GameClub.Billing/PaymentRounding.cs` | Only if a pure write-off mode helper is extracted (optional; prefer composer policy selection). |
| `src/GameClub.Server/Operator/MemberBillComposer.cs` | Replace `pcWriteOff ? Off : policy` stub with: empty tenders → exact (Q2); CounterOnly + ApplyToWallet → live round (O35); any Wallet → exact (O36/Q4); ApplyToWallet=false → exact (O16 F1). |
| `src/GameClub.Server/Operator/OperatorBillService.cs` | `ValidatePayments`: accept cash/mixed over when Allocator/Split valid; reject Q1 + non-cash over + under; pass through `changeToman` on preview; keep Extras on 400. |
| `src/GameClub.Server/Operator/OperatorBuffetServices.cs` | Buffet preview/confirm `changeToman` parity (Q6); ValidatePayments reuse. |
| `src/GameClub.Server/Operator/CounterPaymentRecording.cs` | Persist allocation `TenderResult.AmountToman` as today (already effective per Q5); still reject ≤0 lines. |
| `src/GameClub.Server/Controllers/OperatorControllers.cs` | Thin: project `changeToman` on session confirm JSON; buffet confirm projection if needed — **zero** money logic. |
| `src/GameClub.Server/Services/DomainServices.cs` | Only if finalize/`CreateInvoiceAsync` must read `ChangeToman` for response plumbing (prefer controllers + bill service). |

### Tests (allowed)

| Path | Change |
| --- | --- |
| `tests/GameClub.Billing.Tests/S51_12_*.cs` (new) | Unit: Split/Allocate O34/O33/Q1; O17 Settle E16 |
| `tests/GameClub.Billing.Tests/S51_15_*.cs` (new) | Optional split for O17-only if preferred |
| `tests/GameClub.Billing.Tests/PackageRemovalDeletedTestReplacements.cs` | Intentional oracle update to Q3=A (never skip/delete) |
| `tests/GameClub.Server.Tests/S51_12_*.cs` / `S51_15_*.cs` (new) | HTTP: E1–E15b, E18; write-off E10–E14b; O17 surface consistency |
| `tests/GameClub.Server.Tests/PcInternetBillOracleTests.cs` | Intentional L12 partial-wallet Discount/WriteOff oracle → Q3=A |
| `tests/GameClub.Server.Tests/KioskFixR4AcceptanceTests.cs` | **Keep** empty-tender 15,500 (Q2=A); add/adjust only if a separate all-cash preview case is added without weakening R4 |

### Spec kit (this dir)

| Path | Notes |
| --- | --- |
| `specs/018-s51-12-15-overtender-writeoff-discount/**` | Spec / plan / tasks / analyze; mutants locked by review before implement |

### Hard forbids (zero edits)

- `src/GameClub.Server/wwwroot/operator/**` (Lane 2)
- `OperatorMemberControllers.cs` / `OperatorMemberServices.cs`
- `OperatorRoundingSettingsController.cs` / `RoundingSettingsService.cs` (settings ownership — read-only OK)
- EF `Migrations/**`, ModelSnapshot, schema
- `GameClub.Kiosk*/**`, `KioskPcPrepaidService.cs`, `.github/**`
- Invented Persian; `Skip =`; regex/source-text proof tests
- Business logic in controllers

---

## Write-off rounding matrix (composer)

Given `pcWriteOff == true` and live `PaymentRoundingPolicy policy`:

| Tenders | `ApplyToWallet` | Effective policy / collectible |
| --- | --- | --- |
| null / empty / all-zero | any | **Exact** unrounded (Q2=A) — e.g. 15,500 |
| CounterOnly (Cash and/or Card*) | `true` | Live `Round(..., CounterOnly)` → e.g. 20,000 (O35) |
| CounterOnly | `false` | Exact (O16 F1) |
| Mixed or BalanceOnly (any Wallet > 0) | `true` | Exact (O36 + Q4=A) |
| Mixed or BalanceOnly | `false` | Exact (O16 F1) |

`Invoice.WriteOffToman` / write-off lines are **not** altered by payment rounding.

---

## O34 / change plumbing (Q5=A, Q6=A)

### Billing

1. Detect cash over-tender when `sum(Cash) > 0` and `nonCashTotal <= payable` and `nonCashTotal + cashTotal > payable` (all-cash ⇒ nonCash=0).
2. `changeToman = (nonCashTotal + cashTotal) - payable` (> 0).
3. Effective cash = `cashTotal - changeToman` (= `payable - nonCashTotal`); must be **> 0** else Q1 reject when cash was positive and nonCash == payable.
4. Reject if `nonCashTotal > payable` (any method mix) or wallet-only tender `> payable` (E7) or under-tender (except PO-3 lift band).
5. Set cash `TenderResult.AmountToman` = effective cash; expose `ChangeToman` on result types (`AllocationResult` and/or `SplitPayment` — prefer explicit `ChangeToman` long default 0; keep `DifferenceToman` consistent when valid).

### Server

1. `ValidatePayments` trusts valid allocation/split including change; still rejects invalid.
2. Preview/confirm compute `changeToman` from allocation (0 if none / PO-3).
3. Session preview: add top-level `changeToman` alongside existing fields.
4. Session confirm JSON: add `changeToman`.
5. Buffet preview: add `changeToman` on the same level as other bill money fields (match session — top-level on nested `bill` object that already holds collectible, **or** top-level sibling; **Q6=A** says matching session shape — session is top-level on preview object → buffet nested `bill.changeToman`).
6. Buffet confirm projection: include `changeToman`.
7. `CounterPaymentRecording`: no second subtract.

---

## O17 Settle algorithm (Q3=A)

When `WriteOffToman` path runs and discounts apply:

- For minutes (or marginal amounts) that become write-off because `balance < netDue`, **do not** advance/commit `DiscountLedger` on that written-off gross.
- Covered portion: balance pays discounted net only → `MoneyConsumed = balance` (when balance exhausted against covered net), `Discount` = coveredGross − MoneyConsumed, `WriteOff` = gross − coveredGross (− grace/omitted/uncovered as today).
- Worked lock: gross 100,000 / balance 50,000 / 10% / grace 0 → MoneyConsumed 50,000 / Discount 5,556 / WriteOff 44,444.
- `WriteOffToman == 0` paths: **byte-for-behaviour** unchanged vs pre-S51-15 (E17).
- Update `PackageRemovalDeletedTestReplacements` and `PcInternetBillOracleTests` (L12 partial) to the new oracles intentionally.

---

## CLR / HTTP contracts (exact)

### Session preview (add field)

Existing anonymous object in `PreviewBillAsync` gains:

```csharp
changeToman = /* from AllocationResult.ChangeToman or 0 */,
```

### Session confirm (`OperatorControllers.ConfirmBill`)

```csharp
return Ok(new {
    invoice.Number,
    unroundedPayableToman = invoice.UnroundedPayableToman,
    roundingToman = invoice.RoundingToman,
    collectibleToman = invoice.CollectibleToman,
    changeToman = /* computed at confirm; 0 default */,
    surchargeToman = invoice.SurchargeToman,
    billedToUtc = invoice.BilledToUtc,
    status = invoice.Status,
});
```

### Buffet preview nested `bill`

Add `changeToman` next to `collectibleToman` / `previewToken` / ….

### Error Extras (unchanged keys)

`collectibleToman`, `roundingToman`, `unroundedPayableToman` on `400 payment_invalid` (O16 F2).

### ConfirmRequest

**No** new required fields for change (derived). Existing `Payments`, `PreviewToken?`, `SettleShortRemainderAsDebt` stay.

---

## Test matrix (Stage 3 RED→GREEN)

| ID | Layer | Assert |
| --- | --- | --- |
| E1 | Billing+Server | Cash 20k on 15k → change 5k; line 15k |
| E2 | Billing+Server | W49k+C5k → lines 49k/1k; change 4k |
| E3–E7 | Billing+Server | Non-cash over → 400 + Extras; 0 writes |
| E8 | Server | PO-3 lift line/ledger/receipt; change 0 |
| E9 | Server | W14k+C1 → 400 under; no lift |
| E10/E11 | Server | Write-off all-cash → 20k; +over → change 5k |
| E10b | Server | GET bill empty → 15,500 (`KioskFixR4`) |
| E12/E12b/E13 | Server | Mixed/wallet-only exact; mixed over change |
| E14/E14b | Server | ApplyToWallet=false exact |
| E15/E15b | Server | Extras + Q1 reject |
| E16 | Billing (+Server surfaces) | 50k/5556/44444 |
| E17 | Billing | WriteOff=0 discount unchanged |
| E18 | Server | Buffet changeToman preview+confirm |

---

## Verification & mutant-readiness (for review lock)

High-level intents (criteria MI-01..MI-14) — review turns these into concrete single-line mutants **before** implement:

| ID | Surface | Intent |
| --- | --- | --- |
| MI-01 | `PaymentSplitter` | Reject cash over instead of ChangeToman accept |
| MI-02 | `PaymentSplitter` | Allow CardReader/CardToCard over |
| MI-03 | `PaymentAllocator` | Reject valid Wallet+Cash over when cash covers |
| MI-04 | `PaymentAllocator` | Allow CardReader+Cash when nonCash > payable |
| MI-05 | `PaymentAllocator` | Wrong ChangeToman / fail to set effective cash on TenderResult |
| MI-06 | `CounterPaymentRecording` | Persist raw over-tender (if Billing left raw — must not under Q5=A) |
| MI-07 | `ValidatePayments` | Reject valid cash over or allow non-cash over |
| MI-08 | Preview/confirm 400 | Drop Extras keys |
| MI-09 | `MemberBillComposer` | O35 miss → 15,500 instead of 20,000 |
| MI-10 | `MemberBillComposer` | O36 miss → round mixed to 20,000 |
| MI-11 | `MemberBillComposer` | O16 F1 miss → round when ApplyToWallet=false |
| MI-12 | Controllers / GetInvoice | changeToman stuck 0 on over; or break O33 receipt |
| MI-13 | `AccountSettlement` | Pre-O17 discount on write-off gross |
| MI-14 | `AccountSettlement` | Break conservation or change WriteOff=0 discount |

Also recommend review mutants for: Q1 accept; Q2 empty-tender round; Q4 wallet-only round on write-off.

---

## Implementation phases (see tasks.md)

1. Gate (mutant lock + APPROVED)
2. RED Billing + Server tests (E-table)
3. GREEN Billing Payments (O34/Q1/Q5) + Accounts O17
4. GREEN MemberBillComposer write-off matrix (O35/O36/O16/Q2/Q4)
5. GREEN ValidatePayments + changeToman DTOs (Q6)
6. Intentional oracle updates
7. Full test + allow-list check
8. Mutant kill
9. HARD STOP (no push/PR unless lifted)

## Risks

| Risk | Mitigation |
| --- | --- |
| Double-trim cash if Server also subtracts | Q5=A — Server copies allocation only |
| Empty-tender CounterOnly accidentally rounds write-off | Q2=A — force exact when no positive tenders |
| Wallet-only write-off rounds via BalanceOnly | Q4=A — any Wallet ⇒ exact on write-off |
| O17 breaks conservation | Keep Settle parts assert; E16 exact numbers |
| Lane 2 collision | Hard forbid wwwroot + member controllers |

## Complexity tracking

| Item | Why needed | Simpler rejected |
| --- | --- | --- |
| Explicit `ChangeToman` on result types | Criteria + Q5/Q6 name it; DifferenceToman alone was always-error | Reusing DifferenceToman without valid-over semantics confuses callers |
| Composer write-off matrix | O35≠O36≠O16≠Q2≠Q4 | Always Off (today) fails O35; always live fails O36/Q2/Q4 |
)
