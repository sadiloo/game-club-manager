# Tasks: S51-03 strict-money follow-ups (Issue #91)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-03-strict-money-followups`  
**Status**: Stage 1 Spec Kit complete — **STOP before implement**. Stage 3 requires parent GO.  
**Rule**: TDD — **RED** AC-1/AC-2 (`windowKind` null/omitted → problem+json on base) + AC-9 (`ParsePaymentWires(null)` throws) first, then **GREEN** product hunks (F-1/F-2/F-4 per **OC-1..OC-4**), then F-3 coverage (**OC-5**) + mutants hygiene (**OC-6**).

**Stage 1 fence (this commit)**: ONLY `specs/041-s51-03-strict-money-followups/**`.

**Stage 3 fence**:
- `src/GameClub.Server/Controllers/OperatorMemberControllers.cs` — `BirthdaySettingsBody.WindowKind` `:145` only
- `src/GameClub.Server/Operator/OperatorMemberServices.cs` — `windowKind` param `:683` only (if needed)
- `src/GameClub.Server/Controllers/OperatorPcRatesController.cs` — F-2 only
- `src/GameClub.Server/Operator/OperatorStrictMoneyJson.cs` — add PC-rate helpers only
- `src/GameClub.Server/Operator/OperatorBillService.cs` — `ParsePaymentWires` `:551–556` only
- `tests/GameClub.Server.Tests/S51_03_*.cs` (existing + optional new)
- `specs/009-s51-03-strict-money-input/mutants.md` + `mutant-kill-report.md`
- `specs/041-s51-03-strict-money-followups/**`

**Forbidden**: Lane 2 `*TestDatabase*` / leftover-gate / factory / `.github/**` / `specs/003-forms-s51-01-testdb/**` / `scripts/**` CI helpers; `wwwroot/**`; `BillingExceptionUserMessages.cs`; `ServerApplication.cs`; `OperatorBuffetServices.cs`; `OperatorControllers.cs`; `RoundingSettings*` / `S51_09_*`; any other `src/**`/`tests/**`; `Skip =`; weakened asserts; `anchor` nullability change.

Specs-only push this stage; **no PR**. Cover **AC-1..AC-11**, **OC-1..OC-6**, mutants **MI-A*** / **T-F***. Gate: **FULL / `speed-1`**.

---

## Phase 0 — Gate (before any src/test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/041-s51-03-strict-money-followups` (or parent GO) before writing product/test code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental Lane 2 / `wwwroot/**` / `.github/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** + **OC-1..OC-6** still hold; criteria sha256 `6c0e5a9e57aadde8fd8e2a4d16ecc4a56907724459987a2cb9e15135bdeb4af7`; frozen mutants sha256 `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`
- [ ] T003 [P] Confirm base SHA `9cd993d3e2515c8832be54551d75d626cd97431a` ancestry; reconfirm `WindowKind` `:145` non-nullable; `ValidatePcRate` `:81–82`/`:121–127`; `ParsePaymentWires` `:551–556`; helpers on controller; Lane 2 / wwwroot overlap 0

---

## Phase 1 — RED (product proofs on base)

**Purpose**: Prove F-1 binder shape and F-4 null throw on unfixed code. Test additions only in this phase (product still broken). Prefer `agent/scratch/*` for DB-backed HTTP RED.

- [ ] T1.1 [US1] Add AC-1 HTTP: `windowKind: null` → expect 400 `invalid_policy` shape, not `problem+json`, DB/GET unchanged (expect **RED** on base: problem+json)
- [ ] T1.2 [US1] Add AC-2 HTTP: omitted `windowKind` → same `invalid_policy` shape (expect **RED** on base)
- [ ] T1.3 [US4] Add AC-9: `ParsePaymentWires(null)` returns empty list / does not throw (expect **RED**: `ArgumentNullException`)
- [ ] T1.4 [P] Capture RED evidence (assertion messages / scratch run ids); do **not** “fix” by accepting problem+json or “does not throw” alone
- [ ] T1.5 [P] Confirm existing S51_03 birthday/PC/payment tests still green on base where unchanged

**Checkpoint**: Deterministic RED on AC-1/AC-2/AC-9; no product edit yet.

---

## Phase 2 — GREEN product fixes (F-1, F-2, F-4)

**Allow-list hunks only.**

- [ ] T2.1 [US1] Apply F-1: `BirthdaySettingsBody.WindowKind` → `string?` (`:145`); adjust `UpdateBirthdaySettingsAsync` `windowKind` to `string?` if needed (**FR-001/002**, **OC-4**)
- [ ] T2.2 [US1] Re-run AC-1/AC-2 → **GREEN**; add/confirm AC-3 regressions (bad kinds, valid kinds, 403) still green
- [ ] T2.3 [US2] Add `OperatorStrictMoneyJson.ParseRequiredPcRate` / `ParseOptionalPcRate` (same semantics; **OC-2**)
- [ ] T2.4 [US2] Controller delegates to domain helpers; delete private Parse* methods; delete `ValidatePcRate` + calls `:81–82` (**OC-1**)
- [ ] T2.5 [US2] Add AC-5 direct helper tests (required/optional null/string/decimal/0/−1/valid) → **GREEN**
- [ ] T2.6 [US2] Confirm AC-4 PC HTTP outcomes unchanged (string→`invalid_money`; numeric ≤0→`invalid_rate`; offline null/pair; 403; success/audit)
- [ ] T2.7 [US4] Apply **OC-3**: `ParsePaymentWires(null)` returns empty list; signature nullable as needed
- [ ] T2.8 [US4] Re-run AC-9 → **GREEN**; existing `ParsePaymentWires_rejects_string_amount` still green

**Checkpoint**: F-1/F-2/F-4 green; product diffs only in fenced hunks.

---

## Phase 3 — F-3 test hardening (AC-6..AC-8, OC-5)

Production already rejects; add asserts. Re-confirm missing groups via grep before adding.

- [ ] T3.1 [US3] **AC-6**: top-up `giftToman` string `"5000"`, decimal `5000.5`, explicit `null` → 400 `invalid_money` shape; wallet/ledger unchanged; omitted still 0 (**T-F3-1**)
- [ ] T3.2 [US3] **AC-7**: birthday `percent` `"50"`/`10.5`/`null` → `invalid_cap` + verbatim message; `windowDays` `"1"`/`1.5`/`null` → `invalid_window_days` + verbatim message; settings unchanged (**T-F3-2**)
- [ ] T3.3 [US3] **AC-8** / **OC-5**: one string-token `invalid_money` + stored unchanged for each remaining group: `wallet/gift`; correction `newGiftToman`; opening-balance `realToman`/`giftToman`; debt-floor; operator-gift-cap `maxToman`; sale/buffet-only `customAmountToman`; bill preview; buffet-only preview/confirm; shift close both fields; game-title `nightHourlyToman` (**T-F3-3**)
- [ ] T3.4 [P] Confirm no edits outside allow-listed test files; no weakened existing asserts

**Checkpoint**: AC-6/7/8 killable; fence still clean.

---

## Phase 4 — Item 5 mutants hygiene (OC-6, AC-10)

- [ ] T4.1 [US5] Copy current `specs/009-s51-03-strict-money-input/mutants.md` → `mutant-kill-report.md` unchanged
- [ ] T4.2 [US5] Replace `mutants.md` with frozen table bytes from store/briefs (sha256 `f6762e69…`)
- [ ] T4.3 [P] Verify `sha256sum specs/009-…/mutants.md` == `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`

**Checkpoint**: AC-10 satisfied.

---

## Phase 5 — Preservation + local verify (AC-11)

- [ ] T5.1 [P] [US6] Confirm no existing assert deleted/weakened; 0 `Skip =`
- [ ] T5.2 [US6] `dotnet build tests/GameClub.Server.Tests -c Release -warnaserror` clean (nullable warnings included)
- [ ] T5.3 [US6] Local no-Postgres: `S51_03_StrictMoneyDomainTests` + new no-collection helper/null tests green
- [ ] T5.4 [US6] DB-backed `S51_03_*` via `agent/scratch/*` (never touch `:55432` / `gameclub_test*` / `gameclub_mig_test_*`)
- [ ] T5.5 [P] `scripts/agent/test.sh all` once at end (Linux net10.0) when safe

**Checkpoint**: AC-11 local/scratch green.

---

## Phase 6 — Mutants + CI fence (`speed-1`)

- [ ] V1 **MI-A1**: revert `WindowKind` to `string` → AC-1 red → revert → green
- [ ] V2 **MI-A2**: default null kind to `"birth_month"` → AC-1 DB red → revert → green
- [ ] V3 **MI-A3**: wrong code for null kind → AC-1 red → revert → green
- [ ] V4 **MI-A4**: drop `<= 0` in required helper → AC-5 red → revert → green
- [ ] V5 **MI-A5**: optional null mishandled → AC-5 red → revert → green
- [ ] V6 **MI-A6**: wrong code/boundary for positivity → AC-4/AC-5 red → revert → green
- [ ] V7 **MI-A7**: skip `ParseMoney` / legacy → AC-4 red → revert → green
- [ ] V8 **MI-A8**: null → synthetic / `invalid_money` → AC-9 red → revert → green
- [ ] V9 **MI-A9**: soften string-amount / null-element → existing+AC-9 red → revert → green
- [ ] V10 Confirm regression killers still green: `M-BDAY-KIND`, `M-RATE-LEGACY-PARSER`, `M-BILL-PAYMENT-SKIP`, `M-BINDER-REJECT`
- [ ] V11 **T-F1-1/2**, **T-F2-1/2**, **T-F3-1/2/3**, **T-F4-1**: confirm each kill intent → restore
- [ ] C1 Diff fence: only Stage 3 allow-list; **0** Lane 2 / `wwwroot/**` / `.github/**` / forbidden src
- [ ] C2 Grep: no Skip; no weakened asserts; no committed mutant; no UI copy churn; `ValidatePcRate` gone from controller
- [ ] C3 Trailing LF / `CRLF=0` on touched text files
- [ ] C4 `pull_request` CI: **5/5 green** on exact Stage 3 SHA → `speed-1`

**Checkpoint**: 0 app survivors; QA kills documented; fence clean; CI 5/5.

---

## Phase 7 — Polish / close

- [ ] T7.1 [P] Record RED→GREEN + mutant kill evidence as parent requires (bot store / PR body in implement stage)
- [ ] T7.2 [P] Reconfirm zero user-visible UI copy/design diff; `@Ui/Ux` not needed
- [ ] T7.3 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all src/test work.
- Phase 1 RED before Phase 2 GREEN.
- Phase 3 may follow GREEN (production already rejects; asserts may be authored after RED tests exist).
- Phase 4 (OC-6) independent of product but still Stage 3 only (not Stage 1).
- Phase 5 after all ACs present.
- Phase 6 after GREEN; C4 needs full PR CI; V* scratch then restore.
- **MI-A*** and **T-F*** are mandatory behavioural kills (empirical).

## Implementation strategy

1. Gate → RED AC-1/AC-2/AC-9 on base (scratch for HTTP).
2. GREEN: F-1 nullable WindowKind; F-2 helpers in `OperatorStrictMoneyJson` + delete Validate; F-4 empty list.
3. Add AC-6/7/8 OC-5 coverage; AC-3/4 regressions; OC-6 hygiene.
4. Mutants + fence + 5/5 CI.
5. Never commit mutants; never touch Lane 2 / `wwwroot/**` / forbidden files.

## Notes

- `RequireBirthdayWindowKind` already handles null — F-1 is binder reachability only.
- `ValidatePcRate` is called but redundant (**OC-1**); do not leave it “for safety”.
- `ParsePaymentWires(null)` must match empty-list semantics (**OC-3**), not invent `invalid_money`.
- `anchor: null` stays out of scope (**OC-4**).
- Linux: domain tests local; DB-backed via scratch/CI only.
