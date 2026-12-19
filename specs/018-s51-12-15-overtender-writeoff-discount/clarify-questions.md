# /speckit.clarify — 018-s51-12-15-overtender-writeoff-discount (unanswered)

**Feature dir**: `specs/018-s51-12-15-overtender-writeoff-discount`  
**Spec**: `spec.md` — Stage 1 draft. **Do not answer these questions in `spec.md`.**  
**Round**: Stage 1 clarify roster (agent must **not** pick an option).

LOCK criteria **C1..C12 + MI-01..MI-14** and brief settled rulings (**O34**, **O33**, **O35**, **O36**, **O16**, **O17**) are frozen. These questions only choose details those sources leave open. Nothing here adds or weakens a criterion.

**Sources**: criteria §4 `Q1..Q3`; inspection of `main` `0e4941e2` (`Payments.cs`, `Accounts.cs`, `MemberBillComposer.cs`, `OperatorBillService.cs`, `CounterPaymentRecording.cs`, `OperatorBuffetServices.cs`, `OperatorControllers.cs`, `KioskFixR4AcceptanceTests.cs`, `PcInternetBillOracleTests.cs`, `PackageRemovalDeletedTestReplacements.cs`).

**Settled (do not re-ask)** — see `spec.md` § Settled PO decisions:

- Bundled Lane 1 PR (`S51-12 + S51-15`)
- **O34**, **O33**, **O35**, **O36**, **O16 F1/F2**, **O17** (`t1786u`)
- Strict file fence vs Lane 2 (`019-*`)
- DDD numeric table required (E1–E18); open cells wait on answers below

---

## BUSINESS

### Q1. Excess Cash when non-cash already equals 100% of payable

**Tag**: BUSINESS

**Context**: C2 forbids persisting a 0-toman `PaymentLineEntity`. Example from criteria: payable `50,000`, tenders `Wallet 50,000 + Cash 5,000` (effective cash would be `0`). On `0e4941e2`, `CounterPaymentRecording` already rejects `AmountToman <= 0` (`CounterPaymentRecording.cs:15–20`), and `PaymentSplitter` / `ValidatePayments` reject any tender sum ≠ payable. O34 accepts cash over-tender only when cash covers a positive remainder of payable.

**Options**

- **A) (recommended in criteria)** Reject with `400 payment_invalid` (preserves “no 0-toman payment lines” and prevents pointless redundant cash lines).
- **B)** Accept with `changeToman = 5,000` and omit the 0-toman cash `PaymentLineEntity` (non-cash lines only).
- **C)** صادق names another exact rule (must still forbid persisted 0-toman lines).

**Impact**: Chooses whether `Wallet 50,000 + Cash 5,000` is a hard reject (E2 boundary) or a change-only accept; drives ValidatePayments / Allocator edge tests.

---

### Q2. Empty-tender `GET bill` / `bill/open` on PC write-off when `ApplyToWallet = true`

**Tag**: BUSINESS

**Context**: Today `MemberBillComposer` forces `PaymentRoundingPolicy.Off` for every `pcWriteOff` path (`MemberBillComposer.cs:97–100`), so empty-tender GET stays exact. `KioskFixR4AcceptanceTests.overshoot_pc_plus_buffet_totals_15500` asserts `GET /api/operator/sessions/{id}/bill` → `collectibleToman == 15,500` (`KioskFixR4AcceptanceTests.cs:33–53`). `PaymentRounding.ClassifyMode` maps empty / all-zero tenders to `CounterOnly` (`PaymentRounding.cs:42–84`). O35 rounds explicit all-cash preview/confirm; O36 keeps mixed exact.

**Options**

- **A) (recommended in criteria)** Empty-tender `GET bill` / `bill/open` on a PC write-off bill stays exact `15,500` (matches `KioskFixR4` and O36’s member wallet+cash default expectation); explicit all-cash `bill/preview` and `bill/confirm` with `ApplyToWallet = true` round to `20,000` (O35).
- **B)** Empty-tender `GET bill` / `bill/open` rounds to `20,000` when `ApplyToWallet = true` (treat empty tenders as counter-only O35), and update `KioskFixR4AcceptanceTests` intentionally.
- **C)** صادق names another exact empty-tender vs preview distinction.

**Impact**: Whether S51-12 must change or preserve the R4 GET-bill oracle; how `MemberBillComposer` treats `previewTenders` null/empty on write-off.

---

### Q3. Exact arithmetic formula for `O17` (`S51-15`) when `ApplyDiscountsToPc = true` and `WriteOffToman > 0`

**Tag**: BUSINESS

**Context**: Criteria example: Gross PC time `100,000`, member balance `50,000`, level discount `10%`, grace `0`. On `0e4941e2`, `AccountSettlement.ApplyMoney` commits `DiscountLedger` on the full unpaid minute range even after the unpaid shortfall is classified as write-off (`Accounts.cs:892–920`), so discount currently includes written-off gross. Live oracles bake that in: `PcInternetBillOracleTests` L588–590 (`DiscountToman == 4_466` ≈ 10% of full gross `44,667` with `WriteOffToman == 15,201`); `PackageRemovalDeletedTestReplacements.cs` L55–58 (`DiscountToman == 38,366` with write-off present). O17 (`t1786u`) requires discount only on the collected post-write-off amount. Conservation must still hold.

**Options**

- **A) (recommended in criteria — balance-exhausted covered-gross formula):** Balance `50,000` pays the discounted net of the covered minutes only; no discount on written-off overshoot minutes. For the overshoot tail where `balance < netDue`, only the portion paid by `balance` receives the discount → `MoneyConsumedToman = 50,000`, `DiscountToman` on covered gross only (`5,556` on covered gross `55,556`), `WriteOffToman = 44,444` (`50,000 + 5,556 + 44,444 = 100,000`).
- **B) (post-write-off raw base):** First cap collectible gross at balance (`50,000`, `WriteOff = 50,000`), then apply `10%` to `50,000` → `Discount = 5,000`, `MoneyConsumed = 45,000` (leaving `5,000` unspent despite writing off `50,000`).
- **C)** صادق supplies an exact worked numeric table (gross / balance / % / grace → MoneyConsumed / Discount / WriteOff / …) that still obeys O17 and conservation; agent must not invent.

**Impact**: Locks E16 numbers; forces intentional oracle updates in `PackageRemovalDeletedTestReplacements` and `PcInternetBillOracleTests` (and any sibling) to the chosen formula — never delete/skip.

---

### Q4. Write-off bill + `ApplyToWallet = true` + **wallet-only** tenders (BalanceOnly)

**Tag**: BUSINESS

**Context**: O35 locks all-cash / counter-only → round; O36 locks mixed `Wallet + Cash` → exact; O16 F1 locks `ApplyToWallet = false` → exact for all modes. Criteria does **not** state wallet-only (`PaymentRoundingMode.BalanceOnly`) on a write-off bill when `ApplyToWallet = true`. On the live engine, BalanceOnly would round when `ApplyToWallet && rawBill >= WalletMin` (`PaymentRounding.cs:130–136`) if the composer stopped forcing `Off`. Example: write-off unrounded `15,500`, tenders `Wallet 15,500` or PO-3-band wallet-only.

**Options**

- **A) (recommended default)** Treat wallet-only like O36 (stay **exact** `15,500` when any Wallet tender is present on a write-off bill), even if `ApplyToWallet = true`; only pure counter-only / all-cash rounds (O35).
- **B)** Treat wallet-only like normal BalanceOnly: when `ApplyToWallet = true` and `rawBill >= WalletMin`, **round** to `20,000` (and allow O33 lift against that rounded payable if in band).
- **C)** صادق names an exact truth table for write-off × (`CounterOnly` / `BalanceOnly` / `Mixed`) × `ApplyToWallet`.

**Impact**: Composer write-off policy matrix; whether E10’s “no Wallet tender” wording is the full rule or wallet-only also rounds.

---

## TECHNICAL

### Q5. Where effective cash is capped for persistence (`ChangeToman` plumbing)

**Tag**: TECHNICAL

**Context**: C1/C2 require persisted Cash `PaymentLineEntity.AmountToman = cashTendered - changeToman`. Criteria allow-list names both Billing (`AllocationResult` / `ChangeToman`) and Server `CounterPaymentRecording`. On `0e4941e2`, Allocator records counter `TenderResult.AmountToman` as the raw tender (`Payments.cs:798–801`) and rejects `counterTendered != counterDue`; `CounterPaymentRecording` copies `tender.AmountToman` when allocation is valid (`CounterPaymentRecording.cs:24–49`). MI-05 vs MI-06 span both layers.

**Options**

- **A) (recommended default)** Billing `PaymentAllocator` / `PaymentSplitter` accept cash over-tender, expose `ChangeToman`, and set accepted cash `TenderResult.AmountToman` to the **effective** collected cash; Server `CounterPaymentRecording` persists allocation tender amounts as today (plus `changeToman` on HTTP DTOs).
- **B)** Billing keeps raw cash tender amounts on `TenderResult` and only reports `ChangeToman`; Server `CounterPaymentRecording` (and finalize) must subtract change when building `PaymentLineEntity`.
- **C)** بن names the exact field list (`SplitPayment` / `AllocationResult` / DTO property names) and which layer mutates cash amounts; agent must not invent a third shape.

**Impact**: Single source of truth for effective cash; mutation tests MI-05/MI-06; avoids double-trimming.

---

### Q6. `changeToman` on confirm HTTP responses vs preview-only

**Tag**: TECHNICAL

**Context**: C6 requires session and buffet-only **preview and confirm** to expose `changeToman` (default `0`) without breaking existing JSON. On `0e4941e2`, preview anonymous objects omit it (`OperatorBillService.cs:956–981`, `OperatorBuffetServices.cs:577–594`); confirm returns `{ Number, unroundedPayableToman, roundingToman, collectibleToman, surchargeToman, billedToUtc, status }` only (`OperatorControllers.cs:312–321`) — buffet confirm returns `InvoiceEntity` via the same controller pattern. Untouched `app.js` ignores unknown fields.

**Options**

- **A) (recommended default)** Add top-level `changeToman` to session preview, session confirm JSON, buffet-only preview (`bill.changeToman` or top-level — match session), and buffet-only confirm projection; default `0` when exact / under PO-3 lift; omit nothing that exists today.
- **B)** Same fields as A, but بن requires an additional nested shape (e.g. `payments[].effectiveAmountToman`) — answer must list exact keys.
- **C)** بن supplies the exact JSON property paths for all four endpoints; agent must not invent.

**Impact**: Controller/DTO diff size; E18 assertions; panel Lane 2 later can read the same key.

---

## PERSIAN UI COPY

None. (Lane 1 money/server only; zero `wwwroot/operator/**`; no new user-visible Persian strings.)

---

## Agent STOP

Do **not** answer Q1–Q6. Do **not** run `/speckit.plan`, `/speckit.tasks`, or `/speckit.implement`. Do **not** edit `src/**` or `tests/**`. Do **not** push or open/close/merge PRs. Wait for صادق (BUSINESS) and بن (TECHNICAL) answers to be recorded into `spec.md` § Clarifications in a later turn.
)
