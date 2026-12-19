# Tasks: S51-11 Settlement wiring + preview == confirm (GameClub.Server)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (+ [mutants.md](./mutants.md) once review locks M-01..M-NN)  
**Branch**: `cursor/s51-11-settlement-rounding-wiring`  
**Rule**: TDD — **RED tests first**, then green. DDD — money rules in Billing + Server services; **zero** business logic in controllers. Never weaken/skip tests. Zero migrations / wwwroot / `KioskPcPrepaidService` / PackageRemoval* / Billing (unless blocker STOP).

**Clarify locked**: Q1–Q8 = A, PC-1 = A (`ask-jj45mm`, 2026-12-19 17:26 Asia/Tehran).

**Base**: Stage-1 `0b273769…` / main `460da4e0…`.

---

## Phase 0 — Pre-implement gate

- [ ] T000 Confirm **review** has locked concrete mutants (`mutants.md` / `/workspace/briefs/s51-11/mutants.md`) from [plan.md](./plan.md) § Verification & mutant-readiness
- [ ] T001 Confirm coordinator wrote `APPROVED: implement specs/016-s51-11-settlement-rounding-wiring`
- [ ] T002 Confirm branch tip still descends from `460da4e07f6384f13f7de5272ba6e26f7a68dc8d` / Stage-1 `0b273769e7c5ef7b6822b9c825c6da9927130a69` (rebase only if coordinator asks)

**Checkpoint**: Do not edit `src/**` or `tests/**` before T000–T001.

---

## Phase 1 — RED tests (failing behavioural coverage; no product green yet)

**Purpose**: Encode E1–E20 and C1–C13 as failing Server tests first.

### T1 New S51-11 HTTP / unit suite

File: `tests/GameClub.Server.Tests/S51_11_SettlementRoundingWiringTests.cs` (split token tests into `S51_11_PreviewTokenTests.cs` only if file size warrants)

- [ ] T010 [P] [US1] RED E1 console all-cash preview/confirm collectible 95,000 + PaymentLine 95,000
- [ ] T011 [P] [US1] RED E2 full wallet 91,667 → collectible 95,000; wallet ledger −95,000
- [ ] T012 [P] [US1] RED E3 wallet raw 4,999 exact; E4 == WalletMin with Step=10_000 → 10,000; E5 WalletMin=10_000 raw 6,000 exact
- [ ] T013 [P] [US1] RED E6 ApplyToWallet=false balance-only exact 49,500; E7 Enabled=false exact 91,667
- [ ] T014 [P] [US1] RED E8 mixed 149,850 → 150,000 (W50,001 + Cash 99,999); E9 ApplyToWallet=false mixed 12,000 → 15,000 (not 16,000)
- [ ] T015 [P] [US1] RED E10/E11 mixed under WalletMin exact (3,000 / 4,000)
- [ ] T016 [P] [US1] RED E18 live Step PUT mid-session → collectible uses new step (not snapshot)
- [ ] T017 [P] [US1] RED E19 PC member session preview collectible 20,000 == confirm Invoice.Collectible (M2)
- [ ] T018 [P] [US2] RED E17 stale previewToken → 409 `stale_preview`, Extras four keys, zero invoice/wallet writes; omitted token confirms
- [ ] T019 [P] [US2] RED E20 buffet-only preview==confirm; nested `bill.previewToken`; stale 409; omitted token OK
- [ ] T020 [P] [US3] RED E12 PO-3 W49,500 → PaymentLine 50,000 + Real/Gift + ledger −50,000; E13 W49,499 → 400 with rounded payable, zero DB
- [ ] T021 [P] [US3] RED E14 short remainder cash (W49,700+C300); E15 debt allowed (`settleShortRemainderAsDebt=true`); E16 debt forbidden → 400
- [ ] T022 [P] RED C10 rejected allocation still surfaces rounded collectible/rounding on preview or error body
- [ ] T023 [P] RED unit: `ComputePreviewToken` deterministic; settings or unrounded change flips token
- [ ] T024 [P] RED Q8: bill open / GetBillDetail empty-tender collectible uses live CounterOnly (changes after Enabled/Step PUT)

### T2 Intentional pre-S51-11 oracle flips (Q5=A) — edit asserts so they FAIL on current main wiring, then pass after green

- [ ] T030 [US1] RED update `WalletLoyaltyFixRound1Tests.round1_b1_bill_preview_matches_planned_wallet_payable` expect **95_000**
- [ ] T031 [US1] RED update `S51_09_RoundingSettingsPaymentRegressionTests.defaults_and_non_default_flags_leave_bill_amounts_unchanged` to assert `Enabled=false` → exact (live flags)

### T3 Guardrails (document in test comments / separate facts as needed)

- [ ] T040 Confirm `PackageRemoval*` not modified (status check in Phase 5)
- [ ] T041 Confirm no edits planned under `wwwroot/operator/**` or `KioskPcPrepaidService.cs`

**Checkpoint**: Targeted filter on new S51_11_* (+ T030/T031) shows **failures** for the right reasons before Phase 2.

---

## Phase 2 — GREEN foundation (helpers; still allow-list)

- [ ] T100 Map `RoundingSettingsDto` → `PaymentRoundingPolicy` + `ComputePreviewToken` (canonical `v1` string per plan) in `src/GameClub.Server/Services/RoundingSettingsService.cs`
- [ ] T101 [P] Add `stale_preview` catalog entry in `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` reusing Persian from `:122`; keep `stale_rounding_preview` (Q6/PC-1)
- [ ] T102 [P] Add `src/GameClub.Server/Operator/CounterPaymentRecording.cs` — PaymentLine + Real/Gift from `AllocationResult.Tenders` (lift-aware)
- [ ] T103 [P] Add `src/GameClub.Server/Operator/WalletShortRemainderSupport.cs` (or inline equivalent) — debt flag gate + shortRemainder exposure helpers

**Checkpoint**: Helpers compile; token unit tests from T023 may start going green; HTTP E-table still red.

---

## Phase 3 — GREEN domain wiring (US1 live engine + preview==confirm)

- [ ] T200 Inject `RoundingSettingsService` into `BillCalculator`; all Compute*/open paths call `GetLiveAsync` → policy (C2, Q8)
- [ ] T201 Update `MemberBillComposer.Compute` / `ComputeBuffetOnly` to take `PaymentRoundingPolicy`; use unified `Collect` / CounterOnly; fix PC no-tender M2 branch; stop legacy `rates.Rounding` payment Collect
- [ ] T202 Wire open / `GetBillDetailAsync` / close-settle through live CounterOnly collectible (Q8)
- [ ] T203 Session `PreviewBillAsync`: emit top-level `previewToken`, `shortRemainderToman`, `allowWalletShortBalanceDebt` (Q7)
- [ ] T204 Buffet `PreviewBuffetOnlyBillAsync`: emit same three keys on nested `bill` (Q7)
- [ ] T205 Confirm session + buffet: optional token compare → 409 Extras before mutation (Q1); omitted token proceeds
- [ ] T206 `ValidatePayments` PO-3 lift accept/reject (E12/E13); short-remainder cash path (E14)
- [ ] T207 Confirm + `settleShortRemainderAsDebt` debt path + AllowDebt gate (E15/E16) via WalletShortRemainderSupport
- [ ] T208 `SessionCloser.CreateInvoiceAsync` / Finalize* use CounterPaymentRecording for lifted lines; `ApplyWalletPaymentsAsync` sees lifted allocation

**Checkpoint**: E1–E16, E18–E19 HTTP tests green; E17/E20 green; T030/T031 green.

---

## Phase 4 — GREEN thin controller DTO (DDD)

- [ ] T300 Extend `ConfirmRequest` with `string? PreviewToken = null`, `bool SettleShortRemainderAsDebt = false` in `OperatorControllers.cs`
- [ ] T301 Pass token + debt flag from `ConfirmBill` / `ConfirmBuffetOnly` into services — **no** rounding/allocation logic in controller

**Checkpoint**: Untouched `{ payments }` confirm still works (C11); debt/token optional fields bind.

---

## Phase 5 — Build, full test, newline, allow-list

- [ ] T400 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` — 0 warnings / 0 errors
- [ ] T401 `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~S51_11"` green
- [ ] T402 `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~WalletLoyaltyFixRound1Tests|S51_09_RoundingSettingsPaymentRegressionTests"` green
- [ ] T403 `scripts/agent/test.sh all` (net10.0) green; **PackageRemoval*** still 59/59 and untouched in diff
- [ ] T404 `git diff --name-only` allow-list only (plan product/tests/specs); LF + trailing newline on new files
- [ ] T405 Zero edits: `KioskPcPrepaidService.cs`, `wwwroot/operator/**`, `Migrations/**`, `Entities.cs` schema, `GameClub.Billing/**` (unless documented blocker)

---

## Phase 6 — Mutant kill (after review lock)

- [ ] T500 Apply locked M-01..M-NN from mutants.md against allow-listed Server code only
- [ ] T501 Record kill evidence (which test fails each mutant); all mutants killed
- [ ] T502 Re-run T401–T403 after mutant tooling restored

---

## Phase 7 — Stop / handoff

- [ ] T600 Diff summary + criteria C1–C13 checklist in PR description draft (local only until push approved)
- [ ] T601 **HARD STOP**: no push / no PR unless coordinator explicitly lifts Stage-3 stop
- [ ] T602 Ready for S51-13/14 UI to consume `previewToken` / short-remainder fields; S51-12 owns over-tender/write-off

---

## Dependencies & execution order

```text
T000–T002 (gate)
    → Phase 1 RED (T010–T041, T030–T031)
        → Phase 2 helpers (T100–T103)
            → Phase 3 services/composer (T200–T208)
                → Phase 4 controllers (T300–T301)
                    → Phase 5 verify (T400–T405)
                        → Phase 6 mutants (T500–T502)
                            → Phase 7 stop (T600–T602)
```

- Within Phase 1, tasks marked **[P]** may be authored in parallel (same new test file or split files).
- T030/T031 may be authored with Phase 1 but must remain RED until Phase 3 green.
- Do not start T200 before T010–T024 exist and fail.

---

## Explicit non-goals in these tasks

- `KioskPcPrepaidService.cs` edits (Q4=A)
- `wwwroot/operator/**` / Lane 1 UI
- EF migrations / schema
- Over-tender cash change & write-off (S51-12)
- Invented Persian (PC-1 reuses existing)
- Billing engine changes (S51-10 already merged)
- Push / PR without coordinator approval
