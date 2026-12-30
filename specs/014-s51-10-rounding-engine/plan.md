# Implementation Plan: S51-10 One rounding engine (pure GameClub.Billing domain)

**Branch**: `cursor/s51-10-rounding-engine` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/014-s51-10-rounding-engine/spec.md` (LOCK-1 C1–C13 + E1–E28 + Stage-2 clarify Q1–Q8 locked **A×8**).

**Plan + tasks stage.** Do **not** run `/speckit.implement` or edit `src/**` / `tests/**` until the coordinator writes `APPROVED: implement specs/014-s51-10-rounding-engine`.

**Base**: Stage-1 commit `7dd77c6b6e1be058398613ab860fdf96be864d2b` on `cursor/s51-10-rounding-engine` (ancestor `main` `f96dfd00b888805cd889f94934aed584ed0d9062`). File:line citations are for that main tree unless noted.

**Clarify answers**: بن, all TECHNICAL, **2026-12-19 12:25 Tehran**, `ask-h2aypt` — Q1..Q8 = **A**.

**Mutants**: **review** reviews this `plan.md` and locks concrete app-code mutants into `/workspace/briefs/s51-10/mutants.md` (or `specs/014-s51-10-rounding-engine/mutants.md`) **before** Stage 3 (`/speckit.implement`). Nothing new after that lock. Tasks.md reserves a mutant-kill phase for the locked set.

## Summary

Introduce a dedicated 6-field `PaymentRoundingPolicy`, a pure `PaymentRounding` whole-bill engine, and new `PaymentAllocator.Allocate` / `InvoiceCalculator.Collect` overloads that implement C1–C10 (counter / balance / mixed, PO-3 wallet-only lift, short-remainder exposure, rejected carries rounded payable) while leaving the legacy 4-arg `RoundingPolicy` PA-8 path **byte-behaviour-identical** for Server and existing Billing tests until S51-11. Extend `AllocationResult` with `ShortRemainderToman` and `LiftedTenderToman` (legacy always `0`). **Zero** Server / EF / wwwroot / kiosk / CI edits. Multi-target `netstandard2.0;net10.0`.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# (`LangVersion=latest`); library multi-targets `netstandard2.0;net10.0` |
| Project | `src/GameClub.Billing/GameClub.Billing.csproj` |
| Testing | xUnit via `scripts/agent/test.sh tests/GameClub.Billing.Tests/...`; Linux CI `-f net10.0` |
| Stack | No new NuGet dependencies |
| Migration / Server | **NONE** (C11) |
| Persian / HTTP | None in this slice (pure Billing) |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A | Dedicated `PaymentRoundingPolicy` + new overloads + pure `PaymentRounding`; legacy 4-arg untouched | § CLR contracts below; no mutation of legacy signatures' behaviour |
| Q2 A | Strict `< WalletMin` exact for Up/Down/Nearest (balance & mixed); never collapse to all-cash Down/Nearest | Mode rules in `PaymentRounding.Round`; Down/Nearest under-threshold tests |
| Q3 A | Unified whole-bill only; no Scope on policy; legacy Scope untouched | `PaymentRoundingPolicy` has no Scope; legacy `TimeChargesOnly` path unchanged |
| Q4 A | Unified result exposes `ShortRemainderToman` / `LiftedTenderToman` (0 when N/A); legacy shape unchanged | Trailing fields on `AllocationResult` with default `0`; legacy Allocate sets `0,0` |
| Q5 A | Leave `wl_scenario_03/04` + `ReReview2Tests:125–147` unchanged; new E1–E28 tests on unified path | Do not edit those test bodies; new test class(es) |
| Q6 A | PO-3 lift **wallet-only** only; PcBalance-only / Wallet+PcBalance no lift | Lift gate in unified Allocate |
| Q7 A | `Calculate(InvoiceRequest)` stays legacy; unified via PaymentRounding + Allocate/Collect | No Calculate overload for PaymentRoundingPolicy |
| Q8 A | Spendable = balance + DebtPolicy room; lift if spendable ≥ RoundedPayable and tender in band; else short-remainder | Use `WalletPocket.SpendRoom(debt)`; debt room can enable lift |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec LOCK-1 C1–C13 / E1–E28 unchanged | PASS — plan does not rewrite criteria |
| Clarify Q1–Q8 locked A×8 | PASS — applied above |
| DDD / TDD (C13) | PASS — pure Billing; red→green from E table |
| netstandard2.0;net10.0 (C12) | PASS — no net10-only APIs; see § Compatibility |
| Backward compat (C11) | PASS — zero Server edits; legacy PA-8 preserved |
| Scope guard | PASS — allow-list + hard forbids below |
| Invented Persian | PASS — none |
| Complexity | New policy + engine + overloads + AllocationResult trailing fields + Billing.Tests |

---

## Exact file allow-list — later implement

### Product (allowed)

| Path | Change |
| --- | --- |
| `src/GameClub.Billing/PaymentRounding.cs` | **New** — `PaymentRoundingMode`, `PaymentRoundingResult`, static `PaymentRounding` (C1–C6, C10, Q2/Q3) |
| `src/GameClub.Billing/Invoicing.cs` | Add `PaymentRoundingPolicy` record (Default / Off); add unified `InvoiceCalculator.Collect(..., PaymentRoundingPolicy, ...)` overload (Q1/Q7). **Do not** change legacy `RoundingPolicy` / `Calculate(InvoiceRequest)` behaviour |
| `src/GameClub.Billing/Payments.cs` | Add trailing `ShortRemainderToman` / `LiftedTenderToman` on `AllocationResult` (default `0`); add unified `PaymentAllocator.Allocate(..., PaymentRoundingPolicy, ...)` with whole-bill round, PO-3 lift, short remainder, C9 rejected payable (Q1/Q4/Q6/Q8). Legacy `Allocate(..., RoundingPolicy, ...)` keeps PA-8 counter-only semantics and returns `0,0` for the new fields |
| `src/GameClub.Billing/MoneyMath.cs` | **Only if** a shared helper is extracted for whole-bill step math already in `MoneyMath.Round`; prefer reusing `MoneyMath.Round` via a thin internal adapter from `PaymentRoundingPolicy` → temporary `RoundingPolicy(Enabled, Step, Direction, WholeInvoice)` **for arithmetic only**, or duplicate the rem/half-up formulas inside `PaymentRounding` to avoid accidental Scope coupling. Existing `MoneyMath.Round(long, RoundingPolicy)` signature/behaviour **untouched** |
| `src/GameClub.Billing/PilotSeed.cs` | **Expect no** — optional later helper `PilotSeed.PaymentRoundingDefault` only if tests need it; not required |

### Tests (allowed)

| Path | Change |
| --- | --- |
| `tests/GameClub.Billing.Tests/S51_10_PaymentRoundingTests.cs` | **New** — pure engine E-table + C2/C3/C10 boundaries (no Allocate) |
| `tests/GameClub.Billing.Tests/S51_10_UnifiedAllocationTests.cs` | **New** — unified Allocate/Collect E1–E28 allocation outcomes, lift, short remainder, C9 |
| `tests/GameClub.Billing.Tests/S51_10_LegacyCompatTests.cs` | **New** (optional thin) — assert legacy overload still yields PA-8 numbers for the 91_667 / 150_001 cases **without** editing `wl_scenario_*` / `ReReview2Tests` bodies (Q5) |
| Existing `WalletLoyaltyBillingAcceptanceTests`, `ReReview2Tests`, other Billing.Tests | **Do not weaken or rewrite** PA-8 asserts (Q5=A) |

### Spec kit (this dir)

| Path | Notes |
| --- | --- |
| `specs/014-s51-10-rounding-engine/**` | Spec / plan / tasks; mutants locked by review before implement |

### Hard forbids (zero edits)

- **Any** `src/GameClub.Server/**`
- **Any** `tests/GameClub.Server.Tests/**`
- **Any** EF Core migration / snapshot
- `src/GameClub.Server/wwwroot/operator/**`
- Kiosk / Guard / Shell / installer / CI workflows / `package*.json`
- Invented Persian copy
- Weakening or skipping existing tests (`Skip =` forbidden)
- Changing legacy `RoundingPolicy` 4-arg semantics / PA-8 counter-only rounding
- Adding `InvoiceCalculator.Calculate` overload for `PaymentRoundingPolicy` (Q7=A)
- PO-3 lift for PcBalance-only or Wallet+PcBalance (Q6=A)
- Settlement of short remainder as cash vs debt (S51-11)
- Over-tender / write-off (S51-12)

---

## CLR contracts (exact) — `netstandard2.0;net10.0`

All public API below lives in namespace `GameClub.Billing`. Use `IReadOnlyList<T>` (not `IReadOnlySet`). No `DateOnly`/`TimeOnly`. Prefer `long` toman integer math via `MoneyMath.CheckedAdd`.

### 1. `PaymentRoundingPolicy` — file `Invoicing.cs` (alongside legacy `RoundingPolicy`) or top of `PaymentRounding.cs`

Prefer **`Invoicing.cs`** next to `RoundingDirection` / legacy policy for discoverability; either file is fine if namespace stays `GameClub.Billing`.

```csharp
public sealed record PaymentRoundingPolicy(
    bool Enabled,
    long StepToman,
    RoundingDirection Direction,
    bool ApplyToWallet,
    long WalletMinBillToman,
    bool AllowWalletShortBalanceDebt)
{
    /// <summary>Matches BranchRoundingEntity defaults (S51-09 / C1).</summary>
    public static PaymentRoundingPolicy Default { get; } =
        new(true, 5_000, RoundingDirection.Up, true, 5_000, true);

    /// <summary>Enabled=false; other fields are ignored by Round (C2).</summary>
    public static PaymentRoundingPolicy Off { get; } =
        new(false, 5_000, RoundingDirection.Up, true, 5_000, true);
}
```

**Invariants (validated by `PaymentRounding.Round` / unified Allocate, C2):**

| Condition | Result |
| --- | --- |
| `rawBillToman < 0` | `BillingException(BillingErrors.InvalidMoney, ...)` |
| `policy.Enabled && policy.StepToman <= 0` | `BillingException(BillingErrors.InvalidPolicy, ...)` |
| `policy.WalletMinBillToman < 0` | `BillingException(BillingErrors.InvalidPolicy, ...)` |
| Unknown `RoundingDirection` | `BillingException(BillingErrors.InvalidPolicy, ...)` |
| Upward overflow | `BillingException(BillingErrors.InvalidMoney, ...)` via `MoneyMath.CheckedAdd` |
| `!policy.Enabled` | exact (`RoundedPayable == rawBill`, delta `0`) for every mode |
| `rawBillToman == 0` | exact `0` / delta `0` (never lift to Step) |

**No `RoundingScope` field** (Q3=A). `AllowWalletShortBalanceDebt` is carried for S51-11 callers; S51-10 spendable room comes from the `DebtPolicy` argument to Allocate (Q8=A), not from auto-wiring this flag into DebtPolicy.

### 2. `PaymentRounding` — file `PaymentRounding.cs`

```csharp
public enum PaymentRoundingMode
{
    CounterOnly = 0,
    BalanceOnly = 1,
    Mixed = 2,
}

public sealed record PaymentRoundingResult(
    long RoundedPayableToman,
    long RoundingDeltaToman,
    PaymentRoundingMode Mode);

public static class PaymentRounding
{
    /// <summary>
    /// Mode from positive (&gt; 0) tenders only (C10). AmountToman == 0 ignored.
    /// Counter = Cash | CardReader | CardToCard; Balance = Wallet | PcBalance.
    /// </summary>
    public static PaymentRoundingMode ClassifyMode(IReadOnlyList<Tender> tenders);

    /// <summary>
    /// Whole-bill rounded payable for the given mode (C3–C6, Q2). Idempotent on multiples.
    /// </summary>
    public static PaymentRoundingResult Round(
        long rawBillToman,
        PaymentRoundingPolicy policy,
        PaymentRoundingMode mode);
}
```

**Mode → round decision (locked):**

| Mode | Rule |
| --- | --- |
| `CounterOnly` | If `Enabled && rawBill > 0` → round by Step/Direction **regardless** of `ApplyToWallet` and WalletMin (C4, B5) |
| `BalanceOnly` | If `!ApplyToWallet` → exact; else if `rawBill < WalletMinBillToman` → exact; else → round (C5). Threshold never hard-coded 5_000 |
| `Mixed` | If `rawBill < WalletMinBillToman` → exact **for every Direction** (Q2); else → whole-bill round once regardless of `ApplyToWallet` (C6) |

**Arithmetic:** Up / Down / Nearest half-up must match `MoneyMath.Round` rem formula (`rem >= (step/2) + (step%2==0 ? 0 : 1)`). Round-once: re-`Round` on `RoundedPayable` → delta `0`.

**Optional helper** (same class, for tests / Allocate):

```csharp
public static PaymentRoundingResult RoundForTenders(
    long rawBillToman,
    PaymentRoundingPolicy policy,
    IReadOnlyList<Tender> tenders)
    => Round(rawBillToman, policy, ClassifyMode(tenders));
```

### 3. `AllocationResult` — extend trailing fields (Q4=A)

```csharp
public sealed record AllocationResult(
    bool IsValid,
    long ExactNetToman,
    long BalanceAppliedToman,
    long CounterExactToman,
    long RoundingToman,
    long PayableToman,
    IReadOnlyList<long> CounterRemainderByLine,
    IReadOnlyList<LineShare> Shares,
    IReadOnlyList<TenderResult> Tenders,
    IReadOnlyList<PaymentError> Errors,
    IReadOnlyList<MemberWallet> RemainingWallets,
    long ShortRemainderToman = 0,
    long LiftedTenderToman = 0);
```

| Field | Meaning |
| --- | --- |
| `ShortRemainderToman` | When short-balance path (C8): `RoundedPayable - drawn`; else `0`. Never re-rounded |
| `LiftedTenderToman` | When PO-3 lift applied (C7): effective wallet tender after lift (= `RoundedPayable`); else `0` |

Legacy `Allocate(..., RoundingPolicy, ...)` **always** returns `ShortRemainderToman = 0`, `LiftedTenderToman = 0`. Existing positional 11-arg constructions keep compiling via optional defaults.

### 4. Unified `PaymentAllocator.Allocate` overload

```csharp
public static AllocationResult Allocate(
    IReadOnlyList<PayableLine> lines,
    IReadOnlyList<Tender> tenders,
    PaymentRoundingPolicy rounding,
    IReadOnlyList<MemberWallet>? wallets = null,
    DebtPolicy? walletDebt = null,
    WalletPocket? pcBalance = null);
```

**Pipeline (conceptual — implement in Stage 3):**

1. Same null/line-net guards as legacy; `walletDebt ??= DebtPolicy.None`.
2. `rawBill = sum(line.NetToman)` (exact net before payment rounding).
3. `mode = PaymentRounding.ClassifyMode(tenders)`; `round = PaymentRounding.Round(rawBill, rounding, mode)`.
4. Apply PcBalance then Wallet draws against **exact line nets** (reuse existing pro-rata machinery), then counter tenders against **counter due = RoundedPayable − balanceApplied** (exact; never round remainder alone — O14).
5. **PO-3 (Q6/Q8, C7):** only when wallet-only (positive Wallet tender(s); no positive counter; no positive PcBalance) **and** `RoundedPayable > rawBill` **and** a single wallet tender `T` satisfies `rawBill <= T < RoundedPayable` **and** `wallet.SpendRoom(walletDebt) >= RoundedPayable` → lift effective wallet draw/tender to `RoundedPayable`; set `LiftedTenderToman = RoundedPayable`.
6. **Short remainder (Q8, C8):** wallet-only, `RoundedPayable > rawBill`, spendable `S = SpendRoom(walletDebt) < RoundedPayable` → draw `min(tender, S)` (exact), `ShortRemainderToman = RoundedPayable - drawn`, `IsValid = false` (insufficient), still `PayableToman = RoundedPayable`, `RoundingToman = RoundingDelta`.
7. **C9:** on any `IsValid == false`, still `PayableToman = RoundedPayable`, `RoundingToman = RoundingDelta` (never leave unrounded net when rounding applied).
8. Counter tender sum must equal counter due (`RoundedPayable − balanceApplied`) when valid; mismatch → error + C9 payable fields.

**Legacy overload** remains counter-only PA-8 (`MoneyMath.Round` on counter remainder / Scope) — **do not** call `PaymentRounding` from it.

### 5. Unified `InvoiceCalculator.Collect` overload

```csharp
public static (Invoice Invoice, AllocationResult Allocation) Collect(
    InvoiceRequest request,
    IReadOnlyList<Tender> tenders,
    PaymentRoundingPolicy rounding,
    IReadOnlyList<MemberWallet>? wallets = null,
    DebtPolicy? walletDebt = null,
    WalletPocket? pcBalance = null);
```

Behaviour mirror of legacy Collect, except allocation uses the unified overload:

1. `priced = Calculate(request with { Rounding = RoundingPolicy.Off })` (unchanged).
2. `nets = PayableNets(...)`.
3. `allocation = PaymentAllocator.Allocate(nets, tenders, rounding, wallets, walletDebt, pcBalance)`.
4. Rebuild invoice lines; attach rounding line from `allocation.RoundingToman`.
5. `PayableToman`: when valid → `allocation.PayableToman`; when invalid → still **`allocation.PayableToman`** (already RoundedPayable per C9) — do **not** fall back to unrounded net on the unified path.

**Do not** add `Calculate(InvoiceRequest, PaymentRoundingPolicy)` (Q7=A). Legacy `Collect(..., uses request.Rounding)` unchanged.

### 6. Compatibility notes (`netstandard2.0`)

- Optional record parameters (`= 0`) require `LangVersion` that already is `latest` on the project — OK.
- No `init`-only patterns that break ns2.0 consumers beyond what the library already uses.
- Prefer `List<T>` / arrays over collection expressions if any TFM warning appears; match existing Billing style (`[Fact]`, classic collection initializers already used).
- Build proof: `scripts/agent/build.sh src/GameClub.Billing/GameClub.Billing.csproj` (both TFMs) + `scripts/agent/test.sh tests/GameClub.Billing.Tests/GameClub.Billing.Tests.csproj` (and `all` once at end of Stage 3).

---

## DDD / TDD test plan

### New tests (unified path)

| Area | Coverage |
| --- | --- |
| `PaymentRounding.Round` / `ClassifyMode` | E1–E21, E26–E28 money outcomes **without** full Allocate where possible; C2 rejects; C3 idempotency; Step=1; WalletMin=0; exact multiple; Nearest even/odd midpoint; Q2 Down/Nearest under WalletMin exact |
| Unified Allocate/Collect | E1–E28 full outcomes; E22–E24 PO-3; E25 short remainder fields; C9 rejected payable; C10 zero-amount tenders; Q6 no lift for PcBalance-only / Wallet+PcBalance; Q8 lift when debt room covers |
| All-cash cap (O18) | E18 and Up cases; document Q2 for Down under threshold |
| Multi-target | Build both TFMs clean |

### Legacy regression (must stay green untouched)

| Test | Expectation (PA-8) |
| --- | --- |
| `wl_scenario_03` | 91_667 / Rounding 0 |
| `wl_scenario_04` | 150_001 / Rounding 151 |
| `ReReview2Tests.R2_4…` | 150_001 |
| Full `GameClub.Billing.Tests` | 100% green |
| Server tests | Untouched & green by C11 (no Server diff); not required to re-run Server DB suite on Linux if env missing — Billing suite is the Stage-3 gate; note in PR later |

### Suggested test file layout

- `S51_10_PaymentRoundingTests` — engine table + guards
- `S51_10_UnifiedAllocationTests` — Allocate/Collect + lift/short/C9
- Helpers: local `P_DEF`, tender factories; reuse `CafeFixture` / `T.At` patterns from existing Billing.Tests

---

## Implementation sequence (Stage 3 — after APPROVED)

1. **RED**: write failing unified tests for E1–E28 + boundaries (tasks Phase 1).
2. **GREEN**: `PaymentRoundingPolicy` + `PaymentRounding` + AllocationResult fields + unified Allocate/Collect.
3. **COMPAT**: confirm legacy tests green without edits; both TFMs build.
4. **MUTANTS**: apply review-locked mutants → kill → restore; working tree clean.

---

## Risks & deferred

| Risk / item | Owner |
| --- | --- |
| Server still PA-8 until S51-11 (91_667 HTTP) | S51-11 |
| Short remainder cash vs debt UX | S51-11 |
| Preview-token 409 / Calculate wiring | S51-11 (Q7) |
| Over-tender / write-off | S51-12 |
| Concrete mutant list | **review** locks from this plan before implement |

---

## Complexity tracking

| Item | Why needed |
| --- | --- |
| Separate `PaymentRoundingPolicy` | Q1=A — isolate from PA-8 |
| Trailing AllocationResult fields | Q4=A — S51-11 consumption without Server recomputation |
| Dual Allocate/Collect overloads | C11 — Server/Billing.Tests keep calling legacy |

No extra abstractions beyond the contracts above.
