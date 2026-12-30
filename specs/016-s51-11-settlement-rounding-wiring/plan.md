# Implementation Plan: S51-11 Settlement wiring + preview == confirm (GameClub.Server)

**Branch**: `cursor/s51-11-settlement-rounding-wiring` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/016-s51-11-settlement-rounding-wiring/spec.md` (LOCKED C1–C13 + E1–E20 + Stage-2 clarify Q1–Q8 / PC-1 locked **A**).

**Plan + tasks stage.** Do **not** run `/speckit.implement` or edit `src/**` / `tests/**` until the coordinator writes `APPROVED: implement specs/016-s51-11-settlement-rounding-wiring` **and** review locks concrete mutants.

**Base**: Stage-1 commit `0b273769e7c5ef7b6822b9c825c6da9927130a69` on `cursor/s51-11-settlement-rounding-wiring` (ancestor `main` `460da4e07f6384f13f7de5272ba6e26f7a68dc8d`). File:line citations are for that main tree unless noted.

**Clarify answers**: بن, TECHNICAL + PERSIAN UI COPY, **2026-12-19 17:26 Asia/Tehran**, `ask-jj45mm` — Q1..Q8 = **A**, PC-1 = **A**.

**Mutants**: **review** reviews this `plan.md` and locks concrete app-code mutants into `/workspace/briefs/s51-11/mutants.md` (or `specs/016-s51-11-settlement-rounding-wiring/mutants.md`) **before** Stage 3 (`/speckit.implement`). Nothing new after that lock. Tasks.md reserves a mutant-kill phase for the locked set.

## Summary

Wire the merged S51-10 unified `PaymentRounding` / `InvoiceCalculator.Collect(..., PaymentRoundingPolicy, ...)` engine into `GameClub.Server` settlement paths so open/preview/confirm (console, PC member, buffet-only, close-settle) read **live** `RoundingSettingsService.GetLiveAsync()`, enforce optional `previewToken` with HTTP **409** `stale_preview` + recomputed Extras (zero DB mutation), support PO-3 silent wallet lift end-to-end, and settle short-wallet remainder as cash or debt (`settleShortRemainderAsDebt`). Controllers stay thin DTOs. **Zero** EF migrations, **zero** `wwwroot/operator/**`, **zero** `KioskPcPrepaidService.cs` (Q4=A), **zero** Billing edits unless a genuine blocker is reported.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / ASP.NET Core (.NET 10) Server |
| Projects | `src/GameClub.Server`, `tests/GameClub.Server.Tests` (Billing already on main) |
| Testing | xUnit via `scripts/agent/test.sh`; HTTP integration with isolated `gameclub_test_*` on `:55432` |
| Stack | Existing DI (`ServerApplication.cs`); PostgreSQL; no new NuGet |
| Migration | **NONE** (stateless previewToken) |
| Persian | Reuse existing catalog sentence for `stale_preview` (PC-1=A); map new key in `BillingExceptionUserMessages.cs` (Q6=A) |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A | Optional `previewToken`; 409 `stale_preview` + 4 Extras keys; omitted → live confirm | `ConfirmRequest` gains optional token; confirm services compare before debit |
| Q2 A | SHA-256 hex of live 6 settings + bill identity + frozenAtUtc + unroundedPayableToman | Helper on `RoundingSettingsService` (or sibling static); exact canonical string below |
| Q3 A | `bool settleShortRemainderAsDebt` default false; debt = wallet-only spendable + true | Extend ConfirmRequest + confirm/ValidatePayments paths |
| Q4 A | Zero `KioskPcPrepaidService.cs` | Hard forbid; M2 fixed in composer + BillCalculator |
| Q5 A | Update two Server tests; PackageRemoval* untouched | Intentional assert transitions only |
| Q6 A | Wire code `stale_preview`; map in BillingExceptionUserMessages; keep `stale_rounding_preview` | Catalog dual-key |
| Q7 A | Session top-level new fields; buffet nested under `bill` | Preview response shapes below |
| Q8 A | Empty-tender open/detail/close-settle = live CounterOnly | Composer/BillCalculator never use legacy `rates.Rounding` for payment amounts |
| PC-1 A | Reuse Persian from `:122` for `stale_preview` | Same string under new catalog key |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec C1–C13 / E1–E20 unchanged | PASS — plan does not rewrite criteria |
| Clarify Q1–Q8 / PC-1 locked A | PASS — applied above |
| DDD / TDD (C13) | PASS — Billing engine + Server services; controllers thin; red→green E-table |
| Scope guard | PASS — allow-list + hard forbids below |
| Zero EF / wwwroot / Kiosk prepaid | PASS — Q4/C11 |
| Invented Persian | PASS — PC-1 reuses existing sentence |
| Complexity | Live policy mapper + token helper + composer switch + ValidatePayments + CreateInvoice recording + ConfirmRequest DTO + catalog key + Server.Tests |

---

## Exact file allow-list — later implement

### Product (allowed)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/Services/RoundingSettingsService.cs` | Add `ToPaymentRoundingPolicy(RoundingSettingsDto)` + `ComputePreviewToken(...)` (SHA-256 hex, Q2). Keep `GetLiveAsync` as the O14.1 read. |
| `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` | Add `["stale_preview"]` = same Persian as `stale_rounding_preview` (`:122`); keep existing key (Q6/PC-1). |
| `src/GameClub.Server/Operator/MemberBillComposer.cs` | Accept `PaymentRoundingPolicy`; route **all** paths (with/without tenders, PC member) through S51-10 unified Collect / CounterOnly round; **never** legacy `Collect(..., rates.Rounding)` for payment amounts; fix M2 (`:115–128`). |
| `src/GameClub.Server/Operator/OperatorBillService.cs` | Inject `RoundingSettingsService` into `BillCalculator` / service; live policy on open/preview/confirm/close-settle; emit/validate `previewToken`; PO-3 + short-remainder in `ValidatePayments`; preview JSON fields (Q7); pass `settleShortRemainderAsDebt` into confirm. |
| `src/GameClub.Server/Operator/OperatorBuffetServices.cs` | Same live policy, token, PO-3, short-remainder; buffet preview fields on nested `bill` (Q7). |
| `src/GameClub.Server/Operator/CounterPaymentRecording.cs` | **New** (recommended extract) — build `PaymentLineEntity` rows from `AllocationResult.Tenders` effective/lifted amounts + Real/Gift (fixes `DomainServices.cs:386–409`). |
| `src/GameClub.Server/Operator/WalletShortRemainderSupport.cs` | **New** (optional extract) — debt-flag gate, `shortRemainderToman` exposure helpers, tender normalization for Q3 debt path. |
| `src/GameClub.Server/Services/DomainServices.cs` | `SessionCloser.CreateInvoiceAsync` uses CounterPaymentRecording (lifted amounts); no other money formula. |
| `src/GameClub.Server/Controllers/OperatorControllers.cs` | Extend `ConfirmRequest`; pass `PreviewToken` + `SettleShortRemainderAsDebt` into services — **zero** business logic. |

### Tests (allowed)

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/S51_11_SettlementRoundingWiringTests.cs` | **New** — HTTP/unit coverage for E1–E20 / C1–C13 |
| `tests/GameClub.Server.Tests/S51_11_PreviewTokenTests.cs` | **New** (optional split) — token determinism, E17/E20 409 |
| `tests/GameClub.Server.Tests/WalletLoyaltyFixRound1Tests.cs` | Q5: assert collectible **95_000** for wallet 91,667 |
| `tests/GameClub.Server.Tests/S51_09_RoundingSettingsPaymentRegressionTests.cs` | Q5: assert `Enabled=false` → exact (flags live) |
| `tests/GameClub.Billing.Tests/**` | Only if a genuine Billing bug blocks wiring — prefer STOP/report over silent Billing edits |

### Spec kit (this dir)

| Path | Notes |
| --- | --- |
| `specs/016-s51-11-settlement-rounding-wiring/**` | Spec / plan / tasks; mutants locked by review before implement |

### Hard forbids (zero edits)

- `src/GameClub.Server/Kiosk/KioskPcPrepaidService.cs` (Q4=A)
- `src/GameClub.Server/wwwroot/operator/**`
- EF Core `Migrations/**`, `Entities.cs` schema / ModelSnapshot
- `src/GameClub.Billing/**` (unless genuine blocker → STOP)
- Over-tender / write-off policy (S51-12)
- `GameClub.Kiosk*` client / Guard / Shell / Installer / `.github/**`
- `PackageRemoval*` tests
- Invented Persian copy
- Weakening or skipping tests (`Skip =` forbidden)
- Business logic in controllers

---

## CLR / HTTP contracts (exact)

### 1. `PaymentRoundingPolicy` mapper — `RoundingSettingsService`

```csharp
// Direction: parse dto.Direction ("Up"|"Down") → RoundingDirection
// (S51-09 API stores only Up/Down today; RequireDirection rejects Nearest.)
public static PaymentRoundingPolicy ToPaymentRoundingPolicy(RoundingSettingsDto dto)
    => new(
        dto.Enabled,
        dto.StepToman,
        ParseDirection(dto.Direction), // Up | Down only; unknown → invalid_rounding if ever reached
        dto.ApplyToWallet,
        dto.WalletMinBillToman,
        dto.AllowWalletShortBalanceDebt);
```

### 2. Canonical `previewToken` — SHA-256 hex (Q2=A)

**Input encoding** (UTF-8, LF `\n`, no trailing spaces; bools `true`/`false` lowercase; longs invariant decimal):

```text
v1
enabled={Enabled}
stepToman={StepToman}
direction={Direction as stored, e.g. Up}
applyToWallet={ApplyToWallet}
walletMinBillToman={WalletMinBillToman}
allowWalletShortBalanceDebt={AllowWalletShortBalanceDebt}
billKind={session|buffet}
billId={Guid:D lowercase}
frozenAtUtc={frozenAtUtc:O round-trip, DateTimeKind.Utc}
unroundedPayableToman={unroundedPayableToman}
```

**Output**: lowercase hex of SHA-256 over the UTF-8 bytes of the above string (including the final newline after the last field, matching the trailing `\n` on each line including the last).

**API**:

```csharp
public static string ComputePreviewToken(
    RoundingSettingsDto live,
    string billKind, // "session" | "buffet"
    Guid billId,     // PendingBill.Id (or sessionId/openSaleId if bill id unavailable — prefer PendingBill.Id)
    DateTime frozenAtUtc,
    long unroundedPayableToman);
```

Prefer **`PendingBillEntity.Id`** as `billId` for both session and buffet (stable across preview/confirm). If a call site lacks the pending row, use the same identity both preview and confirm already share.

### 3. `ConfirmRequest` — `OperatorControllers.cs`

```csharp
public sealed record ConfirmRequest(
    IReadOnlyList<OperatorBillService.PaymentWire> Payments,
    string? PreviewToken = null,
    bool SettleShortRemainderAsDebt = false);
```

JSON camelCase: `payments`, `previewToken`, `settleShortRemainderAsDebt`. Omitted / null token and omitted / false debt flag preserve `{ payments }` callers (C11).

Controller methods pass through only:

- `PreviewBill` / `PreviewBuffetOnlyBill` — unchanged body shape (`Payments`).
- `ConfirmBill` / `ConfirmBuffetOnly` — `body.Payments`, `body.PreviewToken`, `body.SettleShortRemainderAsDebt`.

### 4. Stale preview → `ApiException` (Q1/Q6/PC-1)

```csharp
throw new ApiException(
    StatusCodes.Status409Conflict,
    "stale_preview",
    BillingExceptionUserMessages.Resolve("stale_preview")) // or message that middleware remaps
{
    Extras = new Dictionary<string, object>
    {
        ["unroundedPayableToman"] = recomputed.UnroundedPayableToman,
        ["roundingToman"] = recomputed.RoundingToman,
        ["collectibleToman"] = recomputed.CollectibleToman,
        ["previewToken"] = freshToken,
    },
};
```

- Throw **before** wallet debit / invoice insert / pending-bill mutation that would persist settlement.
- Catalog: add `stale_preview` with Persian «تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.»; keep `stale_rounding_preview` entry.

### 5. Session preview success JSON (Q7=A) — additive fields

Existing top-level keys unchanged; **add**:

| Key | Type | When |
| --- | --- | --- |
| `previewToken` | string | always on successful preview |
| `shortRemainderToman` | long | from `AllocationResult.ShortRemainderToman` (0 when N/A) |
| `allowWalletShortBalanceDebt` | bool | from live settings |

### 6. Buffet-only preview success JSON (Q7=A)

Existing nested `bill` object; **add the same three keys on `bill`** (beside `unroundedPayableToman` / `roundingToman` / `collectibleToman`). Do not remove top-level `openSaleId` / `lines` / `linkedCustomer`.

### 7. `MemberBillComposer` signature change

```csharp
public static MemberBillResult Compute(
    SessionCharge charge,
    BranchRatesSnapshot rates,
    IReadOnlyList<OpenSaleLineEntity> saleLines,
    long surchargeToman,
    DateTime billedToUtc,
    Guid? customerId,
    CustomerMemberEntity? member,
    BranchMemberSettingsEntity settings,
    StationKind stationKind,
    PaymentRoundingPolicy paymentRounding,          // NEW — live policy
    IReadOnlyList<Tender>? previewTenders = null,
    bool applyMemberPricing = true);

public static MemberBillResult ComputeBuffetOnly(
    IReadOnlyList<OpenSaleLineEntity> saleLines,
    BranchRatesSnapshot rates,
    Guid? customerId,
    CustomerMemberEntity? member,
    BranchMemberSettingsEntity settings,
    PaymentRoundingPolicy paymentRounding,          // NEW
    IReadOnlyList<Tender>? previewTenders = null);
```

**Behaviour**:

- Build `InvoiceRequest` with `Rounding = RoundingPolicy.Off` for pricing (or keep request.Rounding Off) so invoice net is unrounded before payment engine.
- **With tenders + member**: `InvoiceCalculator.Collect(request, tenders, paymentRounding, wallets, debt)`.
- **Empty tenders / open / detail (Q8)**: apply `PaymentRounding.Round(net, paymentRounding, PaymentRoundingMode.CounterOnly)` (or Collect with empty tenders → CounterOnly per S51-10 N1) so collectible reflects live Enabled/Step/Direction.
- **PC member no-tender path (M2)**: do **not** return raw `pcChargeInvoice` as collectible; round via CounterOnly (or Collect) so preview collectible matches confirm (e.g. 17,000 → 20,000 under P_DEF).
- Stop calling legacy `InvoiceCalculator.Collect(..., rates.Rounding)` and stop using `rates.Rounding` for **payment** collectible.

### 8. `BillCalculator` DI

```csharp
public sealed class BillCalculator(
    SessionBilling billing,
    RateConfigService rates,
    OperatorMemberContext memberContext,
    RoundingSettingsService roundingSettings) // NEW
```

Every `Compute*` / `ComputeWithTenders*` / `ComputeBuffetOnly*` / open path:

1. `var live = await roundingSettings.GetLiveAsync(ct);`
2. `var policy = RoundingSettingsService.ToPaymentRoundingPolicy(live);`
3. Pass `policy` into composer.

### 9. Confirm flow (session & buffet) — order inside existing locks (C12)

Inside `WithSessionBillLockAsync` / `WithOpenSaleLockAsync` + `LockMemberWalletRowIfNeededAsync`:

1. Load pending bill + sale lines; build tenders from payments.
2. `GetLiveAsync` → policy; recompute amounts via composer (unified).
3. Compute current `previewToken` from live settings + bill identity + frozenAtUtc + **recomputed** unrounded.
4. If `previewToken` supplied and ≠ current → **409** with recomputed Extras (step 2 amounts + fresh token); **return without SaveChanges settlement**.
5. Apply short-remainder debt flag (Q3): if `settleShortRemainderAsDebt` and live `AllowWalletShortBalanceDebt`, ensure DebtPolicy room is used for unified Allocate (WalletShortRemainderSupport); if flag true but AllowDebt=false → **400**, zero DB mutation (E16).
6. `ValidatePayments` (PO-3 aware; short-remainder cash Wallet+Cash accepted; rejected allocations still expose rounded payable via error Extras or message path — C10).
7. `FinalizeFromPendingAsync` / `FinalizeBuffetOnlyAsync` → CreateInvoice via CounterPaymentRecording + `ApplyWalletPaymentsAsync(allocation)`.

### 10. PO-3 lift & `PaymentLineEntity` / wallet draw (C7)

**Problem today**: `CreateInvoiceAsync` sets `AmountToman = pay.AmountToman` and matches wallet draw with `t.AmountToman == pay.AmountToman` (`DomainServices.cs:394–407`) — breaks lift (49,500 tender → should record 50,000 + Real/Gift from allocation).

**Fix** (`CounterPaymentRecording`):

- Prefer iterating `allocation.Tenders` (effective/lifted amounts) as source of truth for invoice payment lines when allocation is valid.
- For wallet: `AmountToman = tenderResult.AmountToman` (lifted), `WalletRealDrawnToman` / `WalletGiftDrawnToman` from tender result.
- Counter lines from allocation tenders / payment wires as appropriate.
- `ValidatePayments`: when `allocation.LiftedTenderToman > 0` (or wallet-only lift case), do **not** require `payments.Sum == allocPayable`; require submitted wallet tender in `[rawBill, RoundedPayable)` band and `alloc.IsValid` with `PayableToman == collectible`. Reject tender strictly `< rawBill` (E13).

### 11. Short-remainder cash vs debt (C8, Q3)

| Mode | Confirm body | Engine / Server |
| --- | --- | --- |
| Cash | `{ payments: [Wallet spendable, Cash remainder] }` (`settleShortRemainderAsDebt` omitted/false) | Mixed/Counter tenders; cash remainder **unrounded** (E14) |
| Debt allowed | `{ payments: [Wallet spendable], settleShortRemainderAsDebt: true }` | Live AllowDebt=true + DebtPolicy room ≥ remainder; unified Allocate draws into debt; invoice collectible = RoundedPayable; balance → −remainder (E15) |
| Debt forbidden | same as debt + AllowDebt=false | **400**, zero DB writes (E16) |

Preview exposes `shortRemainderToman` + `allowWalletShortBalanceDebt` even when allocation invalid/short (E14 preview on W50k short case).

### 12. Intentional Server test updates (Q5)

| Test | New oracle |
| --- | --- |
| `WalletLoyaltyFixRound1Tests.round1_b1_bill_preview_matches_planned_wallet_payable` | `collectibleToman == 95_000` |
| `S51_09_RoundingSettingsPaymentRegressionTests.defaults_and_non_default_flags_leave_bill_amounts_unchanged` | After PUT `enabled:false`, collectible equals unrounded (exact); rewrite asserts to prove flags are **live**, not inert |

`PackageRemoval*` — **do not touch**.

---

## Project structure (touched)

```text
specs/016-s51-11-settlement-rounding-wiring/
├── spec.md
├── clarify-questions.md
├── plan.md                 # this file
├── tasks.md
└── mutants.md              # locked by review before implement

src/GameClub.Server/
├── Services/RoundingSettingsService.cs
├── Services/BillingExceptionUserMessages.cs
├── Services/DomainServices.cs          # SessionCloser invoice lines
├── Operator/MemberBillComposer.cs
├── Operator/OperatorBillService.cs     # BillCalculator + confirm/preview/validate
├── Operator/OperatorBuffetServices.cs
├── Operator/CounterPaymentRecording.cs # new
├── Operator/WalletShortRemainderSupport.cs # new optional
└── Controllers/OperatorControllers.cs  # ConfirmRequest only

tests/GameClub.Server.Tests/
├── S51_11_SettlementRoundingWiringTests.cs  # new
├── WalletLoyaltyFixRound1Tests.cs           # Q5
└── S51_09_RoundingSettingsPaymentRegressionTests.cs  # Q5
```

**Structure decision**: Server-only wiring; Billing engine already on main; no new projects.

---

## Verification & mutant-readiness (criteria §5 → file/method)

Concrete mutants (M-01..M-NN) are **locked by review after this plan**. Intents map to these insertion points so review can name exact mutants:

| # | Mutant intent (criteria §5) | Primary target | Killer test focus |
| --- | --- | --- | --- |
| 1 | Live settings vs session-start snapshot | `BillCalculator.ComputeMemberAsync` / `ComputeBuffetOnlyAsync` — must call `RoundingSettingsService.GetLiveAsync`, not `snapshot.Rounding` for payment | E18 mid-session PUT Step; open collectible changes after PUT |
| 2 | Stale previewToken 409 | `OperatorBillService.ConfirmBillAsync` / `OperatorBuffetSaleService.ConfirmBuffetOnlyAsync` — compare token before Finalize; status 409; Extras keys; no SaveChanges settlement | E17, E20 stale branch |
| 3 | Unified engine / M2 PC path | `MemberBillComposer.Compute` branches `:115–128` — must not return unrounded `pcChargeInvoice` as collectible; no legacy `rates.Rounding` Collect | E19; composer unit with PC charge |
| 4 | PO-3 lift ValidatePayments + CreateInvoice | `ValidatePayments` sum check `:358`; `CounterPaymentRecording` / `CreateInvoiceAsync` `:386–409` | E12 PaymentLine=50k + Real/Gift; E13 reject |
| 5 | Short remainder cash/debt gate | `WalletShortRemainderSupport` + confirm debt flag + `AllowWalletShortBalanceDebt` | E14–E16; remainder never re-rounded |
| 6 | Rejected allocation payable (C10) | Preview/confirm error path still reports RoundedPayable | E13 body / preview fields |
| 7 | Buffet-only parity | `OperatorBuffetServices.PreviewBuffetOnlyBillAsync` / `ConfirmBuffetOnlyAsync` | E20 |

Additional readiness checks:

- Token helper: changing any of 6 settings or unrounded flips token; same inputs → identical hex.
- Omitted token confirm succeeds (C11).
- Controllers contain no rounding math (DDD).
- Diff allow-list only; LF + trailing newline on new files.

---

## TDD order (Stage 3 preview — see tasks.md)

1. **RED**: Server.Tests for E1–E20 / C1–C13 (and Q5 oracle flips as failing asserts).
2. **GREEN**: RoundingSettings helpers + catalog key → composer/BillCalculator → ValidatePayments / short-remainder → CounterPaymentRecording → ConfirmRequest plumbing → buffet parity.
3. **VERIFY**: `scripts/agent/build.sh` Server; `scripts/agent/test.sh` targeted then `all`; PackageRemoval untouched.
4. **MUTANTS**: kill locked set from review.

---

## Complexity tracking

| Item | Why needed | Simpler alternative rejected |
| --- | --- | --- |
| Optional extracts `CounterPaymentRecording` / `WalletShortRemainderSupport` | Isolates lift/debt from 1.5k-line services; testable | Inline in DomainServices/OperatorBillService — acceptable if extract skipped, but plan prefers extract for PO-3 Real/Gift clarity |
| Stateless SHA-256 token | Zero EF (C4) | DB Version column — forbidden |

---

## Stage 2 stop

Plan complete. Tasks in [tasks.md](./tasks.md). **No implement / no push / no PR** until `APPROVED: implement` + locked mutants.
