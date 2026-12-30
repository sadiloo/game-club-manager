# Implementation Plan: S51-08 Member opening debt (server)

**Branch**: `cursor/s51-08-opening-debt` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/013-s51-08-opening-debt/spec.md` (LOCK-1 C1–C10 + E1–E15 + Stage-1 clarify Q1–Q3 locked A/A/A).

**Plan stage only.** Do **not** write `tasks.md` or run `/speckit.tasks` / `/speckit.implement` until the coordinator writes `APPROVED: implement specs/013-s51-08-opening-debt`.

**Base**: git tip after this plan commit on `cursor/s51-08-opening-debt` (ancestor `main` `4a944dfc1d137bb1a3319fce2b21f2e35bf42aa9`; Stage-1 commit `e4f8a7937f93d1a387c371e03d7e4feb0a79ab43`). File:line citations are for that main tree unless noted.

**Clarify answers source**: `/workspace/briefs/s51-08/clarify-answers.md` sha256 `9ce621c2fc3a9ea28203456fcc56307775be1c73631aab94dc96bb0df6220b15` (LOCKED 2026-12-19 09:52 Asia/Tehran).

**Mutants**: **review** locks concrete app-code mutants from this `plan.md` into `/workspace/briefs/s51-08/mutants.md` **before** Stage 3 implement. Nothing new after that lock.

## Summary

Close Defect A (`debtToman < 0` silent ignore), Defect B (non-zero `realToman` + `debtToman > 0` when `realToman` is negative), and missing `LifetimeHours < 0` reject by extracting opening money validation + ledger-delta resolution into a new pure static helper `OpeningBalanceMath` under `Operator/`. `RecordOpeningBalanceAsync` delegates to it **before** the member write lock (Q3=A); inside the lock only apply deltas, enforce `HasOpeningBalance` → `409 opening_exists`, and persist. Keep opening debt+gift allowed (Q1=A). Preserve top-up debt-first clearance, top-up gift-vs-debt rule, and the three 2026-11-16 exemptions. Prove Gap E reporting exclusion + post-debt top-up inclusion. **Zero** EF migrations, **zero** panel UI, **zero** kiosk/Shell/CI/`package*.json` edits.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / .NET 10 (`GameClub.Server`); Linux CI runs net10.0 |
| Storage | PostgreSQL via EF Core — **no schema change**; negative `RealToman` / `OpeningBalance` kind already supported |
| Testing | xUnit via `scripts/agent/test.sh`; pure helper tests **without** HTTP/DB; HTTP/DB integration in `GameClub.Server.Tests` |
| Stack | No new NuGet dependencies |
| Migration | **NONE** (C8) |
| Routes | Existing `POST /api/operator/members/customers/{customerId}/opening-balance` only (controller unchanged aside from staying thin) |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A (صادق `t1688s6699`) | Keep allowing opening `{ debt + gift }` together; gift never pays debt; Round1/2/3 a6 intact | Helper accepts debt+gift; no reject path for that combo; do not edit Round a6 assertions |
| Q2 A (بن) | Dedicated pure static helper under `Operator/`, sibling to `MemberWalletMapper` / `WalletGiftCapMath` | **New** `OpeningBalanceMath.cs`; service delegates; controller stays thin |
| Q3 A (بن) | Body C2/C3 validates **before** write lock → `400`; only otherwise-valid body hits `HasOpeningBalance` inside lock → `409` | Exact order in § Validation order |

## Locked error codes & Persian (C7 — zero invented copy)

| Case | `code` | Exact `message` (catalog) |
| --- | --- | --- |
| Strict JSON / MaxToman money reject (C3, E8) | `invalid_money` | `مبلغ را درست وارد کنید.` (`BillingExceptionUserMessages.cs:67`) |
| `debtToman < 0`, non-zero real+debt, `LifetimeHours < 0`, hours+level both, empty payload, other invalid opening shape (C2, E5/E6) | `invalid_opening` | `ماندهٔ افتتاحیه درست نیست. مبلغ، ساعت بازی و سطح را بررسی کنید.` (`:70`) |
| `giftToman < 0` | `invalid_gift` | `هدیه نمی‌تواند منفی باشد.` (`:59`) |
| Second opening | `opening_exists` | `ماندهٔ افتتاحیهٔ این عضو قبلاً ثبت شده است.` (`:104`) |
| Operator (not Manager/Owner) | `forbidden` | `شما اجازهٔ این کار را ندارید.` (`:36`) |
| Top-up gift while debt not fully cleared (unchanged) | `gift_not_allowed_with_debt` | catalog `:45` |

Throw-site English strings may remain for middleware overwrite; operator-visible `message` must match catalog Persian. **Expect no catalog edits** unless review discovers a missing code (none planned).

Response shape: existing `{ error, code, message }` via `ApiMiddleware`.

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec LOCK-1 C1–C10 / E1–E15 unchanged | PASS — plan does not rewrite criteria |
| Clarify Q1–Q3 locked A/A/A | PASS — applied above |
| DDD / TDD (C9) | PASS — `OpeningBalanceMath` pure; red→green from E table |
| No invented Persian (C7) | PASS — reuse catalog only |
| Scope guard (C8) | PASS — allow-list + hard forbids below |
| Zero EF migration | PASS |
| 2026-11-16 exemptions untouched | PASS — no debt check added to gift/confirm/correct |
| Complexity | One new static helper + surgical service edits + tests |

---

## Exact file allow-list — later implement

### Product / server (allowed)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/Operator/OpeningBalanceMath.cs` | **New** — pure static helper (Q2=A); see § Helper contract |
| `src/GameClub.Server/Operator/OperatorMemberServices.cs` | `RecordOpeningBalanceAsync` only: parse → call helper **pre-lock** → lock → `HasOpeningBalance` / apply / ledger / loyalty hours / audit. Do not change top-up / gift / confirm paths |
| `src/GameClub.Server/Operator/MemberWalletMapper.cs` | **Only if** a tiny pure helper must live next to `ApplyRealTopUp` for shared pocket apply — **prefer not**; default is all opening resolution in `OpeningBalanceMath` |
| `src/GameClub.Server/Operator/OperatorReportingService.cs` | **Only if** Gap E reveals a reporting leak; expect **no** change (filters already exclude `OpeningBalance`) |
| `src/GameClub.Server/Operator/WalletCommandSupport.cs` | **Only if** needed (expect **no**) |
| `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` | **Only if** clarify required a new code — Q1–Q3 do not; **expect no** |
| `src/GameClub.Server/Controllers/OperatorMemberControllers.cs` | **Expect no behavioural change** — already delegates (`:95–100`); touch only if signature plumbing requires it |

### Tests (allowed)

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/S51_08_OpeningBalanceMathTests.cs` | **New** — pure unit tests (no HTTP/DB) for helper + E-table money rows |
| `tests/GameClub.Server.Tests/S51_08_OpeningDebtHttpTests.cs` | **New** — DB-backed HTTP for opening C1/C2/C3 + E1–E8 + E15 + role |
| `tests/GameClub.Server.Tests/S51_08_OpeningDebtTopUpHttpTests.cs` | **New** — E9–E14 top-up clearance, gift block, manager gift exemption |
| `tests/GameClub.Server.Tests/S51_08_OpeningDebtReportingHttpTests.cs` | **New** — Gap E / C6 reporting exclusion + post-debt inclusion |
| `tests/GameClub.Server.Tests/S51_08_OpeningDebtExemptionTests.cs` | **New** (or fold into top-up file) — ConfirmPending + CorrectTopUp exemptions with opening debt |
| Existing `WalletLoyaltyFixRound*Tests`, `PackageRemoval*`, `S51_03_*` | **Do not weaken**; Round1/2/3 a6 **unchanged** (Q1=A). May add adjacent tests only if needed without editing a6 bodies |

### Spec kit (this dir)

| Path | Notes |
| --- | --- |
| `specs/013-s51-08-opening-debt/**` | Spec / plan / later tasks when approved |

### Hard forbids (zero edits)

- **Any** EF Core migration / `AppDbContextModelSnapshot.cs` / schema change
- `src/GameClub.Server/wwwroot/operator/**` (F10 / S51-07)
- Kiosk / Guard / Shell / installer / CI workflows / `package*.json`
- `OperatorMemberWalletGiftCorrection.cs` — **not expected**; touching needs written justification (exemptions must stay)
- Invented Persian copy
- Weakening or skipping existing tests (`Skip =` forbidden)

---

## Helper contract (Q2 = A) — exact

### Type & file

| Item | Locked value |
| --- | --- |
| Class | `public static class OpeningBalanceMath` |
| Namespace | `GameClub.Server.Operator` |
| File | `src/GameClub.Server/Operator/OpeningBalanceMath.cs` |
| Sibling of | `MemberWalletMapper` (`MemberWalletMapper.cs`), `WalletGiftCapMath` (`OperatorMemberWalletGiftCorrection.cs`) |

### Result shape

```csharp
public readonly record struct OpeningMoneyPlan(
    long RealDeltaToman,
    long GiftDeltaToman,
    bool WriteLedger);
```

Invariants on a successful plan:

- `GiftDeltaToman >= 0` (negative gift rejected earlier as `invalid_gift`).
- If `debtToman > 0` was supplied: `RealDeltaToman == -debtToman` and caller must not also have supplied non-zero `realToman` (rejected earlier).
- If only `realToman` was supplied (debt absent or not > 0): `RealDeltaToman == realToman` (may be negative, zero, or positive).
- If neither debt>0 nor real supplied: `RealDeltaToman == 0`.
- `GiftDeltaToman == giftToman ?? 0`.
- `WriteLedger == (RealDeltaToman != 0 || GiftDeltaToman != 0)` (U16 / E4: zero money → no ledger row).
- Q1=A: `RealDeltaToman < 0` **and** `GiftDeltaToman > 0` in the same plan is **allowed**.

### Method signatures (locked)

```csharp
/// <summary>
/// Pre-lock C2 shape checks (non-money + money presence). Throws ApiException 400.
/// Does not touch HasOpeningBalance / DB.
/// </summary>
public static void ValidateRequestShape(
    long? realToman,
    long? giftToman,
    long? debtToman,
    long? lifetimeHours,
    string? levelName);

/// <summary>
/// Pre-lock C2 money rules + Q1=A resolution of ledger deltas.
/// Assumes money fields already passed OperatorStrictMoneyJson (C3).
/// Throws ApiException 400 invalid_opening / invalid_gift.
/// </summary>
public static OpeningMoneyPlan ResolveMoneyPlan(
    long? realToman,
    long? giftToman,
    long? debtToman);
```

`ValidateRequestShape` MUST reject (all `400`, catalog codes):

| Condition | Code |
| --- | --- |
| `lifetimeHours is < 0` | `invalid_opening` |
| `lifetimeHours is not null && levelName is not null` | `invalid_opening` |
| No money fields (`real`/`gift`/`debt` all null) **and** no `lifetimeHours` **and** no `levelName` | `invalid_opening` |

`ResolveMoneyPlan` MUST reject:

| Condition | Code |
| --- | --- |
| `giftToman is < 0` | `invalid_gift` |
| `debtToman is < 0` | `invalid_opening` (Defect A) |
| `debtToman is > 0` **and** `realToman is not null` **and** `realToman != 0` | `invalid_opening` (Defect B — covers both `> 0` and `< 0` real) |

`ResolveMoneyPlan` MUST accept (Q1=A):

| Input | Plan |
| --- | --- |
| `debtToman > 0`, `giftToman > 0`, real omitted/null | `RealDelta = -debt`, `GiftDelta = gift`, `WriteLedger = true` |
| `debtToman > 0`, gift omitted/0 | `RealDelta = -debt`, `GiftDelta = 0`, `WriteLedger = true` |
| `realToman` any (incl. negative), debt omitted/null/0 | `RealDelta = real`, `GiftDelta = gift ?? 0`, `WriteLedger` per U16 |
| `debtToman == 0` and/or `realToman == 0`, gift 0/omitted | deltas 0, `WriteLedger = false` (E4) |

Strict JSON / MaxToman (C3) stay in `OperatorStrictMoneyJson.ParseOptionalMoney` — **not** reimplemented inside `OpeningBalanceMath`. Helper receives already-parsed `long?`.

### What stays out of the helper

- `EnsureManager()` / role → service (before parse or immediately after; still pre-lock).
- `HasOpeningBalance` / `409 opening_exists` → **inside** write lock only (Q3=A).
- EF writes, audit, loyalty hour ledger, spend-basis refresh → service after plan.
- Existing “no money fields but spendableBefore != 0” guard → remain inside lock (needs member row).

---

## Validation order (Q3 = A) — exact

`RecordOpeningBalanceAsync` must follow this order:

1. **`EnsureManager()`** → else `403 forbidden` (no DB write).
2. **`EnsureMemberAsync`** (member exists; does not set opening).
3. **Parse** `RealToman` / `GiftToman` / `DebtToman` via `OperatorStrictMoneyJson.ParseOptionalMoney` → C3/`invalid_money` **before lock**.
4. **`OpeningBalanceMath.ValidateRequestShape(...)`** → C2 shape rejects **before lock**.
5. **`OpeningBalanceMath.ResolveMoneyPlan(...)`** → C2 money rejects + plan **before lock**.
6. **Enter member write lock** (`WithMemberWriteLockAsync`).
7. **Inside lock:** if `member.HasOpeningBalance` → `409 opening_exists` (E15). Else apply plan deltas with `MoneyMath.CheckedAdd`, refresh spend basis, set `HasOpeningBalance = true`, write ledger **only if** `plan.WriteLedger`, loyalty hours / audit as today.

Consequence: an already-opened member posting `{ debtToman: -1 }` gets **`400 invalid_opening`**, not `409` (body fails at step 5).

---

## Approach (service / persistence)

### Apply plan inside lock (unchanged money semantics)

Given `OpeningMoneyPlan plan` and current `member`:

```text
member.RealToman = CheckedAdd(member.RealToman, plan.RealDeltaToman)
if gift was supplied (or GiftDelta != 0): member.GiftToman = CheckedAdd(..., plan.GiftDeltaToman)
RefreshSpendBasis / ApplyPocket
HasOpeningBalance = true
if plan.WriteLedger:
  WalletLedger Kind=OpeningBalance, RealDelta=plan.RealDeltaToman, GiftDelta=plan.GiftDeltaToman,
  Method=null, ShiftId=null, WorkingDay*=null, Label="مانده‌ی افتتاحیه" (existing; do not invent)
```

Lifetime hours / level name application stays as on main (after plan validation); `LifetimeHours < 0` already rejected in step 4.

### Paths that must NOT change

| Path | Rule |
| --- | --- |
| `TopUpCoreAsync` + `ValidateGiftNotBlockedByDebt` | Keep as-is (criteria Q2 / C5) |
| `ApplyRealTopUp` | Keep debt-first (C4) |
| `IssueGiftCoreAsync` | No debt check (E14 / criteria Q3) |
| `ConfirmPendingTopUpAsync` | No debt re-check |
| `CorrectTopUpAsync` | No debt block on `giftDelta > 0` |
| Reporting filters in `ShiftIncomeMath` / Cu8 | Expect already correct; only edit if Gap E finds a leak |

---

## DDD / TDD test plan (C9, C10)

**Order:** write failing tests first (red), then helper + service wiring (green). Never delete/skip/loosen.

### A. Pure unit tests — `S51_08_OpeningBalanceMathTests` (no HTTP/DB)

| Test focus | Maps to |
| --- | --- |
| Resolve positive real → plan E1 deltas | E1 / C1 |
| Resolve `debtToman > 0` → negative RealDelta | E2 |
| Resolve `realToman < 0` alone → same negative RealDelta | E3 |
| Resolve zero debt/real + gift 0 → `WriteLedger=false` | E4 / U16 |
| `debtToman < 0` → `invalid_opening` | E5 / Defect A |
| Non-zero real (pos or neg) + `debtToman > 0` → `invalid_opening` | E6 / Defect B |
| `debtToman = MaxToman` → RealDelta `-MaxToman` | E7 |
| `LifetimeHours < 0` / hours+level / empty shape → `invalid_opening` | C2 / criteria Q6 |
| `giftToman < 0` → `invalid_gift` | C2 |
| Q1=A: debt+gift → RealDelta negative, GiftDelta positive, WriteLedger true | C5 / Round a6 |
| Boundary: debt 0 + gift > 0 → WriteLedger true (gift-only opening) | C1 adjacent |

Also keep/extend pure coverage for existing `ValidateGiftNotBlockedByDebt` and `ApplyRealTopUp` if not already sufficient for E9–E13 math (may live in this file or a thin companion test class — still no HTTP).

C3 strict JSON boundaries (`"5000"`, `5000.5`, MaxToman+1) are **not** helper duties; cover via existing `OperatorStrictMoneyJson` / S51_03 tests + HTTP E8.

### B. HTTP / service integration — opening (DB)

`S51_08_OpeningDebtHttpTests`:

| Scenario | Maps to |
| --- | --- |
| Manager E1–E4, E7 success + ledger / `HasOpeningBalance` asserts | C1 |
| E5, E6, LifetimeHours&lt;0, empty, gift&lt;0, hours+level → 400 + flag false + 0 ledger | C2 |
| E8 invalid_money tokens | C3 |
| Operator → 403 `forbidden` | C1 / C7 |
| E15 second call → 409; **and** already-opened + `debtToman:-1` → **400** (Q3=A) | E15 / Q3 |
| Q1=A debt+gift opening HTTP matches Round a6 (optional mirror; do not edit Round) | Q1 |

### C. HTTP — top-up auto-repay + gift rule + manager gift

`S51_08_OpeningDebtTopUpHttpTests`:

| Scenario | Maps to |
| --- | --- |
| E9 partial Cash clearance + reporting fields later | C4 |
| E10 exact clearance | C4 |
| E11 over-clear CardReader | C4 |
| E12 gift while debt remains → 409, unchanged wallet | C5 |
| E13 full clear + gift → 200, gift pocket only | C5 / criteria Q2 |
| E14 manager `POST .../wallet/gift` with debt → 200, Real unchanged | C5 / criteria Q3 |

### D. HTTP — 2026-11-16 exemptions (must stay green)

`S51_08_OpeningDebtExemptionTests` (or section in C):

| Scenario | Maps to |
| --- | --- |
| C2C pending registered with gift while projected real ≥ 0; later member goes into more debt; **confirm** still adds gift | `ConfirmPendingTopUpAsync` exempt |
| Correction with `giftDelta > 0` on a member with `RealToman < 0` succeeds (or follows existing correction rules) without `gift_not_allowed_with_debt` | `CorrectTopUpAsync` exempt |
| Manager gift exemption already E14 | `IssueGiftCoreAsync` |

Do **not** add new debt checks to those paths.

### E. HTTP — reporting exclusion + post-debt inclusion (Gap E / C6)

`S51_08_OpeningDebtReportingHttpTests` — one coherent fixture:

1. Manager records opening debt (and/or positive opening / opening gift per E1–E2).
2. Assert **before** any top-up:
   - `GET /api/operator/shift/close/preview` (and/or close-record income) — opening does **not** increase Cash/Card/C2C expected received.
   - `GET /api/operator/shift/income/daily` — `walletTopUpToman` / `giftIssuedToman` / `received.*` unchanged by opening; opening gift **not** in gifts issued.
   - `GET /api/operator/shift/income/monthly` (+ working-day list) — **no** ghost Jalali working day from opening alone (`WorkingDay*` null on opening ledger).
   - `GET /api/operator/shift/wallet/cu8` — `realMoneyLiabilityToman` uses `Max(0, RealToman)` (opening debt contributes 0); opening gift excluded from `giftsIssuedToman`.
3. Operator/manager posts real top-up Cash/CardReader amount `A` that pays (part of) opening debt.
4. Assert same surfaces now count **+A** under the payment method / `walletTopUpToman` (E9–E11 reporting column).

Reuse existing test factory / shift open helpers from PackageRemoval or shift tests; do not invent new report routes.

### F. Regression suite (must remain green)

- All `WalletLoyaltyFixRound1/2/3/4Tests` — **especially a6 bodies untouched** (Q1=A).
- `PackageRemovalBriefAcceptanceTests` / `PackageRemovalPr37FixR1Tests` debt+gift top-up cases.
- `S51_03_StrictMoneyHttpTests` / service tests including `Opening_balance_negative_still_ok_http`.
- Zero `Skip =` anywhere in new or edited tests.

---

## Implementation sequence (for later Stage 3 — not this run)

1. Red: pure `OpeningBalanceMath` tests for Defect A/B, E4–E6, Q1=A debt+gift.
2. Green: add `OpeningBalanceMath.cs` implementing § Helper contract.
3. Red: HTTP tests for E5/E6/LifetimeHours/Q3 order.
4. Green: rewire `RecordOpeningBalanceAsync` to § Validation order.
5. Red→green: E1–E4/E7/E15 HTTP; top-up E9–E14; exemptions; Gap E reporting.
6. Full `scripts/agent/test.sh all` (net10.0) once at end.
7. Diff audit: zero migrations, zero `wwwroot/operator`, zero kiosk/CI/`package*.json`, no unjustified gift-correction edits.

---

## Complexity & risks

| Risk | Mitigation |
| --- | --- |
| Accidental reject of debt+gift opening | Q1=A locked; Round a6 must stay green unmodified |
| Moving `HasOpeningBalance` check before body validation | Forbidden by Q3=A; test already-opened + bad debt |
| Touching reporting “to be safe” | Prefer prove-only; edit `OperatorReportingService` only on proven leak |
| Scope creep into panel / migration | Hard forbids above |
| Mutants drift | Review locks mutants from this plan before implement |

---

## Out of scope (plan footer)

- `/speckit.tasks` and `/speckit.implement` (blocked until `APPROVED: implement`)
- Mutant list authoring (owned by **review** after this plan)
- Panel F10 UI (S51-07)
- EF migrations / schema
- Changing top-up gift rule or removing 2026-11-16 exemptions
- Invented Persian
