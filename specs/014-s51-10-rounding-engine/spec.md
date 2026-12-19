# Feature Specification: S51-10 One rounding engine (pure GameClub.Billing domain)

**Feature Branch**: `cursor/s51-10-rounding-engine` (git); SpecKit dir `specs/014-s51-10-rounding-engine`

**Created**: 2026-12-19

**Status**: Clarify locked (Stage-2 Q1–Q8 = A×8). **Plan + tasks written** — do **not** implement until the coordinator writes `APPROVED: implement specs/014-s51-10-rounding-engine`.

**Input**: KERNEL-SK v1 Checkpoint — S51-10: One rounding engine (pure `GameClub.Billing` domain) · Track M (Lane 2) — Stage 2 (`/speckit.clarify` answers + `/speckit.plan` + `/speckit.tasks` ONLY, STOP before implement)

**Product / copy**: Artifacts English. **ZERO invented Persian copy**; any user-visible Persian string choice is BUSINESS (صادق). This slice is pure Billing domain — no new operator-visible strings expected.

**Base commit**: `f96dfd00b888805cd889f94934aed584ed0d9062` (`main`; PR #92 S51-09 and PR #98 S51-08 merged; verified `git rev-parse HEAD`)

**Criteria source**: LOCK-1 `/workspace/briefs/s51-10/criteria.md` (sha256 `6a775a32e37cc5b09e1cd5fd721d6b7e1cea703a114457b6417f7bf3fdc64a0c`, locked 2026-12-19 Tehran) — box path not mounted in this environment; criteria text supplied verbatim in the Stage 1 checkpoint brief. C1–C13 and E1–E28 below are **verbatim**. Do not add, rewrite, or weaken. Anything new → `follow-ups.md` only (later stage).

**Related (read-only)**: Track M Lane 2 parallel with Lane 1 `wwwroot/operator/**`. Spec dirs: `011` = S51-09, `012` = S51-05 (PR #96), `013` = S51-08 on `main`. Rulings O9, O11, O12, O13, O14, O15 (Q-A, Q-B), O16 (F2), O18, O19/O33, B5, B8. Split `SPLIT-PROPOSAL.md` lines 68–70 & 124. Defects M1–M5. Write-off F1 / O35 / O36 / O34 → S51-12. Settlement wiring → S51-11.

**Reference inputs (brief-verified sha256)**:
- `SPLIT-PROPOSAL.md` — `07a6862a703c0d3f38fefb76dd1e3c9edfd46a11728ff38eb1c07de237069bc2`
- `RULINGS.md` — `ca40ddb63e0898953ce573b8917e7d98d626ea4d388b6d773fab5b4f67fb29f3`
- `DEFECTS.md` — `ee5b2f443004ef16c939e0ffe68c568ec4307c7ce894219e01f18de22f18189f`

---

## Goal

Introduce one pure, deterministic rounding engine in `GameClub.Billing` (`PaymentRounding.cs` + S51-09-aligned 6-field policy + unified Allocate/Collect overloads) so cash, wallet, PC balance, and mixed payments all share whole-bill-once semantics (O9, O11–O15, O18, O19/O33, B5, B8), while **legacy 4-arg `RoundingPolicy` and every existing Server / Billing.Tests caller stay source-compatible and behaviour-preserving until S51-11**.

---

## Preflight (P0) & Orientation (P1)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `f96dfd00b888805cd889f94934aed584ed0d9062`; branch `cursor/s51-10-rounding-engine` created from that SHA; `git ls-remote --heads origin cursor/s51-10-rounding-engine` empty (no push) |
| Criteria LOCK-1 | **PASS** — C1–C13 + E1–E28 copied verbatim from checkpoint LOCK-1 (sha256 `6a775a32…c64a0c`); box file `/workspace/briefs/s51-10/criteria.md` not present here; text taken from the agent brief |
| Feature dir | **PASS** — NEW `specs/014-s51-10-rounding-engine` (`011` S51-09, `012` S51-05, `013` S51-08 reserved/used) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| `PaymentRounding.cs` | **ABSENT** on `f96dfd00` — to be introduced in Stage 3 |
| Goal already met? | **NO** — `PaymentAllocator.Allocate` still implements **old PA-8** counter-only rounding; `RoundingPolicy` is still 4-arg (no ApplyToWallet / WalletMinBillToman / AllowWalletShortBalanceDebt); Server `BuildRounding` ignores S51-09 flags (by design until S51-11) |

### LOCK-1 citation verification (confirmed on `f96dfd00`)

| LOCK-1 claim | Confirmed on main |
| --- | --- |
| `GameClub.Billing.csproj` multi-targets `netstandard2.0;net10.0`, `LangVersion=latest` | `GameClub.Billing.csproj:4–5` |
| `PaymentRounding.cs` does not exist | confirmed absent |
| `MoneyMath.Round(long, RoundingPolicy)` guards + Up/Down/Nearest half-up | `MoneyMath.cs:185–222` |
| `RoundingDirection` / `RoundingScope` / 4-arg `RoundingPolicy` + `Off` + `Create` | `Invoicing.cs:3–44` |
| `InvoiceCalculator.Calculate` rounds net/timeNet via `MoneyMath.Round` | `Invoicing.cs:397–481` |
| `Collect` prices with `RoundingPolicy.Off`, allocates with `request.Rounding` | `Invoicing.cs:793–830` |
| `PaymentAllocator.Allocate` PA-8: rounds **only** `counterExact` | `Payments.cs:610–625` (signature `:407–413`; `AllocationResult` `:388–399`) |
| `PilotSeed.CounterRounding` = Create(5_000, Up, WholeInvoice) | `PilotSeed.cs:48` |
| `BranchRoundingEntity` 6 fields (S51-09) | `Entities.cs:459–473` |
| `RoundingSettingsDto` + live read | `RoundingSettingsService.cs:26–27`, `:188–194` |
| `BuildRounding` → `RoundingPolicy.Create(..., WholeInvoice)` ignores Enabled/ApplyToWallet/WalletMinBill/AllowDebt | `RateConfigService.cs:12`, `:173–179` |
| Server callers: `MemberBillComposer` Collect/Calculate with `rates.Rounding` | `MemberBillComposer.cs:90`, `:109`, `:121`, `:126`, `:131`, `:173`, `:181`, `:187` |
| Server test: Wallet 91,667 → collectible 91_667 (PA-8) | `WalletLoyaltyFixRound1Tests.cs:90–105` |
| S51-09 flags do not alter Server amounts yet | `S51_09_RoundingSettingsPaymentRegressionTests.cs` |
| PA-8 Billing acceptance: full wallet 91,667 exact; mixed 149,850 → 150,001 | `WalletLoyaltyBillingAcceptanceTests.wl_scenario_03/04`; `ReReview2Tests.cs:125–147` |

---

## Scope allow-list (later implement / Stage 3; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Billing/PaymentRounding.cs` | **New** single pure rounding engine (C1) |
| `src/GameClub.Billing/Invoicing.cs` | Policy record / unified `Collect` overload if needed; **legacy 4-arg `RoundingPolicy` untouched in behaviour** |
| `src/GameClub.Billing/Payments.cs` | Unified `Allocate` overload / PO-3 lift / short-balance remainder / rejected `PayableToman` (C7–C9) |
| `src/GameClub.Billing/MoneyMath.cs` | Only if a shared helper is needed; existing `MoneyMath.Round(long, RoundingPolicy)` stays intact |
| `tests/GameClub.Billing.Tests/**` | New comprehensive DDD/TDD tests for E1–E28 + boundaries (C13) |
| `specs/014-s51-10-rounding-engine/**` | This feature dir (Stage 1 writes **only** here) |

### Out of scope / non-goals (forbidden in implement diff)

- **ZERO** `src/GameClub.Server/**` edits and **ZERO** `tests/GameClub.Server.Tests/**` edits (C11).
- **No settlement wiring** (`OperatorBillService`, `MemberBillComposer`, `CounterPaymentRecording`, `WalletShortRemainderSupport`, `KioskPcPrepaidService`, preview-token 409) → **S51-11**.
- **No over-tender / write-off** (O34, O35, O36, O16 F1) → **S51-12**.
- **ZERO** EF Core migrations.
- **ZERO** `wwwroot/operator/**` edits (Lane 1).
- **ZERO** Kiosk / Guard / Shell / Installer / CI / `package*.json` edits.
- **ZERO invented Persian copy**; any user-visible Persian string choice is BUSINESS (صادق).

### Hard rules for later implement (must remain true in this spec)

- **Backward compatibility (C11 + §1.3):** Legacy 4-arg `RoundingPolicy`, `Off`, `Create`, `MoneyMath.Round(long, RoundingPolicy)`, `InvoiceCalculator.Calculate(InvoiceRequest)`, `InvoiceCalculator.Collect(..., RoundingPolicy path)`, and `PaymentAllocator.Allocate(..., RoundingPolicy, ...)` remain **source-compatible and behaviour-preserving** (including PA-8 counter-only semantics that keep `wl_scenario_03/04` and Server wallet/rounding regression tests green). New engine is introduced **alongside** legacy until S51-11 switches Server.
- **Multi-target (C12):** All S51-10 Billing code remains `netstandard2.0`-compatible (no `net10`-only APIs or language features that break `netstandard2.0`); compiles 0 warnings / 0 errors for both `netstandard2.0` and `net10.0`.
- **R2a TDD / R2b DDD (Stage 3):** Red test first from E1–E28, then green code. All rounding rules live in pure `GameClub.Billing` domain functions (no HTTP, EF Core, IO, or wall clock). Never delete, skip, or loosen tests.
- **Invented Persian = defect.**

---

## Settled clarifications (do **not** re-ask)

Traced from `RULINGS.md` / LOCK-1 §2. Recorded here so Stage 2 does not reopen them.

| Id | Ruling (locked) |
| --- | --- |
| **O9** | Wallet payments round like cash (49,500 → 50,000), same rounding function. |
| **O11** | Full-wallet bill rounds like cash (91,667 → 95,000); short wallet balance takes whole balance; remainder cash or debt by operator choice (**choice deferred to S51-11**). |
| **O12** | Wallet under threshold exact; generalised by O13 to `WalletMinBillToman`. |
| **O13** | Manager settings: Enabled, StepToman, Direction, ApplyToWallet, WalletMinBillToman (default 5,000), AllowWalletShortBalanceDebt. |
| **O14** | Settings at payment time; whole bill rounded **once**; cash remainder **never** rounded alone. |
| **O15 Q-A** | PcBalance follows the exact same rounding rule as Wallet. |
| **O15 Q-B** | When ApplyToWallet = false, mixed bill ≥ WalletMinBillToman still rounded **once as a whole**. |
| **O16 F2** | Rejected allocation still carries computed rounded payable (and rounding delta). *(F1 / O35 / O36 → S51-12.)* |
| **O18** | Mixed under WalletMinBillToman exact; threshold is configured WalletMinBillToman (never hard-coded 5,000, M3); mixed payable never above all-cash payable. |
| **O19 / O33** | PO-3 silent lift: wallet-only tender with `rawBill ≤ tender < roundedPayable` lifts to roundedPayable on payment line, wallet debit, and invoice. |
| **B5** | Counter-only under WalletMinBillToman still rounds like main when Enabled = true. |
| **B8** | Exact only when **strictly** `< WalletMinBillToman`; `== WalletMinBillToman` rounds. |

**Business ambiguities for صادق:** **None** for S51-10 (OPEN-BUSINESS none per SPLIT-PROPOSAL). Open items are technical (بن) — see `clarify-questions.md`.

---

## GO criteria (LOCK-1 — VERBATIM)

Source: `/workspace/briefs/s51-10/criteria.md` sha256 `6a775a32e37cc5b09e1cd5fd721d6b7e1cea703a114457b6417f7bf3fdc64a0c`

### Observable Behavioural Criteria (`C1..C13`)

- **C1 — Single pure rounding engine & S51-09 policy alignment:**
  src/GameClub.Billing/PaymentRounding.cs provides one pure, deterministic rounding engine used for all payment modes (counter-only, wallet-only, PC-balance-only, balance-only Wallet + PcBalance, and mixed). Its policy record mirrors S51-09's 6 settings: Enabled (bool), StepToman (long), Direction (RoundingDirection), ApplyToWallet (bool), WalletMinBillToman (long), and AllowWalletShortBalanceDebt (bool), with a canonical default matching BranchRoundingEntity (Enabled=true, StepToman=5_000, Direction=Up, ApplyToWallet=true, WalletMinBillToman=5_000, AllowWalletShortBalanceDebt=true) and an Off preset (Enabled=false).

- **C2 — Validation & arithmetic guardrails:**
  - rawBillToman < 0 -> throws BillingException(BillingErrors.InvalidMoney, ...).
  - policy.Enabled == true && policy.StepToman <= 0 -> throws BillingException(BillingErrors.InvalidPolicy, ...).
  - policy.WalletMinBillToman < 0 -> throws BillingException(BillingErrors.InvalidPolicy, ...).
  - Unknown RoundingDirection enum value -> throws BillingException(BillingErrors.InvalidPolicy, ...).
  - Overflow during upward rounding (e.g. near long.MaxValue) -> throws BillingException(BillingErrors.InvalidMoney, ...) via MoneyMath.CheckedAdd.
  - policy.Enabled == false -> **always exact** (RoundedPayable == rawBill, RoundingDelta == 0) across every payment mode (even if StepToman is e.g. 5_000 or 1).
  - rawBillToman == 0 -> **always 0** (RoundedPayable == 0, RoundingDelta == 0), never lifted to StepToman.

- **C3 — Direction semantics, exact multiples, and round-once idempotency:**
  - Exact multiple of StepToman (including any amount when StepToman == 1) -> RoundedPayable == rawBill, RoundingDelta == 0.
  - Up: rounds strictly upward to next multiple of StepToman (delta = step - (raw % step) > 0).
  - Down: rounds strictly downward to previous multiple of StepToman (delta = -(raw % step) < 0).
  - Nearest: half-up (away from zero for non-negative amounts) without multiplication overflow, matching MoneyMath.Round (rem >= (step / 2) + (step % 2 == 0 ? 0 : 1)).
  - **Round-once / idempotency (O14):** Rounding the whole bill once produces a multiple of StepToman; re-applying rounding to RoundedPayable returns RoundedPayable with delta == 0. Individual invoice components (time, buffet, services) and cash remainders are **never** rounded independently.

- **C4 — Counter-only payment mode (Cash, CardReader, CardToCard):**
  When there are no positive Wallet or PcBalance tenders:
  - If Enabled == true and rawBill > 0, the whole bill rounds via (StepToman, Direction) **regardless** of ApplyToWallet and **regardless** of rawBill < WalletMinBillToman (B5, O13).

- **C5 — Balance-only payment mode (Wallet-only, PcBalance-only, or Wallet + PcBalance):**
  - PcBalance follows the exact same rounding rule as Wallet (O15 Q-A).
  - If ApplyToWallet == false -> **exact** (RoundedPayable == rawBill, RoundingDelta == 0), regardless of rawBill vs WalletMinBillToman.
  - If ApplyToWallet == true:
    - If rawBill < WalletMinBillToman (strict <) -> **exact** (O12, B8).
    - If rawBill >= WalletMinBillToman (== rounds!) -> whole bill rounds via (StepToman, Direction) (O9, O11, B8).
  - Threshold uses the configured policy.WalletMinBillToman — never a hard-coded 5_000 (M3, O18).

- **C6 — Mixed payment mode (positive Wallet or PcBalance + positive counter tender):**
  - If rawBill < WalletMinBillToman (strict <) -> **exact** (O14, O18, B8), regardless of ApplyToWallet.
  - If rawBill >= WalletMinBillToman (== rounds!) -> **whole bill rounds ONCE** via (StepToman, Direction), **regardless** of ApplyToWallet (true OR false, O14, O15 Q-B, B8).
  - Counter due = RoundedPayable - balanceApplied (exact subtraction; the counter remainder is **never** rounded separately, O14).
  - **All-cash cap invariant (O18):** For Direction == Up (and whenever rounding does not reduce below rawBill), mixed RoundedPayable <= allCashRoundedPayable always holds (equal when >= WalletMinBillToman, strictly <= when < WalletMinBillToman). *(See technical clarify Q2 for Down/Nearest below threshold.)*

- **C7 — PO-3 wallet-only silent lift (O19, O33):**
  When a payment is **wallet-only** (no counter tender), rounding increases the payable (RoundedPayable > rawBill), and the submitted wallet tender satisfies rawBill <= walletTender < RoundedPayable:
  - The engine lifts the effective wallet tender to RoundedPayable (subject to wallet spend room under DebtPolicy).
  - Payment line amount, wallet debit, and invoice PayableToman all equal RoundedPayable.
  - A wallet-only tender strictly < rawBill is **not** lifted (rejected as sum mismatch / short tender).

- **C8 — Short wallet balance remainder (O11):**
  When a wallet-only payment has RoundedPayable > rawBill and the member's spendable wallet balance (positive balance + allowed debt room) is < RoundedPayable (e.g. bill 49,500 -> 50,000, wallet balance 49,700):
  - The pure engine exposes the exact balance drawn (49,700) and exact unrounded short remainder (RoundedPayable - drawn = 300), never rounding that remainder again.
  - Choosing whether that 300 remainder is settled as cash or recorded as debt (per AllowWalletShortBalanceDebt and operator choice) is deferred to S51-11.

- **C9 — Rejected allocation carries rounded payable (O16 F2):**
  Whenever unified allocation or collection fails (IsValid == false, e.g. counter tender sum mismatch, insufficient wallet, missing member), the returned result still sets PayableToman = RoundedPayable and RoundingToman = RoundingDelta (never 0 or unrounded net when rounding applies).

- **C10 — Zero-toman tenders do not alter payment mode:**
  A tender with AmountToman == 0 does not classify a counter-only payment as mixed, nor a balance-only payment as mixed; payment mode is determined strictly by positive (> 0) tenders (or explicit mode input to the pure engine).

- **C11 — Zero Server breakage / backward compatibility:**
  Zero files modified under src/GameClub.Server/** or tests/GameClub.Server.Tests/**. Full solution builds cleanly and 100% of existing GameClub.Server.Tests and GameClub.Billing.Tests remain green.

- **C12 — Multi-target netstandard2.0;net10.0 compliance:**
  src/GameClub.Billing compiles with 0 warnings and 0 errors for both netstandard2.0 and net10.0.

- **C13 — Pure DDD & TDD test bar:**
  All rounding rules live in pure GameClub.Billing domain functions (no HTTP, EF Core, IO, or wall clock). Deterministic xUnit tests in tests/GameClub.Billing.Tests/** cover every row of the example table (E1..E28), every boundary (WalletMinBillToman - 1, == WalletMinBillToman, + 1, 0, exact step multiple, StepToman == 1, Nearest midpoint for even & odd steps, overflow), and every invariant. Zero Skip =, zero test weakening.

---

## DDD/TDD Example Table (E1..E28) — VERBATIM

Notation: default policy P_DEF = (Enabled=true, Step=5_000, Dir=Up, ApplyToWallet=true, WalletMin=5_000, AllowDebt=true).

| ID | Raw Bill | Policy (delta from P_DEF) | Payment Mode / Tenders | Expected Rounded Payable | Rounding Delta | Exact or Rounded? | Allocation / Outcome Notes | Ruling |
|---|---:|---|---|---:|---:|---|---|---|
| E1 | 49,500 | P_DEF | Cash 50,000 | **50,000** | +500 | Rounded | Counter-only rounds up to 5,000 step | O13 |
| E2 | 3,000 | P_DEF | Cash 5,000 | **5,000** | +2,000 | Rounded | Counter-only < WalletMin still rounds like main | B5, O13 |
| E3 | 3,000 | ApplyToWallet=false | CardReader 5,000 | **5,000** | +2,000 | Rounded | Counter-only ignores ApplyToWallet | B5, O13 |
| E4 | 49,500 | P_DEF | Wallet 50,000 (bal 100k) | **50,000** | +500 | Rounded | Full wallet rounds like cash | O9 |
| E5 | 91,667 | P_DEF | Wallet 95,000 (bal 100k) | **95,000** | +3,333 | Rounded | Full wallet rounds like cash | O11 |
| E6 | 49,500 | P_DEF | PcBalance 50,000 (bal 100k) | **50,000** | +500 | Rounded | PcBalance follows wallet rule | O15 (Q-A) |
| E7 | 4,999 | P_DEF | Wallet 4,999 | **4,999** | 0 | **Exact** | Strict < WalletMinBillToman (5,000) | O12, B8 |
| E8 | 4,999 | P_DEF | PcBalance 4,999 | **4,999** | 0 | **Exact** | PcBalance strict < WalletMinBillToman | O15 (Q-A), B8 |
| E9 | 5,000 | Step=10_000, WalletMin=5_000 | Wallet 10,000 | **10,000** | +5,000 | **Rounded** | == WalletMinBillToman rounds (NOT exact!) | B8 |
| E10 | 5,001 | P_DEF | Wallet 10,000 | **10,000** | +4,999 | Rounded | > WalletMinBillToman rounds | O12, B8 |
| E11 | 6,000 | WalletMin=10_000 | Wallet 6,000 | **6,000** | 0 | **Exact** | Dynamic threshold 10,000 (not hard-coded 5,000) | O18, M3 |
| E12 | 4,000 | WalletMin=3_000 | Wallet 5,000 | **5,000** | +1,000 | Rounded | Dynamic threshold 3,000 (4,000 >= 3,000) | O18, M3 |
| E13 | 49,500 | ApplyToWallet=false | Wallet 49,500 | **49,500** | 0 | **Exact** | Balance-only with ApplyToWallet=false is exact | O13 |
| E14 | 49,500 | ApplyToWallet=false | PcBalance 49,500 | **49,500** | 0 | **Exact** | PcBalance follows ApplyToWallet=false | O15 (Q-A), O13 |
| E15 | 149,850 | P_DEF | Wallet 50,001 + Cash 99,999 | **150,000** | +150 | Rounded once | Whole bill rounded once; cash due = 99,999 (never 150,001) | O14 |
| E16 | 12,000 | ApplyToWallet=false | Wallet 1,000 + Cash 14,000 | **15,000** | +3,000 | Rounded once | Mixed >= WalletMin rounds once as a whole even with ApplyToWallet=false (cash 14,000, NOT 16,000) | O15 (Q-B) |
| E17 | 3,000 | P_DEF | Wallet 1,000 + Cash 2,000 | **3,000** | 0 | **Exact** | Mixed < WalletMin is exact | O14, O18 |
| E18 | 4,000 | P_DEF | Wallet 1,000 + Cash 3,000 | **4,000** | 0 | **Exact** | Mixed < WalletMin is exact; <= allCash (5,000) | O18 |
| E19 | 4,999 | ApplyToWallet=false | Wallet 1,000 + Cash 3,999 | **4,999** | 0 | **Exact** | Mixed strict < WalletMin exact regardless of ApplyToWallet | O18, B8 |
| E20 | 5,000 | Step=10_000, WalletMin=5_000 | Wallet 1,000 + Cash 9,000 | **10,000** | +5,000 | **Rounded** | Mixed == WalletMin rounds once as a whole | B8, O14 |
| E21 | 6,000 | WalletMin=10_000 | PcBalance 2,000 + Cash 4,000 | **6,000** | 0 | **Exact** | Mixed PcBalance + Cash under custom WalletMin=10,000 | O15 (Q-A), O18, M3 |
| E22 | 49,500 | P_DEF | Wallet 49,500 (bal 100k, wallet-only) | **50,000** | +500 | Rounded + Lift | PO-3 silent lift: 49,500 <= 49,500 < 50,000 -> wallet debits 50,000 | O19, O33 |
| E23 | 12,345 | P_DEF | Wallet 14,000 (bal 100k, wallet-only) | **15,000** | +2,655 | Rounded + Lift | PO-3 silent lift: 12,345 <= 14,000 < 15,000 -> wallet debits 15,000 | O19, O33 |
| E24 | 49,500 | P_DEF | Wallet 49,499 (bal 100k, wallet-only) | **50,000** | +500 | Rejected (IsValid=false) | Tender < rawBill is NOT lifted; rejected result still carries PayableToman=50,000, RoundingToman=+500 | O19, O16 (F2) |
| E25 | 49,500 | P_DEF | Wallet 50,000 (bal 49,700, no debt) | **50,000** | +500 | Short balance | Wallet draws full 49,700, short remainder = 300 (unrounded); rejected allocation carries PayableToman=50,000 | O11, O16 (F2) |
| E26 | 49,500 | Enabled=false | Cash / Wallet / Mixed | **49,500** | 0 | **Exact** | Disabled rounding never rounds any mode | O13 |
| E27 | 0 | P_DEF | Cash 0 / Wallet 0 | **0** | 0 | Exact | Zero bill never lifted to StepToman | O13 |
| E28 | 47,500 / 47,499 / 49,500 | Dir=Nearest (47,500 & 47,499) / Dir=Down (49,500) | Cash or Wallet | **50,000** / **45,000** / **45,000** | +2,500 / -2,499 / -4,500 | Rounded | Nearest exact half rounds up; Down floors to multiple of StepToman | C3 |

*(Also verify StepToman = 1 -> exact for all amounts; WalletMinBillToman = 0 -> all positive bills >= 1 round; exact multiple 50,000 -> delta = 0; negative rawBill / StepToman <= 0 / WalletMinBillToman < 0 / overflow -> BillingException.)*

---

## Mandatory process mandates (Stage 3)

### TDD (RED → GREEN)

1. Add failing xUnit tests in `tests/GameClub.Billing.Tests/**` covering every E1–E28 row, every C2–C10 boundary listed in C13, and every invariant — **before** production code that makes them pass.
2. Implement pure domain code in `src/GameClub.Billing/**` until green.
3. Never delete, skip (`Skip =`), or loosen an existing or new test to get green.
4. Concrete app-code mutants (M-01..M-NN) are locked in `mutants.md` **after plan and before implement** (not this Stage 1 run).

### DDD (pure Billing domain)

- All C1–C10 money rules live in pure `GameClub.Billing` functions (no HTTP, EF Core, IO, wall clock).
- Server remains on the legacy PA-8 path until S51-11; this PR must not change Server call sites.

### Compatibility mandates (explicit)

1. **`netstandard2.0;net10.0`:** no `net10`-only APIs or language features that break `netstandard2.0` (C12; `GameClub.Billing/AGENTS.md`).
2. **Legacy unbroken until S51-11:** 4-arg `RoundingPolicy` and all existing `GameClub.Server` / `GameClub.Billing.Tests` callers of the legacy overloads stay unbroken (C11).

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 (PaymentRounding + 6-field policy) |
| D2 | C2 (validation / guards) |
| D3 | C3 (directions + round-once) |
| D4 | C4 (counter-only) |
| D5 | C5 (balance-only) |
| D6 | C6 (mixed + all-cash cap) |
| D7 | C7 (PO-3 lift) |
| D8 | C8 (short-balance remainder) |
| D9 | C9 (rejected carries rounded payable) |
| D10 | C10 (zero tenders / mode) |
| D11 | C11 + C12 (compat + multi-target) |
| D12 | C13 + E1–E28 (TDD bar) |

---

## Evidence from main (`f96dfd00`) — confirmed file:line

### Pure Billing (will change in Stage 3; read-only here)

| Piece | Confirmed |
| --- | --- |
| Multi-target `netstandard2.0;net10.0` | `GameClub.Billing.csproj:4` |
| `PaymentRounding.cs` | **does not exist** |
| `RoundingPolicy` 4-arg only; missing ApplyToWallet / WalletMinBillToman / AllowWalletShortBalanceDebt | `Invoicing.cs:28–44` |
| `MoneyMath.Round` sound arithmetic primitive; no payment-mode awareness | `MoneyMath.cs:185–222` |
| `Calculate` invoice rounding via policy Scope | `Invoicing.cs:445–458` |
| `Collect` → Off pricing + `PaymentAllocator.Allocate(..., request.Rounding)` | `Invoicing.cs:805–807`; rejected invoice payable `:827` uses `priced.NetBeforeRoundingToman + allocation.RoundingToman` when `!IsValid` |
| PA-8 allocator: rounds counter remainder only (lines 610–625) | `Payments.cs:610–625` — e.g. full wallet 91,667 stays 91,667; mixed 149,850 + W50,001 → cash rem rounds → **150,001** |
| `AllocationResult` fields today: IsValid, ExactNet, BalanceApplied, CounterExact, RoundingToman, PayableToman, … — **no** ShortRemainderToman / LiftedTenderToman | `Payments.cs:388–399` |
| Pilot seed | `PilotSeed.cs:48` |

### Server S51-09 settings & call sites (READ-ONLY for entire S51-10)

| Piece | Confirmed |
| --- | --- |
| `BranchRoundingEntity` 6 fields with C1 defaults | `Entities.cs:459–473` |
| `RoundingSettingsDto` + GetLiveAsync | `RoundingSettingsService.cs` |
| `BuildRounding` ignores Enabled / ApplyToWallet / WalletMinBill / AllowDebt | `RateConfigService.cs:173–179` |
| `MemberBillComposer` Collect/Calculate with `rates.Rounding` | `MemberBillComposer.cs` (see table above) |
| Wallet 91,667 preview stays 91_667 under current wiring | `WalletLoyaltyFixRound1Tests.cs:102–105` |
| Non-default S51-09 flags do not change Server amounts | `S51_09_RoundingSettingsPaymentRegressionTests.cs` |

### Legacy PA-8 Billing tests that must stay green on the **legacy** overload

| Test | Asserts (PA-8) |
| --- | --- |
| `WalletLoyaltyBillingAcceptanceTests.wl_scenario_03` | full wallet 91,667 → Payable 91_667, Rounding 0 |
| `WalletLoyaltyBillingAcceptanceTests.wl_scenario_04` | mixed 149,850 → Payable **150_001**, Rounding 151 |
| `ReReview2Tests.R2_4_collect_rounds_only_the_counter_remainder` | same 150_001 counter-remainder behaviour |

Unified-engine tests for E5 (91,667 → 95,000) and E15 (149,850 → 150,000) are **new** tests on the new overload — they must not alter the legacy asserts above (clarify Q5).

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Counter-only rounds whole bill (Priority: P1)

Operator collects cash/card with no positive wallet/PC tenders. When Enabled, the whole bill rounds by Step/Direction even below WalletMinBillToman (E1–E3, B5).

**Why this priority**: Baseline counter path; must not regress vs main for cash-only.

**Independent Test**: Billing unit tests E1–E3 + Enabled=false (E26) + zero bill (E27).

**Acceptance Scenarios**:

1. **Given** P_DEF and raw 49,500 cash, **When** counter-only allocate/collect, **Then** RoundedPayable = 50,000, delta +500 (E1).
2. **Given** raw 3,000 < WalletMin, **When** cash or CardReader, **Then** still rounds to 5,000 (E2–E3).

### User Story 2 — Balance-only and mixed whole-bill-once (Priority: P1)

Wallet / PcBalance / mixed use one engine: threshold strict `<` exact; `==` rounds; mixed never rounds cash remainder alone; ApplyToWallet=false still rounds mixed once when ≥ WalletMin (E4–E21).

**Independent Test**: E4–E21 + dynamic WalletMin (E11–E12, E21) + all-cash cap (E18).

### User Story 3 — PO-3 lift, short remainder, rejected carries rounded (Priority: P1)

Wallet-only lift (E22–E24), short balance remainder unrounded (E25), rejected IsValid=false still exposes PayableToman/RoundingToman (E24–E25, C9).

**Independent Test**: E22–E25; settlement choice of the 300 remainder is **out** (S51-11).

### Edge Cases (from C2/C3/C10/C13 + table footer)

- Negative rawBill / StepToman ≤ 0 while Enabled / WalletMinBillToman < 0 / unknown Direction / upward overflow → `BillingException`.
- Enabled=false → always exact for every mode (E26).
- rawBill == 0 → never lifted to Step (E27).
- Exact multiple of Step → delta 0; StepToman == 1 → exact for all amounts.
- WalletMinBillToman == 0 → all positive bills ≥ 1 round (when mode/policy would round).
- Nearest midpoint even & odd steps; Down floors (E28).
- AmountToman == 0 tenders do not flip payment mode (C10).
- Round-once idempotency: re-round RoundedPayable → delta 0 (C3/O14).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Provide `PaymentRounding` pure engine + S51-09-aligned 6-field policy with Default and Off (C1).
- **FR-002**: Enforce C2 validation/guardrails and C3 direction/idempotency semantics.
- **FR-003**: Classify payment mode from positive tenders (or explicit mode) per C4–C6 and C10; compute RoundedPayable / RoundingDelta accordingly.
- **FR-004**: Implement PO-3 silent lift (C7) and short-balance remainder exposure (C8) on the unified path.
- **FR-005**: On unified-path rejection, still set PayableToman = RoundedPayable and RoundingToman = RoundingDelta (C9).
- **FR-006**: Keep legacy 4-arg RoundingPolicy path behaviour-identical (C11); add new overloads / types alongside.
- **FR-007**: Compile cleanly for netstandard2.0 and net10.0 (C12).
- **FR-008**: Cover E1–E28 + C13 boundaries with deterministic Billing.Tests; TDD red→green (C13).

### Key Entities *(domain)*

- **PaymentRoundingPolicy** (Q1=A): Enabled, StepToman, Direction, ApplyToWallet, WalletMinBillToman, AllowWalletShortBalanceDebt — dedicated 6-field record; see `plan.md`.
- **PaymentRounding** + mode/result (Q1=A, Q3=A): pure whole-bill engine; no Scope.
- **Unified AllocationResult** (Q4=A): existing fields plus `ShortRemainderToman` and `LiftedTenderToman` (0 when N/A); legacy overload keeps returning 0/0.
- **Legacy RoundingPolicy** (unchanged 4-arg record): remains the Server/Billing.Tests PA-8 path until S51-11 (Q5=A, Q7=A).

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every E1–E28 row has a passing Billing unit test on the unified engine.
- **SC-002**: 100% of pre-existing `GameClub.Billing.Tests` and `GameClub.Server.Tests` remain green with **zero** Server file edits.
- **SC-003**: `scripts/agent/build.sh src/GameClub.Billing/GameClub.Billing.csproj` succeeds for both TFMs with 0 warnings / 0 errors attributable to this change.
- **SC-004**: Legacy PA-8 asserts (`wl_scenario_03/04`, `ReReview2Tests` 150_001) still pass on the legacy overload.
- **SC-005**: Diff touches only allow-listed Billing + Billing.Tests (+ this specs dir); no Server / EF / wwwroot / kiosk / CI / package edits.

---

## Assumptions

- Stage 3 code follows only after `APPROVED: implement specs/014-s51-10-rounding-engine`.
- **review** locks concrete app-code mutants from `plan.md` into `mutants.md` / briefs **before** Stage 3 implement (LOCK-1 process note).
- S51-11 owns Server switch-over, short-remainder cash-vs-debt operator choice, and preview-token 409.
- S51-12 owns over-tender change and write-off rounding cases (O34–O36, O16 F1).

---

## Clarifications

Recorded from locked Stage-2 answers (بن — all 8 technical, **2026-12-19 12:25 Tehran**, `ask-h2aypt`). Numbering matches `clarify-questions.md`. C1–C13 and E1–E28 remain frozen; every answer is **Option A**.

### TECHNICAL (بن)

#### Q1. Backward-compatibility API shape

Q1 (TECHNICAL, بن 2026-12-19 12:25 Tehran, `ask-h2aypt`): **Option A** — Dedicated 6-field `PaymentRoundingPolicy` + new overloads on `PaymentAllocator.Allocate` / `InvoiceCalculator.Collect` + pure `PaymentRounding` APIs; keep legacy 4-arg `RoundingPolicy` untouched until S51-11.

**Locked consequence**: New types/overloads alongside PA-8; Server stays on legacy until S51-11.

#### Q2. O18 under Direction.Down / Nearest below WalletMinBillToman

Q2 (TECHNICAL, بن 2026-12-19 12:25 Tehran, `ask-h2aypt`): **Option A** — Strict `< WalletMinBillToman` stays **exact** for every `RoundingDirection` (`Up`/`Down`/`Nearest`) for balance-only & mixed modes; never collapse to all-cash `Down`/`Nearest` (e.g., `4,000` stays `4,000`, never `0`).

**Locked consequence**: C6 exact-under-threshold wins over a naive “always ≤ all-cash numeric” reading when all-cash would round down.

#### Q3. RoundingScope.TimeChargesOnly in the unified engine

Q3 (TECHNICAL, بن 2026-12-19 12:25 Tehran, `ask-h2aypt`): **Option A** — Unified engine is **strictly whole-bill only** (no `Scope` on `PaymentRoundingPolicy`); legacy `RoundingPolicy.Scope` (`TimeChargesOnly`) stays untouched on the legacy path.

**Locked consequence**: `PaymentRoundingPolicy` has no Scope field; legacy Scope tests stay on PA-8 overloads.

#### Q4. Short-balance remainder / PO-3 lift representation

Q4 (TECHNICAL, بن 2026-12-19 12:25 Tehran, `ask-h2aypt`): **Option A** — Unified allocation/collection result exposes explicit `ShortRemainderToman` and `LiftedTenderToman` (`0` when N/A); legacy overload return shape unchanged.

**Locked consequence**: See `plan.md` — trailing fields on `AllocationResult` defaulting to `0` for legacy; unified path sets them per C7/C8.

#### Q5. Existing PA-8 Billing tests during S51-10 vs S51-11

Q5 (TECHNICAL, بن 2026-12-19 12:25 Tehran, `ask-h2aypt`): **Option A** — Leave existing PA-8 Billing tests (`wl_scenario_03/04`, `ReReview2Tests:125–147`) unchanged on legacy overload in S51-10; add new Billing unit tests covering E1..E28 + all boundaries on the unified engine/overload; migrate/retire PA-8 asserts in S51-11.

**Locked consequence**: Do not edit those three test bodies; add new unified-path tests for E5/E15 etc.

#### Q6. PO-3 silent lift for PcBalance-only (and Wallet+PcBalance with no counter)

Q6 (TECHNICAL, بن 2026-12-19 12:25 Tehran, `ask-h2aypt`): **Option A** — PO-3 silent lift applies **only** to Wallet-only tenders per locked criteria.md C7 / E22–E24; `PcBalance`-only and `Wallet+PcBalance` round per C5 without silent lift.

**Locked consequence**: Lift gate requires wallet-only (positive Wallet tender(s), no positive counter, no positive PcBalance); other balance-only modes allocate without lift.

#### Q7. `InvoiceCalculator.Calculate` (no tenders) vs the unified payment engine

Q7 (TECHNICAL, بن 2026-12-19 12:25 Tehran, `ask-h2aypt`): **Option A** — Leave `InvoiceCalculator.Calculate(InvoiceRequest)` on legacy `RoundingPolicy` path in S51-10; expose unified behaviour via `PaymentRounding` + unified `Allocate`/`Collect` overloads (S51-11 handles preview wiring).

**Locked consequence**: No Calculate overload for `PaymentRoundingPolicy` in this slice.

#### Q8. PO-3 lift vs short-balance when debt room could cover the lift

Q8 (TECHNICAL, بن 2026-12-19 12:25 Tehran, `ask-h2aypt`): **Option A** — Consistent with locked criteria.md C7 & C8: spendable = `positive balance + allowed debt room` under `DebtPolicy`; if spendable `>= RoundedPayable` and wallet-only tender is in `[rawBill, RoundedPayable)`, perform PO-3 lift; if spendable `< RoundedPayable`, take short-remainder path (C8, exact drawn + exact unrounded short remainder).

**Locked consequence**: DebtPolicy room participates in the lift-vs-short decision; operator cash-vs-debt settlement of a short remainder remains S51-11.

---

## Open questions

**None** — Stage-2 Q1–Q8 locked A×8 (`ask-h2aypt`). Further product questions belong in a later slice / `follow-ups.md`.
