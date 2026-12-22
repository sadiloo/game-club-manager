# Implementation Plan: Card-to-card destination card validation (Issue #6)

**Branch**: `cursor/card-to-card-destination-validation` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/050-card-to-card-destination-validation/spec.md` (**AC-1..AC-14**; **0 open clarify questions**; locked **Q1=B / Q2=A / Q3=A** + `@Ui/Ux` Persian).

**Stage 2 only this push.** Stage 3 implement requires later explicit `APPROVED: implement 050-card-to-card-destination-validation`. **NO PR** this turn.

**Base**: `main` `daf6016d2efe85b1a91268ae214e42ddbb7737a9`.

**Clarify**: **0 open clarify questions**. Answers locked verbatim in spec § Clarifications. `clarify-questions.md` marked resolved.

## Summary

**FULL gate** (Money) for Issue #6 (PR #5 review D1). On base `daf6016d`, `CounterPaymentRecording.BuildPaymentLines` copies `DestinationCardId` with no check that a CardToCard tender chose a card or that the id names an active `destination_cards` row. Missing/blank → success; unknown → payment_lines FK → unhandled `DbUpdateException` → **500**.

Stage 3 (after explicit implement approval) will:

1. Reject CardToCard blank/whitespace `destinationCardId` with **400** `destination_card_required` (Persian locked).
2. `.Trim()` non-blank ids; look up `IsActive == true` in `destination_cards`; else **400** `destination_card_invalid`; store **trimmed** id on success (**Q3 = A**).
3. Cover **payment_lines only**: session bill confirm + buffet-only confirm via `CounterPaymentRecording` + `OperatorBillService` / `SessionCloser` (**Q2 = A**).
4. Add catalog entries for both codes; add behavioural HTTP + unit tests; TDD RED on base first.
5. Kill reachable Money mutants with zero survivors; no migration; fence OFF controllers / wallet / wwwroot.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 |
| Primary types | `CounterPaymentRecording.BuildPaymentLines`, `OperatorBillService` / `SessionCloser.CreateInvoiceAsync`, `BillingExceptionUserMessages` |
| Storage | Existing `destination_cards` + payment_lines FK — **no migration** |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory` / `[Collection("server")]`; DB-free unit tests for blank/trim |
| Target | Linux `ubuntu` net10 CI proves Server tests (HTTP + Postgres) |
| Gate profile | **FULL Money** — behavioural AC-1..AC-14 + reachable MI kill; TDD; exact-SHA CI |
| Constraints | Stage 2 = specs only; Stage 3 = allow-list only; zero controllers/wallet/wwwroot; zero invented Persian; zero regex proofs |
| Scale | Blank/trim in recording + async active lookup in finalize/service + 2 catalog lines + 2 new test files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **Q1 = B** | Codes `destination_card_required` / `destination_card_invalid` + locked Persian | Exact catalog keys; HTTP asserts use these codes |
| **Q2 = A** | payment_lines only (bill + buffet) | No `OperatorMemberServices.cs`; no wallet tests in this PR |
| **Q3 = A** | blank/whitespace → required; else Trim + active lookup; store trimmed; non-C2C unchanged | Recording stores trimmed; lookup uses trimmed; Cash/CardReader untouched |
| `@Ui/Ux` Persian | Verbatim two sentences | Catalog only those two messages |
| Clarify count | **0 open** | Implement AC text as locked |
| Lane fence | OFF controllers / wallet / wwwroot | Stage 3 allow-list below |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/050-*/**` only | PASS |
| Planned Stage 3 fence = allow-list; zero controllers / wallet / wwwroot / migrations | PASS |
| FULL Money: AC-1..AC-14 + reachable MI-* behavioural killers | PASS |
| TDD RED→GREEN (missing + unknown RED on base first) | PASS — tasks require RED first |
| DDD: logic in recording/service, not controller | PASS |
| Zero regex/source-text proofs; zero invented Persian | PASS |
| Stage 2 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/050-card-to-card-destination-validation/
├── spec.md                 # Feature spec + clarify (0 open; Q1=B Q2=A Q3=A)
├── clarify-questions.md    # Resolved roster
├── plan.md                 # This file
├── tasks.md                # Ordered TDD tasks + MI kill matrix
└── analyze.md              # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Operator/CounterPaymentRecording.cs
└── CardToCard blank/whitespace → destination_card_required; Trim; store trimmed id

src/GameClub.Server/Operator/OperatorBillService.cs
└── Optional: early destination validation hook shared with finalize (keep ValidatePayments amount rules)

src/GameClub.Server/Services/DomainServices.cs
└── SessionCloser.CreateInvoiceAsync (and/or Finalize*) — async active-card lookup before BuildPaymentLines / SaveChanges
   (single chokepoint for bill + buffet payment_lines)

src/GameClub.Server/Services/BillingExceptionUserMessages.cs
└── ["destination_card_required"] + ["destination_card_invalid"] locked Persian only

tests/GameClub.Server.Tests/
├── CardToCardDestinationValidationTests.cs       # NEW — HTTP + Postgres; bill + buffet
└── CardToCardDestinationValidationUnitTests.cs   # NEW — DB-free blank/trim BuildPaymentLines
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `CounterPaymentRecording.cs` | `OperatorControllers.cs` |
| `OperatorBillService.cs` (destination validation only) | `OperatorMemberServices.cs` / wallet top-up |
| `DomainServices.cs` (`SessionCloser` finalize / CreateInvoiceAsync only) | `wwwroot/**` |
| `BillingExceptionUserMessages.cs` (two locked entries) | `Data/Migrations/**`, `AppDbContext` model |
| New `CardToCardDestinationValidation*.cs` under Server.Tests | `PackageRemoval*`; editing unrelated test expectations |
| `specs/050-card-to-card-destination-validation/**` | Invented Persian; source-regex proofs; new `Skip=` |

**Structure decision** (normative sketch — Stage 3 implements):

```csharp
// CounterPaymentRecording.BuildPaymentLines — for each CardToCard input (before/while building lines):
//   if string.IsNullOrWhiteSpace(destinationCardId) → ApiException(400, "destination_card_required", ...)
//   else trimmed = destinationCardId.Trim(); store trimmed on PaymentLineEntity

// SessionCloser / OperatorBillService — before SaveChanges (shared for bill + buffet):
//   for each CardToCard payment with trimmed id:
//     if !await db.DestinationCards.AnyAsync(c => c.Id == trimmed && c.IsActive) →
//         ApiException(400, "destination_card_invalid", ...)
// Non-CardToCard: no new destination rules (Q3 / BC-4).
```

Persian catalog (exact):

```csharp
["destination_card_required"] = "کارت مقصد را انتخاب کنید.",
["destination_card_invalid"] = "کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.",
```

---

## Concrete mutant intents (Stage 2 reachability)

| MI | Concrete mutant | Reachable? | Killer |
| --- | --- | --- | --- |
| **MI-1** | Drop blank/null CardToCard check | Yes | AC-1 → success / not 400 required |
| **MI-2** | Whitespace-only accepted or mapped to invalid | Yes | AC-2 → must be `destination_card_required` |
| **MI-3** | Wrong code/status for missing (e.g. `invalid_payment` / 500) | Yes | AC-1/AC-2 code+status |
| **MI-4** | Drop existence/active lookup | Yes | AC-3 → 500 FK or success |
| **MI-5** | Lookup without `IsActive` filter | Yes | AC-4 inactive accepted |
| **MI-6** | Wrong code for unknown/inactive | Yes | AC-3/AC-4 assert `destination_card_invalid` |
| **MI-7** | Skip Trim / store untrimmed | Yes | AC-6 stored id / padded fail |
| **MI-8** | Reject Cash when destination missing | Yes | AC-10 / AC-11 regression |
| **MI-9** | Partial persist on multi-tender bad C2C | Yes | AC-7 invoice/payment_lines count = 0 |
| **MI-10** | Buffet path skips validation | Yes | AC-8 / AC-9 |
| **MI-11** | Catalog missing / wrong Persian for either code | Yes | HTTP `message` asserts AC-1/AC-3 |
| **MI-12** | Validate only one BuildPaymentLines branch (allocation vs walk-in vs raw) | Yes | Unit/HTTP covering allocation + walk-in paths used by confirm |
| **MI-13** | Active happy path broken (wrong status / lost destination) | Yes | AC-5 Pending + id |

All killers are behavioural (HTTP status/code/Persian/DB counts or unit `ApiException`). **Zero source-regex killers.**

---

## Phased approach (Stage 3)

### Phase A — RED (mandatory first)

1. Add `CardToCardDestinationValidationUnitTests` for blank/whitespace → `destination_card_required` via `BuildPaymentLines` (RED on base).
2. Add `CardToCardDestinationValidationTests` HTTP for AC-1..AC-4, AC-7..AC-9 (bill + buffet); expect RED: missing currently succeeds; unknown currently **500**.
3. Record RED evidence (log path / filter) (**AC-13**).

### Phase B — GREEN (allow-list only)

1. Catalog two locked codes/Persian.
2. Blank/trim in `CounterPaymentRecording`; active lookup in `SessionCloser` and/or `OperatorBillService` before SaveChanges.
3. All new tests green; existing C2C happy-path suites (e.g. `Pr5ReviewRound2Tests` b3a, shift C2C tests) green unmodified.
4. Release build `-warnaserror` clean; diff fence; CRLF=0.

### Phase C — Mutants + CI

1. Apply each reachable MI one at a time → named RED → restore → GREEN.
2. Full `scripts/agent/test.sh all` (net10.0); exact-SHA CI when PR opens (later — **not** this push).

## Risks

| Risk | Mitigation |
| --- | --- |
| Buffet finalize bypasses bill-only validation | Prefer `SessionCloser.CreateInvoiceAsync` chokepoint (AC-8/AC-9) |
| Three BuildPaymentLines branches miss blank check | Shared helper called for every CardToCard input; MI-12 |
| Inactive seeding without deactivate API | Tests insert `DestinationCardEntity { IsActive = false }` via DbContext |
| Accidental wallet / controller edits | Fence checklist Phase 0; AC-12 |
| Invented Persian drift | Paste locked strings only |

## Complexity tracking

No constitution violations. No new projects. No migration. Optional small shared helper inside Operator assembly is fine; avoid new public API surface beyond catalog codes.
