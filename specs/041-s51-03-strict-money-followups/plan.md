# Implementation Plan: S51-03 strict-money follow-ups (Issue #91)

**Branch**: `cursor/s51-03-strict-money-followups` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/041-s51-03-strict-money-followups/spec.md` (**AC-1..AC-11**, F-1..F-4 + item 5, mutants MI-A*/T-F*; **0 open clarify questions**; **OC-1..OC-6** locked). Criteria sha256 `6c0e5a9e57aadde8fd8e2a4d16ecc4a56907724459987a2cb9e15135bdeb4af7`. Frozen mutants sha256 `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`.

**Stage 1**: Spec Kit only (specify → clarify → plan → tasks → analyze). **STOP before implement. NO PR.** Single push of `specs/041-*/**` only.

**Base**: `main` `9cd993d3e2515c8832be54551d75d626cd97431a`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). **OC-1..OC-6** locked verbatim. No `clarify-questions.md`.

## Summary

Close Issue #91 follow-ups from PR #90 / S51-03:

| Item | Nature | Stage 3 action |
| --- | --- | --- |
| **F-1** | **Product** — birthday `windowKind` null/omitted → `problem+json` | Make `WindowKind` `string?` (+ service param `string?` if needed); assert `invalid_policy` (**OC-4**) |
| **F-2** | **Product** — move PC parse helpers; delete redundant `ValidatePcRate` | Add helpers to `OperatorStrictMoneyJson` (**OC-2**); delete method + `:81–82` (**OC-1**); controller delegates |
| **F-3** | Tests only | AC-6/AC-7/AC-8 string-token coverage per **OC-5** groups |
| **F-4** | **Product** — `ParsePaymentWires(null)` throws | Return empty list (**OC-3**) |
| **Item 5** | Spec hygiene | Restore frozen `mutants.md`; move kill report (**OC-6**) |

Gate: **FULL / `speed-1`** — zero surviving app mutants on changed behaviour + QA mutant kills + exact-SHA CI 5/5.

## Technical context

| Item | Value |
| --- | --- |
| Birthday DTO | `OperatorMemberControllers.cs:145` — change `WindowKind` to `string?` only |
| Birthday service | `OperatorMemberServices.cs:681–699` — `windowKind` `:683` → `string?` if needed |
| Kind validator | `OperatorStrictMoneyJson.RequireBirthdayWindowKind` `:111–119` (unchanged) |
| PC rates controller | `OperatorPcRatesController.cs` — remove helpers `:94–127` + calls `:81–82`; call domain helpers |
| Domain helper home | `OperatorStrictMoneyJson.cs` — add `ParseRequiredPcRate` / `ParseOptionalPcRate` |
| Payment wires | `OperatorBillService.ParsePaymentWires` `:551–556` — null → empty list |
| Tests | Existing `S51_03_*.cs` (4 files) + optional new `S51_03_*.cs` |
| Mutants hygiene | `specs/009-s51-03-strict-money-input/mutants.md` + new `mutant-kill-report.md` |
| Local verify (Linux) | `dotnet build -warnaserror`; pure domain tests (no Postgres). Never touch `:55432`, `gameclub_test`, `gameclub_test_ci`, `gameclub_mig_test_*` |
| DB-backed / mutants | Via `agent/scratch/*` CI (RED-first proof) |
| Gate | FULL / `speed-1` — mutants + exact-SHA 5/5 CI |
| Constraints | Zero UI copy/design; 0 Lane 2; 0 wwwroot; 0 Skip; fence strict |
| Scale | Tiny product hunks + additive tests + two spec files under `009` |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **OC-1** | Delete `ValidatePcRate` + `:81–82`; keep `invalid_rate` for `<= 0` | Helpers retain positivity check; no separate Validate |
| **OC-2** | Helpers live in `OperatorStrictMoneyJson` | No new service; controller delegates |
| **OC-3** | `ParsePaymentWires(null)` → empty list | AC-9 asserts empty; not `invalid_money` |
| **OC-4** | Omitted `windowKind` → `invalid_policy`; `anchor: null` OOS | AC-2; do not change `Anchor` type |
| **OC-5** | One string-token reject per criteria route/field group | AC-8 matrix below |
| **OC-6** | Restore frozen `mutants.md`; kill report → sibling file | sha256 must match `f6762e69…` |
| Business / PO | **0 open** | Implement AC text as locked |
| UI copy | Zero changes | Never edit `wwwroot/**` / message catalog |
| Lane 2 | Overlap 0 | Never touch test-DB/CI allow-forbidden list |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1: only `specs/041-*/**` | PASS |
| File fence Stage 3: criteria §2 allow-list; 0 Lane 2 / wwwroot | PASS |
| TDD RED→GREEN planned (AC-1 on base; helpers; null wires) | PASS |
| DDD: parse/validate in domain/service helpers | PASS |
| FULL gate mutants MI-A* + T-F* planned | PASS |
| No fake-green / no Skip / no weaken existing asserts | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/041-s51-03-strict-money-followups/
├── spec.md       # Feature spec + clarify (0 open Qs; OC-1..OC-6)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Controllers/OperatorMemberControllers.cs
  # EDIT ONLY: BirthdaySettingsBody.WindowKind :145 → string?

src/GameClub.Server/Operator/OperatorMemberServices.cs
  # EDIT ONLY: UpdateBirthdaySettingsAsync windowKind param :683 → string? (if needed)

src/GameClub.Server/Controllers/OperatorPcRatesController.cs
  # F-2: replace local Parse* with OperatorStrictMoneyJson.*; delete ValidatePcRate + :81-82

src/GameClub.Server/Operator/OperatorStrictMoneyJson.cs
  # ADD: ParseRequiredPcRate / ParseOptionalPcRate (same semantics); leave existing methods unchanged

src/GameClub.Server/Operator/OperatorBillService.cs
  # EDIT ONLY: ParsePaymentWires :551-556 — null → empty list

tests/GameClub.Server.Tests/S51_03_*.cs   # ADD / extend only (existing 4 + optional new)

specs/009-s51-03-strict-money-input/mutants.md              # OC-6 restore frozen table
specs/009-s51-03-strict-money-input/mutant-kill-report.md   # OC-6 move current kill report

# READ-ONLY / FORBIDDEN:
wwwroot/**, BillingExceptionUserMessages.cs, ServerApplication.cs,
OperatorBuffetServices.cs, OperatorControllers.cs, Lane 2 *TestDatabase*,
.github/**, scripts/** CI helpers, RoundingSettings / S51_09_*, Skip, weakened asserts
```

**Stage 1 commit fence**: **ONLY** `specs/041-s51-03-strict-money-followups/**`.

**Structure decision (minimal)**: Surgical DTO/helper/null-guard hunks; append AC blocks to existing `S51_03_*` tests (or one new file for helper/null unit tests that need no `[Collection("server")]`); reuse `AssertInvalidMoneyAsync` / domain `El` helpers.

---

## Detailed design

### 1. F-1 — Birthday `windowKind` (**OC-4**, AC-1..AC-3)

**Today**: `string WindowKind` under nullable enable → binder rejects JSON `null`/omitted with default `problem+json`. `RequireBirthdayWindowKind(string?)` already throws `invalid_policy` for null.

**Target**:

```csharp
public sealed record BirthdaySettingsBody(
    JsonElement Percent,
    string? WindowKind,   // was string
    JsonElement WindowDays,
    string Anchor);       // unchanged — anchor:null OOS
```

Service signature: `string? windowKind` if needed to compile cleanly under `-warnaserror`.

**Tests (RED first on base for AC-1)**:
- PUT with `windowKind: null` → 400, content-type not problem+json, `code`/`error`=`invalid_policy`, message = `OperatorStrictMoneyJson.InvalidPolicyMessage`; GET/DB birthday columns unchanged.
- PUT with `windowKind` omitted → same shape (**OC-4**).
- Preserve existing bad-kind / success / 403 cases (**AC-3**).

Do **not** edit `ServerApplication.cs` or `Anchor`.

### 2. F-2 — PC-rate helpers (**OC-1**, **OC-2**, AC-4/AC-5)

**Move** into `OperatorStrictMoneyJson` (behavioural clone of controller helpers):

```csharp
public static long ParseRequiredPcRate(JsonElement value)
{
    var toman = ParseMoney(value);
    if (toman <= 0)
        throw new ApiException(400, "invalid_rate", "عدد معتبر وارد کنید.");
    return toman;
}

public static long? ParseOptionalPcRate(JsonElement value)
{
    if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        return null;
    var toman = ParseMoney(value);
    if (toman <= 0)
        throw new ApiException(400, "invalid_rate", "عدد معتبر وارد کنید.");
    return toman;
}
```

**Controller**: call `OperatorStrictMoneyJson.ParseRequiredPcRate` / `ParseOptionalPcRate`; delete private helpers; delete `ValidatePcRate` and calls at `:81–82` (**OC-1**). Keep offline pair rule, Upsert, audit, RequireManager unchanged.

**AC-5 direct tests** (prefer no-collection domain tests): required null/Undefined/`"80000"`/`10.5`/`0`/`-1`; optional null → null; optional `"0"` → `invalid_money`; optional `0` → `invalid_rate`; valid integers returned.

**AC-4**: existing PC HTTP string/`invalid_rate`/offline pair/403 paths must stay green unchanged in meaning.

### 3. F-4 — `ParsePaymentWires(null)` (**OC-3**, AC-9)

```csharp
public static IReadOnlyList<PaymentInput> ParsePaymentWires(IReadOnlyList<PaymentWire>? wires)
{
    if (wires is null)
        return Array.Empty<PaymentInput>(); // or equivalent empty list
    return wires.Select(...).ToList();
}
```

Test: `ParsePaymentWires(null)` equals empty; does not throw; existing string-amount test still green; valid wire maps fields.

Do **not** edit `OperatorBuffetServices.cs` / `OperatorControllers.cs`. HTTP `payments: null` stays binder behaviour.

### 4. F-3 — Test hardening (**OC-5**, AC-6..AC-8)

| AC | Coverage |
| --- | --- |
| **AC-6** | Top-up `giftToman` = `"5000"`, `5000.5`, explicit `null` → 400 `invalid_money` shape; wallet/ledger unchanged; omitted still 0 |
| **AC-7** | Birthday `percent` = `"50"`, `10.5`, `null` → `invalid_cap` + verbatim msg; `windowDays` = `"1"`, `1.5`, `null` → `invalid_window_days` + verbatim msg; settings unchanged (HTTP and/or service) |
| **AC-8** | One JSON string money token → 400 `invalid_money` `{code,error,message}` not problem+json + stored unchanged, for each OC-5 group: |

**OC-5 route/field groups** (one string-token rejection each):

1. Top-up `giftToman` (satisfied by AC-6 string case; do not double-count if AC-6 already asserts string)
2. `POST …/wallet/gift` `giftToman`
3. Correction `newGiftToman`
4. Opening-balance `realToman` and/or `giftToman` (group)
5. Debt-floor `floorToman`
6. Operator-gift-cap `maxToman`
7. Sale lines / buffet-only lines `customAmountToman`
8. Bill preview `payments[].amountToman`
9. Buffet-only preview/confirm `payments[].amountToman`
10. Shift close `actualCashToman` / `actualCardReaderToman` (group)
11. Game-title `nightHourlyToman`

Stage 3 re-confirms via grep that each group has a rejection assertion; add only where missing. Prefer extending `S51_03_StrictMoneyHttpTests` / service tests; may add new `S51_03_*.cs` if clearer. Non-weakening: never change existing expected codes/messages.

### 5. Item 5 — mutants hygiene (**OC-6**, AC-10)

1. Copy current `specs/009-s51-03-strict-money-input/mutants.md` unchanged → `mutant-kill-report.md`.
2. Replace `mutants.md` with frozen table from `/cursor/stores/bot/s51-03-strict-money-followups/frozen-mutants.md` (same bytes as `/workspace/briefs/s51-03/mutants.md`).
3. Verify `sha256sum specs/009-…/mutants.md` == `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`.

### 6. Forbidden tactics

No `wwwroot/**` / UI copy; no Lane 2 files; no `ServerApplication` / catalog / buffet controllers edits; no Skip; no weakened asserts; no committed mutants; no Stage 1 PR; Stage 1 commit only under `specs/041-*/**`.

---

## TDD RED→GREEN design (mandatory)

### RED (base `9cd993d3`, before product fixes)

1. **AC-1**: Add `windowKind: null` HTTP assert expecting `invalid_policy` shape / not problem+json → expect **RED** on base (actual problem+json).
2. **AC-2**: Omitted `windowKind` same assert → **RED** on base.
3. **AC-5**: Direct helper tests may be written against not-yet-public API after move, or against controller-private behaviour via HTTP until move — prefer write domain helper tests that fail to compile/link until helpers exist, then GREEN.
4. **AC-9**: `ParsePaymentWires(null)` empty-list assert → **RED** (`ArgumentNullException`).
5. Assertion-only F-3 (AC-6/7/8): may be **GREEN on base** if production already rejects (criteria: production already clean); still add asserts; kill under T-F3-* weakenings.

### GREEN

1. Nullable `WindowKind` (+ service param) → AC-1/AC-2 green; AC-3 green.
2. Move helpers + delete Validate → AC-4/AC-5 green.
3. Null → empty list → AC-9 green.
4. Add AC-6/7/8 coverage.
5. OC-6 file move/restore.
6. `git diff` only fenced paths.

### Mutant loop (after GREEN)

Scratch-apply each MI-A* / verify T-F*; expect named assertion failure; restore. **Zero app survivors. Never commit mutants.** DB-backed via `agent/scratch/*`.

---

## Concrete product mutants (scratch)

| ID | Needle | Expected RED signal |
| --- | --- | --- |
| **MI-A1** | Revert `WindowKind` to `string` | AC-1 problem+json |
| **MI-A2** | Default null kind to `"birth_month"` before service | AC-1 DB changed |
| **MI-A3** | Throw `invalid_money`/`invalid_cap` for null kind | AC-1 wrong code |
| **MI-A4** | Drop `<= 0` in required helper | AC-5 accepts 0 |
| **MI-A5** | Optional null → 0 / non-null map break | AC-5 |
| **MI-A6** | `invalid_rate`→`invalid_money` or `< 0` only | AC-4/AC-5 |
| **MI-A7** | Skip `ParseMoney` / legacy parser | AC-4 string |
| **MI-A8** | Null → synthetic payment or `invalid_money` | AC-9 |
| **MI-A9** | Swallow null element / soften string reject | existing + AC-9 |

## Concrete QA / test mutants

| ID | Needle | Kill AC |
| --- | --- | --- |
| **T-F1-1** | Drop not-problem+json assert | AC-1 |
| **T-F1-2** | Drop DB/GET unchanged | AC-1 |
| **T-F2-1** | Status-only PC assert | AC-4 |
| **T-F2-2** | Drop optional-null helper case | AC-5 |
| **T-F3-1** | String in `amountToman` not `giftToman` | AC-6 |
| **T-F3-2** | 400-only birthday token | AC-7 |
| **T-F3-3** | Drop stored-unchanged | AC-8 |
| **T-F4-1** | Only "does not throw" | AC-9 |

---

## Complexity tracking

| Topic | Decision |
| --- | --- |
| Product surface | DTO nullability + helper move + one null guard |
| New service? | **No** (**OC-2**) |
| Tests | Additive in `S51_03_*` only |
| Buffet/controller DTOs | **No edit** — HTTP payments null stays as-is |
| Mutants.md | Restore + sibling kill report (**OC-6**) |
| Scratch CI | Required for DB-backed RED/mutants; prefer existing scratch workflow patterns; **this lane forbids `.github/**` and Lane 2 scripts** |

---

## Implementation phases (Stage 3 preview)

1. **Gate** — explicit implement approval; reconfirm criteria + frozen hashes + fence + OC-1..OC-6.
2. **RED** — AC-1/AC-2 problem+json on base; AC-9 ArgumentNullException; (AC-5 compile/fail as needed).
3. **GREEN** — F-1 nullable; F-2 helpers+delete Validate; F-4 empty list.
4. **Coverage** — AC-6/7/8 OC-5 matrix; AC-3/4 regression greens.
5. **Hygiene** — OC-6 mutants restore + kill-report move; sha256 verify.
6. **Mutants** — MI-A* + T-F* scratch kills; restore.
7. **Prove** — build -warnaserror; domain tests local; scratch/CI DB tests; exact-SHA 5/5; fence diff; zero Lane 2 / wwwroot.
