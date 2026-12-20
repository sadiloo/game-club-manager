# Implementation Plan: Wallet-Rounding Removal + PC Overshoot Write-Off Cap (Lane 1)

**Branch**: `cursor/wallet-rounding-writeoff-cap` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/022-wallet-rounding-writeoff-cap/spec.md` (LOCKED G1–G5 + AC-1..AC-12 + MI-1..MI-14; **BA-1 = B**, **BA-2 = A**; **0 open ambiguities**).

**Plan + tasks + analyze stage.** Do **not** run `/speckit.implement` or edit `src/**` / `tests/**` until review locks concrete mutants **and** the coordinator writes `APPROVED: implement specs/022-wallet-rounding-writeoff-cap`.

**Base**: `main` `47950599925036ab7707057bb370c47029346888`. File:line citations are for that tree.

**Pinned inputs**: criteria sha256 `e3875e31fc1a2054fd346765acaef53d5b947029c82964024a0152b1295b044f`; ui-ux-copy sha256 `68e966b1fe5ffe8139d0f5c6f073712146432d9d6210816d989cb445c6383c47`.

**Mutants**: Review locks concrete app-code mutants from § Verification into `mutants.md` / bot store **before** Stage 3.

## Summary

Remove wallet rounding end-to-end (engine never rounds `BalanceOnly`; Mixed follows **BA-1 Option B**; buffet-only stays exact; Rounding card + settings never re-enable wallet rounding). Add PC overshoot write-off cap on `branch_member_settings` (one migration), enforce in `AccountSettlement` with **BA-2 Option A / O17**, wire Manager API + Financial Settings card with **verbatim** Persian, and fold cap fields into `previewToken` for `409 stale_preview`. **TDD** red→green; **DDD** money in Billing/services; thin controllers; **PackageRemoval\*** untouched/passing; **zero** PR #112 overlap; **no** `ServerApplication.cs` / `GameClubWebApplicationFactory.cs`.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — `GameClub.Billing` (netstandard2.0 + net10.0) + ASP.NET Core Server (.NET 10) |
| Projects | Billing, Server, Billing.Tests, Server.Tests (+ panel jsdom/Playwright as existing harness) |
| Testing | xUnit via `scripts/agent/test.sh`; HTTP integration with isolated `gameclub_test_*` |
| Storage | PostgreSQL; **1** EF migration on existing `branch_member_settings` |
| Stack | Existing DI; **no** new registration required for member settings singleton; no new NuGet |
| Persian | **Only** strings from `ui-ux-copy.md` (verbatim) |
| Forbidden | PR #112 paths; `ServerApplication.cs`; `GameClubWebApplicationFactory.cs`; push/PR this stage |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| BA-1 B | Mixed whole-bill; Wallet exact; counter absorbs; clamp ≥ 0 | `PaymentRounding` + allocator/composer; E6–E8 |
| BA-2 A | Cap write-off; discount on post-write-off gross | `AccountSettlement` + surfaces; E13 |
| 0 open | No clarify-questions.md | Proceed plan/tasks/analyze |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec AC/G/MI intent unchanged | PASS |
| Clarify 0 open; BA-1/BA-2 locked | PASS |
| DDD / TDD (AC-12, G1) | PASS — Billing + Server services; thin controllers; red→green E-table |
| Target file fence / ≤1 migration | PASS — allow-list + hard forbids below |
| Invented Persian | PASS — none |
| PackageRemoval\* | PASS — keep green; prefer no edits |
| Complexity | Rounding mode change + Mixed absorb + buffet exact + settings force-off + member settings migration + Settle cap + O17 compose + panel card |

---

## Target file fence (MUST)

### Product (allowed)

| Path | Change |
| --- | --- |
| `src/GameClub.Billing/PaymentRounding.cs` | `BalanceOnly` → never round; `Mixed` round when Enabled (ignore ApplyToWallet/WalletMin gate for “should round”); `CounterOnly` unchanged |
| `src/GameClub.Billing/Payments.cs` | Ensure Mixed: wallet draw = exact wallet share; `counterDue` absorbs whole-bill delta; clamp `counterDue >= 0`; no PO-3 lift when BalanceOnly (rounded==exact) |
| `src/GameClub.Billing/Accounts.cs` | Cap PC overshoot write-off; BA-2 discount base; grace tails; conservation |
| `src/GameClub.Billing/CustomerAccounts.cs` | Thin pass-through only if PcInvoice needs excess on bill |
| `src/GameClub.Billing/Invoicing.cs` | Only if Collect must carry capped write-off / excess |
| `src/GameClub.Server/Data/Entities/MemberEntities.cs` | `PcOvershootWriteOffEnabled` (default true), `PcOvershootWriteOffCapToman` (default 0) |
| `src/GameClub.Server/Data/Migrations/<ts>_PcOvershootWriteOffCap.cs` (+ Designer + `AppDbContextModelSnapshot.cs`) | **Single** migration after `20261218221559_011S51RoundingSettings` |
| `src/GameClub.Server/Services/RoundingSettingsService.cs` | Force never-wallet (MI-4); extend `ComputePreviewToken` with write-off cap fields (MI-12) — read cap via member settings live values passed in or overload |
| `src/GameClub.Server/Controllers/OperatorRoundingSettingsController.cs` | Thin DTO only if needed |
| `src/GameClub.Server/Controllers/OperatorMemberControllers.cs` | Thin `GET/PUT settings/pc-writeoff-cap` |
| `src/GameClub.Server/Operator/OperatorMemberServices.cs` | Manager-only get/update, validation, audit before/after |
| `src/GameClub.Server/Operator/MemberSettingsMapper.cs` | Map cap into settle/pricing inputs |
| `src/GameClub.Server/Operator/MemberBillComposer.cs` | Buffet-only force exact (MI-3); Mixed/BalanceOnly selection; excess on UnroundedPayable |
| `src/GameClub.Server/Operator/OperatorBillService.cs` | Live settings; preview==confirm; token includes cap |
| `src/GameClub.Server/Operator/OperatorBuffetServices.cs` | Buffet-only never rounds; O34 vs exact |
| `src/GameClub.Server/Operator/WalletShortRemainderSupport.cs` | Ensure rounding-uplift debt path inert when no uplift |
| `src/GameClub.Server/wwwroot/operator/index.html` | Insert `#mgrPcWriteOffCapBtn` (or equiv) after rounding, before discount-cap |
| `src/GameClub.Server/wwwroot/operator/app.js` | Rounding cleanup + new card; **verbatim** copy |
| `src/GameClub.Server/wwwroot/operator/styles.css` | Only if spacing parity required |

### Tests (allowed)

| Path | Change |
| --- | --- |
| `tests/GameClub.Billing.Tests/**` (new `WalletRounding*` / `PcWriteOffCap*` suites) | E1–E14 unit oracles; MI-1..MI-10 |
| `tests/GameClub.Server.Tests/**` (new HTTP/UI suites) | E15–E18; AC-4/6/10/11; **exclude** editing `GameClubWebApplicationFactory.cs` |
| Existing `PackageRemoval*` | **Untouched** and must stay green |

### Spec kit (this dir)

| Path | Notes |
| --- | --- |
| `specs/022-wallet-rounding-writeoff-cap/**` | Stage 1 artifacts only this run |

### Hard forbids (zero edits)

- `src/GameClub.Kiosk*/**`, `src/GameClub.Server/Kiosk/**`
- `src/GameClub.Server/ServerApplication.cs`
- `src/GameClub.Server/Services/DomainServices.cs`
- `src/GameClub.Server/Services/SessionInternetSupport.cs`
- `tests/GameClub.Server.Tests/GameClubWebApplicationFactory.cs`
- `tests/GameClub.Kiosk*/**`, `.github/**`
- Second EF migration; invented Persian; `Skip =`; regex/source-text proof tests
- Business logic in controllers

---

## Algorithm notes

### Rule 1 — PaymentRounding

```text
when !Enabled → exact
when mode == BalanceOnly → exact (ignore ApplyToWallet / WalletMin)
when mode == CounterOnly → ApplyStep(Enabled, Step, Direction)  # existing
when mode == Mixed → if Enabled then ApplyStep else exact
  # WalletMin no longer gates Mixed (AC-5)
```

Mixed settlement (BA-1 B):

```text
roundedWhole = Round(raw, Mixed).RoundedPayableToman
walletExact = walletShareBeforeRound   # never altered
counterPayable = max(0, roundedWhole - walletExact)
# if Direction Down and roundedWhole < walletExact:
#   counterPayable = 0
#   effectiveRounding = walletExact - raw   # == -counterBeforeRounding
#   collectible = walletExact
```

Allocator already clamps `counterDue = max(0, roundedPayable - balanceApplied)` (`Payments.cs:1272–1276`); ensure wallet draw stays exact unrounded share and BalanceOnly never lifts.

### Buffet-only (AC-3)

Force `PaymentRoundingPolicy.Off` (or equivalent) in `ComputeBuffetOnly` / buffet preview/confirm so CounterOnly cash never rounds buffet-only bills.

### Rule 2 — Write-off cap

```text
overshootGross = … # existing PC overshoot amount subject to write-off
if !enabled:
  writeOff = 0; billedExcess = overshootGross
else if capToman == 0:
  writeOff = 0; billedExcess = overshootGross
else:
  writeOff = min(overshootGross, capToman)
  billedExcess = overshootGross - writeOff
# billedExcess → UnroundedPayableToman (counter); never debit past PC positive balance
```

BA-2 A / O17 when `ApplyDiscountsToPc` and overshoot exceeds cap:

```text
# Oracle lock:
# gross 100_000, balance 50_000, 10%, cap 5_000
# WriteOff = 5_000
# postWriteOffCollectibleGross = 95_000
# Discount = 9_500
# net = 85_500 = 50_000 (PC) + 35_500 (counter)
# conservation: 50_000 + 35_500 + 9_500 + 5_000 == 100_000
```

Discount applies to **entire post-write-off collectible gross**, never to the written-off `cap` portion.

### Settings API

`GET/PUT /api/operator/members/settings/pc-writeoff-cap`

```json
{ "enabled": true, "capToman": 0 }
```

- Manager/Owner only; Operator → `403`
- `enabled = true`: strict money validation (empty/format/leading-zero/too-long/negative) aligned with Kind=Money
- `enabled = false`: do not validate/clear `capToman`; preserve stored value
- Audit before/after

Rounding PUT: if body still accepts `applyToWallet`, coerce/store false or ignore true so live policy never rounds wallet (MI-4).

### previewToken (MI-12)

Extend canonical material with:

```text
pcOvershootWriteOffEnabled=…
pcOvershootWriteOffCapToman=…
```

Stale confirm → `409 stale_preview`, recomputed Extras, 0 DB writes.

### Manager UI

1. Update `F20_COPY.enabledHelp` to locked helper; remove wallet / walletMin / debt fields from Rounding `cpForm`.
2. Add trigger button after `#mgrRoundingBtn`, before `#mgrDiscountCapBtn`, title `بخشش اضافه‌زمان PC`.
3. New form: switch + Kind=Money cap; dependency `aria-disabled` when OFF; validation + toast/error verbatim.

---

## CLR / HTTP contracts

### Rounding GET/PUT

Existing route `/api/operator/settings/rounding`. Behaviour change: wallet rounding never active. Response may still expose legacy fields for compatibility; UI no longer edits wallet rows.

### Write-off cap GET/PUT

```csharp
// OperatorMemberControllers — thin
[HttpGet("settings/pc-writeoff-cap")]
[HttpPut("settings/pc-writeoff-cap")]
// body: { enabled: bool, capToman: number|string-as-strict-money per existing Kind=Money server parse }
```

### Bill surfaces

No new required confirm fields. Existing money fields must reflect capped write-off / excess / discount. `changeToman` / O34 unchanged for counter and buffet-exact paths.

---

## Test matrix (Stage 3 RED→GREEN)

| ID | Layer | Assert |
| --- | --- | --- |
| E1–E3 | Billing (+ Server) | BalanceOnly exact |
| E4 | Billing + Server | CounterOnly rounds; preview==confirm |
| E5 | Server | Buffet-only exact + O34 |
| E6–E8 | Billing + Server | Mixed BA-1 B Up / Down clamp |
| E9–E12 | Billing | Cap math + enabled false / cap 0 |
| E13–E14 | Billing (+ Server) | BA-2 A oracle + grace parity |
| E15 | Server | stale_preview on cap change |
| E16 | Server | applyToWallet true inert |
| E17 | Server | Operator 403 |
| E18 | Panel jsdom | UI disable/validate/toast |
| G1 | Full | build + `scripts/agent/test.sh all` net10.0; PackageRemoval\* green |

---

## TDD + DDD (mandatory)

1. **RED first:** Add failing tests encoding E1–E18 / AC examples before product edits.
2. **GREEN:** Implement Billing domain first (`PaymentRounding`, `Payments`, `Accounts`), then Server services, then thin controllers, then `wwwroot/operator/**`.
3. **DDD:** Controllers only route/DTO; no money formulas in `OperatorMemberControllers` / rounding controller / `app.js` beyond display/validation copy.
4. **Never** skip/loosen/delete tests; **PackageRemoval\*** must pass.

---

## Verification & mutant-readiness (for review lock)

Proposed concrete mutants (review finalizes before Stage 3):

| ID | File | Kill condition |
| --- | --- | --- |
| M-01 | `PaymentRounding.cs` | BalanceOnly returns non-zero delta |
| M-02 | `PaymentRounding.cs` / `Payments.cs` | Mixed alters Wallet or allows counter < 0 |
| M-03 | `MemberBillComposer.cs` | Buffet-only CounterOnly rounds |
| M-04 | `RoundingSettingsService.cs` | Live policy ApplyToWallet true rounds wallet |
| M-05 | `Accounts.cs` | enabled false still writes off |
| M-06 | `Accounts.cs` | cap 0 treated unlimited |
| M-07 | `Accounts.cs` | overshoot 7k / cap 5k wrong split |
| M-08 | `Accounts.cs` | GraceMinuteEnabled tail uncapped |
| M-09 | Composer / PcInvoice | excess missing or wallet-debited |
| M-10 | `Accounts.cs` | discount on write-off or wrong 9_500 |
| M-11 | Member services | Operator 200 or clears cap when disabled |
| M-12 | `ComputePreviewToken` | cap omitted → silent confirm |
| M-13 | `app.js` | wallet rows / old helper remain |
| M-14 | `app.js` | OFF clears/validates; accepts `05` |

---

## Project structure (documentation)

```text
specs/022-wallet-rounding-writeoff-cap/
├── spec.md
├── plan.md
├── tasks.md
└── analyze.md
```

**Structure Decision**: Existing monorepo layout (`src/GameClub.Billing`, `src/GameClub.Server`, `tests/**`); no new projects.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| Touch Billing + Server + wwwroot in one PR | Criteria ships Rule 1 + Rule 2 together with panel copy | Splitting would leave Mixed/cap/UI inconsistent and duplicate migrations |
| One EF migration | New persistent cap settings | Config-only rejected by AC-6 |

## Implementation order (Stage 3)

1. RED tests (Billing then Server/UI)
2. `PaymentRounding` + `Payments` (Rule 1)
3. Buffet-only exact + RoundingSettings never-wallet + UI rounding cleanup
4. Migration + member settings API
5. `AccountSettlement` cap + BA-2
6. previewToken + bill surface parity
7. Manager write-off card UI
8. Full test + allow-list + PackageRemoval\* check
