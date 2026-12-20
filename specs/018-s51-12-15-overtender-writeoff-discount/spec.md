# Feature Specification: S51-12 + S51-15 Over-tender / cash change / PC write-off rounding / member discount base (Lane 1 — Money)

**Feature Branch**: `cursor/s51-12-15-overtender-writeoff-discount` (git); SpecKit dir `specs/018-s51-12-15-overtender-writeoff-discount`

**Created**: 2026-12-19

**Status**: Stage 2 — clarifications locked (Q1–Q6 = **A**); `/speckit.plan` + `/speckit.tasks` + `/speckit.analyze` written. **HARD STOP** before `/speckit.implement`. Do **not** edit `src/**` or `tests/**`. Do **not** `git push`. Do **not** open, close, or merge any PR. Implement waits for review mutant lock + `APPROVED: implement specs/018-s51-12-15-overtender-writeoff-discount`.

**Input**: S51-12 + S51-15 Stage 2 Brief — Record clarifications + plan + tasks + analyze ONLY (`/cursor/stores/bot/s51-12-15/stage2-plan-tasks.md` sha256 `e50b861019cf35773e30531f385c97fe320e8963bf0914695dfdb23a16cbcac4`)

**Product / copy**: Artifacts English. **ZERO invented Persian copy.** Existing error codes (`payment_invalid`, `stale_preview`) and Extras keys stay as today.

**Base commit**: `0e4941e2cb08e14a3e29c423840c3a083423ae45` (`main`; includes S51-10 + S51-11)

**Stage 1 commit**: `ef8f2afcc05b5e3b3aee2f9dad1120a8c3728b3a`

**Criteria source**: LOCK `/cursor/stores/bot/s51-12-15/criteria.md` (sha256 `3c3b7d734f8d86a948cb359eb3dbe743b09df4aa8bc5cbc57728508c935f2bf7`) — **C1..C12 + MI-01..MI-14**. Do not add, rewrite, or weaken.

**Related (read-only)**: Lane 2 (`S51-13 + S51-14`, feature dir `019-*`) owns `wwwroot/operator/**`, member discount-cap API. Spec dirs: `014` = S51-10, `016` = S51-11, this dir `018` = S51-12+S51-15. Rulings O34, O33, O35, O36, O16 (F1+F2), O17 (`t1786u`).

---

## Goal

Close the S51-11 deferrals for over-tender cash change and PC overshoot write-off settlement rounding, and fix the exceptional PC overshoot write-off discount base (`S51-15` / `O17`), so that:

1. Extra **cash** above rounded payable is accepted with `changeToman` given back; effective cash on `PaymentLineEntity` equals payable net of non-cash (`O34`).
2. Non-cash over-tender (`CardReader` / `CardToCard` / `Wallet` without cash covering the excess) stays **`400 payment_invalid`** with `Extras` (`O34`, `O16 F2`).
3. Wallet-only PO-3 lift (`O33` / prior `O19`) stays consistent across payment line, wallet ledger, and receipt; lift does **not** apply when cash is present.
4. PC overshoot write-off bills (`WriteOff` line present) round under `ApplyToWallet = true` + counter-only / all-cash (`O35`), stay exact under mixed `Wallet + Cash` (`O36`), and stay exact whenever `ApplyToWallet = false` (`O16 F1`).
5. Member discount on PC overshoot write-off (`ApplyDiscountsToPc = true`, `WriteOffToman > 0`) applies **only** to the collected post-write-off amount — never the pre-write-off gross (`O17`).
6. **Zero** `wwwroot/operator/**`, **zero** EF migrations, **zero** Lane 2 / manager-settings / `.github/**` overlap.

**Out of scope**: Operator UI wiring (`S51-13`/`S51-14`); discount-cap manager API; kiosk client / Guard; inventing Persian copy; Stage 3 product edits until approved.

---

## Preflight (P0) & Orientation (P1)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `0e4941e2cb08e14a3e29c423840c3a083423ae45`; branch `cursor/s51-12-15-overtender-writeoff-discount` |
| Criteria LOCK | **PASS** — sha256 `3c3b7d734f8d86a948cb359eb3dbe743b09df4aa8bc5cbc57728508c935f2bf7` |
| Feature dir | **PASS** — NEW `specs/018-s51-12-15-overtender-writeoff-discount` (max before = `017-*`; Lane 2 uses `019-*`) |
| `.specify/` present | **PASS** — present (no edits this run) |
| Goal already met? | **NO** — see ground-truth gap table below |

### Observed `main` (`0e4941e2`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `PaymentSplitter.Split` rejects any `tendered != payable` via `SumMismatch` (`DifferenceToman`); **no** `ChangeToman` | `Payments.cs:174–180`, `:73–81` |
| Unified `PaymentAllocator.Allocate(..., PaymentRoundingPolicy, ...)` rejects `counterTendered != counterDue`; **no** cash over-tender / `ChangeToman` | `Payments.cs:1105–1110`, `:388–401` |
| PO-3 wallet-only lift already sets `LiftedTenderToman` when `walletOnly && tender ∈ [exact, roundedPayable)` | `Payments.cs:918–929`, `:1112–1122` |
| `ValidatePayments` accepts PO-3 lift; otherwise requires `tendered == collectible`; wallet path has no cash-change branch | `OperatorBillService.cs:398–497` (`:467–475`, `:489–497`) |
| `BuildPaymentErrorExtras` already carries `collectibleToman`, `roundingToman`, `unroundedPayableToman` | `OperatorBillService.cs:357–386` |
| `MemberBillComposer` forces `PaymentRoundingPolicy.Off` for every `pcWriteOff` path (comment: owned by S51-12) | `MemberBillComposer.cs:97–100`, `:129–146` |
| Empty-tender GET bill / pending on write-off+buffet asserts **15,500** | `KioskFixR4AcceptanceTests.cs:33–53` |
| Preview/confirm JSON has **no** `changeToman`; confirm returns number + amounts + status only | `OperatorBillService.cs:956–981`; `OperatorControllers.cs:312–321` |
| Buffet-only preview/confirm likewise lack `changeToman` | `OperatorBuffetServices.cs:534–594` |
| `CounterPaymentRecording.BuildPaymentLines` persists `tender.AmountToman` from allocation (or raw `pay.AmountToman`); rejects `AmountToman <= 0` | `CounterPaymentRecording.cs:10–72` |
| `SessionCloser` / finalize uses `CounterPaymentRecording.BuildPaymentLines` | `DomainServices.cs:386` |
| `ConfirmRequest` = `Payments` + optional `PreviewToken` + `SettleShortRemainderAsDebt` | `OperatorControllers.cs:275–278` |
| PC discount settlement commits `DiscountLedger` on full unpaid minutes including write-off shortfall (pre-`O17`) | `Accounts.cs:892–920` (`CommitRange(0, unpaidMinutes)` after `writeOff += shortfall`) |
| Pre-`O17` oracle: L12 partial wallet `DiscountToman == 4_466` with `WriteOffToman == 15_201` (= 10% of full gross) | `PcInternetBillOracleTests.cs:588–599` |
| Pre-`O17` oracle: PackageRemoval replacement `DiscountToman == 38_366` with write-off present | `PackageRemovalDeletedTestReplacements.cs:55–58` |
| Conservation invariant already enforced in `AccountSettlement.Settle` | `Accounts.cs:450–456` |

---

## Scope allow-list (later implement / Stage 3; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Billing/Payments.cs` | `PaymentSplitter`, `PaymentAllocator`, `SplitPayment`, `AllocationResult`, `ChangeToman` |
| `src/GameClub.Billing/Accounts.cs` | `AccountSettlement.Settle` — `O17` discount base |
| `src/GameClub.Billing/CustomerAccounts.cs` | `CustomerPlay.Settle` path for `O17` |
| `src/GameClub.Billing/Invoicing.cs` | Only if needed by O34/O35/O36/O16/O17 |
| `src/GameClub.Billing/PaymentRounding.cs` | Only if write-off mode composition needs a pure helper |
| `src/GameClub.Server/Operator/MemberBillComposer.cs` | Replace write-off `Off` stub with O35/O36/O16 tender-aware rounding |
| `src/GameClub.Server/Operator/OperatorBillService.cs` | `ValidatePayments`, preview/confirm `changeToman`, O16 F2 Extras |
| `src/GameClub.Server/Operator/OperatorBuffetServices.cs` | Buffet-only preview/confirm `changeToman` + O34 parity |
| `src/GameClub.Server/Operator/CounterPaymentRecording.cs` | Effective cash = `cashTendered - changeToman`; lifted wallet line |
| `src/GameClub.Server/Controllers/OperatorControllers.cs` | Thin DTO projection only: `changeToman` on confirm/preview if returned |
| `src/GameClub.Server/Services/DomainServices.cs` | Only if `CreateInvoiceAsync` / finalize needs effective-payment/change plumbing |
| `tests/GameClub.Billing.Tests/**` | New `S51_12_*` / `S51_15_*` + intentional oracle updates where criteria require |
| `tests/GameClub.Server.Tests/**` | New HTTP/integration tests + intentional updates to pre-O17/O35 oracles only where required |
| `specs/018-s51-12-15-overtender-writeoff-discount/**` | This feature dir |

### Strictly forbidden (zero overlap with Lane 2 & out-of-scope)

- **NO** `wwwroot/operator/**` (Lane 2 `S51-13 + S51-14`)
- **NO** `OperatorMemberControllers.cs` / `OperatorMemberServices.cs` (discount-cap API — Lane 2)
- **NO** `OperatorRoundingSettingsController.cs` / `RoundingSettingsService.cs` edits for settings ownership (`S51-09` / `S51-11`)
- **NO** EF Core migrations / `AppDbContextModelSnapshot.cs` (`changeToman` is stateless/computed; persisted `PaymentLineEntity.AmountToman` = effective collected)
- **NO** `GameClub.Kiosk*/**`, `KioskPcPrepaidService.cs`, `.github/**`

### Hard rules for later implement (must remain true in this spec)

- **TDD:** Red tests from C1–C12 numeric examples (+ DDD table), then green. Never delete, skip (`Skip =`), or loosen tests. No regex/source-text proof tests.
- **DDD:** Money / over-tender / write-off / discount rules live in `GameClub.Billing` + Server domain/operator services. Controllers stay thin DTO/route plumbing.
- **Concurrency:** Existing confirm locks (`WithSessionBillLockAsync`, `WithOpenSaleLockAsync`, `LockMemberWalletRowIfNeededAsync`) and `previewToken` `409 stale_preview` remain intact; 400/409 leave DB untouched.
- **Invariant:** `sum(PaymentLines.AmountToman) == Invoice.CollectibleToman`; no 0-toman `PaymentLineEntity` persisted.
- **Conservation (O17):** `MoneyConsumedToman + DiscountToman + Grace.WaivedToman + WriteOffToman + OmittedToman + UncoveredToman == Charge.TotalAmountToman`, every part `>= 0`.

---

## Settled PO decisions (do **not** re-ask)

| ID | Decision | Effect |
| --- | --- | --- |
| **Bundled PR** | S51-12 + S51-15 as one Lane 1 money PR | Single feature dir `018`; one later implement PR |
| **O34** (`t1182s4739` / `t1758…`) | Extra cash above rounded payable → record payable + `changeToman`; non-cash above payable → `400 payment_invalid` | C1–C3 |
| **O33** | Wallet-only `unrounded <= tendered < roundedPayable` lifts to rounded on line, ledger, receipt; **no** lift when cash present | C5 |
| **O35** (`t1183s4744`) | Write-off + `ApplyToWallet = true` + all-cash / counter-only → rounds (15,500 → 20,000) | C7 |
| **O36** | Write-off + `ApplyToWallet = true` + mixed `Wallet + Cash` → exact 15,500 | C8 |
| **O16 F1** | Write-off + `ApplyToWallet = false` → exact 15,500 (any tender mix) | C9 |
| **O16 F2** | Rejected allocation Extras carry `collectibleToman`, `roundingToman`, `unroundedPayableToman` | C3, C4 |
| **O17** (`t1786u`) | Exceptional PC overshoot write-off: member discount applies strictly to collected post-write-off amount, never pre-write-off total | C10, C11 |
| **File fence** | Lane 1 allow-list above; Lane 2 owns panel UI / discount-cap | Zero path overlap |
| **Q1 = A** | `nonCash == payable` + positive Cash → `400 payment_invalid` | Never 0-toman cash line; never redundant cash when non-cash covers 100% |
| **Q2 = A** | Empty-tender GET bill / open on write-off stays exact `15,500` | Preserve `KioskFixR4`; O35 only on explicit all-cash preview/confirm |
| **Q3 = A** | O17 = balance-exhausted covered-gross | MoneyConsumed 50,000 / Discount 5,556 / WriteOff 44,444 on 100,000 @ 10% |
| **Q4 = A** | Write-off + `ApplyToWallet=true` + **wallet-only** stays exact | Any Wallet tender on write-off → exact; only pure counter-only rounds (O35) |
| **Q5 = A** | Billing sets effective cash on `TenderResult`; Server persists as today | No double-trim in `CounterPaymentRecording` |
| **Q6 = A** | Top-level `changeToman` on session + buffet preview/confirm | Default `0`; keep all existing JSON fields |

---

## Clarifications

### Stage 1 roster — locked Stage 2 (**2026-12-20**)

Source: `/cursor/stores/bot/s51-12-15/stage2-plan-tasks.md` sha256 `e50b861019cf35773e30531f385c97fe320e8963bf0914695dfdb23a16cbcac4`.  
Roster file: `clarify-questions.md` (questions remain for audit; answers live here).

#### BUSINESS — locked by صادق, 2026-12-20

| ID | Answer | Ruling (verbatim intent) |
| --- | --- | --- |
| **Q1 = A** | Reject `400 payment_invalid` | Excess Cash when non-cash already equals 100% of payable (e.g. payable `50,000`, tenders `Wallet 50,000 + Cash 5,000`) MUST be **rejected with `400 payment_invalid`**. Never persist a 0-toman `PaymentLineEntity`, and never accept a redundant cash line when non-cash already covers 100% of payable. |
| **Q2 = A** | Empty-tender stays `15,500` | Empty-tender `GET bill` / `bill/open` on a PC write-off bill stays **exact `15,500`** (preserving `KioskFixR4AcceptanceTests` and O36's member wallet+cash default expectation); explicit all-cash `bill/preview` and `bill/confirm` with `ApplyToWallet = true` round to `20,000` (O35). |
| **Q3 = A** | Covered-gross formula | Exact arithmetic for `O17` when `ApplyDiscountsToPc = true` and `WriteOffToman > 0` is the **balance-exhausted covered-gross formula**: Gross PC `100,000`, balance `50,000`, level `10%`, grace `0` → `MoneyConsumedToman = 50,000`, `DiscountToman = 5,556` (covered gross `55,556`), `WriteOffToman = 44,444` (`50,000 + 5,556 + 44,444 = 100,000`). Zero discount on written-off overshoot minutes. Conservation holds; update live oracles intentionally — never delete or skip. |
| **Q4 = A** | Wallet-only write-off exact | Write-off bill + `ApplyToWallet = true` + **wallet-only** tenders (`BalanceOnly`) stays **exact `15,500`** (same as O36: whenever any Wallet tender is present on a write-off bill, stay exact even if `ApplyToWallet = true`; only pure counter-only / all-cash rounds per O35). |

#### TECHNICAL — locked by بن, 2026-12-20

| ID | Answer | Ruling (verbatim intent) |
| --- | --- | --- |
| **Q5 = A** | Effective cash in Billing | Billing `PaymentAllocator` / `PaymentSplitter` accept cash over-tender, expose `ChangeToman`, and set accepted cash `TenderResult.AmountToman` to the **effective** collected cash (`cashTendered - changeToman`); Server `CounterPaymentRecording` persists allocation tender amounts as today (no double-trimming) and surfaces `changeToman` on HTTP DTOs. |
| **Q6 = A** | Top-level `changeToman` | Add top-level `changeToman` (default `0` when exact / under PO-3 lift) to session preview, session confirm JSON, buffet-only preview (matching session shape), and buffet-only confirm projection; omit nothing that exists today. |

Open slots: **none**. No `[NEEDS CLARIFICATION]` remain.

---

## GO criteria (LOCKED — VERBATIM intent from criteria)

Source: `/cursor/stores/bot/s51-12-15/criteria.md` sha256 `3c3b7d73…935f2bf7`

### Part A — Over-tender, cash change & wallet lift (`S51-12`: `O34`, `O33`, `O16 F2`)

- **C1 — All-cash over-tender records payable and returns exact change (`O34`):**
  - When all tenders are `Cash` and `sum(Cash) > roundedPayable`, `PaymentSplitter.Split`, `PaymentAllocator.Allocate`, and server preview/confirm succeed (`200 OK`).
  - `changeToman = sum(Cash) - roundedPayable` (> 0).
  - Persisted `PaymentLineEntity` records effective cash = `roundedPayable` (never the raw over-tendered cash), so `sum(PaymentLines.AmountToman) == Invoice.CollectibleToman` and shift cash totals reflect net cash kept.
  - *Numeric example (`O34`):* bill `12,345` → rounded `15,000` (`Step=5,000, Up`), tender `Cash 20,000` → `200`, `Invoice.CollectibleToman == 15,000`, persisted `PaymentLine(Cash).AmountToman == 15,000`, `changeToman == 5,000`.

- **C2 — Mixed tender with cash over-tender trims only the cash line and returns change (`O34`):**
  - When tenders mix non-cash (`Wallet`, `CardReader`, `CardToCard`) and `Cash`, and `nonCashTotal <= roundedPayable` while `nonCashTotal + cashTotal > roundedPayable`, allocation succeeds (`200 OK`):
    - `changeToman = (nonCashTotal + cashTotal) - roundedPayable`.
    - Non-cash lines are recorded at their exact amounts; effective cash recorded = `cashTotal - changeToman = roundedPayable - nonCashTotal`.
    - No 0-toman `PaymentLineEntity` is ever persisted. If `nonCashTotal == roundedPayable` and an extra positive `Cash` line is sent → **`400 payment_invalid`** (**Q1 = A**).
  - *Numeric example (`O34` / `M6`):* bill `49,500` → rounded `50,000`, tenders `Wallet 49,000 + Cash 5,000` → `200`, `Invoice == 50,000`, `PaymentLine(Wallet) == 49,000`, `PaymentLine(Cash) == 1,000`, `changeToman == 4,000`.
  - *Q1 boundary:* payable `50,000`, `Wallet 50,000 + Cash 5,000` → `400 payment_invalid`, zero DB writes.

- **C3 — Non-cash over-tender stays rejected with `400 payment_invalid` + `Extras` (`O34`, `O16 F2`):**
  - Any over-tender where non-cash tenders alone exceed `roundedPayable` — or where no `Cash` tender covers the excess — is rejected with `400 payment_invalid`, `0` DB writes, and `Extras` carrying `collectibleToman` (= `roundedPayable`), `roundingToman`, and `unroundedPayableToman`.
  - *Examples:*
    - `CardReader 20,000` on `15,000` → `400 payment_invalid` (`collectibleToman: 15,000`, `roundingToman: 2,655` for unrounded `12,345`).
    - `CardToCard 20,000` on `15,000` → `400 payment_invalid`.
    - `Wallet 49,000 + CardReader 5,000` on `50,000` → `400 payment_invalid`.
    - `CardReader 16,000 + Cash 4,000` on `15,000` (non-cash `16,000 > 15,000`) → `400 payment_invalid`.
    - `Wallet 55,000` on `50,000` (wallet-only above rounded payable) → `400 payment_invalid`.

- **C4 — Under-tender remains rejected with `400 payment_invalid` + `Extras` (`O16 F2`):**
  - Any total tender below `roundedPayable` (except C5 PO-3 wallet-only lift) is rejected with `400 payment_invalid`, `0` DB writes, and `Extras` carrying `collectibleToman`, `roundingToman`, `unroundedPayableToman`.

- **C5 — Wallet-only PO-3 lift consistency across payment line, ledger, and receipt (`O33`):**
  - Wallet-only tender `unrounded <= tendered < roundedPayable` is lifted to `roundedPayable` on:
    1. persisted `PaymentLineEntity.AmountToman` (+ `WalletRealDrawnToman + WalletGiftDrawnToman == roundedPayable`),
    2. member wallet ledger debit (`-roundedPayable`), and
    3. receipt/invoice endpoint `GET /api/operator/invoices/{number}` (`collectibleToman == roundedPayable` and `payments[0].amountToman == roundedPayable`).
  - *Numeric example (`O33`):* bill `12,345` → rounded `15,000`, tender `Wallet 14,000` → `200`, `PaymentLine == 15,000`, ledger `-15,000`, receipt `15,000`, `changeToman == 0`.
  - When `Cash` is present alongside `Wallet`, PO-3 wallet-only lift does **not** apply; C2/C4 counter-tender / over-tender rules apply.

- **C6 — `changeToman` parity across session & buffet-only preview/confirm + untouched `app.js` compatibility:**
  - Both session (`bill/preview`, `bill/confirm`) and buffet-only (`buffet-only/{id}/preview`, `buffet-only/{id}/confirm`) expose `changeToman` (default `0` when exact) without breaking existing JSON fields or untouched `app.js` callers.

### Part B — PC overshoot write-off rounding (`S51-12`: `O35`, `O36`, `O16`)

- **C7 — Write-off bill + `ApplyToWallet = true` + all-cash / counter-only → rounds (`O35`):**
  - When a PC overshoot write-off bill (e.g. PC wallet `500` paid + `>= 1,500` write-off + Soda `15,000` → unrounded `15,500`) is settled with `ApplyToWallet = true` and **all-cash / counter-only** tenders (no `Wallet` tender):
    - Preview and confirm both compute `unroundedPayableToman = 15,500`, `roundingToman = 4,500`, `collectibleToman = 20,000` (under `Enabled = true, Step = 5,000, Up`).
    - `preview == confirm`; `Invoice.WriteOffToman` remains unchanged (`>= 1,500`).
    - Over-tender `Cash 25,000` on this `20,000` bill records `Cash 20,000` + `changeToman = 5,000` (`O34` + `O35` composition).
  - Empty-tender `GET bill` / `bill/open` stays exact `15,500` (**Q2 = A**); does not round.

- **C8 — Write-off bill + `ApplyToWallet = true` + any Wallet tender → stays exact (`O36` + `Q4 = A`):**
  - Same write-off bill (`15,500`) with `ApplyToWallet = true` and mixed tenders `Wallet 500 + Cash 15,000` **or wallet-only** (`BalanceOnly`):
    - Preview and confirm both compute `unroundedPayableToman = 15,500`, `roundingToman = 0`, `collectibleToman = 15,500`.
    - Confirming `Wallet 500 + Cash 15,000` succeeds (`200`), `Invoice.CollectibleToman == 15,500`, `changeToman == 0`.
    - Confirming `Wallet 500 + Cash 20,000` applies `O34` against `15,500` → `Invoice == 15,500`, `PaymentLine(Wallet) == 500`, `PaymentLine(Cash) == 15,000`, `changeToman == 5,000`.
    - Wallet-only tenders on this bill also stay exact `15,500` (**Q4 = A**).

- **C9 — Write-off bill + `ApplyToWallet = false` → never rounded (`O16 F1`):**
  - Same write-off bill (`15,500`) with `ApplyToWallet = false` (whether all-cash, mixed, or wallet-only):
    - Preview and confirm both compute `unroundedPayableToman = 15,500`, `roundingToman = 0`, `collectibleToman = 15,500`.
    - Preview and confirm always agree (`preview == confirm`, preventing regression of defect `M4`).

### Part C — Member discount base on written-off PC time (`S51-15`: `O17`)

- **C10 — Member discount applies only to collected PC time, never to written-off time (`O17`):**
  - When a PC session has `ApplyDiscountsToPc = true` and an overshoot write-off (`WriteOffToman > 0`):
    - Member level/birthday discount is computed **only on the collected (non-written-off) portion**, never on the pre-write-off gross total.
    - Non-write-off PC sessions (`WriteOffToman == 0`) keep their exact existing discount behaviour unchanged.
    - Conservation invariant holds strictly: `MoneyConsumedToman + DiscountToman + Grace.WaivedToman + WriteOffToman + OmittedToman + UncoveredToman == Charge.TotalAmountToman`, with every part `>= 0`, and `PcInvoice` line sum == `Invoice.PayableToman == MoneyConsumedToman`.
    - Exact boundary formula is **Q3 = A** (balance-exhausted covered-gross): e.g. gross `100,000`, balance `50,000`, level `10%`, grace `0` → `MoneyConsumedToman = 50,000`, `DiscountToman = 5,556` (covered gross `55,556`), `WriteOffToman = 44,444`.

- **C11 — End-to-end PC overshoot write-off + member discount consistency across Billing, Preview, Confirm, Invoice, and Reports:**
  - `AccountSettlement.Settle`, `CustomerPlay.Settle`, `MemberBillComposer.Compute`, `GET /api/operator/sessions/{id}/bill`, `bill/preview`, `bill/confirm`, `GET /api/operator/invoices/{number}`, and write-off reporting all report the exact same `DiscountToman`, `WriteOffToman`, and `UnroundedPayableToman`.

- **C12 — DDD, TDD, Concurrency & Zero-Regression:**
  - All money/over-tender/write-off/discount rules live in `GameClub.Billing` and Server domain/operator services (thin controllers).
  - Concurrent confirm locks (`WithSessionBillLockAsync`, `WithOpenSaleLockAsync`, `LockMemberWalletRowIfNeededAsync`) and `previewToken` `409 stale_preview` guards remain intact.
  - Zero `Skip =` attributes, zero regex/source-text proof tests, independent oracle assertions in tests.

---

## DDD numeric example table (mandatory — ruling ID per row)

Default rounding policy for rows that round: `Enabled=true`, `StepToman=5_000`, `Direction=Up`, `WalletMinBillToman=5_000`. Amounts in toman.

| Row | Ruling | Scenario (inputs) | Unrounded | Rounding | Collectible | `changeToman` | Payment lines (effective) | Wallet ledger | Invoice notes | Write-off | Discount |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| E1 | **O34** | Bill 12,345; `Cash 20,000` | 12,345 | 2,655 | 15,000 | 5,000 | Cash 15,000 | — | Collectible 15,000 | 0 | 0 |
| E2 | **O34**/M6 | Bill 49,500; `Wallet 49,000 + Cash 5,000` | 49,500 | 500 | 50,000 | 4,000 | Wallet 49,000; Cash 1,000 | −49,000 | Collectible 50,000 | 0 | 0 |
| E3 | **O34** | Bill → 15,000; `CardReader 20,000` | 12,345 | 2,655 | 15,000 | — | **reject** `400 payment_invalid` | 0 writes | Extras: collectible 15,000 / rounding 2,655 / unrounded 12,345 | 0 | 0 |
| E4 | **O34** | Bill → 15,000; `CardToCard 20,000` | 12,345 | 2,655 | 15,000 | — | **reject** `400` | 0 writes | Extras as E3 | 0 | 0 |
| E5 | **O34** | Bill → 50,000; `Wallet 49,000 + CardReader 5,000` | 49,500 | 500 | 50,000 | — | **reject** `400` (non-cash over) | 0 writes | Extras collectible 50,000 | 0 | 0 |
| E6 | **O34** | Bill → 15,000; `CardReader 16,000 + Cash 4,000` | 12,345 | 2,655 | 15,000 | — | **reject** `400` (non-cash > payable) | 0 writes | Extras as E3 | 0 | 0 |
| E7 | **O34** | Bill → 50,000; `Wallet 55,000` only | 49,500 | 500 | 50,000 | — | **reject** `400` | 0 writes | Extras collectible 50,000 | 0 | 0 |
| E8 | **O33** | Bill 12,345; `Wallet 14,000` only (PO-3) | 12,345 | 2,655 | 15,000 | 0 | Wallet 15,000 (lifted) | −15,000 | Receipt payments[0]=15,000 | 0 | 0 |
| E9 | **O33**/C5 | Bill 12,345 → 15,000; `Wallet 14,000 + Cash 1` (not wallet-only) | 12,345 | 2,655 | 15,000 | — | **reject** `400` under-tender; **no** PO-3 lift | 0 writes | Extras: collectible 15,000 / rounding 2,655 / unrounded 12,345 | 0 | 0 |
| E10 | **O35** | Write-off bill 15,500; `ApplyToWallet=true`; `Cash 20,000` (counter-only) | 15,500 | 4,500 | 20,000 | 0 | Cash 20,000 | — | WriteOff ≥1,500 unchanged; preview==confirm | ≥1,500 | 0 |
| E10b | **Q2=A** | Same write-off bill; empty-tender `GET bill` / open; `ApplyToWallet=true` | 15,500 | 0 | 15,500 | 0 | (no payments yet) | — | Exact; preserves `KioskFixR4` | ≥1,500 | 0 |
| E11 | **O35+O34** | Same as E10; `Cash 25,000` | 15,500 | 4,500 | 20,000 | 5,000 | Cash 20,000 | — | Collectible 20,000 | ≥1,500 | 0 |
| E12 | **O36** | Write-off 15,500; `ApplyToWallet=true`; `Wallet 500 + Cash 15,000` | 15,500 | 0 | 15,500 | 0 | Wallet 500; Cash 15,000 | −500 | Exact | ≥1,500 | 0 |
| E12b | **Q4=A** | Write-off 15,500; `ApplyToWallet=true`; wallet-only `Wallet 15,500` | 15,500 | 0 | 15,500 | 0 | Wallet 15,500 | −15,500 | Exact (any Wallet → no O35 round) | ≥1,500 | 0 |
| E13 | **O36+O34** | Same as E12; `Wallet 500 + Cash 20,000` | 15,500 | 0 | 15,500 | 5,000 | Wallet 500; Cash 15,000 | −500 | Exact collectible | ≥1,500 | 0 |
| E14 | **O16 F1** | Write-off 15,500; `ApplyToWallet=false`; all-cash `Cash 15,500` | 15,500 | 0 | 15,500 | 0 | Cash 15,500 | — | preview==confirm; never rounds | ≥1,500 | 0 |
| E14b | **O16 F1** | Write-off 15,500; `ApplyToWallet=false`; mixed or wallet-only exact tenders | 15,500 | 0 | 15,500 | 0 | matches tenders (effective) | per tenders | preview==confirm | ≥1,500 | 0 |
| E15 | **O16 F2** | Rejected under/over (non-cash) — same Extras as E3–E7/E9 | (as row) | (as row) | (rounded payable) | — | **reject** `400` | 0 writes | Extras always: collectible / rounding / unrounded | (as row) | (as row) |
| E15b | **Q1=A** | Payable 50,000; `Wallet 50,000 + Cash 5,000` | 49,500 | 500 | 50,000 | — | **reject** `400` (non-cash already 100%) | 0 writes | Extras collectible 50,000; no 0-toman cash line | 0 | 0 |
| E16 | **O17**/Q3=A | Gross PC 100,000; balance 50,000; level 10%; grace 0; `WriteOff>0` | 50,000 | 0 | 50,000 | 0 | balance draw / MoneyConsumed 50,000 | −50,000 | Conservation: 50,000+5,556+44,444=100,000 | 44,444 | 5,556 |
| E17 | **O17** | Same pricing/balance path with `WriteOffToman == 0` (balance covers net) | (existing) | (existing) | (existing) | 0 | (existing) | (existing) | Discount behaviour **unchanged** from pre-S51-15 | 0 | (existing pre-S51-15) |
| E18 | **C6**/Q6=A | Buffet-only unrounded 12,345 → 15,000; `Cash 20,000` | 12,345 | 2,655 | 15,000 | 5,000 | Cash 15,000 | — | preview + confirm both expose top-level `changeToman` | 0 | 0 |

All E1–E18 cells are locked (Q1–Q6 = A). Rows E10b / E12b / E14b / E15b are clarifying sub-rows of the same acceptance set (still cite parent criteria).

---

## High-level mutant intents (`MI-01..MI-14`)

Concrete app-code mutants are locked by **review** after this Stage 2 plan (into `mutants.md` or bot store) **before** `/speckit.implement`. Intents from criteria:

| ID | Surface | Intent |
| --- | --- | --- |
| MI-01 | Billing `PaymentSplitter` | Rejecting cash over-tender (`difference > 0`) instead of accepting with `ChangeToman` |
| MI-02 | Billing `PaymentSplitter` | Allowing non-cash (`CardReader` / `CardToCard`) over-tender instead of rejecting with `SumMismatch` |
| MI-03 | Billing `PaymentAllocator` | Rejecting mixed `Wallet + Cash` over-tender when `nonCash <= roundedPayable` and cash covers excess |
| MI-04 | Billing `PaymentAllocator` | Allowing mixed `CardReader + Cash` over-tender when `nonCash > roundedPayable` |
| MI-05 | Billing `PaymentAllocator` | Wrong `ChangeToman` or failing to cap effective cash to `cashTendered - changeToman` |
| MI-06 | Server `CounterPaymentRecording` | Persisting raw over-tendered `pay.AmountToman` instead of effective cash |
| MI-07 | Server `ValidatePayments` | Rejecting valid cash/mixed over-tender or allowing non-cash over-tender |
| MI-08 | Server preview/confirm | Dropping Extras on rejected over-tender `400` |
| MI-09 | `MemberBillComposer` | Failing to round write-off all-cash when `ApplyToWallet=true` (O35 → 15,500 instead of 20,000) |
| MI-10 | `MemberBillComposer` | Rounding write-off mixed Wallet+Cash when `ApplyToWallet=true` (O36 → 20,000 instead of 15,500) |
| MI-11 | `MemberBillComposer` | Rounding write-off when `ApplyToWallet=false` (O16 F1 → 20,000 instead of 15,500) |
| MI-12 | Controllers / GetInvoice | Returning `changeToman=0` on over-tender or breaking O33 receipt amount |
| MI-13 | `AccountSettlement.Settle` | Committing written-off gross into `DiscountLedger` (pre-O17 base) |
| MI-14 | `AccountSettlement.Settle` | Breaking conservation or altering discount on non-write-off sessions |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Cash over-tender with change (Priority: P1)

Operator settles a rounded session or buffet bill with more cash than collectible. System accepts the payment, records only the collectible cash on the invoice payment lines, and returns `changeToman`.

**Why this priority**: Blocks real counter work today (`PaymentSplitter` / `ValidatePayments` reject any overage).

**Independent Test**: Billing unit tests for Split/Allocate + Server preview/confirm HTTP tests using E1/E2/E11/E13/E18.

**Acceptance Scenarios**:

1. **Given** rounded payable 15,000, **When** operator confirms `Cash 20,000`, **Then** `200`, `changeToman=5,000`, persisted Cash line 15,000 (C1 / E1).
2. **Given** payable 50,000, **When** `Wallet 49,000 + Cash 5,000`, **Then** Wallet 49,000 + Cash 1,000 + `changeToman=4,000` (C2 / E2).

---

### User Story 2 — Non-cash over-tender / under-tender rejection (Priority: P1)

Operator tenders card/wallet above payable without cash covering the excess, or under-tenders. System rejects with `400 payment_invalid` and Extras; no DB mutation.

**Independent Test**: Server HTTP tests E3–E7, E15 + Billing SumMismatch cases.

**Acceptance Scenarios**:

1. **Given** payable 15,000, **When** `CardReader 20,000`, **Then** `400 payment_invalid` with Extras (C3 / E3).
2. **Given** payable 15,000, **When** under-tender (except PO-3), **Then** `400` + Extras (C4).

---

### User Story 3 — Wallet-only PO-3 lift end-to-end (Priority: P1)

Member pays wallet-only in the lift band. Line, ledger, and receipt all show rounded payable; `changeToman=0`. Cash present disables lift.

**Independent Test**: E8 (+ E9: cash co-tender disables lift → under-tender `400`).

**Acceptance Scenarios**:

1. **Given** bill 12,345 → 15,000, **When** `Wallet 14,000` only with sufficient spend room, **Then** line/ledger/receipt 15,000 (C5 / E8).

---

### User Story 4 — PC write-off settlement rounding (Priority: P1)

Operator settles a PC overshoot write-off bill (e.g. 15,500 with buffet). Rounding depends on `ApplyToWallet` and tender mode per O35/O36/O16.

**Independent Test**: Composer + Server tests E10–E14; preserve `KioskFixR4` empty-tender 15,500 pending Q2.

**Acceptance Scenarios**:

1. **Given** write-off bill 15,500, `ApplyToWallet=true`, **When** all-cash preview/confirm, **Then** collectible 20,000 (C7 / E10).
2. **Given** same bill, **When** `Wallet 500 + Cash 15,000`, **Then** collectible 15,500 (C8 / E12).
3. **Given** `ApplyToWallet=false`, **When** any tender mode, **Then** collectible 15,500 (C9 / E14).

---

### User Story 5 — Member discount on written-off PC time (Priority: P1)

Member with `ApplyDiscountsToPc=true` overshoots. Discount applies only to collected post-write-off amount (`O17`); non-write-off sessions unchanged; all surfaces agree (C11).

**Independent Test**: Billing Settle oracles + Server bill/invoice/report consistency after Q3 locks the formula; update pre-O17 oracles intentionally.

**Acceptance Scenarios**:

1. **Given** overshoot with discount, **When** Settle / bill / invoice / reports are read, **Then** same Discount/WriteOff/Unrounded (C10–C11 / E16–E17).

---

### Edge Cases

- `nonCash == roundedPayable` + positive Cash → **Q1 = A** reject `400` (E15b).
- Empty-tender GET bill / bill/open on write-off + `ApplyToWallet=true` → **Q2 = A** stay `15,500` (E10b).
- Exact `O17` arithmetic when balance exhausts mid-session → **Q3 = A** covered-gross (E16).
- Wallet-only tenders on write-off + `ApplyToWallet=true` → **Q4 = A** exact (E12b).
- Buffet-only over-tender must mirror session `changeToman` (C6 / Q6 = A / E18).
- Effective cash capped in Billing; Server persists allocation amounts (**Q5 = A**).
- No 0-toman payment lines; locks + stale preview unchanged (C12).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST accept cash (and mixed-with-cash) over-tender against rounded payable and return `changeToman` per O34 / C1–C2.
- **FR-002**: System MUST reject non-cash over-tender and under-tender (except PO-3) with `400 payment_invalid` and Extras per O34 / O16 F2 / C3–C4.
- **FR-003**: System MUST lift wallet-only PO-3 tenders consistently on payment line, ledger, and receipt per O33 / C5; MUST NOT lift when cash is present.
- **FR-004**: System MUST expose `changeToman` (default 0) on session and buffet-only preview and confirm without breaking existing JSON fields (C6).
- **FR-005**: System MUST round PC write-off bills under O35; keep exact under O36 and O16 F1 (C7–C9); `preview == confirm`.
- **FR-006**: System MUST compute member PC discounts on collected post-write-off amount only when `WriteOffToman > 0` (O17 / C10); MUST leave `WriteOffToman == 0` sessions unchanged.
- **FR-007**: System MUST keep Billing + Server surfaces consistent for Discount / WriteOff / Unrounded (C11).
- **FR-008**: System MUST persist only effective collected payment line amounts (`sum == Invoice.CollectibleToman`); NEVER persist 0-toman lines; NEVER add EF migrations for `changeToman`.
- **FR-009**: System MUST keep confirm concurrency locks and `previewToken` stale-409 behaviour intact (C12).
- **FR-010**: Implement diff MUST stay inside the Lane 1 allow-list; MUST NOT touch forbidden Lane 2 / settings / kiosk / `.github` paths.

### Key Entities

- **Tender / SplitPayment / AllocationResult**: Payment composition; gains explicit change semantics (`ChangeToman`) under O34.
- **PaymentLineEntity**: Persisted effective collected amounts (Cash trimmed; Wallet lifted when PO-3).
- **InvoiceEntity / PendingBill**: `UnroundedPayableToman`, `RoundingToman`, `CollectibleToman`, `WriteOffToman`.
- **Settlement / DiscountLedger**: PC account settlement parts; O17 changes when discount is committed relative to write-off.
- **PaymentRoundingPolicy / PaymentRoundingMode**: Live settings; write-off path must stop forcing `Off` for all modes.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every row E1–E8, E10–E15, E17–E18 has a failing-then-passing automated test citing the ruling ID.
- **SC-002**: E16 passes under the Q3-locked formula; pre-O17 oracles updated intentionally (not deleted/skipped).
- **SC-003**: `KioskFixR4AcceptanceTests.overshoot_pc_plus_buffet_totals_15500` behaviour matches the Q2 lock.
- **SC-004**: Untouched `wwwroot/operator/app.js` callers remain compatible (extra `changeToman` field; omitted token still works).
- **SC-005**: Full `scripts/agent/test.sh all` green on Linux net10.0; zero new `Skip =`.

## Assumptions

- S51-10 unified engine and S51-11 Server wiring are already on `0e4941e2` (live `PaymentRoundingPolicy`, PO-3 lift, Extras, previewToken).
- Default branch rounding for examples is `Enabled=true`, `Step=5_000`, `Up`, `WalletMin=5_000` unless a row says otherwise.
- `changeToman` is response-only (not an EF column); effective cash is what is persisted.
- Lane 2 (`019-*`) does not edit Billing money paths in parallel.
- Clarify Q1–Q6 are locked **A** (2026-12-20) and recorded in § Clarifications; DDD table E1–E18 complete.
- Stage 3 implements only after review mutant lock + `APPROVED: implement specs/018-s51-12-15-overtender-writeoff-discount`.
)
