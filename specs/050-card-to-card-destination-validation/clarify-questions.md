# /speckit.clarify — 050-card-to-card-destination-validation (unanswered)

**Feature dir**: `specs/050-card-to-card-destination-validation`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. بن answers **TECHNICAL**; صادق answers **BUSINESS** / **PERSIAN UI COPY** (Persian already locked by `@Ui/Ux` — no open Persian questions). Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

Issue **#6** behavioural criteria BC-1..BC-5 and locked `@Ui/Ux` Persian are frozen. These questions only choose details the brief / codebase leave open. Nothing here adds or weakens a locked criterion. Agent must not pick an option.

**Sources**: Issue #6 body; Stage 2 kickoff; `@Ui/Ux` locked Persian (2026-12-22); live `main` `daf6016d` inspection (`CounterPaymentRecording.BuildPaymentLines`, `OperatorBillService.ValidatePayments`, `SessionCloser.CreateInvoiceAsync`, `DestinationCardEntity` / `DestinationCardService`, `BillingExceptionUserMessages`, payment_lines FK, wallet pending path).

**Settled (do not re-ask)**

- Missing/blank → **400** + Persian `کارت مقصد را انتخاب کنید.`
- Unknown **or inactive** → **400** + Persian `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.`
- Active known card still records as today; non-CardToCard unchanged; **no migration**.
- Entire confirm is atomic on failure (nothing saved).
- Issue **#22** out of scope.
- Validation lives in recording/service path; **`OperatorControllers.cs` not required** (lane stays OFF controllers and OFF `wwwroot/**`).
- TDD / DDD / behavioural-only tests / Money zero-survivor mutant bar / `PackageRemoval*` untouched.

**Parallel lane note for بن**: `OperatorControllers.cs` is **avoided**. If answers somehow force controller-only validation, re-open lane split — current inspection says that is **not** needed.

---

## BUSINESS

### Q2. Wallet CardToCard top-up surface — in or out of Issue #6?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن) — product surface fence

**Context**: Issue #6 / kickoff ground the defect in **payment lines**: `CounterPaymentRecording.BuildPaymentLines` + payment_lines FK → missing accepted, bogus → **500**. On `daf6016d`, wallet CardToCard top-up (`OperatorMemberWalletService` / `PendingWalletTopUpEntity`) also accepts a `destinationCardId` with **no** validation, but `pending_wallet_topups` / `wallet_ledger` have **no** FK to `destination_cards`, so bogus ids do **not** 500 there. Issue **#22** (allow C2C without destination) stays out of scope either way.

**Options**

- **A)** **Payment_lines only** — session bill confirm + buffet-only confirm (all paths that build payment lines via `BuildPaymentLines` / `SessionCloser`). Wallet CardToCard top-up **out of scope** for Issue #6 (defer separately if desired).
- **B)** **Payment_lines + wallet CardToCard top-up** — same missing/invalid rules + locked Persian also apply to `POST .../wallet/top-up` when `method=CardToCard` (still no Issue #22 “allow missing” product change).
- **C)** صادق/بن name an exact allow-list of HTTP routes / services (agent must not invent a third surface set).

**Impact**: Chooses Stage 3 file/test allow-list (`OperatorMemberServices.cs` vs not) and whether wallet fixtures must RED/GREEN under this Money gate.

---

## TECHNICAL

### Q1. Exact error `code` strings for the two locked Persian messages

**Tag**: TECHNICAL (بن)

**Context**: `@Ui/Ux` locked **two** distinct Persian `message` strings. `BillingExceptionUserMessages` maps **one Persian per code** (`ForCode`; unknown code → `Fallback`). Therefore FR-001 and FR-002 need **two** catalog codes. No destination-card codes exist on `daf6016d`. Nearby patterns: required-style `target_required` / `command_required`; invalid-style `invalid_method` / `invalid_payment`. Reusing a single existing code cannot carry both Persians.

**Options**

- **A)** New codes:
  - missing/blank → `destination_card_required` → `کارت مقصد را انتخاب کنید.`
  - unknown/inactive → `invalid_destination_card` → `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.`
- **B)** New codes with alternate snake names:
  - missing/blank → `destination_card_required`
  - unknown/inactive → `destination_card_invalid`
  (same Persians as locked)
- **C)** بن supplies the **exact** two `code` strings (and confirms they are new catalog keys). Agent must not invent codes beyond A/B/C.

**Impact**: Locks HTTP JSON `code`, catalog keys, mutant asserts, and client/error-mapping expectations. Wrong reuse of `invalid_payment` / `payment_invalid` would either show the wrong Persian or collapse two messages into one.

---

### Q3. Whitespace / trim rules for `destinationCardId`

**Tag**: TECHNICAL (بن)

**Context**: Criteria say missing/**blank** → missing Persian. On `daf6016d`, destination card ids are opaque strings (`PutDestinationCard` route `{id}`; list/compare is ordinal). `PaymentInput.DestinationCardId` is `string?` with no trim today. CreateUser lane locked trim for roles; money ids are not automatically the same.

**Options**

- **A)** Treat null / omitted / `""` / **whitespace-only** as blank → missing Persian (`کارت مقصد را انتخاب کنید.`). For non-blank values, **Trim** then look up by exact trimmed id (so `" card-a "` matches active `card-a`).
- **B)** Treat null / omitted / `""` / **whitespace-only** as blank → missing Persian. For non-blank values, **do not trim** — surrounding spaces fail active-card lookup → invalid Persian (`کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.`).
- **C)** بن specifies exact normalize rules (e.g. trim only for blank classification, case folding, Unicode space classes). Agent must not invent.

**Impact**: Determines which Persian/code path whitespace and padded ids hit, and how tests seed assert strings.

---

## PERSIAN UI COPY

None open — both operator-visible sentences locked by `@Ui/Ux` (recorded in `spec.md` § Clarifications).
