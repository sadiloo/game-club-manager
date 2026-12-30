# Feature Specification: Wallet-Rounding Removal + PC Overshoot Write-Off Cap (Lane 1)

**Feature Branch**: `cursor/wallet-rounding-writeoff-cap` (git); SpecKit dir `specs/022-wallet-rounding-writeoff-cap`

**Created**: 2026-12-20

**Status**: Stage 1 — `/speckit.specify` + `/speckit.clarify` + `/speckit.plan` + `/speckit.tasks` + `/speckit.analyze` written. **HARD STOP** before `/speckit.implement`. Do **not** edit `src/**` or `tests/**`. Do **not** `git push`. Do **not** open, close, or merge any PR.

**Input**: Lane 1 Stage 1 Spec Kit ONLY — pinned criteria + Ui/Ux copy.

**Product / copy**: Artifacts English except operator-visible Persian locked verbatim in § Locked Persian / `ui-ux-copy.md`. **Invented Persian = defect.**

**Base commit**: `47950599925036ab7707057bb370c47029346888` (`main`; verified `git rev-parse HEAD`)

**Criteria source**: LOCK `/cursor/stores/bot/wallet-rounding-writeoff-cap/criteria.md` (sha256 `e3875e31fc1a2054fd346765acaef53d5b947029c82964024a0152b1295b044f`) — **G1..G5 + AC-1..AC-12 + MI-1..MI-14**. Do not add, rewrite, or weaken.

**Pinned Ui/Ux**: `/cursor/stores/bot/wallet-rounding-writeoff-cap/ui-ux-copy.md` (sha256 `68e966b1fe5ffe8139d0f5c6f073712146432d9d6210816d989cb445c6383c47`).

**Parallel fence**: Zero file overlap with PR #112 (`S51-K3`). **NO** `ServerApplication.cs`, **NO** `GameClubWebApplicationFactory.cs`. At most **1** EF Core migration after `20261218221559_011S51RoundingSettings.cs`.

**Related (read-only)**: Spec dirs `011`/`014`/`016` = rounding settings/engine/wiring; `018` = over-tender/write-off discount; `019` = financial panel F20 + discount-cap. Rulings O17 (literal), O34 cash change, BA-1 Option B, BA-2 Option A.

---

## Goal

1. **Counter-only rounding:** Wallet / `PcBalance` deductions are never rounded (`BalanceOnly` → exact). Counter-only session bills still round. Buffet-only bills stay exact. Mixed (`Wallet + Counter`) rounds the **whole bill**, keeps **Wallet exact**, absorbs the delta on the **counter** slice, and clamps counter at `0` when `Direction = Down` would push counter negative (**BA-1 = Option B**). Manager Rounding card drops wallet-rounding UI and shows the locked helper.
2. **PC overshoot write-off cap:** Persist `pcOvershootWriteOffEnabled` (default `true`) + `pcOvershootWriteOffCapToman` (default `0`) on `BranchMemberSettingsEntity`; enforce cap when enabled; compose with grace + **O17 / BA-2 = Option A** (discount on post-write-off collectible gross only); Manager card `بخشش اضافه‌زمان PC` with locked Persian; preview/confirm/invoice/report parity + `409 stale_preview` when cap settings change mid-checkout.

**Out of scope**: Kiosk/Guard/Shell; PR #112 files; inventing Persian; Stage 3 product edits until approved; more than one EF migration.

---

## Preflight (P0) & Orientation (P1)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `47950599925036ab7707057bb370c47029346888`; branch `cursor/wallet-rounding-writeoff-cap` |
| Criteria LOCK | **PASS** — sha256 `e3875e31fc1a2054fd346765acaef53d5b947029c82964024a0152b1295b044f` |
| Ui/Ux LOCK | **PASS** — sha256 `68e966b1fe5ffe8139d0f5c6f073712146432d9d6210816d989cb445c6383c47` |
| Feature dir | **PASS** — NEW `specs/022-wallet-rounding-writeoff-cap` (max before = `020-*`) |
| `.specify/` present | **PASS** — present (no edits this run) |
| Goal already met? | **NO** — see ground-truth gap table below |

### Observed `main` (`47950599`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `PaymentRounding.Round` still rounds `BalanceOnly` when `ApplyToWallet && raw >= WalletMin`, and rounds `Mixed` when `raw >= WalletMin` | `PaymentRounding.cs:130–135` |
| `PaymentRoundingPolicy.Default` has `ApplyToWallet = true`, `WalletMinBillToman = 5_000` | `PaymentRounding.cs:16–17` |
| Allocator already computes `counterDue = roundedPayable - balanceApplied` and clamps `< 0` → `0` | `Payments.cs:1272–1276` |
| Wallet-only PO-3 lift still active when `roundedPayable > exact` | `Payments.cs:1105–1117` |
| `ComputeBuffetOnly` can still apply CounterOnly payment rounding via `ApplyPaymentRounding` | `MemberBillComposer.cs:258–265` |
| F20 Rounding form still shows wallet / walletMin / debt rows; helper is old text | `app.js` `F20_COPY` + `mgrRoundingBtn` fields |
| Manager Financial order: `#mgrRoundingBtn` then `#mgrDiscountCapBtn` (no write-off card) | `index.html:343–344` |
| `BranchMemberSettingsEntity` has **no** PC write-off cap columns | `MemberEntities.cs:30–60` |
| Latest migration `20261218221559_011S51RoundingSettings` | `Data/Migrations/` |
| Discount-cap pattern: `GET/PUT …/members/settings/discount-cap` + `EnsureManager` in service | `OperatorMemberControllers.cs` / `OperatorMemberServices.cs` |
| `ComputePreviewToken` hashes rounding fields only — **no** write-off cap fields | `RoundingSettingsService.cs:43–69` |
| O17 covered-gross write-off exists; **no** toman cap on PC overshoot write-off | `Accounts.cs` `ApplyCoveredGrossWriteOff` |
| Forbidden for this lane: `ServerApplication.cs`, `GameClubWebApplicationFactory.cs`, Kiosk* | criteria §4 |

---

## Scope allow-list (later implement / Stage 3; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Billing/PaymentRounding.cs` | Counter-only / never-wallet rounding; Mixed whole-bill result |
| `src/GameClub.Billing/Payments.cs` | Mixed wallet-exact + counter absorbs delta; no BalanceOnly round/lift from rounding |
| `src/GameClub.Billing/Accounts.cs` | PC overshoot write-off cap + BA-2 / O17 composition |
| `src/GameClub.Billing/CustomerAccounts.cs` | Only if Settle/PcInvoice path needs thin pass-through |
| `src/GameClub.Billing/Invoicing.cs` | Only if Collect path must surface capped write-off |
| `src/GameClub.Server/Data/Entities/MemberEntities.cs` | Two new singleton columns |
| `src/GameClub.Server/Data/Migrations/<timestamp>_PcOvershootWriteOffCap.cs` (+ Designer + `AppDbContextModelSnapshot.cs`) | **At most 1** migration after `011S51RoundingSettings` |
| `src/GameClub.Server/Services/RoundingSettingsService.cs` | Force never-wallet; include write-off cap in `ComputePreviewToken` |
| `src/GameClub.Server/Controllers/OperatorRoundingSettingsController.cs` | Thin DTO only if response shape changes |
| `src/GameClub.Server/Controllers/OperatorMemberControllers.cs` | Thin GET/PUT for write-off cap |
| `src/GameClub.Server/Operator/OperatorMemberServices.cs` | Manager-only get/update + audit + validation |
| `src/GameClub.Server/Operator/MemberSettingsMapper.cs` | Map cap settings into billing/settle inputs |
| `src/GameClub.Server/Operator/MemberBillComposer.cs` | Buffet-only exact; Mixed/BalanceOnly policy selection |
| `src/GameClub.Server/Operator/OperatorBillService.cs` | Live settings; preview==confirm; parity |
| `src/GameClub.Server/Operator/OperatorBuffetServices.cs` | Buffet-only never rounds |
| `src/GameClub.Server/Operator/WalletShortRemainderSupport.cs` | Only if uplift-debt path needs adjust for never-wallet |
| `src/GameClub.Server/wwwroot/operator/index.html` | Insert write-off card trigger after rounding, before discount-cap |
| `src/GameClub.Server/wwwroot/operator/app.js` | Rounding cleanup + new card (verbatim Persian) |
| `src/GameClub.Server/wwwroot/operator/styles.css` | Only if needed for card spacing parity |
| `tests/GameClub.Billing.Tests/**` | New AC/MI tests; **PackageRemoval\*** untouched/passing |
| `tests/GameClub.Server.Tests/**` | New HTTP/UI tests — **excluding** `GameClubWebApplicationFactory.cs` |
| `specs/022-wallet-rounding-writeoff-cap/**` | This feature dir |

### Strictly forbidden (zero overlap with PR #112 `S51-K3` & out-of-scope)

- **NO** `src/GameClub.Kiosk*/**`, `src/GameClub.Server/Kiosk/**`
- **NO** `src/GameClub.Server/ServerApplication.cs`
- **NO** `src/GameClub.Server/Services/DomainServices.cs` (PR #112 fence)
- **NO** `src/GameClub.Server/Services/SessionInternetSupport.cs`
- **NO** `tests/GameClub.Server.Tests/GameClubWebApplicationFactory.cs`
- **NO** `tests/GameClub.Kiosk*/**`, `.github/**`
- **NO** second EF migration; **NO** invented Persian; **NO** `Skip =`; **NO** regex/source-text proof tests
- **NO** business logic in controllers (DDD)

### Hard rules for later implement (must remain true in this spec)

- **TDD:** Red tests from AC numeric examples + MI intents first, then green. Never delete, skip, or loosen tests. `PackageRemoval*` stay green without edits unless criteria forces an intentional oracle (prefer untouched).
- **DDD:** Write-off cap & counter-only rounding logic in `GameClub.Billing` + Server services; thin controllers.
- **Concurrency:** Existing session/buffet locks; live settings at preview/confirm; `previewToken` includes write-off cap → `409 stale_preview` with 0 DB writes when token present and stale.
- **Conservation:** `MoneyConsumedToman + BilledOvershootExcessToman + DiscountToman + GraceWaivedToman + WriteOffToman + OmittedToman == Charge.TotalAmountToman`, every part `>= 0` (AC-7 / AC-9).

---

## Settled PO decisions (do **not** re-ask)

| ID | Decision | Effect |
| --- | --- | --- |
| **BA-1 = Option B** | Mixed: round whole bill; Wallet exact; absorb delta on counter; clamp counter at 0 if Down would go negative | AC-5 |
| **BA-2 = Option A** | Cap write-off at `cap` (undiscounted); member discount on entire post-write-off collectible gross | AC-9 / O17 literal |
| **AC-1** | `BalanceOnly` never rounds; no wallet PO-3 lift / uplift debt from rounding | Engine + allocator |
| **AC-2** | Counter-only session bills still round | Preserve CounterOnly path |
| **AC-3** | Buffet-only never rounds | Composer / buffet services force exact |
| **AC-4** | Remove wallet / walletMin / debt rows from Rounding card; locked helper; never enable wallet rounding even if legacy `applyToWallet: true` | UI + settings service |
| **AC-6..AC-8** | Cap settings defaults, validation, enabled=false preserves cap, cap=0 means 0 write-off | Member settings |
| **AC-10..AC-12** | Surface parity, Manager UI card placement/copy, DDD + live settings | Panel + services |
| **File fence** | Criteria §4 allow-list / forbid list | Zero PR #112 overlap |
| **Migration** | At most 1 after `011S51RoundingSettings` on `branch_member_settings` | AC-6 / G2 |

---

## Clarifications

**Open ambiguities: 0.**

`/speckit.clarify` reviewed criteria + ui-ux-copy against ground truth. Every behavioural choice needed for Stage 1 is already locked (`BA-1 = Option B`, `BA-2 = Option A`, AC-1..AC-12, G1..G5, MI intents, Persian copy, file fence). No `[NEEDS CLARIFICATION]` remain. No `clarify-questions.md` produced.

### Locked business answers (verbatim intent)

| ID | Answer | Ruling |
| --- | --- | --- |
| **BA-1** | **Option B** | Mixed session bills: round whole bill; Wallet deduction strictly exact; absorb rounding on counter cash/card; if `Direction = Down` would make `roundedWholeBill < walletToman`, clamp counter at `0`, never alter Wallet. |
| **BA-2** | **Option A** | When overshoot exceeds cap and `ApplyDiscountsToPc = true`: write-off capped at `cap` (undiscounted); discount applies to entire post-write-off collectible gross (oracle: gross `100,000` / balance `50,000` / 10% / cap `5,000` → WriteOff `5,000`, collected gross `95,000`, Discount `9,500`, net `85,500`). |

### Plan-level technical choices (not business ambiguities)

| Topic | Choice for plan/tasks |
| --- | --- |
| Write-off cap route | `GET/PUT /api/operator/members/settings/pc-writeoff-cap` on existing `OperatorMemberControllers` + `OperatorMemberServices` (criteria example) |
| Legacy `applyToWallet` / `walletMinBillToman` API fields | May remain in rounding GET/PUT JSON for compatibility, but **never** enable wallet rounding (`ApplyToWallet` forced false / ignored as true); WalletMin unused for BalanceOnly (never rounds) and for Mixed gate (AC-5 uses Enabled/Step/Direction only) |
| Rounding card debt row | Removed from Manager UI per AC-4; `allowWalletShortBalanceDebt` may remain in API/DB for non-uplift short-remainder; uplift-from-rounding debt never triggers (AC-1) |
| previewToken | Extend canonical hash with write-off cap enabled + cap toman (MI-12) |

---

## GO criteria (LOCKED — VERBATIM intent from criteria)

Source: `/cursor/stores/bot/wallet-rounding-writeoff-cap/criteria.md` sha256 `e3875e31…295b044f`

### Gates

- **G1 — Build & Tests:** `dotnet build -c Release` 0 warnings / 0 errors; Billing, Server, and Panel UI tests green on exact HEAD; 0 `Skip =`; 0 regex/source-text proof tests.
- **G2 — Zero Overlap & Single Migration:** Strict target file fence; at most **1** clean EF Core migration after `20261218221559_011S51RoundingSettings.cs`.
- **G3 — Independent Oracle & Conservation:** Every money/write-off/discount/rounding test uses independent oracle assertions and verifies strict gross conservation.
- **G4 — Lean Mutant Bar:** 100% of locked app-code mutants (locked after `plan`) KILLED; no surviving product mutant downgraded to follow-up.
- **G5 — Exact Persian Copy & Role Auth:** Every UI label/helper/validation/toast matches `ui-ux-copy.md` verbatim; settings write endpoints Manager/Owner-only (`403` Operator) with before/after audit.

### Part A — Counter-Only Rounding / Remove Wallet Rounding (Rule 1)

- **AC-1 — Wallet / balance deductions are never rounded:**
  - Any bill settled purely by `Wallet` or `PcBalance` (`PaymentRoundingMode.BalanceOnly`) produces `roundingToman == 0` and `collectibleToman == unroundedPayableToman` regardless of `Enabled`, `StepToman`, `Direction`, or bill amount (e.g. raw `91,667` → `91,667`; raw `12,345` → `12,345`; PC member `17,000` no-tender / wallet → `17,000`).
  - Wallet-only PO-3 lift and short-wallet-remainder debt **from rounding uplift** never trigger; wallet deduction on payment line, ledger, and receipt equals the exact unrounded wallet share.

- **AC-2 — Counter-only session bills still round normally:**
  - Console and PC session bills paid solely at the counter (`Cash`, `CardReader`, `CardToCard`) round per live `Enabled`, `StepToman`, `Direction`, with `preview == confirm`, `previewToken` `409 stale_preview`, and `O34` cash over-tender change preserved (e.g. `91,667` all-cash at `Step=5,000 Up` → `95,000`, `roundingToman == 3,333`).

- **AC-3 — Buffet-only bills stay exact:**
  - Buffet-only (`ComputeBuffetOnly`, `POST /api/operator/buffet-only/{id}/preview` and `/confirm`) never rounded (`roundingToman == 0`, `collectibleToman == unroundedPayableToman`), even when `Enabled = true` and paid all-cash. Helper: `فقط روی پرداخت‌های پیشخوان اعمال می‌شود؛ شامل کیف پول و فروش فقط بوفه نمی‌شود.` `O34` cash over-tender against exact payable continues.

- **AC-4 — Rounding Settings API & Manager UI card cleanup:**
  - Manager Rounding card (`رند کردن مبلغ`) removes wallet-rounding toggle (`applyToWallet` / `set.round.wallet`), wallet-below threshold (`walletMinBillToman`), and wallet short-balance debt row; helper under `رند کردن مبلغ فاکتور` is exactly:
    `فقط روی پرداخت‌های پیشخوان اعمال می‌شود؛ شامل کیف پول و فروش فقط بوفه نمی‌شود.`
  - `GET/PUT /api/operator/settings/rounding` remains Manager/Owner-only (`403` Operator), validates `stepToman > 0` and `direction`, logs before/after audit, and never enables wallet rounding even if legacy payload passes `applyToWallet: true`.

- **AC-5 — Mixed (`Wallet + Counter`) session bills (`BA-1 = Option B`):**
  - Round the **whole bill**; keep **Wallet** deduction strictly exact; absorb rounding on **counter** slice (e.g. raw `149,850`, Step `5,000` Up → rounded `150,000`, `roundingToman == +150`, Wallet exact `50,001`, counter `99,849 + 150 == 99,999`).
  - **Down non-negative counter boundary:** If `roundedWholeBill < walletToman` (equiv. `counterBeforeRounding + rawRoundingDelta < 0`), clamp counter at `0`, `collectibleToman == walletToman`, effective `roundingToman == -counterBeforeRounding`; Wallet never reduced/refunded/altered (examples in criteria: `50,200` / Wallet `50,000` / counter `200` → counter `0`, rounding `-200`; `51,000` / Wallet `50,500` / counter `500` → collectible `50,500`, rounding `-500`).
  - `preview == confirm` and payment-line / ledger / receipt parity for Up, Down, and clamped cases.

### Part B — PC Overshoot Write-Off Cap (Rule 2)

- **AC-6 — Settings persistence, defaults & Manager-only API:**
  - Singleton on `BranchMemberSettingsEntity` / `branch_member_settings` (1 migration): `pcOvershootWriteOffEnabled` (`bool`, default `true`), `pcOvershootWriteOffCapToman` (`long`, default `0`, `0` allowed, `>= 0`, `<= 15` digits / `MaxToman`).
  - Dedicated Manager/Owner-only `GET/PUT` (e.g. `/api/operator/members/settings/pc-writeoff-cap`): `403` Operator; when `enabled = true` reject malformed/negative/non-integer/fractional/too-long; when `enabled = false` skip cap validation and **preserve** stored cap; audit before/after.

- **AC-7 — Cap enforcement when `enabled = true` and `capToman > 0`:**
  - `cap = 5,000`, overshoot `3,000` → `WriteOffToman == 3,000`, billed excess `0`.
  - overshoot `7,000` → `WriteOffToman == 5,000`, billed excess `2,000` added to session `UnroundedPayableToman` (counter/confirm; never debit past PC wallet positive balance).
  - Conservation holds with every part `>= 0`.

- **AC-8 — Default `cap = 0` (`enabled = true`) vs `enabled = false`:**
  - `enabled = true`, `cap = 0`: `WriteOffToman == 0`, full overshoot billed; `0` does **not** disable the toggle.
  - `enabled = false` (even if stored cap `5,000`): `WriteOffToman == 0`, full overshoot billed; stored cap intact when re-enabled.

- **AC-9 — Composition with O17 / BA-2 = Option A, grace, buffet add-ons, counter rounding:**
  - Identical under `GraceMinuteEnabled` true/false.
  - Oracle: gross `100,000`, PC balance `50,000`, 10% discount, `cap = 5,000` → WriteOff `5,000`, post-write-off gross `95,000`, Discount `9,500`, net `85,500` (`50,000` PC + `35,500` counter); conservation `50,000 + 35,500 + 9,500 + 5,000 == 100,000`.
  - Buffet/service add-ons add to `UnroundedPayableToman`; counter rounding per Rule 1.

- **AC-10 — End-to-end surface parity:**
  - `GET …/sessions/{id}/bill`, `POST …/bill/preview`, `POST …/bill/confirm`, `GET …/invoices/{number}`, daily income / shift write-off reports agree on `writeOffToman`, `unroundedPayableToman`, `collectibleToman`, `discountToman`.
  - Cap change between preview and confirm → `409 stale_preview` + recomputed Extras + 0 DB writes (or live recompute when `previewToken` omitted).

- **AC-11 — Manager UI card `بخشش اضافه‌زمان PC`:**
  - Own card/trigger **right after** `رند کردن مبلغ` and **before** `سقف مجموع تخفیف`.
  - Switch default ON; labels/helpers/validation/toasts **verbatim** from ui-ux-copy §2–§3 (see § Locked Persian).
  - Toggle OFF → cap input `aria-disabled="true"`, value kept, not validated on `ذخیره`.

- **AC-12 — DDD, Concurrency & Live Settings:**
  - Logic in Billing + Server services (thin controllers); settings read live at preview/confirm inside existing session locks.

---

## Pre-Plan Mutant Intents (`MI-1..MI-14`)

Concrete mutants locked after `plan` (see `plan.md` § Verification). Intents verbatim from criteria:

| ID | Target | Intent |
| --- | --- | --- |
| MI-1 | `PaymentRounding.Round` | Rounding BalanceOnly / altering Wallet on Mixed (incl. Down clamp) |
| MI-2 | `PaymentRounding.Round` | Breaking CounterOnly; failing Mixed counter absorb; negative counter instead of clamp |
| MI-3 | `MemberBillComposer.ComputeBuffetOnly` | Still rounding buffet-only |
| MI-4 | `RoundingSettingsService` | Allowing `ApplyToWallet = true` to re-enable wallet rounding |
| MI-5 | `AccountSettlement.Settle` | Ignoring `enabled = false` |
| MI-6 | `AccountSettlement.Settle` | Treating `cap = 0` as unlimited |
| MI-7 | `AccountSettlement.Settle` | Wrong cap when overshoot > cap |
| MI-8 | `AccountSettlement.Settle` | Missing cap on GraceMinuteEnabled overshoot tails |
| MI-9 | `CustomerAccounts.PcInvoice` / `MemberBillComposer` | Excess not in UnroundedPayable / debiting PC wallet |
| MI-10 | Settle O17 / BA-2 | Discount on written-off portion OR missing discount on post-write-off gross |
| MI-11 | Member controllers/services | Operator 200; clearing/validating cap when disabled |
| MI-12 | `ComputePreviewToken` | Omitting write-off cap from token |
| MI-13 | `app.js` Rounding card | Leaving wallet rows / stale helper |
| MI-14 | `app.js` Write-Off Cap card | Fail disable/keep value/`0` / accept `05`/neg/too long |

---

## DDD numeric example table (mandatory)

| ID | Ruling | Input | Expected |
| --- | --- | --- | --- |
| E1 | AC-1 | BalanceOnly raw `91,667`, Enabled, Step 5_000 Up | rounding `0`, collectible `91,667` |
| E2 | AC-1 | BalanceOnly raw `12,345` | rounding `0`, collectible `12,345` |
| E3 | AC-1 | PC member wallet/no-tender `17,000` | `17,000` exact |
| E4 | AC-2 | CounterOnly `91,667`, Step 5_000 Up | collectible `95,000`, rounding `3,333` |
| E5 | AC-3 | Buffet-only all-cash, Enabled true | rounding `0`, exact payable; O34 change OK |
| E6 | AC-5 Up | Mixed raw `149,850`, Wallet `50,001`, Step 5_000 Up | bill `150,000`, rounding `+150`, Wallet `50,001`, counter `99,999` |
| E7 | AC-5 Down clamp | raw `50,200`, Wallet `50,000`, counter before `200`, Step 5_000 Down | counter `0`, rounding `-200`, Wallet `50,000` |
| E8 | AC-5 Down clamp | raw `51,000`, Wallet `50,500`, counter before `500`, Step 5_000 Down | collectible `50,500`, counter `0`, rounding `-500` |
| E9 | AC-7 | enabled, cap `5,000`, overshoot `3,000` | WriteOff `3,000`, excess `0` |
| E10 | AC-7 | enabled, cap `5,000`, overshoot `7,000` | WriteOff `5,000`, excess `2,000` in UnroundedPayable |
| E11 | AC-8 | enabled, cap `0`, overshoot `7,000` | WriteOff `0`, bill full `7,000` |
| E12 | AC-8 | enabled false, stored cap `5,000`, overshoot `7,000` | WriteOff `0`; cap remains `5,000` |
| E13 | AC-9 / BA-2 A | gross `100,000`, bal `50,000`, 10%, cap `5,000` | WriteOff `5,000`, Discount `9,500`, net `85,500`; conservation |
| E14 | AC-9 | same with GraceMinuteEnabled true and false | identical money outcomes for cap/discount |
| E15 | AC-10 | change cap between preview and confirm with token | `409 stale_preview`, 0 writes |
| E16 | AC-4 / MI-4 | PUT rounding `applyToWallet: true` | wallet rounding still never applies |
| E17 | AC-6 / MI-11 | Operator GET/PUT pc-writeoff-cap | `403` |
| E18 | AC-11 / MI-14 | toggle OFF | cap `aria-disabled="true"`, value kept, not validated; toast on save per copy |

---

## Locked Persian (verbatim from ui-ux-copy.md)

### Rounding card (`رند کردن مبلغ`)

- Remove wallet-rounding toggle, wallet-below threshold, and (per AC-4) wallet short-balance debt row.
- Helper under `رند کردن مبلغ فاکتور`:
  `فقط روی پرداخت‌های پیشخوان اعمال می‌شود؛ شامل کیف پول و فروش فقط بوفه نمی‌شود.`

### New card (`بخشش اضافه‌زمان PC`)

- Title / trigger: `بخشش اضافه‌زمان PC`
- Toggle label: `فعال بودن بخشش اضافه‌زمان`
- Toggle helper: `اگر خاموش باشد، کل هزینهٔ اضافه‌زمان PC در فاکتور حساب می‌شود.`
- Cap label: `سقف بخشش (تومان)`
- Cap helper: `مقدار ۰ به‌معنای خاموش بودن نیست؛ یعنی ۰ تومان بخشیده می‌شود و کل اضافه‌زمان حساب می‌شود. اگر مثلاً ۵٬۰۰۰ باشد و اضافه‌زمان ۷٬۰۰۰ تومان شود، ۵٬۰۰۰ بخشیده و فقط ۲٬۰۰۰ تومان در فاکتور می‌آید.`
- Validation (toggle ON only):
  1. `مبلغ را وارد کنید.`
  2. `مبلغ درست نیست؛ فقط رقم بنویسید.`
  3. `مبلغ نباید با صفر شروع شود.`
  4. `مبلغ نباید بیشتر از ۱۵ رقم باشد.`
- Primary: `ذخیره` / cancel: `انصراف`
- Success toast: `تنظیم بخشش اضافه‌زمان PC ذخیره شد.`
- Fallback error: `کار انجام نشد. دوباره تلاش کنید.`

### Layout

- Place card **right after** `رند کردن مبلغ` and **before** `سقف مجموع تخفیف`.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Counter-only rounding / never wallet (Priority: P1)

Manager turns on invoice rounding. Operators settle wallet-only bills at exact toman; counter-only bills round; Mixed absorbs delta on counter without changing Wallet.

**Why this priority**: Core money correctness / BA-1.

**Independent Test**: Billing unit + Server HTTP for E1–E8, E16 without write-off cap UI.

**Acceptance Scenarios**:

1. **Given** Enabled rounding Step 5_000 Up, **When** Wallet-only bill `91,667`, **Then** collectible `91,667`, rounding `0`.
2. **Given** same settings, **When** all-cash `91,667`, **Then** collectible `95,000`, rounding `3,333`.
3. **Given** Mixed raw `149,850` Wallet `50,001`, **When** preview/confirm, **Then** Wallet `50,001`, counter `99,999`, rounding `150`.
4. **Given** Down would undershoot Wallet, **When** Mixed settle, **Then** counter clamped at `0`; Wallet unchanged.

---

### User Story 2 — Buffet-only exact + Rounding card cleanup (Priority: P1)

Buffet-only sales never round. Manager Rounding card no longer offers wallet rounding; helper matches locked copy.

**Independent Test**: Buffet preview/confirm E5; jsdom/panel asserts for AC-4 / MI-13.

**Acceptance Scenarios**:

1. **Given** Enabled true, **When** buffet-only all-cash, **Then** rounding `0`.
2. **Given** Manager opens Rounding, **When** form renders, **Then** no wallet/walletMin/debt rows; helper exact locked string.
3. **Given** legacy PUT `applyToWallet: true`, **When** wallet-only settle, **Then** still exact.

---

### User Story 3 — PC overshoot write-off cap (Priority: P1)

Manager configures cap; settlement writes off at most `cap`; excess bills to counter; BA-2 discount oracle holds; surfaces agree; stale preview on mid-checkout change.

**Independent Test**: E9–E15, E17–E18; PackageRemoval\* still green.

**Acceptance Scenarios**:

1. **Given** enabled + cap `5,000`, **When** overshoot `7,000`, **Then** WriteOff `5,000`, excess `2,000` on bill.
2. **Given** enabled + cap `0`, **When** overshoot `7,000`, **Then** WriteOff `0`.
3. **Given** BA-2 oracle inputs, **When** Settle, **Then** Discount `9,500`, net `85,500`, conservation.
4. **Given** preview token, **When** cap changes then confirm, **Then** `409 stale_preview`.

---

### User Story 4 — Manager write-off card UI (Priority: P2)

Manager Financial Settings shows new card between rounding and discount-cap with locked Persian, dependency, validation, toast.

**Independent Test**: jsdom / Playwright against AC-11 / MI-14.

**Acceptance Scenarios**:

1. **Given** Manager panel, **When** inspect triggers, **Then** order Rounding → Write-Off Cap → Discount Cap.
2. **Given** toggle OFF, **When** edit form, **Then** cap disabled + value kept + save without cap validation.
3. **Given** toggle ON and invalid money, **When** save, **Then** exact four error strings.

---

### Edge Cases

- Mixed Down clamp when `roundedWholeBill < walletToman`.
- `capToman = 0` with toggle ON vs toggle OFF with stored positive cap.
- GraceMinuteEnabled true/false overshoot tails still respect cap (MI-8).
- Operator role on both settings endpoints → `403`.
- Legacy `applyToWallet: true` cannot resurrect wallet rounding.
- Leading zero `05` rejected; single `0` accepted for cap.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST never round `BalanceOnly` (`Wallet`/`PcBalance`) payments (AC-1).
- **FR-002**: System MUST round CounterOnly session bills per live settings (AC-2).
- **FR-003**: System MUST keep buffet-only bills exact (AC-3).
- **FR-004**: System MUST implement Mixed BA-1 Option B whole-bill round + Wallet exact + counter absorb/clamp (AC-5).
- **FR-005**: Rounding settings MUST never enable wallet rounding; Manager UI MUST match locked cleanup/helper (AC-4).
- **FR-006**: System MUST persist and enforce PC overshoot write-off cap settings (AC-6..AC-8).
- **FR-007**: System MUST compose cap with O17 / BA-2 Option A, grace, add-ons, and Rule 1 rounding (AC-9).
- **FR-008**: Bill/preview/confirm/invoice/reports MUST agree; stale cap → `409 stale_preview` (AC-10).
- **FR-009**: Manager UI MUST add `بخشش اضافه‌زمان PC` with verbatim copy and placement (AC-11).
- **FR-010**: Money logic MUST live in Billing/services; TDD red→green; PackageRemoval\* pass (AC-12, G1–G5).

### Key Entities

- **PaymentRoundingPolicy / PaymentRoundingResult**: Whole-bill rounding decision by mode.
- **BranchRoundingEntity**: Existing rounding singleton (wallet flags forced inert for wallet rounding).
- **BranchMemberSettingsEntity**: Gains `PcOvershootWriteOffEnabled`, `PcOvershootWriteOffCapToman`.
- **AccountSettlement result**: WriteOffToman, DiscountToman, MoneyConsumedToman, billed overshoot excess.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: All E1–E18 oracles pass with independent assertions + conservation where money moves.
- **SC-002**: Zero path overlap with PR #112 forbid list; ≤1 migration after `011S51RoundingSettings`.
- **SC-003**: 100% locked mutants KILLED (G4) after implement.
- **SC-004**: Every user-visible Persian string equals ui-ux-copy verbatim (G5).
- **SC-005**: `PackageRemoval*` tests remain passing without skip/loosen.

## Assumptions

- Criteria + ui-ux-copy are the only requirement sources for this Stage 1 kit.
- `PackageRemoval*` remain untouched unless an intentional oracle update is forced by BA-2 (prefer prove via new tests; keep PackageRemoval green).
- Concrete mutant list is finalized in plan § Verification for review lock before Stage 3.
- Stage 1 produces local commit only — no push / no PR.
