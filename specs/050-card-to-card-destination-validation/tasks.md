# Tasks: Card-to-card destination card validation (Issue #6)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/card-to-card-destination-validation`  
**Status**: Stage 2 complete — Stage 3 implement only after explicit `APPROVED: implement 050-card-to-card-destination-validation`. **NO PR** this turn.  
**Rule**: **FULL Money gate**. TDD — **RED tests first** on base `daf6016d`, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. Zero regex/source-text proofs. Zero invented Persian. Zero `OperatorControllers.cs` / `OperatorMemberServices.cs` / `wwwroot/**` / migrations / `PackageRemoval*`.

Cover **AC-1..AC-14**; kill reachable **MI-1..MI-13**.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement 050-card-to-card-destination-validation` (parent GO) before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list in `plan.md` / `spec.md`; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** + **Q1=B / Q2=A / Q3=A** + `@Ui/Ux` Persian still hold
- [ ] T003 [P] Confirm base SHA `daf6016d2efe85b1a91268ae214e42ddbb7737a9` ancestry; ground-truth pins still match (`BuildPaymentLines` no dest check; payment_lines FK; `ValidatePayments` no dest rules; ConfirmBill/ConfirmBuffetOnly thin)
- [ ] T004 [P] Confirm fence never includes `OperatorControllers.cs`, `OperatorMemberServices.cs`, `wwwroot/**`, migrations, `AppDbContext` model, `PackageRemoval*`
- [ ] T005 [P] Confirm locked codes + Persian verbatim for catalog paste (spec § Clarifications)

**Checkpoint**: Implement unlocked; fence + Q locks confirmed. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`. Operator via `CreateOperatorClientAsync()`; Manager for `PUT /api/operator/destination-cards/{id}` seed. Assert HTTP status + JSON `code` + `message` (catalog Persian) + invoice/payment_lines counts. Inactive card: insert via `AppDbContext` (`IsActive=false`). No sleeps/retries. No source-regex.

**Files**:
- `tests/GameClub.Server.Tests/CardToCardDestinationValidationTests.cs` (NEW)
- `tests/GameClub.Server.Tests/CardToCardDestinationValidationUnitTests.cs` (NEW)

### US1 — Missing / blank → 400 `destination_card_required`

- [ ] T1.1 [US1] **AC-1**: Bill confirm CardToCard omit/null `destinationCardId` → **400** `destination_card_required` + Persian `کارت مقصد را انتخاب کنید.`; 0 invoices/payment_lines; session still awaiting payment (**MI-1**, **MI-3**, **MI-11**) — **must RED on base** (success today)
- [ ] T1.2 [P] [US1] **AC-2**: Bill confirm `destinationCardId=""` and `"   "` → **400** `destination_card_required` (**MI-2**) — **RED on base**
- [ ] T1.3 [P] [US1] **AC-8**: Buffet-only confirm CardToCard missing → **400** `destination_card_required`; nothing saved (**MI-10**) — **RED on base**
- [ ] T1.4 [P] [US1] **Unit**: `BuildPaymentLines` CardToCard null/`""`/`"  "` throws `ApiException` 400 `destination_card_required` (**AC-13**) — **RED on base**

### US2 — Unknown / inactive → 400 `destination_card_invalid`

- [ ] T1.5 [US2] **AC-3**: Bill confirm CardToCard `destinationCardId="bogus-no-row"` → **400** `destination_card_invalid` + Persian `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.`; never **500**; 0 invoices/payment_lines (**MI-4**, **MI-6**, **MI-11**) — **must RED on base** (500 today)
- [ ] T1.6 [P] [US2] **AC-4**: Seed inactive card via DB; bill confirm with that id → **400** `destination_card_invalid`; nothing saved (**MI-5**) — **RED on base** (would succeed via FK today)
- [ ] T1.7 [US2] **AC-7**: Multi-tender Cash + CardToCard missing/invalid → **400**; 0 invoices/payment_lines (**MI-9**) — **RED on base** for missing arm
- [ ] T1.8 [P] [US2] **AC-9**: Buffet-only confirm unknown/inactive → **400** `destination_card_invalid`; nothing saved (**MI-10**) — **RED on base** for unknown

### US3 — Happy path + non-C2C + baselines

- [ ] T1.9 [US3] **AC-5**: Manager seeds active `card-a`; bill confirm CardToCard with `card-a` → success; payment line Pending; `DestinationCardId=="card-a"` (**MI-13**) — may already green on base; keep as regression
- [ ] T1.10 [P] [US3] **AC-6**: Confirm with `" card-a "` → success; stored id `"card-a"` (**MI-7**) — **RED on base** if untrimmed stored / FK miss
- [ ] T1.11 [P] [US3] **AC-10**: Cash confirm without destination → success unchanged (**MI-8**)
- [ ] T1.12 [P] [US3] **AC-11**: Cash line with spurious `destinationCardId` does not newly 400 solely for that field (**MI-8** / BC-4)
- [ ] T1.13 [P] [US3] **AC-14 baseline**: confirm existing `Pr5ReviewRound2Tests` b3a / shift C2C helpers still present; do not edit their expectations
- [ ] T1.14 [P] [US3] **Unit**: non-CardToCard `BuildPaymentLines` with null destination does not throw destination codes (**AC-11**)

**Checkpoint**: Phase 1 tests exist; **AC-1, AC-2, AC-3, AC-8 (and buffet unknown AC-9) fail for the right reasons on base**. No Skip. No product green yet. Record RED evidence (log path / filter).

---

## Phase 2 — GREEN product (allow-list only)

**Allow-list**: `CounterPaymentRecording.cs`, `OperatorBillService.cs` (destination validation only), `DomainServices.cs` (`SessionCloser` finalize / `CreateInvoiceAsync` only), `BillingExceptionUserMessages.cs`, plus Phase 1 test files. **Never** `OperatorControllers.cs` / `OperatorMemberServices.cs` / `wwwroot/**`.

- [ ] P2.1 Add `["destination_card_required"]` and `["destination_card_invalid"]` to `BillingExceptionUserMessages` with **exact** locked Persian (**Q1 = B**, **MI-11**)
- [ ] P2.2 In `CounterPaymentRecording.BuildPaymentLines`: for CardToCard inputs, reject null/empty/whitespace with `destination_card_required`; otherwise Trim and assign trimmed id on built lines (**Q3 = A**, **MI-1**, **MI-2**, **MI-7**, **MI-12** — cover all three build branches)
- [ ] P2.3 In `SessionCloser.CreateInvoiceAsync` (preferred chokepoint) and/or `OperatorBillService` before finalize: for each CardToCard payment, ensure trimmed id exists with `IsActive==true` else throw `destination_card_invalid` **before** `SaveChangesAsync` (**MI-4**, **MI-5**, **MI-10**)
- [ ] P2.4 Do **not** apply destination rules to non-CardToCard methods (**Q3 / BC-4**, **MI-8**)
- [ ] P2.5 Do **not** touch controllers, wallet/`OperatorMemberServices`, migrations, AppDbContext model, wwwroot, PackageRemoval* (**AC-12**, **Q2 = A**)
- [ ] P2.6 All T1.* green; T1.13 existing suites green unmodified
- [ ] P2.7 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "CardToCardDestinationValidation|Pr5ReviewRound2"` green; Release `-warnaserror` 0W/0E
- [ ] P2.8 Diff fence: only Stage 3 allow-list + specs; CRLF=0; trailing LF; no new `Skip=`

**Checkpoint**: AC-1..AC-14 green through real HTTP/DB + units; forbidden files untouched.

---

## Phase 3 — Mutants (reachable MI-*)

Apply one at a time on Stage 3 head; named RED behavioural test; restore; `git status --short` clean.

- [ ] V1 **MI-1** Drop blank check → RED on T1.1 → restore → GREEN
- [ ] V2 **MI-2** Treat whitespace as valid/invalid-wrong → RED on T1.2 → restore → GREEN
- [ ] V3 **MI-3** Wrong code/status for missing → RED on T1.1 → restore → GREEN
- [ ] V4 **MI-4** Drop existence lookup → RED on T1.5 (500 or success) → restore → GREEN
- [ ] V5 **MI-5** Lookup without `IsActive` → RED on T1.6 → restore → GREEN
- [ ] V6 **MI-6** Wrong invalid code → RED on T1.5/T1.6 → restore → GREEN
- [ ] V7 **MI-7** Skip Trim / store untrimmed → RED on T1.10 → restore → GREEN
- [ ] V8 **MI-8** Apply required rule to Cash → RED on T1.11/T1.12 → restore → GREEN
- [ ] V9 **MI-9** Allow partial invoice on multi-tender → RED on T1.7 → restore → GREEN
- [ ] V10 **MI-10** Buffet path skips validation → RED on T1.3/T1.8 → restore → GREEN
- [ ] V11 **MI-11** Wrong/missing catalog Persian → RED on T1.1/T1.5 message assert → restore → GREEN
- [ ] V12 **MI-12** Blank check only on one BuildPaymentLines branch → RED on unit covering other branch → restore → GREEN
- [ ] V13 **MI-13** Break Pending/id on happy path → RED on T1.9 → restore → GREEN
- [ ] V14 Record kill evidence for all reachable MIs; full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0

**Checkpoint**: All reachable MIs killed behaviourally; no regex proofs; zero survivors on app/product code.

---

## Phase 4 — Polish / CI gate

- [ ] T3.1 [P] Confirm no edits to `OperatorControllers.cs` / `OperatorMemberServices.cs` / `wwwroot/**`
- [ ] T3.2 [P] Confirm catalog Persian matches locked strings exactly; zero invented copy elsewhere
- [ ] T3.3 [P] Confirm zero migrations / AppDbContext model changes
- [ ] T3.4 [P] Confirm no new `Skip=`; CRLF=0; no source-regex AC proofs
- [ ] T3.5 **AC-14 / SC-006**: Exact-SHA `ci.yml` all jobs green on the Stage 3 PR HEAD (merge gate — later)
- [ ] T3.6 Final `git diff --name-only daf6016d...HEAD` ⊆ Stage 3 allow-list + specs
- [ ] T3.7 Stop before merge until parent GO; do **not** write implement approval token yourself

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN); **AC-1 / AC-3 / AC-8 red on base are mandatory**.
- P2.1–P2.4 before P2.6.
- Phase 3 mutants only after green.
- Tasks marked [P] may run in parallel when independent.

## Implementation strategy

1. Gate → RED missing + unknown (bill + buffet) + unit blank/trim on base.
2. GREEN catalog + recording blank/trim + finalize active lookup.
3. Kill reachable MI-*; full test run; exact-SHA CI when PR opened; wait for PR GO.
