# Tasks: Wallet-Rounding Removal + PC Overshoot Write-Off Cap (Lane 1)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (+ `mutants.md` once review locks M-01..M-14)  
**Branch**: `cursor/wallet-rounding-writeoff-cap`  
**Feature dir**: `specs/022-wallet-rounding-writeoff-cap`  
**Rule**: **TDD** — RED tests first, then GREEN. **DDD** — money/write-off/rounding in `GameClub.Billing` + Server services; **zero** business logic in controllers. Never weaken/skip/delete tests. **PackageRemoval\*** untouched and passing. **Target file fence** respected (zero PR #112 overlap; no `ServerApplication.cs`; no `GameClubWebApplicationFactory.cs`; ≤1 migration after `011S51RoundingSettings`). **Persian** only from `ui-ux-copy.md` verbatim.

**Clarify**: **0 open ambiguities** (`BA-1 = Option B`, `BA-2 = Option A` locked).

**Base**: `main` `47950599925036ab7707057bb370c47029346888`.

**Persian locked (must appear verbatim in UI tasks):**

- Helper: `فقط روی پرداخت‌های پیشخوان اعمال می‌شود؛ شامل کیف پول و فروش فقط بوفه نمی‌شود.`
- Card title: `بخشش اضافه‌زمان PC`
- Toggle: `فعال بودن بخشش اضافه‌زمان` / helper `اگر خاموش باشد، کل هزینهٔ اضافه‌زمان PC در فاکتور حساب می‌شود.`
- Cap: `سقف بخشش (تومان)` + helper from ui-ux-copy §2
- Errors: `مبلغ را وارد کنید.` / `مبلغ درست نیست؛ فقط رقم بنویسید.` / `مبلغ نباید با صفر شروع شود.` / `مبلغ نباید بیشتر از ۱۵ رقم باشد.`
- Buttons: `ذخیره` / `انصراف`
- Toast: `تنظیم بخشش اضافه‌زمان PC ذخیره شد.`
- Fallback: `کار انجام نشد. دوباره تلاش کنید.`

---

## Phase 0 — Pre-implement gate

- [ ] T000 Confirm **review** locked concrete mutants (`mutants.md` / bot store) from [plan.md](./plan.md) § Verification
- [ ] T001 Confirm coordinator wrote `APPROVED: implement specs/022-wallet-rounding-writeoff-cap`
- [ ] T002 Confirm branch tip descends from `47950599925036ab7707057bb370c47029346888` (rebase only if coordinator asks)
- [ ] T003 [P] Re-read allow-list / hard forbids in `plan.md`; working tree has **no** accidental `src/**` / `tests/**` edits from Stage 1

**Checkpoint**: Do not edit `src/**` or `tests/**` before T000–T001.

---

## Phase 1 — RED tests (failing behavioural coverage; no product green yet)

**Purpose**: Encode E1–E18 / AC-1..AC-12 as failing tests first.

### T1 Billing unit suite (new)

Suggested files: `tests/GameClub.Billing.Tests/WalletRoundingWriteOffCapTests.cs` (and/or split `PcOvershootWriteOffCapTests.cs`)

- [ ] T010 [P] [US1] RED E1–E3 BalanceOnly exact (`91,667` / `12,345` / `17,000`); roundingToman `0` regardless Enabled/step/direction (AC-1, MI-1)
- [ ] T011 [P] [US1] RED E4 CounterOnly `91,667` Step 5_000 Up → `95,000` / rounding `3,333` (AC-2, MI-2)
- [ ] T012 [P] [US1] RED E6 Mixed Up: raw `149,850`, Wallet `50,001` → bill `150,000`, Wallet exact `50,001`, counter `99,999`, rounding `+150` (AC-5 / BA-1 B)
- [ ] T013 [P] [US1] RED E7–E8 Mixed Down clamp: counter `0`; Wallet unchanged; effective rounding negative as criteria (AC-5, MI-2)
- [ ] T014 [P] [US3] RED E9–E10 cap: overshoot `3,000`/`7,000` with cap `5,000` → WriteOff/excess oracles + conservation (AC-7, MI-7)
- [ ] T015 [P] [US3] RED E11–E12: cap `0` enabled → WriteOff `0`; enabled false → WriteOff `0` preserves cap (AC-8, MI-5, MI-6)
- [ ] T016 [P] [US3] RED E13 BA-2 A oracle: WriteOff `5,000`, Discount `9,500`, net `85,500`, conservation (AC-9, MI-10)
- [ ] T017 [P] [US3] RED E14 GraceMinuteEnabled true/false same cap outcomes (AC-9, MI-8)

### T2 Server HTTP / integration suite (new)

Suggested: `tests/GameClub.Server.Tests/WalletRoundingWriteOffCapHttpTests.cs` — **do not** edit `GameClubWebApplicationFactory.cs`

- [ ] T020 [P] [US1] RED session preview/confirm BalanceOnly exact + CounterOnly round; preview==confirm (AC-1/AC-2)
- [ ] T021 [P] [US1] RED Mixed BA-1 B Up/Down clamp payment-line / ledger / receipt parity (AC-5)
- [ ] T022 [P] [US2] RED buffet-only preview/confirm never round when Enabled; O34 change vs exact (AC-3, MI-3)
- [ ] T023 [P] [US2] RED PUT rounding `applyToWallet: true` still never rounds wallet; Manager-only 403 Operator (AC-4, MI-4)
- [ ] T024 [P] [US3] RED GET/PUT `/api/operator/members/settings/pc-writeoff-cap` defaults, validation, preserve-on-disable, audit, Operator 403 (AC-6, MI-11, E17)
- [ ] T025 [P] [US3] RED bill/preview/confirm/invoice/report same writeOff/unrounded/collectible/discount after cap (AC-10, MI-9)
- [ ] T026 [P] [US3] RED E15 change cap mid-checkout with previewToken → `409 stale_preview`, 0 writes (AC-10, MI-12)

### T3 Panel UI tests (new jsdom / existing harness)

- [ ] T030 [P] [US2] RED Rounding card: no applyToWallet / walletMin / debt rows; helper exact locked string (AC-4, MI-13)
- [ ] T031 [P] [US4] RED write-off card placement after `رند کردن مبلغ` before `سقف مجموع تخفیف`; title `بخشش اضافه‌زمان PC` (AC-11)
- [ ] T032 [P] [US4] RED E18: toggle OFF → `aria-disabled="true"`, value kept, not validated; ON validates four exact errors; accepts `0` rejects `05`; toast/error verbatim (AC-11, MI-14)

### T4 Regression anchors

- [ ] T040 Confirm `PackageRemovalConservationTests` / `PackageRemovalDeletedTestReplacements` / Server `PackageRemoval*` **still green without edits** (or intentional oracle only if BA-2 forces — prefer new tests)
- [ ] T041 [P] Confirm O34 cash over-tender still covered by existing S51-12 tests (no weaken)

**Checkpoint**: Targeted filters show **failures** for the right reasons before Phase 2.

---

## Phase 2 — Foundational (migration + settings plumbing)

**⚠️ CRITICAL**: User-story money behaviour can start in parallel after RED exists, but API persistence needs this phase.

- [ ] T100 Add `PcOvershootWriteOffEnabled` (default `true`) + `PcOvershootWriteOffCapToman` (default `0`) on `src/GameClub.Server/Data/Entities/MemberEntities.cs`
- [ ] T101 Add **one** EF migration `*_PcOvershootWriteOffCap.cs` (+ Designer + `AppDbContextModelSnapshot.cs`) after `20261218221559_011S51RoundingSettings` — **no** second migration
- [ ] T102 [P] `MemberSettingsMapper.cs` map cap settings into settle inputs
- [ ] T103 [US3] `OperatorMemberServices.cs`: Manager-only Get/Update write-off cap; validate when enabled; preserve cap when disabled; audit before/after (AC-6)
- [ ] T104 [US3] `OperatorMemberControllers.cs`: thin `GET/PUT settings/pc-writeoff-cap` only — **no** money logic (DDD)

**Checkpoint**: Migration applies cleanly; Operator 403 / Manager round-trip red tests can turn green for AC-6.

---

## Phase 3 — User Story 1 GREEN — Counter-only / never wallet / Mixed BA-1 B

**Goal**: AC-1, AC-2, AC-5  
**Independent Test**: T010–T013, T020–T021

- [ ] T200 [US1] `PaymentRounding.Round` in `src/GameClub.Billing/PaymentRounding.cs`: BalanceOnly always exact; Mixed rounds on Enabled only; CounterOnly unchanged (MI-1/MI-2)
- [ ] T201 [US1] `Payments.cs` allocator: Wallet exact on Mixed; counter absorbs delta; clamp ≥ 0; no BalanceOnly PO-3 lift from rounding (AC-1/AC-5)
- [ ] T202 [US1] `MemberBillComposer.cs` / `OperatorBillService.cs`: session paths use live policy; preview==confirm for E4/E6–E8
- [ ] T203 [P] [US1] `WalletShortRemainderSupport.cs` only if needed so uplift-debt never triggers without uplift

**Checkpoint**: US1 Billing+Server green.

---

## Phase 4 — User Story 2 GREEN — Buffet exact + Rounding cleanup

**Goal**: AC-3, AC-4  
**Independent Test**: T022–T023, T030

- [ ] T300 [US2] `MemberBillComposer.ComputeBuffetOnly` + `OperatorBuffetServices.cs`: force exact (never round) (MI-3)
- [ ] T301 [US2] `RoundingSettingsService.cs`: never enable wallet rounding even if `applyToWallet: true` (MI-4); keep Manager-only + audit
- [ ] T302 [P] [US2] Thin `OperatorRoundingSettingsController.cs` only if DTO projection requires
- [ ] T303 [US2] `wwwroot/operator/app.js` (+ `index.html` if needed): remove wallet/walletMin/debt rows; set helper to locked string (MI-13)

**Checkpoint**: US2 green; Rounding card matches ui-ux-copy §1.

---

## Phase 5 — User Story 3 GREEN — Write-off cap + BA-2 + surfaces

**Goal**: AC-6..AC-10, AC-12  
**Independent Test**: T014–T017, T024–T026

- [ ] T400 [US3] `Accounts.cs` `AccountSettlement.Settle` / write-off path: enforce enabled/cap; MI-5..MI-8; conservation
- [ ] T401 [US3] BA-2 A / O17: discount on post-write-off collectible gross only (E13, MI-10)
- [ ] T402 [US3] `CustomerAccounts.cs` / `Invoicing.cs` / `MemberBillComposer.cs`: billed excess in `UnroundedPayableToman`; never debit past PC positive balance (MI-9)
- [ ] T403 [US3] `RoundingSettingsService.ComputePreviewToken` (or bill-service wrapper): include write-off cap fields (MI-12)
- [ ] T404 [US3] `OperatorBillService.cs`: live read at preview/confirm inside existing locks; surface parity AC-10; stale → `409`

**Checkpoint**: US3 green; PackageRemoval\* still green (T040).

---

## Phase 6 — User Story 4 GREEN — Manager write-off card UI

**Goal**: AC-11  
**Independent Test**: T031–T032

- [ ] T500 [US4] `index.html`: insert write-off trigger **after** `رند کردن مبلغ` **before** `سقف مجموع تخفیف` with title `بخشش اضافه‌زمان PC`
- [ ] T501 [US4] `app.js`: switch + Kind=Money cap; helpers/labels/errors/toast/fallback **verbatim**; OFF → `aria-disabled="true"`, keep value, skip validation (MI-14)
- [ ] T502 [P] [US4] `styles.css` only if needed for card spacing parity with Rounding

**Checkpoint**: US4 panel tests green.

---

## Phase 7 — Polish, full verify, fence check

- [ ] T600 `scripts/agent/build.sh src/GameClub.Billing/GameClub.Billing.csproj` — 0 warnings / 0 errors
- [ ] T601 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` — 0 warnings / 0 errors
- [ ] T602 Targeted Billing filter green (new suites + PackageRemoval\*)
- [ ] T603 Targeted Server filter green (new suites + PackageRemoval\*)
- [ ] T604 `scripts/agent/test.sh all` (net10.0) green; zero new `Skip =`
- [ ] T605 `git diff --name-only` allow-list only; **CRLF=0**; trailing LF OK
- [ ] T606 Zero edits: Kiosk*, `ServerApplication.cs`, `DomainServices.cs`, `SessionInternetSupport.cs`, `GameClubWebApplicationFactory.cs`, `.github/**`
- [ ] T607 Confirm ≤1 new migration after `011S51RoundingSettings`
- [ ] T608 Kill locked mutants M-01..M-14 (G4)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 0**: Blocks all product edits
- **Phase 1 RED**: No product green; can author all tests
- **Phase 2**: Migration/API foundation for US3/US4
- **Phase 3 (US1)**: After RED; Billing-first
- **Phase 4 (US2)**: After/parallel US1 once Rounding service touch planned
- **Phase 5 (US3)**: Needs Phase 2; Settle after/with US1 oracles
- **Phase 6 (US4)**: Needs Phase 2 API
- **Phase 7**: After all desired stories

### User Story Dependencies

- **US1 (P1)**: Independent after RED
- **US2 (P1)**: Independent; shares RoundingSettings with US1
- **US3 (P1)**: Needs migration/API; composes with Rule 1 rounding
- **US4 (P2)**: Needs API; UI only

### Within Each Story

- Tests MUST fail before implementation
- Domain/Billing before Server services before thin controllers before `wwwroot`
- Story complete before claiming next priority done

### Parallel Opportunities

- T010–T017 parallel; T020–T026 parallel; T030–T032 parallel
- After Phase 2: US1 Billing vs US3 Settle can parallel if no file clash on `Accounts.cs` / `PaymentRounding.cs`
- UI T500–T502 parallel with Settle once API contract stable

---

## Implementation Strategy

### MVP First (US1 + US2)

1. Phase 0–1  
2. Phase 3 US1 + Phase 4 US2  
3. Validate E1–E8, E16, buffet exact, Rounding UI cleanup  

### Incremental Delivery

1. Add Phase 2 + Phase 5 (write-off cap + BA-2 + stale token)  
2. Add Phase 6 Manager card  
3. Phase 7 full gate + mutants  

### Notes

- [P] = different files, no dependencies  
- [USx] maps to spec user stories  
- Invented Persian = defect  
- Stop at checkpoints to validate independently  
- **HARD STOP**: no push / no PR in Stage 1; Stage 3 waits for APPROVED + mutant lock
