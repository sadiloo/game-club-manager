# /speckit.clarify — 014-s51-10-rounding-engine (unanswered)

**Feature dir**: `specs/014-s51-10-rounding-engine`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C13 and E1–E28 are frozen. These questions only choose API/shape/edge details that C1–C13 leave open. Nothing here adds or weakens a criterion. Agent must not pick an option.

**Settled (do not re-ask)** — see `spec.md` § Settled clarifications:

- **O9**, **O11**, **O12**, **O13**, **O14**, **O15** (Q-A, Q-B), **O16 F2**, **O18**, **O19/O33**, **B5**, **B8**
- **Business ambiguities for صادق: none** for S51-10 (OPEN-BUSINESS none per SPLIT-PROPOSAL)

Sources: LOCK-1 clarify candidates Q1–Q5 + ambiguities found on `main` `f96dfd00` during P1 orientation (Q6–Q8).

---

## 1. Backward-compatibility API shape

**Tag**: TECHNICAL (بن)

**Context**: C1 requires a 6-field policy mirroring S51-09 (`Enabled`, `StepToman`, `Direction`, `ApplyToWallet`, `WalletMinBillToman`, `AllowWalletShortBalanceDebt`) plus a pure engine. C11 requires the existing 4-arg `RoundingPolicy` (`Invoicing.cs:28–44`), `MoneyMath.Round(long, RoundingPolicy)`, `InvoiceCalculator.Collect` / `PaymentAllocator.Allocate(..., RoundingPolicy, ...)` to stay source-compatible and behaviour-preserving for Server and all existing Billing tests until S51-11. On `f96dfd00`, Server `BuildRounding` still constructs only the 4-arg policy (`RateConfigService.cs:173–179`). LOCK-1 recommends a dedicated policy + overloads so legacy PA-8 cannot accidentally leak into S51-11 once Server switches types.

**Options**

- **A)** Introduce a dedicated `PaymentRoundingPolicy` record (6 fields) plus new overloads on `PaymentAllocator.Allocate` and `InvoiceCalculator.Collect` (and pure `PaymentRounding` APIs); leave the existing 4-arg `RoundingPolicy` legacy path untouched until S51-11. *(LOCK-1 recommended.)*
- **B)** Extend `RoundingPolicy` with optional parameters / additional fields whose legacy defaults preserve PA-8 counter-only behaviour for existing 4-arg call sites; unified callers pass the full policy.
- **C)** بن supplies an exact type/overload map (names + which signatures are legacy vs unified) in the answer; agent must not invent a third shape.

**Trade-off**: A isolates PA-8 from the new engine and makes the S51-11 Server switch a type change; B minimises new types but risks accidental mixing of PA-8 defaults with S51-09 flags; C removes naming ambiguity.

---

## 2. O18 ("mixed never above all-cash") under Direction.Down / Nearest below WalletMinBillToman

**Tag**: TECHNICAL (بن)

**Context**: C6 locks mixed `< WalletMinBillToman` → **exact**, and states the all-cash cap invariant for Direction == Up (and whenever rounding does not reduce below rawBill). LOCK-1 asks confirmation for Down/Nearest: e.g. Step=5_000, WalletMin=5_000, rawBill=4_000 — all-cash with Direction.Down would round to 0, while mixed `< WalletMin` stays exact 4,000. Collapsing a paid mixed bill to 0 would contradict C6's exact-under-threshold rule. O18 specifically forbids adding a counter-rounding *lift* above all-cash.

**Options**

- **A)** Confirm: mixed (and balance-only) **strict `< WalletMinBillToman` stays exact** for every Direction (Up/Down/Nearest); never collapse to the all-cash Down/Nearest result. O18's "never above all-cash" forbids a counter-only-style *lift* of the mixed payable above what all-cash would charge; it does **not** require mixed to follow all-cash when all-cash would round *down* below the exact raw bill under the threshold.
- **B)** When Direction is Down or Nearest-down, mixed `< WalletMin` may follow all-cash (including rounding down, possibly to 0) so mixed Payable always ≤ all-cash Payable numerically — even if that abandons "exact under threshold" for those directions.
- **C)** بن supplies an exact truth table for (Direction × mode × rawBill vs WalletMin) including the 4_000 Down example; agent must not invent.

**Trade-off**: A preserves C6/O14/O18 exact-under-threshold and avoids zeroing a 4,000 mixed bill; B maximises a naive ≤ all-cash numeric reading at the cost of product surprise; C only if neither A nor B is precise enough.

---

## 3. RoundingScope.TimeChargesOnly in the unified engine

**Tag**: TECHNICAL (بن)

**Context**: `BranchRoundingEntity` (S51-09) has **no** RoundingScope column (`Entities.cs:459–473`); `BuildRounding` always passes `RoundingScope.WholeInvoice` (`RateConfigService.cs:173–179`). O14/O15 mandate whole-bill rounding once. Legacy `RoundingPolicy.Scope` still supports `TimeChargesOnly` on the PA-8 path (`Payments.cs:615–620`; `Invoicing.cs:446–457`) and existing Billing tests use it.

**Options**

- **A)** Unified engine is **strictly whole-bill only** (no Scope on `PaymentRoundingPolicy` / unified overloads). Legacy `RoundingPolicy.Scope` remains untouched on the legacy path.
- **B)** Unified policy includes Scope; `TimeChargesOnly` is implemented on the unified path (widens beyond S51-09 persistence and O14 whole-bill mandate).
- **C)** Unified path rejects / throws `invalid_policy` if a caller somehow passes TimeChargesOnly; legacy path unchanged.

**Trade-off**: A matches S51-09 storage + O14 and keeps scope smallest; B expands product surface without a persisted setting; C is defensive API hygiene if Scope could leak across overloads.

---

## 4. Short-balance remainder (O11) / PO-3 lift representation

**Tag**: TECHNICAL (بن)

**Context**: C7–C8 require the pure engine to expose lift and short-remainder amounts so S51-11 can settle without recomputing money math. Today's `AllocationResult` (`Payments.cs:388–399`) has IsValid, ExactNetToman, BalanceAppliedToman, CounterExactToman, RoundingToman, PayableToman, shares/tenders/errors/wallets — **no** ShortRemainderToman / LiftedTenderToman. C11 forbids changing Server this slice; adding fields to the existing record is source-compatible for Server if new fields have defaults, but may force Billing.Tests call-site updates unless optional/defaulted carefully.

**Options**

- **A)** Extend unified `AllocationResult` (or a parallel unified result type used only by new overloads) with explicit `ShortRemainderToman` and `LiftedTenderToman` (0 when N/A); legacy overload return shape unchanged. S51-11 reads these fields directly.
- **B)** Keep `AllocationResult` field list unchanged; put short-remainder / lift only on a separate `PaymentRounding` / round-result type that unified Allocate/Collect also returns (e.g. tuple or wrapper); S51-11 consumes that type.
- **C)** بن names the exact CLR return shape (type names + field list + when each is non-zero) in the answer; agent must not invent.

**Trade-off**: A is simplest for S51-11 call sites; B avoids widening the legacy record; C removes ambiguity before implement.

---

## 5. Existing PA-8 Billing tests during S51-10 vs S51-11

**Tag**: TECHNICAL (بن)

**Context**: On `f96dfd00`, legacy PA-8 behaviour is asserted by:

- `WalletLoyaltyBillingAcceptanceTests.wl_scenario_03` — full wallet 91,667 → Payable 91_667, Rounding 0
- `WalletLoyaltyBillingAcceptanceTests.wl_scenario_04` — mixed 149,850 → Payable **150_001**, Rounding 151
- `ReReview2Tests.R2_4_collect_rounds_only_the_counter_remainder` (`:125–147`) — same 150_001

C11 requires these to stay green in S51-10. Unified E5 (91,667 → 95,000) and E15 (149,850 → 150,000) are **new** tests on the new path. LOCK-1 asks confirmation they stay on the legacy overload in S51-10 and are migrated/retired in S51-11 when the legacy PA-8 path is removed.

**Options**

- **A)** Confirm: in S51-10, leave `wl_scenario_03/04` and `ReReview2Tests:125–147` **unchanged** on the legacy overload (still expect 91_667 / 150_001). Add **new** Billing tests for E5/E15 on the unified overload. Migrate or retire the PA-8 asserts in **S51-11** when Server switches and the legacy path is removed.
- **B)** In S51-10, update those three tests now to the O9/O14 numbers (95_000 / 150_000), calling the unified overload — only if بن explicitly accepts changing existing Billing.Tests in this slice while Server still uses PA-8 (would desync Billing acceptance vs Server until S51-11).
- **C)** Keep legacy asserts in S51-10 as in A, but also add dual-path characterization tests that document PA-8 vs unified side-by-side; retirement still S51-11.

**Trade-off**: A matches C11 and avoids Server/Billing oracle drift; B aligns Billing tests early but breaks the "Server still PA-8" story; C adds documentation cost.

---

## 6. PO-3 silent lift for PcBalance-only (and Wallet+PcBalance with no counter)

**Tag**: TECHNICAL (بن)

**Context**: C7 and E22–E24 lock PO-3 for **wallet-only** (no counter tender). O15 Q-A locks that PcBalance follows the **same rounding rule** as Wallet (exact vs round / ApplyToWallet) — see E6/E8/E14. P1 found no locked example that a PcBalance-only tender in `[rawBill, RoundedPayable)` is silently lifted. Balance-only Wallet+PcBalance (C5) similarly has no lift example. Over-claiming lift onto PcBalance without a ruling would invent money behaviour; omitting it may surprise if O15 Q-A is read as "every wallet rule including O19".

**Options**

- **A)** PO-3 lift applies **only** to Wallet-only tenders as written in C7/E22–E24. PcBalance-only (and Wallet+PcBalance with no counter) round per C5 but do **not** silent-lift; a tender in `[rawBill, RoundedPayable)` that is not a wallet-only lift case follows ordinary accept/reject without lift.
- **B)** PO-3 lift applies to any **balance-only** payment (PcBalance-only and Wallet+PcBalance with no counter) exactly as for wallet-only, treating O15 Q-A as extending O19/O33.
- **C)** بن supplies an exact lift matrix (which tender method combinations lift, how multi-tender balance-only splits the lifted debit); agent must not invent.

**Trade-off**: A stays inside the literal C7/E22–E24 text; B maximises O15 Q-A symmetry; C needed if split rules across Wallet+PcBalance matter.

---

## 7. `InvoiceCalculator.Calculate` (no tenders) vs the unified payment engine

**Tag**: TECHNICAL (بن)

**Context**: Server `MemberBillComposer` often calls `InvoiceCalculator.Calculate(request)` without tenders (`:121`, `:126`, `:131`, `:187`) using `rates.Rounding` (4-arg). `Calculate` today rounds the invoice net via `MoneyMath.Round` with `RoundingPolicy.Scope` (`Invoicing.cs:445–458`) and has **no payment-mode input**. C1's engine is payment-mode-aware (C4–C6). S51-10 must not edit Server. Whether Stage 3 adds a Calculate overload that takes the 6-field policy (treating unknown/no-tender as counter-only per C4) or leaves Calculate exclusively on the legacy path until S51-11 is unspecified.

**Options**

- **A)** S51-10 leaves `InvoiceCalculator.Calculate(InvoiceRequest)` on the **legacy** `RoundingPolicy` path only. Unified behaviour is exposed via `PaymentRounding` + unified `Allocate`/`Collect` overloads (tenders or explicit mode required). S51-11 decides how no-tender preview maps to the engine.
- **B)** S51-10 also adds a Calculate overload (or policy field) that applies unified **counter-only** whole-bill rounding (C4) when no tenders are present, for Billing-level preview parity; Server still not switched.
- **C)** بن names the exact Calculate/Collect surface for no-tender preview in S51-10; agent must not invent.

**Trade-off**: A keeps Stage 3 smallest and matches "payment-mode engine"; B improves Billing preview API early; C removes ambiguity.

---

## 8. PO-3 lift vs short-balance when debt room could cover the lift

**Tag**: TECHNICAL (بن)

**Context**: C7 lifts when `rawBill ≤ walletTender < RoundedPayable` **subject to wallet spend room under DebtPolicy**. C8 / E25 cover spendable balance `< RoundedPayable` with **no debt** → draw full spendable, expose unrounded short remainder, reject allocation, still carry PayableToman=RoundedPayable. Unclear precedence when: tender is in the PO-3 band, balance alone is short, but `AllowWalletShortBalanceDebt` / DebtPolicy room would make spendable ≥ RoundedPayable (lift into debt room) versus always taking the short-remainder path when cash balance `< RoundedPayable`.

**Options**

- **A)** If spendable (balance + allowed debt room) ≥ RoundedPayable and the tender is in the PO-3 band, **perform the lift** (debit may use debt room); short-remainder path only when spendable `< RoundedPayable` (E25 shape).
- **B)** If cash/real spendable balance `< RoundedPayable`, always take the **short-remainder** path (C8) even when debt room would cover the lift; never auto-lift into debt in S51-10 (operator debt choice stays S51-11).
- **C)** بن supplies an exact precedence table (tender band × balance × debt room × AllowWalletShortBalanceDebt); agent must not invent.

**Trade-off**: A maximises silent success when debt policy already allows the room; B keeps debt as an explicit S51-11 operator choice and matches E25's "no debt" framing; C only if mixed cases need a custom order.
