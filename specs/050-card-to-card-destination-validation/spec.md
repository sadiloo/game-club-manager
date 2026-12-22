# Feature Specification: Card-to-card destination card validation (Issue #6)

**Feature Branch**: `cursor/card-to-card-destination-validation` (git); SpecKit dir `specs/050-card-to-card-destination-validation`

**Created**: 2026-12-22

**Status**: Stage 2 — **STOPPED at `/speckit.clarify`**. Open questions in `clarify-questions.md`. Do **not** proceed to `plan` / `tasks` / `analyze` / implement until answers land. **NO PR**.

**Input**: Stage 2 Spec Kit kickoff — Issue **#6** Lane B Money; **FULL gate**. Behavioural criteria BC-1..BC-5 below. Do **not** widen into Issue **#22** (product “allow C2C without destination” decision — out of scope; Issue #6 already requires reject → **400**).

**Base commit (Stage 2 branch root)**: `daf6016d2efe85b1a91268ae214e42ddbb7737a9` (`main`, Merge PR #139).

**Classification**: **FULL gate** (Money). Behavioural AC proofs + reachable mutant kill with **zero survivors** on app/product code. TDD (RED on base first). DDD (validation in recording/service path, **not** controllers). Release `-warnaserror` 0W/0E. Exact-SHA `ci.yml` green. Zero source-regex / source-text proofs. Zero invented Persian copy — only `@Ui/Ux`-approved strings below. `PackageRemoval*` untouched.

**Parallel Lane fence (MANDATORY)**:

- Keep this lane **OFF** `OperatorControllers.cs` — validation can live cleanly in the recording/service path (preferred; matches DDD). Controllers already thin-delegate `body.Payments` into `OperatorBillService` / buffet confirm.
- Keep this lane **OFF** `wwwroot/**`.
- Stage 2 this push: **ONLY** `specs/050-card-to-card-destination-validation/**`.

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/050-card-to-card-destination-validation/**`

### Stage 3 allow-list (planned after clarify answers + plan/tasks; document here for fence)

- `src/GameClub.Server/Operator/CounterPaymentRecording.cs` — CardToCard destination presence checks on payment-line build (no DB)
- `src/GameClub.Server/Operator/OperatorBillService.cs` and/or `src/GameClub.Server/Services/DomainServices.cs` (`SessionCloser` / invoice finalize) — active-card existence lookup before `SaveChanges` (DDD; not controller)
- `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` — catalog entries for locked Persian only (exact codes TBD — see clarify Q1)
- New behavioural Server.Tests covering BC-1..BC-5 (HTTP + Postgres and/or DB-free unit as plan decides)
- `specs/050-card-to-card-destination-validation/**`

### Strictly forbidden

- `src/GameClub.Server/Controllers/OperatorControllers.cs` (lane fence — not required)
- `src/GameClub.Server/wwwroot/**`
- `src/GameClub.Server/Data/Migrations/**`, `AppDbContext` model / FK changes (BC-5: **no migration**)
- Issue **#22** product widening; inventing “allow missing destination” behaviour
- `PackageRemoval*` tests / product paths
- Invented Persian copy; source-regex proofs; new `Skip=`; sleeps/retries; weakened asserts
- `.github/**`, `.cursor/**`, `scripts/**`, Kiosk/Shell/installer

---

## Goal

Reject CardToCard payment lines that omit a destination card or name an unknown / inactive destination card with **HTTP 400** and **no persisted money state** (no invoice / payment_lines / session close side-effects from that confirm). Keep known **active** destination cards recording as today. Leave non-CardToCard payment methods unchanged. Add **no** EF migration.

Prove behavioural criteria with TDD RED→GREEN and kill reachable Money-gate mutants with behavioural tests only.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `daf6016d2efe85b1a91268ae214e42ddbb7737a9` |
| Feature dir | **PASS** — `specs/050-card-to-card-destination-validation` |
| Git branch | **PASS** — `cursor/card-to-card-destination-validation` |
| Goal already met on base? | **NO** — `BuildPaymentLines` stores `DestinationCardId` with no existence/choice check; missing → success path; unknown → FK `DbUpdateException` → **500** |
| `OperatorControllers.cs` required? | **NO** — ConfirmBill / ConfirmBuffetOnly already pass `body.Payments` into services; validation belongs in recording/service path |
| `wwwroot/**` overlap | **PASS** — Stage 3 allow-list has **0** `wwwroot/**` paths |
| Issue #22 widen | **PASS** — explicitly out of scope |
| Spec Kit installed | **PASS** — `.specify/` present |
| Clarify | **OPEN** — see `clarify-questions.md` (do **not** proceed to plan/tasks) |

### Observed `main` (`daf6016d`) ground truth (read-only)

| Claim | Confirmed on `daf6016d` |
| --- | --- |
| Payment-line build | `CounterPaymentRecording.BuildPaymentLines` (`Operator/CounterPaymentRecording.cs:10–121`) copies `input?.DestinationCardId` / `pay.DestinationCardId` with **no** null/blank/existence check; only rejects non-positive amounts (`payment_invalid`, `:18–21`) |
| Invoice finalize | `SessionCloser.CreateInvoiceAsync` (`DomainServices.cs:342+`) calls `BuildPaymentLines` (`:386–390`) then later `SaveChangesAsync` (`FinalizeFromPendingAsync` `:302`, buffet `:338`) |
| FK | `PaymentLineEntity.DestinationCardId` → `DestinationCardEntity` optional FK (`AppDbContext.cs:279`; snapshot payment_lines); unknown id → FK failure → unhandled → **500** `internal_error` |
| Destination card entity | `DestinationCardEntity` (`Entities.cs:397–404`): `Id`, `Label`, `IsActive` (default `true`) |
| List active only | `DestinationCardService.ListAsync` (`OperatorAuthService.cs:376–377`) filters `c.IsActive` |
| Upsert | `UpsertAsync` sets `IsActive = true` (`:385`); **no** deactivate API on this base (flag still authoritative for validation) |
| Bill confirm controller | `OperatorControllers.ConfirmBill` `:303–322` — thin → `bills.ConfirmBillAsync(..., body.Payments, ...)` |
| Buffet confirm | `ConfirmBuffetOnly` `:519–539` — thin → `buffetSales.ConfirmBuffetOnlyAsync(..., body.Payments, ...)` |
| Payment validation today | `OperatorBillService.ValidatePayments` (`:421–525`) — amounts / wallet / splitter only; **no** destination-card rules |
| Payment DTO | `PaymentInput(string Method, long AmountToman, string? DestinationCardId, string? Reference)` (`:547`) |
| Catalog | `BillingExceptionUserMessages` has `invalid_payment` / `payment_invalid` / `invalid_method` etc.; **no** destination-card codes yet; `ForCode` unknown → `Fallback` |
| Wallet C2C top-up | `OperatorMemberWalletService` pending path stores `DestinationCardId` (`OperatorMemberServices.cs:193`) on `PendingWalletTopUpEntity`; **no** FK on `pending_wallet_topups` / `wallet_ledger` (snapshot) — bogus id does **not** 500 there |
| Issue #6 | Missing `destinationCardId` accepted; bogus id → **500** (FK); expected **400** |
| Issue #22 | Separate PM product question — **out of scope** for this lane |

### Parallel lane controller check (CRITICAL)

**Verdict: `OperatorControllers.cs` is NOT required.** Validation can live cleanly in:

1. `CounterPaymentRecording.BuildPaymentLines` (sync presence/blank for CardToCard lines — already throws `ApiException` for bad amounts), and/or
2. `OperatorBillService` / `SessionCloser` (async DB lookup that the destination id exists and `IsActive`) **before** `SaveChangesAsync`.

Controllers already only forward payment wires. Touching `OperatorControllers.cs` would violate the Money lane fence and DDD. **No lane re-split needed for controllers.**

---

## Clarifications

### Locked `@Ui/Ux`-approved Persian copy — verbatim

Locked by بن / `@Ui/Ux` for Lane B Issue #6 (2026-12-22). Zero invented Persian:

| Case | HTTP | Persian `message` (must be catalog entry keyed by the code chosen in clarify Q1) |
| --- | --- | --- |
| Missing / blank destination card | **400** | `کارت مقصد را انتخاب کنید.` |
| Invalid / unknown **or inactive** destination card id | **400** | `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.` |

Operator `/api/operator/*` (non-auth) responses continue to substitute `message` via `BillingExceptionUserMessages.ForCode(code)`. English strings inside `ApiException` constructors remain internal; clients see the catalog Persian.

### Locked by brief / codebase (not open)

- **BC-1:** CardToCard with missing/blank `destinationCardId` → **400**, nothing saved.
- **BC-2:** CardToCard with unknown `destinationCardId` → **400** (not **500**), nothing saved.
- **BC-3:** Known **active** destination card still records as today (Pending C2C confirmation status unchanged).
- **BC-4:** Non-CardToCard payments unchanged (do not newly reject Cash/CardReader/Wallet solely because a destination field is present or absent).
- **BC-5:** No migration / no `AppDbContext` model change.
- Inactive destination cards use the **invalid** Persian message (locked by `@Ui/Ux` parenthetical).
- Split / multi-line confirms that include any invalid CardToCard line must fail the **entire** confirm with **400** and persist **nothing** from that attempt (atomicity — matches “nothing saved” and existing finalize/`SaveChanges` unit of work).
- Issue **#22** out of scope.
- DDD: logic in recording/service, not controller; lane OFF `OperatorControllers.cs` and OFF `wwwroot/**`.
- TDD RED first; behavioural tests only; Money zero-survivor mutant bar; `PackageRemoval*` untouched.

### `/speckit.clarify` — 2026-12-22

**Open clarify questions: 3** — see numbered `clarify-questions.md`.

Do **not** answer questions here. Do **not** proceed to `plan.md` / `tasks.md` / `analyze.md` until بن / صادق answer and answers are recorded into this section.

`[NEEDS CLARIFICATION]` markers:

- **FR-003 / FR-004 error codes** — exact catalog `code` strings for the two locked Persian messages (**clarify Q1**).
- **Surface scope** — whether wallet CardToCard top-up is in Issue #6 or payment_lines-only (**clarify Q2**).
- **Whitespace / trim** of `destinationCardId` (**clarify Q3**).

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Reject missing destination on CardToCard (Priority: P1)

An operator confirms a bill (or buffet-only sale) with a CardToCard tender and omits / blanks `destinationCardId`. The API returns **400** with the locked missing-card Persian message; the session/sale stays awaiting payment; no invoice or payment_lines rows are created.

**Why this priority**: Issue #6 primary defect — missing destination currently accepted.

**Independent Test**: HTTP confirm with CardToCard and null/omitted/empty `destinationCardId` → assert 400 + code (TBD) + Persian + zero new invoices/payment_lines.

**Acceptance Scenarios**:

1. **Given** an open bill awaiting payment, **When** confirm includes CardToCard without `destinationCardId` (null/omitted), **Then** **400** + locked missing Persian; nothing saved.
2. **Given** the same, **When** `destinationCardId` is `""` or whitespace-only (per Q3), **Then** **400** + locked missing Persian; nothing saved.

---

### User Story 2 — Reject unknown / inactive destination (Priority: P1)

An operator confirms with CardToCard naming a destination id that does not exist, or exists with `IsActive == false`. The API returns **400** (never **500**) with the locked invalid-card Persian; nothing saved.

**Why this priority**: Issue #6 — bogus id currently hits FK → **500**.

**Independent Test**: Seed no card / seed inactive card; confirm CardToCard with that id → 400 + Persian; DB unchanged.

**Acceptance Scenarios**:

1. **Given** no `destination_cards` row for id `bogus`, **When** confirm CardToCard with `destinationCardId=bogus`, **Then** **400** + locked invalid Persian; no invoice; not **500**.
2. **Given** a row with `IsActive=false` for id `old-card`, **When** confirm CardToCard with that id, **Then** **400** + locked invalid Persian; nothing saved.

---

### User Story 3 — Happy path + non-C2C unchanged (Priority: P2)

Known active destination cards still create Pending CardToCard payment lines as today. Cash / CardReader / Wallet confirms without destination requirements behave as today.

**Why this priority**: Regression fence for BC-3 / BC-4.

**Independent Test**: Existing C2C-with-card and Cash confirm flows stay green; new tests cover active-card success shape.

**Acceptance Scenarios**:

1. **Given** active destination card `card-a`, **When** confirm CardToCard with `destinationCardId=card-a`, **Then** success as today; payment line Pending with that id.
2. **Given** a Cash-only confirm, **When** payments omit destination, **Then** behaviour unchanged (success path unchanged).

---

### Edge Cases

- Multi-tender confirm: one Cash line + one CardToCard missing/invalid destination → entire confirm **400**, **no** partial invoice.
- Multiple CardToCard lines: any one missing/invalid → entire confirm **400**.
- Non-CardToCard line carrying a spurious `destinationCardId` → **unchanged** vs today (BC-4); do not invent new rejection for that alone.
- Wallet CardToCard top-up → **[NEEDS CLARIFICATION Q2]** in or out of this Issue #6 surface.
- Whitespace / surrounding spaces on an otherwise-known id → **[NEEDS CLARIFICATION Q3]**.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST reject CardToCard payment recording when `destinationCardId` is missing or blank with **HTTP 400** and Persian `کارت مقصد را انتخاب کنید.`
- **FR-002**: System MUST reject CardToCard payment recording when `destinationCardId` does not name an existing **active** destination card with **HTTP 400** and Persian `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.` (covers unknown and inactive).
- **FR-003**: System MUST expose distinct catalog `code` values for FR-001 vs FR-002 such that `BillingExceptionUserMessages.ForCode` returns the matching locked Persian (**[NEEDS CLARIFICATION: exact code strings — Q1]**).
- **FR-004**: On FR-001 / FR-002 rejection, System MUST persist **no** invoice, payment_lines, or other money side-effects from that confirm attempt (session/sale remains awaiting payment as before the call).
- **FR-005**: System MUST continue to record CardToCard with a known **active** `destinationCardId` as today (Pending confirmation status).
- **FR-006**: System MUST leave non-CardToCard payment methods’ destination handling behaviourally unchanged.
- **FR-007**: System MUST NOT add an EF migration or change the payment_lines ↔ destination_cards FK model for this issue.
- **FR-008**: Validation logic MUST live in domain/service / `CounterPaymentRecording` paths — **not** in `OperatorControllers.cs`.
- **FR-009**: Tests MUST be behavioural only (HTTP status/code/Persian/DB effects and/or unit throws); MUST NOT use source-regex / source-text proofs; MUST RED on base first (TDD); MUST kill reachable Money mutants with zero survivors on app/product code.
- **FR-010**: `PackageRemoval*` MUST remain untouched.
- **FR-011**: Wallet CardToCard top-up surface inclusion is **[NEEDS CLARIFICATION Q2]**.

### Key Entities

- **DestinationCardEntity**: `Id`, `Label`, `IsActive` — catalog of operator destination cards; list API returns active only.
- **PaymentLineEntity**: invoice tender line; optional `DestinationCardId` FK to destination_cards; CardToCard lines use Pending confirmation.
- **PaymentInput / PaymentWire**: operator confirm payload carrying `Method`, `AmountToman`, `DestinationCardId`, `Reference`.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Missing/blank CardToCard destination → **400** + locked missing Persian; zero new invoices/payment_lines for that attempt.
- **SC-002**: Unknown destination id → **400** (never **500**) + locked invalid Persian; zero new invoices/payment_lines.
- **SC-003**: Inactive destination id → **400** + locked invalid Persian; zero new invoices/payment_lines.
- **SC-004**: Active known destination → success parity with today’s Pending C2C recording.
- **SC-005**: Non-CardToCard confirms unchanged; no migration in the change set.
- **SC-006**: FULL Money gate: behavioural ACs green; reachable mutants zero survivors; exact-SHA CI green; lane fence respected (`OperatorControllers.cs` / `wwwroot/**` untouched).

---

## Assumptions

- Issue #6 applies at minimum to all paths that create `payment_lines` via `CounterPaymentRecording.BuildPaymentLines` / `SessionCloser` (session bill confirm and buffet-only confirm on this base).
- Wallet CardToCard top-up is **not** assumed in or out until Q2 is answered.
- Exact error `code` strings are **not** assumed until Q1 is answered (Persian text is locked; codes are not).
- Trim / whitespace rules for non-blank ids are **not** assumed until Q3 is answered; “blank” includes null/omitted/empty string pending Q3 for whitespace-only.
- English `ApiException` constructor messages stay internal (catalog Persian is client-facing), matching existing operator API convention.

---

## Out of scope (Issue #22 and related)

- Product decision to **allow** CardToCard without a destination card.
- UI changes in `wwwroot/**` (picker UX, labels, client-side validation).
- Deactivate-destination-card manager API (flag already exists; no new settings UI).
- Migrations / FK redesign.
- `PackageRemoval*`.
