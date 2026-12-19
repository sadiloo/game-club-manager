# Feature Specification: S51-11 Settlement wiring + preview == confirm (GameClub.Server)

**Feature Branch**: `cursor/s51-11-settlement-rounding-wiring` (git); SpecKit dir `specs/016-s51-11-settlement-rounding-wiring`

**Created**: 2026-12-19

**Status**: Stage 2 — clarifications locked; `/speckit.plan` + `/speckit.tasks` only. **HARD STOP** before `/speckit.implement`, push, or PR.

**Input**: S51-11 Stage 1 Brief — Track M (Lane 2) settlement wiring of merged S51-10 `PaymentRounding` / `InvoiceCalculator.Collect(..., PaymentRoundingPolicy, ...)` into `GameClub.Server` settlement paths.

**Product / copy**: Artifacts English. **ZERO invented Persian copy**; any user-visible Persian string choice is BUSINESS/PERSIAN UI COPY (صادق). Server error-code catalog already contains `stale_rounding_preview` Persian text — see `clarify-questions.md` (do not invent alternate Persian here).

**Base commit**: `460da4e07f6384f13f7de5272ba6e26f7a68dc8d` (`main`; PR #100 S51-10 merged; verified `git rev-parse HEAD`)

**Criteria source**: LOCKED pre-specify `/workspace/briefs/s51-11/criteria.md` (sha256 `66467efc3c6bd2030107c0b765b3afc173b87f4c68c010d9ab2a950f9172b127`, locked 2026-12-19 Tehran) — box path not mounted in this environment; criteria text supplied verbatim in the Stage 1 checkpoint brief. C1–C13 and E1–E20 below are **verbatim** from that lock. Do not add, rewrite, or weaken. Anything new → `follow-ups.md` only (later stage).

**Related (read-only)**: Track M Lane 2 parallel with Lane 1 `wwwroot/operator/**`. Spec dirs: `011` = S51-09, `014` = S51-10 (engine on `main`), this dir `016` = S51-11. Rulings O9, O11, O12, O13, O13.5, O14, O14.1, O15 (Q-A, Q-B), O16 (F2), O18, O19, O24 (CSH-14 A), B5, B8. Defects M1–M5. Over-tender / write-off (O34, O35, O36, O16 F1) → **S51-12**. Operator UI wiring → **S51-13 / S51-14**.

**Reference inputs (brief-verified sha256)**:
- `SPLIT-PROPOSAL.md` — `07a6862a703c0d3f38fefb76dd1e3c9edfd46a11728ff38eb1c07de237069bc2`
- `RULINGS.md` — `ca40ddb63e0898953ce573b8917e7d98d626ea4d388b6d773fab5b4f67fb29f3`
- `DEFECTS.md` — `ee5b2f443004ef16c939e0ffe68c568ec4307c7ce894219e01f18de22f18189f`
- S51-10 criteria — `6a775a32e37cc5b09e1cd5fd721d6b7e1cea703a114457b6417f7bf3fdc64a0c`

---

## Goal

Wire the merged S51-10 unified `PaymentRounding` / `InvoiceCalculator.Collect(..., PaymentRoundingPolicy, ...)` engine into `GameClub.Server` settlement paths (console session bills, PC member bills, buffet-only bills) so that:

1. All pricing / preview / confirm delegate to the Billing engine (DDD; zero duplicated rounding formulas in Server).
2. Live `RoundingSettingsService.GetLiveAsync()` is read at payment time (O14.1) — never session-start snapshot for payment rounding.
3. `preview == confirm` holds; optional `previewToken` rejects stale confirms with HTTP **409** `stale_preview` + recomputed preview (CSH-14 A / O14.1) with **zero** DB mutation.
4. PO-3 silent wallet lift (O19) and short-wallet remainder cash-vs-debt (O11 / O13.5) work end-to-end through validation, wallet ledger, `PaymentLineEntity`, and `InvoiceEntity`.
5. Untouched `wwwroot/operator/app.js` (`{ payments }` only) remains 100% compatible.
6. **Zero** EF migrations; **zero** `wwwroot/operator/**` edits; **zero** S51-12 over-tender/write-off policy changes; **zero** `GameClub.Billing/**` edits unless a genuine Billing blocker is reported.

---

## Preflight (P0) & Orientation (P1)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `460da4e07f6384f13f7de5272ba6e26f7a68dc8d`; branch `cursor/s51-11-settlement-rounding-wiring` created from that SHA; **no push** |
| Criteria LOCK | **PASS** — C1–C13 + E1–E20 copied verbatim from checkpoint criteria (sha256 `66467efc…f9172b127`); box file `/workspace/briefs/s51-11/criteria.md` not present here; text taken from the agent brief |
| Feature dir | **PASS** — NEW `specs/016-s51-11-settlement-rounding-wiring` (`014` = S51-10; `015` unused; brief mandates `016`) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| S51-10 engine on main | **PASS** — `PaymentRounding.cs`, `PaymentRoundingPolicy`, unified `Collect`/`Allocate` overloads, `AllocationResult.ShortRemainderToman` / `LiftedTenderToman` present |
| Goal already met? | **NO** — Server still calls legacy `Collect(..., RoundingPolicy)` via `rates.Rounding`; `ValidatePayments` rejects PO-3 lift; `CreateInvoiceAsync` records unlifted tender amounts; no `previewToken`; PC no-tender path returns unrounded `pcChargeInvoice` (M2) |

### LOCK citation verification (confirmed on `460da4e0`)

| LOCK / criteria claim | Confirmed on main |
| --- | --- |
| `RoundingSettingsService.GetLiveAsync` → `RoundingSettingsDto` (6 fields) | `RoundingSettingsService.cs:19–27`, `:188–194` |
| `BranchRoundingEntity` 6 fields; **no** Version/Token column | `Entities.cs:459–473` |
| `BuildRounding` → legacy 4-arg `RoundingPolicy` (ignores Enabled / ApplyToWallet / WalletMin / AllowDebt); Direction Up/Down only (non-Down → Up) | `RateConfigService.cs:173–179` |
| `BillCalculator.ComputeMemberAsync` / `ComputeBuffetOnlyAsync` pass `snapshot.Rounding` into composer | `OperatorBillService.cs:24–128` |
| `MemberBillComposer` uses legacy `InvoiceCalculator.Collect` only when `previewTenders.Count > 0 && member != null`; PC no-tender returns `pcChargeInvoice` unrounded | `MemberBillComposer.cs:75–229` (esp. `:115–128`) |
| `ValidatePayments` sum check rejects PO-3 lift (`tendered != allocPayable`); no short-remainder debt choice | `OperatorBillService.cs:296–381` (`:327`, `:358`) |
| `SessionCloser.CreateInvoiceAsync` sets `PaymentLineEntity.AmountToman = pay.AmountToman` and matches wallet draw by `AmountToman == pay.AmountToman` | `DomainServices.cs:386–409` |
| Buffet preview/confirm call `ComputeBuffetOnlyAsync` + `ValidatePayments` | `OperatorBuffetServices.cs:478–540` |
| `ConfirmRequest(IReadOnlyList<PaymentWire> Payments)` only — no PreviewToken | `OperatorControllers.cs:275`, routes `:201–203`, `:300–303`, `:490–492`, `:510–513` |
| `KioskPcPrepaidService` = PrepaidPlanner only (duration/amount); no payment rounding | `KioskPcPrepaidService.cs:1–93` |
| PC pending bill → `CreatePcPendingBillAsync` → `BillCalculator` → `MemberBillComposer` | `OperatorBillService.cs:659+`; callers in `DomainServices.cs` |
| `wwwroot/operator/app.js` sends `{ payments }` only (preview `:483–493`, confirm `:1631–1633`) | confirmed; **UNTOUCHED** |
| Wallet 91,667 preview asserts **91_667** (legacy PA-8) | `WalletLoyaltyFixRound1Tests.cs:88–105` |
| S51-09 flags asserted not to change bill amounts yet | `S51_09_RoundingSettingsPaymentRegressionTests.cs:39–70` |
| Unified Billing already on main | `PaymentRounding.cs`; `Invoicing.cs:836–846`; `Payments.cs:400–401`, `:692+` |
| `ApiException.Extras`; catalog key `stale_rounding_preview` (Persian) already present | `DomainServices.cs:1213–1220`; `BillingExceptionUserMessages.cs:122` |
| Session/buffet locks + wallet `FOR UPDATE` already exist | `OperatorBillService.cs:279–286`, `:923+`; `OperatorBuffetServices.cs:787`; `OperatorMemberServices.cs:58–62` |
| `CounterPaymentRecording.cs` / `WalletShortRemainderSupport.cs` | **ABSENT** — optional extracts in Stage 3 |

---

## Scope allow-list (later implement / Stage 3; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/Services/RoundingSettingsService.cs` | Live `PaymentRoundingPolicy` mapper + deterministic preview/settings token helper (zero EF) |
| `src/GameClub.Server/Operator/OperatorBillService.cs` | Inject live settings; previewToken; PO-3 / short-remainder in `ValidatePayments` / confirm |
| `src/GameClub.Server/Operator/MemberBillComposer.cs` | Route **all** session / buffet / PC paths through S51-10 unified Collect |
| `src/GameClub.Server/Operator/OperatorBuffetServices.cs` | Same live policy, token, PO-3, short-remainder |
| `src/GameClub.Server/Operator/CounterPaymentRecording.cs` | **New**, if extracted for lifted PaymentLine / Real/Gift recording |
| `src/GameClub.Server/Operator/WalletShortRemainderSupport.cs` | **New**, if extracted for cash-vs-debt remainder |
| `src/GameClub.Server/Services/DomainServices.cs` | `SessionCloser.CreateInvoiceAsync` lifted/short-remainder tenders |
| `src/GameClub.Server/Controllers/OperatorControllers.cs` | Thin DTO/route plumbing only — **zero** business logic (DDD) |
| `src/GameClub.Server/Kiosk/KioskPcPrepaidService.cs` | Only if needed; P1 suggests **zero** edits (clarify Q4) |
| `tests/GameClub.Server.Tests/**` | New S51-11 tests + intentional updates to the two PA-8 Server tests in §1.2 |
| `tests/GameClub.Billing.Tests/**` | Only if needed (prefer Server tests; Billing engine already on main) |
| `specs/016-s51-11-settlement-rounding-wiring/**` | This feature dir (Stage 1 writes **only** here) |

### Out of scope / non-goals (forbidden in implement diff)

- **ZERO** `src/GameClub.Server/wwwroot/operator/**` edits (Lane 1; UI wiring is S51-13 / S51-14).
- **ZERO** EF Core migrations (`Migrations/**`) and **ZERO** `Entities.cs` schema changes (no Version/Token column).
- **ZERO** over-tender cash-change or write-off rounding policy changes (O34, O35, O36, O16 F1 → **S51-12**).
- **ZERO** `src/GameClub.Billing/**` changes unless a genuine Billing bug blocks wiring (then STOP and report; do not silently patch).
- **ZERO** `GameClub.Kiosk*` client / Guard / Shell / Installer edits.
- **ZERO** `.github/**` edits.
- **ZERO** edits to `PackageRemoval*` tests (must stay untouched and 59/59).
- **ZERO invented Persian copy.**

### Hard rules for later implement (must remain true in this spec)

- **TDD (R2a):** Red test first from E1–E20 (+ QA matrix where cited), then green Server code. Never delete, skip (`Skip =`), or loosen tests.
- **DDD (R2b):** Rounding / allocation / lift / short-remainder money rules stay in `GameClub.Billing` (already) + Server **domain/service** classes (`OperatorBillService`, composer, optional extracts, `SessionCloser`). Controllers stay thin DTO/route plumbing — **zero** business logic in controllers.
- **Backward compatibility (C11):** Omitted `previewToken` on confirm must succeed using live settings so untouched `wwwroot/operator/app.js` keeps working.
- **Concurrency (C12):** Confirm keeps existing session/open-sale lock + member wallet `FOR UPDATE` before live rounding, token check, debit, and invoice persist; 409/400 leave DB untouched.
- **Invented Persian = defect.**

---

## Settled clarifications (do **not** re-ask)

Traced from `RULINGS.md` / locked criteria §6. Recorded here so Stage 2 does not reopen them.

| Id | Ruling (locked) |
| --- | --- |
| **O9** | Wallet payments round like cash (49,500 → 50,000), same rounding function. |
| **O11** | Full-wallet bill rounds like cash (91,667 → 95,000); short wallet balance takes whole balance; remainder cash or debt by operator choice. |
| **O12** | Wallet under threshold exact; generalised by O13 to `WalletMinBillToman`. |
| **O13** | Manager settings: Enabled, StepToman, Direction, ApplyToWallet, WalletMinBillToman (default 5,000), AllowWalletShortBalanceDebt. |
| **O13.5** | Short-remainder debt gated by `AllowWalletShortBalanceDebt` (+ DebtPolicy credit floor). |
| **O14** | Settings at payment time; whole bill rounded **once**; cash remainder **never** rounded alone. |
| **O14.1** | Live settings at payment time; stale preview → 409 + recompute (CSH-14 A). |
| **O15 Q-A** | PcBalance / PC member session follows the wallet rounding rule (same engine path). |
| **O15 Q-B** | When ApplyToWallet = false, mixed bill ≥ WalletMinBillToman still rounded **once as a whole**. |
| **O16 F2** | Rejected allocation still carries computed rounded payable (and rounding delta). *(F1 / O35 / O36 → S51-12.)* |
| **O18** | Mixed under WalletMinBillToman exact; threshold is configured WalletMinBillToman (never hard-coded 5,000, M3); mixed payable never above all-cash payable. |
| **O19** | PO-3 silent lift: wallet-only tender with `rawBill ≤ tender < roundedPayable` lifts; line, ledger, invoice record rounded payable. |
| **O24 / CSH-14 A** | Stale preview → 409 and recompute. |
| **B5** | Counter-only under WalletMinBillToman still rounds like main when Enabled = true. |
| **B8** | Exact only when **strictly** `< WalletMinBillToman`; `== WalletMinBillToman` rounds. |
| **M1–M5** | Preview≠confirm (M1), PC unrounded preview (M2), hard-coded 5k threshold (M3), … rejected payable (M5) — closed by this wiring. |

**Business ambiguities for صادق:** **None** for S51-11 (locked criteria §6). Open items are technical (بن) and Persian catalog/code mapping — see `clarify-questions.md`.

---

## Observed main (`460da4e0`) Server audit & compatibility contract

### Current Server billing & rounding call sites (gap table)

| File & lines | What exists on main `460da4e0` | Gap to close in S51-11 |
| --- | --- | --- |
| `RoundingSettingsService.cs:19–27`, `:188–194` | `GetLiveAsync()` returns `RoundingSettingsDto` (6 fields). No Version/Token DB column. | Map live DTO → `PaymentRoundingPolicy` + deterministic in-memory settings/preview token (SHA-256 or canonical hash of live settings + bill state); **zero EF migration**. |
| `RateConfigService.cs:12`, `:173–179` | `BuildRounding` builds legacy 4-arg `RoundingPolicy` (ignores Enabled/ApplyToWallet/WalletMin/AllowDebt). | Bill **payment** rounding must stop relying on session-start snapshot / legacy 4-arg for payment; read live via `GetLiveAsync` (O14.1). Rate-card snapshot may still hold legacy `Rounding` for other uses until callers stop reading it for payment. |
| `OperatorBillService.cs:24–128` (`BillCalculator`) | `ComputeMemberAsync` / `ComputeBuffetOnlyAsync` pass `snapshot.Rounding` to composer. | Inject `RoundingSettingsService`; pass live `PaymentRoundingPolicy` into `MemberBillComposer` at open/preview/confirm. |
| `MemberBillComposer.cs:75–229` | Legacy `Collect` when tenders present; PC no-tender → unrounded `pcChargeInvoice` (**M2**). | Route **ALL** session, buffet-only, and PC member paths through S51-10 unified Collect / PaymentRounding. |
| `OperatorBillService.cs:296–381` (`ValidatePayments`) | `:358` rejects PO-3 lift; `:327` rejects short-wallet without cash/debt choice. | Support PO-3 lifted wallet-only tenders (O19) and short-wallet remainder cash-vs-debt (O11/O13.5). |
| `DomainServices.cs:386–409` (`CreateInvoiceAsync`) | Records `pay.AmountToman`; wallet draw match by equal amount → breaks PO-3 Real/Gift. | Record effective/lifted amounts from `AllocationResult.Tenders` (extract `CounterPaymentRecording.cs` if helpful). |
| `OperatorBuffetServices.cs:478–540` | Preview/confirm via calculator + `ValidatePayments`. | Same live policy, previewToken stale-409, PO-3, short-remainder. |
| `OperatorControllers.cs:201–203`, `:275`, `:300–303`, `:490–492`, `:510–513` | `ConfirmRequest(Payments)` only. | Optional `PreviewToken` (+ optional short-remainder choice per clarify) so `{ payments }` stays compatible. |
| `KioskPcPrepaidService.cs:1–93` | PrepaidPlanner only. | Verify PC member settlement already flows CreatePcPendingBill → BillCalculator → composer; touch only if needed (clarify Q4). |
| `wwwroot/operator/app.js:483–493`, `:1631–1633` | `{ payments }` only. **UNTOUCHED.** | Omitted previewToken allowed; supplied stale token → 409 + recompute. |

### Existing Server tests that must intentionally change

- `WalletLoyaltyFixRound1Tests.round1_b1_bill_preview_matches_planned_wallet_payable` (`:88–105`): under S51-11 with O9/O11 defaults, full wallet 91,667 → **95,000** (was 91,667).
- `S51_09_RoundingSettingsPaymentRegressionTests.defaults_and_non_default_flags_leave_bill_amounts_unchanged` (`:39–70`): `Enabled=false` MUST now disable rounding (exact bills). Confirm transition via clarify Q5.

---

## GO criteria (LOCKED — VERBATIM)

Source: `/workspace/briefs/s51-11/criteria.md` sha256 `66467efc3c6bd2030107c0b765b3afc173b87f4c68c010d9ab2a950f9172b127`

### Observable Behavioural Criteria (`C1..C13`)

- **C1 — Single rounding engine delegation (DDD):**
  All Server bill pricing, preview, and confirm paths (console session, PC member session, buffet-only, close-settle) delegate rounding and allocation to S51-10's pure GameClub.Billing engine (PaymentRounding / PaymentAllocator.Allocate / InvoiceCalculator.Collect with PaymentRoundingPolicy). Zero duplicated rounding formulas in Server services or controllers.

- **C2 — Live payment-time settings (O14.1):**
  Bill open, preview, and confirm read the branch's **live** rounding settings via RoundingSettingsService.GetLiveAsync at payment time — never a session-start snapshot. Changing Enabled, StepToman, Direction, ApplyToWallet, WalletMinBillToman, or AllowWalletShortBalanceDebt via PUT /api/operator/settings/rounding immediately governs the next preview and confirm for already-open sessions.

- **C3 — preview == confirm invariant (M1, M2, O14.1):**
  For any session (console or PC member) or buffet-only sale and any valid payment tender list, the unroundedPayableToman, roundingToman, and collectibleToman returned by POST .../bill/preview are **identical** to the amounts settled and recorded on the InvoiceEntity by POST .../bill/confirm under the same live rounding settings.

- **C4 — Stale preview token -> 409 Conflict & recompute (O14.1, CSH-14 A):**
  - Bill preview responses (session & buffet-only) include a deterministic previewToken bound to the live rounding settings (and bill state) without requiring any EF migration.
  - When POST .../bill/confirm supplies a previewToken that does not match the current live token (e.g. manager changed rounding settings after preview), the server rejects confirmation with **HTTP 409 Conflict** (error code stale_preview) and includes the **recomputed** preview fields (unroundedPayableToman, roundingToman, collectibleToman, and the fresh previewToken) in the 409 JSON body, mutating zero DB state (no invoice created, no wallet debited).
  - When previewToken is omitted (untouched wwwroot/operator/app.js or legacy callers), confirm proceeds normally using current live settings.

- **C5 — Full wallet & PC balance rounding + threshold boundaries (O9, O11, O12, O15 Q-A, B8, M3):**
  - Full wallet or PC balance with ApplyToWallet=true and rawBill >= WalletMinBillToman rounds like cash (e.g. 49,500 -> 50,000; 91,667 -> 95,000; 5,000 with Step=10,000 -> 10,000).
  - Strict rawBill < WalletMinBillToman is exact (4,999 -> 4,999; 6,000 with WalletMin=10,000 -> 6,000).
  - ApplyToWallet=false leaves balance-only exact (49,500 -> 49,500).
  - Enabled=false leaves every mode exact (91,667 -> 91,667).

- **C6 — Mixed payments whole-bill rounded once & all-cash cap (O14, O15 Q-B, O18, B8):**
  - Mixed >= WalletMinBillToman rounds whole bill once regardless of ApplyToWallet (149,850 + W50,001 -> 150,000, cash 99,999; 12,000 + W1,000 with ApplyToWallet=false -> 15,000, cash 14,000). Cash remainder is never rounded separately.
  - Mixed strict < WalletMinBillToman is exact (3,000 + W1,000 -> 3,000; 4,000 + W1,000 -> 4,000).
  - Mixed collectible is never above all-cash collectible under Up rounding (O18).

- **C7 — PO-3 wallet-only silent lift end-to-end (O19):**
  When a member confirms a wallet-only payment with rawBill <= walletTender < roundedPayable (e.g. W49,500 on 49,500 -> 50,000, or W14,000 on 12,345 -> 15,000) and has sufficient spend room:
  - Confirm succeeds (HTTP 200).
  - PaymentLineEntity.AmountToman == 50,000 (with accurate Real/Gift split), wallet ledger debit == -50,000, and InvoiceEntity.CollectibleToman == 50,000.
  - A wallet-only tender strictly < rawBill (e.g. W49,499) is rejected (HTTP 400) and NOT lifted.

- **C8 — Short wallet balance remainder: cash or debt by operator choice (O11, O13.5):**
  When a member's spendable balance is short of RoundedPayable (e.g. bill 49,500 -> 50,000, wallet balance 49,700, remainder 300):
  - Preview exposes shortRemainderToman = 300 (unrounded) and whether debt settlement is allowed (allowWalletShortBalanceDebt).
  - **Cash/counter choice:** submitting Wallet 49,700 + Cash 300 succeeds, debits 49,700 from wallet, records Cash 300 (unrounded!), and closes the invoice at 50,000.
  - **Debt choice:** when AllowWalletShortBalanceDebt == true (and within member's credit floor DebtPolicy), settling the 300 remainder as debt succeeds, debits 49,700 positive + 300 debt (member balance becomes -300), and closes the invoice at 50,000.
  - When AllowWalletShortBalanceDebt == false, attempting to settle the short remainder as debt is rejected (HTTP 400, no DB mutation).

- **C9 — Kiosk PC member session parity (M2, O15 Q-A):**
  A stopped/pending kiosk PC member session (CreatePcPendingBillAsync -> GetBillDetailAsync / PreviewBillAsync -> ConfirmBillAsync) uses the exact same unified rounding engine and live settings as console sessions, eliminating the M2 preview-vs-confirm mismatch (e.g. 17,000 vs 20,000).

- **C10 — Rejected allocation carries rounded payable (O16 F2, M5):**
  When preview or confirm encounters an invalid payment allocation (e.g. insufficient wallet or sum mismatch), the error / preview response still reports the computed rounded payable (collectibleToman = RoundedPayable, roundingToman = RoundingDelta), never reverting to unrounded net or 0.

- **C11 — Untouched wwwroot/operator/** compatibility:**
  Zero edits to wwwroot/operator/**. All existing panel API payload shapes ({ payments }) continue to work on /bill/open, /bill/preview, /bill/confirm, /buffet-only/.../preview, /buffet-only/.../confirm, and /bill/close-settle.

- **C12 — Concurrency & atomicity:**
  Confirm acquires the existing session/open-sale lock + FOR UPDATE member wallet row lock before computing live rounding, validating previewToken, debiting wallet, and persisting the invoice in one transaction. A 409 stale_preview or 400 validation failure leaves DB state completely untouched.

- **C13 — DDD/TDD & CI bar:**
  Business logic stays in domain/service classes (not controllers). Comprehensive xUnit tests (unit + HTTP integration) cover E1..E20 and the QA rounding matrix cases with isolated gameclub_test_* DBs on :55432, zero Skip =, zero test weakening, and 0 warnings/errors.

---

## Concrete Verification Matrix (E1..E20) — VERBATIM DDD example table

Default live settings P_DEF = (Enabled=true, Step=5_000, Dir=Up, ApplyToWallet=true, WalletMin=5_000, AllowDebt=true).

| ID | Scenario / Route | Live Settings | Inputs | Expected Preview | Expected Confirm / DB Outcome | Ruling |
|---|---|---|---|---|---|---|
| E1 | Console all-cash | P_DEF | raw 91,667, Cash 95,000 | unrounded 91,667, round +3,333, collect 95,000, token T1 | 200; Invoice.Collectible=95,000, PaymentLine=95,000 | O13, C3 |
| E2 | Console full wallet | P_DEF | raw 91,667, Wallet 95,000 (bal 100k) | collect 95,000, round +3,333 | 200; Invoice=95,000, Wallet ledger -95,000 | O9, O11 |
| E3 | Console full wallet < WalletMin | P_DEF | raw 4,999, Wallet 4,999 (bal 10k) | collect 4,999, round 0 | 200; Invoice=4,999, Wallet ledger -4,999 | O12, B8 |
| E4 | Console full wallet == WalletMin | Step=10_000, WalletMin=5_000 | raw 5,000, Wallet 10,000 (bal 20k) | collect 10,000, round +5,000 | 200; Invoice=10,000, Wallet ledger -10,000 | B8 |
| E5 | Dynamic WalletMin (not hard-coded 5k) | WalletMin=10_000 | raw 6,000, Wallet 6,000 (bal 20k) | collect 6,000, round 0 | 200; Invoice=6,000 | O18, M3 |
| E6 | ApplyToWallet=false balance-only | ApplyToWallet=false | raw 49,500, Wallet 49,500 (bal 100k) | collect 49,500, round 0 | 200; Invoice=49,500, Wallet ledger -49,500 | O13 |
| E7 | Enabled=false any mode | Enabled=false | raw 91,667, Cash or Wallet 91,667 | collect 91,667, round 0 | 200; Invoice=91,667 | O13 |
| E8 | Mixed >= WalletMin (whole bill once) | P_DEF | raw 149,850, W50,001 + Cash 99,999 | collect 150,000, round +150 | 200; Invoice=150,000, W=50,001, Cash=99,999 | O14, M1 |
| E9 | Mixed >= WalletMin, ApplyToWallet=false | ApplyToWallet=false | raw 12,000, W1,000 + Cash 14,000 | collect 15,000, round +3,000 | 200; Invoice=15,000, W=1,000, Cash=14,000 (NOT 16,000) | O15 (Q-B) |
| E10 | Mixed < WalletMin (exact) | P_DEF | raw 3,000, W1,000 + Cash 2,000 | collect 3,000, round 0 | 200; Invoice=3,000, W=1,000, Cash=2,000 | O14, O18 |
| E11 | Mixed < WalletMin (4,000 exact) | P_DEF | raw 4,000, W1,000 + Cash 3,000 | collect 4,000, round 0 | 200; Invoice=4,000 <= all-cash 5,000 | O18 |
| E12 | PO-3 silent lift (W49,500 -> 50,000) | P_DEF | raw 49,500, Wallet 49,500 (bal 100k) | collect 50,000, round +500 | 200; Invoice=50,000, PaymentLine=50,000, Wallet ledger -50,000 | O19 |
| E13 | PO-3 rejected below rawBill | P_DEF | raw 49,500, Wallet 49,499 (bal 100k) | collect 50,000, round +500 | 400 payment_invalid (body carries rounded payable 50,000); 0 DB writes | O19, O16 F2 |
| E14 | Short wallet remainder -> Cash | P_DEF | raw 49,500, bal 49,700, W49,700 + Cash 300 | shortRemainderToman=300 on W50k; collect 50,000 on W49,700+C300 | 200; Invoice=50,000, W=49,700, Cash=300 (unrounded) | O11 |
| E15 | Short wallet remainder -> Debt allowed | AllowDebt=true, credit floor >= 300 | raw 49,500, bal 49,700, debt choice | shortRemainderToman=300, allowDebt=true | 200; Invoice=50,000, Wallet -50,000 (bal becomes -300) | O11, O13.5 |
| E16 | Short wallet remainder -> Debt forbidden | AllowDebt=false | raw 49,500, bal 49,700, debt choice | shortRemainderToman=300, allowDebt=false | 400 rejected; 0 DB writes | O13.5 |
| E17 | Stale previewToken -> 409 & recompute | P_DEF at preview -> Enabled=false before confirm | confirm sends previewToken from P_DEF | preview had collect 95,000, token T1 | 409 stale_preview with recomputed collect=91,667 & fresh token T2; 0 DB writes | O14.1, CSH-14 A |
| E18 | Live settings mid-session (no snapshot) | Open session under P_DEF -> PUT Step=10_000 before preview/confirm | raw 91,667, Cash 100,000 | collect 100,000 (reads live 10k, not start 5k) | 200; Invoice=100,000 | O14.1 |
| E19 | Kiosk PC member session (preview == confirm) | P_DEF | PC member session raw 17,000 | preview collect == 20,000 (NOT 17,000!) | 200; Invoice.Collectible == 20,000 == preview | M2, O15 Q-A |
| E20 | Buffet-only preview == confirm + stale 409 | P_DEF -> changed | buffet raw 12,000, W1,000 + Cash 14,000 | collect 15,000, token T1 | Valid T1 -> 200 Invoice=15,000; stale T1 -> 409 stale_preview; omitted token -> 200 | C3, C4, C11 |

---

## High-level mutant intents (concrete mutants after plan)

Concrete app-code mutants (M-01..M-NN, targeting `src/GameClub.Server/**` only) will be locked in `/workspace/briefs/s51-11/mutants.md` / feature `mutants.md` **after plan and before implement**. Intents to cover:

1. Live settings read vs session-start snapshot (mutating BillCalculator to read `snapshot.Rounding` instead of `RoundingSettingsService.GetLiveAsync`).
2. Stale previewToken 409 check (bypassing token comparison, returning wrong status, omitting recomputed amounts/token, or mutating DB before rejecting).
3. Unified engine wiring in MemberBillComposer (falling back to legacy RoundingPolicy, skipping rounding on PC member `pcChargeInvoice` M2, or rounding cash remainder separately).
4. PO-3 silent lift in ValidatePayments & CreateInvoiceAsync (rejecting lifted wallet tender, recording unlifted 49,500 on PaymentLineEntity, or losing Real/Gift split).
5. Short wallet remainder cash-vs-debt gate (ignoring AllowWalletShortBalanceDebt=false, re-rounding the 300 remainder, or failing to expose shortRemainderToman).
6. Rejected allocation payable propagation (C10 / O16 F2).
7. Buffet-only route parity with session bill route.

---

## Mandatory process mandates (Stage 3)

### TDD (RED → GREEN)

1. Add failing xUnit tests in `tests/GameClub.Server.Tests/**` covering every E1–E20 row (and QA matrix cases cited by criteria) — **before** production code that makes them pass.
2. Implement Server wiring until green.
3. Never delete, skip (`Skip =`), or loosen an existing or new test to get green.
4. Intentionally update the two pre-S51-11 PA-8 Server asserts in §1.2 only after clarify Q5 confirms the transition.
5. Concrete mutants locked after plan; kill before claiming done.

### DDD

- Money rules remain in `GameClub.Billing` (already shipped by S51-10).
- Server orchestration / persistence / HTTP mapping live in services (`OperatorBillService`, `MemberBillComposer`, optional extracts, `SessionCloser`, `RoundingSettingsService` helpers).
- Controllers: DTO + route only.

### Compatibility mandates (explicit)

1. Omitted `previewToken` → confirm uses live settings (C4 / C11).
2. Existing `{ payments }` JSON shapes unchanged for current panel.
3. Zero EF schema / migration.
4. Zero `wwwroot/operator/**`.
5. `PackageRemoval*` tests untouched (59/59).

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 (delegate to S51-10 engine) |
| D2 | C2 (live GetLiveAsync) |
| D3 | C3 (preview == confirm) |
| D4 | C4 (previewToken + 409 stale_preview) |
| D5 | C5 (wallet/PC threshold) |
| D6 | C6 (mixed whole-bill + all-cash cap) |
| D7 | C7 (PO-3 end-to-end) |
| D8 | C8 (short remainder cash/debt) |
| D9 | C9 (PC member parity / M2) |
| D10 | C10 (rejected carries rounded payable) |
| D11 | C11 (wwwroot untouched) |
| D12 | C12 (locks / atomicity) |
| D13 | C13 + E1–E20 (TDD/DDD bar) |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Live rounded settle with preview == confirm (Priority: P1)

Operator opens a console (or PC member / buffet-only) bill, previews with tenders, and confirms. Amounts use live rounding settings; preview collectible equals invoice collectible (E1–E11, E18–E20).

**Why this priority**: Core settlement correctness; closes M1/M2.

**Independent Test**: HTTP integration E1, E2, E8, E19, E20 under P_DEF; mid-session PUT Step (E18).

**Acceptance Scenarios**:

1. **Given** P_DEF and console raw 91,667 cash, **When** preview then confirm Cash 95,000, **Then** preview collectible 95,000 and Invoice.Collectible=95,000 (E1).
2. **Given** open session under P_DEF, **When** manager PUTs Step=10_000 then preview/confirm, **Then** collectible uses 10_000 step (E18).

### User Story 2 — Stale previewToken 409 without DB mutation (Priority: P1)

Operator previews, manager changes rounding, operator confirms with old token → 409 `stale_preview` + recomputed fields; wallet/invoice untouched (E17, E20).

**Independent Test**: E17 + buffet E20 stale branch; assert zero invoice / zero wallet ledger rows.

### User Story 3 — PO-3 lift and short-wallet remainder (Priority: P1)

Wallet-only lift records rounded amounts (E12–E13). Short balance exposes remainder; cash or debt per AllowWalletShortBalanceDebt (E14–E16).

**Independent Test**: E12–E16; PaymentLine Real/Gift and ledger asserts for E12/E15.

### Edge Cases

- Omitted previewToken → confirm succeeds with live settings (C4/C11).
- Wallet tender strictly &lt; rawBill → 400, not lifted; body still carries rounded payable (E13, C10).
- AllowWalletShortBalanceDebt=false + debt choice → 400, zero DB writes (E16).
- Cash remainder 300 never re-rounded (E14).
- Enabled=false → exact for every mode (E7).
- Concurrent confirm uses session/open-sale lock + wallet FOR UPDATE (C12).
- close-settle cash path still delegates to same engine (C1).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST map live `RoundingSettingsDto` to `PaymentRoundingPolicy` and use S51-10 Collect/Allocate for all settlement paths listed in C1.
- **FR-002**: System MUST read live settings via `GetLiveAsync` at bill open, preview, and confirm (C2).
- **FR-003**: System MUST include a deterministic `previewToken` on session and buffet-only preview responses without EF schema changes (C4).
- **FR-004**: System MUST reject confirm with HTTP 409 code `stale_preview` (exact code spelling subject to clarify Q1/Q6) when a supplied token mismatches, including recomputed unrounded/rounding/collectible + fresh token in Extras, with zero DB mutation (C4, E17).
- **FR-005**: System MUST allow omitted previewToken and proceed with live settings (C4, C11).
- **FR-006**: System MUST accept PO-3 lifted wallet-only tenders and persist lifted PaymentLine / ledger / invoice amounts (C7, E12).
- **FR-007**: System MUST expose shortRemainderToman and allowWalletShortBalanceDebt on preview, and settle cash or debt per C8 (E14–E16); debt wire shape per clarify Q3.
- **FR-008**: System MUST keep controllers free of business logic (C13 / DDD).
- **FR-009**: System MUST NOT edit `wwwroot/operator/**`, EF migrations, Billing (unless blocker), Kiosk client, or PackageRemoval tests.
- **FR-010**: Tests MUST cover E1–E20 with isolated `gameclub_test_*` DBs; zero Skip; 0 warnings/errors (C13).

### Key Entities

- **RoundingSettingsDto / PaymentRoundingPolicy**: Live 6-field payment rounding policy (already persisted by S51-09).
- **previewToken**: Stateless deterministic hash; not a DB column.
- **AllocationResult**: Billing result including PayableToman, RoundingToman, ShortRemainderToman, LiftedTenderToman, Tenders (Real/Gift).
- **InvoiceEntity / PaymentLineEntity**: Persistence of collectible and effective payment lines after lift.
- **ConfirmRequest**: HTTP confirm body; Payments required; PreviewToken optional; short-remainder choice per clarify.

### Backward-compatibility contract (untouched `wwwroot/operator/app.js`)

| Call | Current body | S51-11 requirement |
| --- | --- | --- |
| POST `.../bill/preview` | `{ payments }` | Still accepted; response may **add** fields (`previewToken`, `shortRemainderToman`, …) without removing existing fields |
| POST `.../bill/confirm` | `{ payments }` | Still accepted; omitted previewToken → live confirm |
| POST buffet-only preview/confirm | `{ payments }` | Same |
| close-settle | existing shapes | Still work; still use unified engine |

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every E1–E20 row has a green Server test matching Expected Preview and Expected Confirm / DB Outcome.
- **SC-002**: Preview and confirm amounts match under identical live settings for console, PC member, and buffet-only (C3).
- **SC-003**: Stale token confirm returns 409 with recomputed fields and zero DB writes (E17).
- **SC-004**: Untouched panel `{ payments }` confirm still succeeds (C11).
- **SC-005**: Full `scripts/agent/test.sh all` (net10.0) green; 0 warnings/errors; PackageRemoval* untouched and 59/59.
- **SC-006**: Diff touches only allow-listed paths; zero Migrations / wwwroot/operator / Billing (unless reported blocker).

---

## Assumptions

- S51-10 Billing engine on `460da4e0` is correct for E-table money math; S51-11 wires it rather than re-implementing.
- `RoundingSettingsService.GetLiveAsync` already exists and is the O14.1 read surface.
- Existing session / open-sale / wallet row locks are sufficient for C12 (extend usage, do not invent a new locking subsystem).
- Lane 1 continues to own `wwwroot/operator/**`; S51-13/14 will consume previewToken / short-remainder fields later.
- S51-12 owns over-tender and write-off rounding behaviour.

---

## Clarifications

**Source**: بن, `ask-jj45mm`, 2026-12-19 17:26 Asia/Tehran (TECHNICAL Q1–Q8 and PERSIAN UI COPY PC-1). Recorded verbatim; agent must not reopen.

| ID | Answer | Ruling (verbatim summary) |
| --- | --- | --- |
| **Q1** | **A** | `previewToken` optional on `ConfirmRequest` (null/omitted allowed until S51-13/S51-14). Supplied & mismatched → HTTP `409`, code `stale_preview`, `Extras: { unroundedPayableToman, roundingToman, collectibleToman, previewToken }`, zero DB mutation. Omitted → confirm with live settings. |
| **Q2** | **A** | Canonical SHA-256 hex over live `RoundingSettingsDto` (all 6 fields) + bill identity + `frozenAtUtc` + `unroundedPayableToman` (stateless, zero EF migration). |
| **Q3** | **A** | Optional `bool settleShortRemainderAsDebt` on `ConfirmRequest` (default `false`/omitted); debt path = wallet-only spendable balance + `true`, cash path = Wallet + Cash tenders. |
| **Q4** | **A** | Zero edits to `KioskPcPrepaidService.cs` (`M2` / `O15 Q-A` fixed in `MemberBillComposer` + `OperatorBillService`). |
| **Q5** | **A** | Update `WalletLoyaltyFixRound1Tests.round1_b1_bill_preview_matches_planned_wallet_payable` (`91,667` → `95,000`) and `S51_09_RoundingSettingsPaymentRegressionTests.defaults_and_non_default_flags_leave_bill_amounts_unchanged` (`Enabled=false` disables rounding); keep `PackageRemoval*` untouched. |
| **Q6** | **A** | Emit wire code `stale_preview` per locked `C4`/`E17`, and map `stale_preview` in `BillingExceptionUserMessages.cs` (keeping `stale_rounding_preview` mapped too if referenced elsewhere). |
| **Q7** | **A** | Session preview: `previewToken` / `shortRemainderToman` / `allowWalletShortBalanceDebt` top-level beside amounts; Buffet-only preview: on nested `bill` object beside amounts. |
| **Q8** | **A** | Empty-tender open / `GetBillDetail` / close-settle use live `PaymentRoundingPolicy` in `CounterOnly` mode so open collectible reflects live settings from first paint. |
| **PC-1** | **A** | Reuse the existing Persian sentence from `BillingExceptionUserMessages.cs:122` unchanged («تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.») for `stale_preview`. |

**Business**: None (locked criteria §6).

---

## Stage 2 stop

This Stage 2 run updates/writes **only**:

- `specs/016-s51-11-settlement-rounding-wiring/spec.md` (Clarifications)
- `specs/016-s51-11-settlement-rounding-wiring/plan.md`
- `specs/016-s51-11-settlement-rounding-wiring/tasks.md`

**No** implement, production/test code, push, or PR. Await `APPROVED: implement` + locked mutants from review.
