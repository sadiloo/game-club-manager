# Feature Specification: Card-to-card destination card validation (Issue #6)

**Feature Branch**: `cursor/card-to-card-destination-validation` (git); SpecKit dir `specs/050-card-to-card-destination-validation`

**Created**: 2026-12-22

**Status**: Stage 2 — **`plan` / `tasks` / `analyze` complete**. Clarify **Q1=B / Q2=A / Q3=A** locked (بن, 2026-12-22 14:19 Asia/Tehran). **STOP before implement.** Do **not** write `APPROVED: implement 050-card-to-card-destination-validation`. **NO PR**.

**Input**: Stage 2 Spec Kit kickoff — Issue **#6** Lane B Money; **FULL gate**. Behavioural criteria **BC-1..BC-5** / **AC-1..AC-14** below. Do **not** widen into Issue **#22**.

**Base commit (Stage 2 branch root)**: `daf6016d2efe85b1a91268ae214e42ddbb7737a9` (`main`, Merge PR #139).

**Classification**: **FULL gate** (Money). Behavioural AC proofs + reachable mutant kill with **zero survivors** on app/product code. TDD (RED on base first). DDD (validation in `CounterPaymentRecording` + `OperatorBillService` / `SessionCloser`, **not** controllers). Release `-warnaserror` 0W/0E. Exact-SHA `ci.yml` green. Zero source-regex / source-text proofs. Zero invented Persian copy — only `@Ui/Ux`-approved strings below. `PackageRemoval*` untouched.

**Parallel Lane fence (MANDATORY)**:

- Keep this lane **OFF** `OperatorControllers.cs` — validation lives in recording/service path (DDD). Controllers already thin-delegate `body.Payments`.
- Keep this lane **OFF** `OperatorMemberServices.cs` / wallet top-ups (**Q2 = A**).
- Keep this lane **OFF** `wwwroot/**`.
- Stage 2 this push: **ONLY** `specs/050-card-to-card-destination-validation/**`.

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/050-card-to-card-destination-validation/**`

### Stage 3 allow-list (planned; document here / plan / tasks)

- `src/GameClub.Server/Operator/CounterPaymentRecording.cs` — CardToCard blank/trim + store trimmed id on payment-line build
- `src/GameClub.Server/Operator/OperatorBillService.cs` and/or `src/GameClub.Server/Services/DomainServices.cs` (`SessionCloser` / invoice finalize) — active-card DB lookup before `SaveChanges` (covers bill confirm + buffet-only confirm)
- `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` — `destination_card_required` + `destination_card_invalid` with locked Persian only
- New behavioural Server.Tests: `CardToCardDestinationValidationTests.cs` (HTTP + Postgres) + `CardToCardDestinationValidationUnitTests.cs` (DB-free blank/trim)
- `specs/050-card-to-card-destination-validation/**`

### Strictly forbidden

- `src/GameClub.Server/Controllers/OperatorControllers.cs`
- `src/GameClub.Server/Operator/OperatorMemberServices.cs` / wallet top-up paths (**Q2 = A**)
- `src/GameClub.Server/wwwroot/**`
- `src/GameClub.Server/Data/Migrations/**`, `AppDbContext` model / FK changes (BC-5: **no migration**)
- Issue **#22** product widening; inventing “allow missing destination” behaviour
- `PackageRemoval*` tests / product paths
- Invented Persian copy; source-regex proofs; new `Skip=`; sleeps/retries; weakened asserts
- `.github/**`, `.cursor/**`, `scripts/**`, Kiosk/Shell/installer

---

## Goal

Reject CardToCard **payment_lines** (session bill confirm + buffet-only confirm) that omit a destination card or name an unknown / inactive destination card with **HTTP 400** and **no persisted money state**. Keep known **active** destination cards recording as today. Leave non-CardToCard payment methods unchanged. Add **no** EF migration. Do **not** touch wallet top-ups (**Q2 = A**).

Prove **AC-1..AC-14** with TDD RED→GREEN and kill reachable Money-gate mutants with behavioural tests only.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `daf6016d2efe85b1a91268ae214e42ddbb7737a9` |
| Feature dir | **PASS** — `specs/050-card-to-card-destination-validation` |
| Git branch | **PASS** — `cursor/card-to-card-destination-validation` |
| Goal already met on base? | **NO** — `BuildPaymentLines` stores `DestinationCardId` with no existence/choice check; missing → success path; unknown → FK `DbUpdateException` → **500** |
| `OperatorControllers.cs` required? | **NO** — ConfirmBill / ConfirmBuffetOnly already pass `body.Payments` into services |
| Wallet / `OperatorMemberServices.cs` | **OUT** — **Q2 = A** (payment_lines only) |
| `wwwroot/**` overlap | **PASS** — Stage 3 allow-list has **0** `wwwroot/**` paths |
| Issue #22 widen | **PASS** — explicitly out of scope |
| Business / UI clarify | **PASS** — **0** open (`Q1=B`, `Q2=A`, `Q3=A` + `@Ui/Ux` Persian) |
| Spec Kit installed | **PASS** — `.specify/` present |

### Observed `main` (`daf6016d`) ground truth (read-only)

| Claim | Confirmed on `daf6016d` |
| --- | --- |
| Payment-line build | `CounterPaymentRecording.BuildPaymentLines` (`Operator/CounterPaymentRecording.cs:10–121`) copies `DestinationCardId` with **no** null/blank/existence check; only rejects non-positive amounts (`payment_invalid`, `:18–21`) |
| Invoice finalize | `SessionCloser.CreateInvoiceAsync` (`DomainServices.cs:342+`) calls `BuildPaymentLines` (`:386–390`) then later `SaveChangesAsync` (`FinalizeFromPendingAsync` `:302`, buffet `:338`) |
| FK | `PaymentLineEntity.DestinationCardId` → `DestinationCardEntity` optional FK (`AppDbContext.cs:279`); unknown id → FK failure → unhandled → **500** `internal_error` |
| Destination card entity | `DestinationCardEntity` (`Entities.cs:397–404`): `Id`, `Label`, `IsActive` (default `true`) |
| List active only | `DestinationCardService.ListAsync` (`OperatorAuthService.cs:376–377`) filters `c.IsActive` |
| Upsert | `UpsertAsync` sets `IsActive = true` (`:385`); **no** deactivate API on this base (seed inactive via DB in tests) |
| Bill confirm controller | `OperatorControllers.ConfirmBill` `:303–322` — thin → `bills.ConfirmBillAsync(..., body.Payments, ...)` |
| Buffet confirm | `ConfirmBuffetOnly` `:519–539` — thin → `buffetSales.ConfirmBuffetOnlyAsync(..., body.Payments, ...)` |
| Payment validation today | `OperatorBillService.ValidatePayments` (`:421–525`) — amounts / wallet / splitter only; **no** destination-card rules |
| Payment DTO | `PaymentInput(string Method, long AmountToman, string? DestinationCardId, string? Reference)` (`:547`) |
| Catalog | No destination-card codes yet; `ForCode` unknown → `Fallback` |
| Wallet C2C top-up | Out of scope (**Q2 = A**); pending path has no FK |
| Issue #6 | Missing accepted; bogus → **500**; expected **400** |
| Issue #22 | Out of scope |

### Parallel lane controller check (CRITICAL)

**Verdict: `OperatorControllers.cs` is NOT required.** Validation lives in:

1. `CounterPaymentRecording.BuildPaymentLines` — sync blank/whitespace → `destination_card_required`; Trim before store for CardToCard (**Q3 = A**).
2. `OperatorBillService` / `SessionCloser` — async DB lookup that trimmed id exists and `IsActive == true` → else `destination_card_invalid`, **before** `SaveChangesAsync` (covers bill + buffet via shared finalize).

**No lane re-split needed.**

---

## Clarifications

### Locked `@Ui/Ux`-approved Persian copy — verbatim

Locked by بن / `@Ui/Ux` for Lane B Issue #6 (2026-12-22). Zero invented Persian:

| Case | HTTP | Code (**Q1 = B**) | Persian `message` |
| --- | --- | --- | --- |
| Missing / blank destination card | **400** | `destination_card_required` | `کارت مقصد را انتخاب کنید.` |
| Invalid / unknown **or inactive** destination card id | **400** | `destination_card_invalid` | `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.` |

Operator `/api/operator/*` (non-auth) responses continue to substitute `message` via `BillingExceptionUserMessages.ForCode(code)`. English strings inside `ApiException` constructors remain internal; clients see the catalog Persian.

### Locked open choices (`Q1` / `Q2` / `Q3`) — verbatim

Locked by بن, 2026-12-22 14:19 Asia/Tehran:

- **Q1 = B:** Exact error codes:
  - Missing/blank: `destination_card_required` (HTTP 400, Persian: `کارت مقصد را انتخاب کنید.`)
  - Unknown/inactive: `destination_card_invalid` (HTTP 400, Persian: `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.`)
- **Q2 = A:** Scope strictly to `payment_lines` (bill confirm + buffet-only confirm, i.e. the exact PR #5 D1 scope). Keep one topic per PR; do **not** touch `OperatorMemberServices.cs` / wallet top-ups in this PR.
- **Q3 = A:** `null` / empty / whitespace-only `destinationCardId` → 400 `destination_card_required`; otherwise `.Trim()` and look up an active (`IsActive == true`) row in `destination_cards`, returning 400 `destination_card_invalid` if missing or inactive, and **storing the trimmed id**. Non-`CardToCard` payment lines stay unchanged.

### Locked by brief / codebase

- **BC-1..BC-5** as kickoff (missing/unknown → 400 nothing saved; active OK; non-C2C unchanged; no migration).
- Split / multi-line confirms: any invalid CardToCard line → entire confirm **400**, nothing saved.
- Issue **#22** out of scope.
- DDD: recording/service only; OFF `OperatorControllers.cs`, OFF `OperatorMemberServices.cs`, OFF `wwwroot/**`.
- TDD RED first; behavioural tests only; Money zero-survivor mutant bar; `PackageRemoval*` untouched.

### `/speckit.clarify` — 2026-12-22 (answers 14:19 Asia/Tehran)

**0 open clarify questions.**

Rationale: `Q1=B`, `Q2=A`, `Q3=A` + `@Ui/Ux` Persian lock every previously open detail. No `[NEEDS CLARIFICATION]` markers remain. `clarify-questions.md` marked **resolved**.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.** Do **not** write `APPROVED: implement 050-card-to-card-destination-validation`.

---

## Acceptance criteria (binding)

| ID | Criterion |
| --- | --- |
| **AC-1** | Session bill confirm CardToCard with null/omitted `destinationCardId` → **400** `destination_card_required` + Persian `کارت مقصد را انتخاب کنید.`; 0 new invoices/payment_lines; session still awaiting payment |
| **AC-2** | Same for `""` and whitespace-only (`"   "`) → **400** `destination_card_required` (**Q3 = A**) |
| **AC-3** | Session bill confirm CardToCard with unknown id → **400** `destination_card_invalid` + Persian `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.`; never **500**; nothing saved |
| **AC-4** | Session bill confirm CardToCard with existing `IsActive=false` id → **400** `destination_card_invalid`; nothing saved |
| **AC-5** | Session bill confirm CardToCard with active id → success as today; payment line Pending; `DestinationCardId` equals trimmed id |
| **AC-6** | Confirm with `" card-a "` when active `card-a` exists → success; stored id is `"card-a"` (trimmed) (**Q3 = A**) |
| **AC-7** | Multi-tender (Cash + CardToCard missing/invalid) → **400** appropriate code; **0** invoices/payment_lines (atomic) |
| **AC-8** | Buffet-only confirm CardToCard missing → **400** `destination_card_required`; nothing saved |
| **AC-9** | Buffet-only confirm CardToCard unknown/inactive → **400** `destination_card_invalid`; nothing saved |
| **AC-10** | Cash / CardReader confirms without destination requirements unchanged (BC-4) |
| **AC-11** | Non-CardToCard line with spurious `destinationCardId` does not newly reject solely for that field (BC-4) |
| **AC-12** | DDD: no edits to `OperatorControllers.cs` / `OperatorMemberServices.cs` / `wwwroot/**`; logic in recording/service |
| **AC-13** | TDD: RED on base for AC-1 / AC-3 (and buffet AC-8) before product green; behavioural proofs only |
| **AC-14** | No migration; `PackageRemoval*` untouched; catalog codes exact; Money reachable mutants zero survivors |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Reject missing destination on CardToCard (Priority: P1)

Operator confirms a bill or buffet-only sale with CardToCard and omits / blanks `destinationCardId` → **400** `destination_card_required`; nothing saved.

**Independent Test**: HTTP confirm → assert status/code/Persian + zero new invoices/payment_lines.

**Acceptance Scenarios**: AC-1, AC-2, AC-8.

---

### User Story 2 — Reject unknown / inactive destination (Priority: P1)

Operator confirms with unknown or inactive destination → **400** `destination_card_invalid` (never **500**); nothing saved.

**Independent Test**: Seed none / seed inactive via DB; confirm → 400 + DB unchanged.

**Acceptance Scenarios**: AC-3, AC-4, AC-7, AC-9.

---

### User Story 3 — Happy path + non-C2C unchanged (Priority: P2)

Active destination still records Pending C2C; trim stores trimmed id; Cash/CardReader unchanged.

**Acceptance Scenarios**: AC-5, AC-6, AC-10, AC-11.

---

### Edge Cases

- Multi-tender with one bad CardToCard line → entire confirm **400**, no partial invoice (**AC-7**).
- Multiple CardToCard lines: any one missing/invalid → entire confirm **400**.
- `" card-a "` with active `card-a` → success, stored `"card-a"` (**AC-6**).
- Wallet CardToCard top-up → **out of scope** (**Q2 = A**).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: CardToCard payment_lines with missing/blank (`null` / `""` / whitespace-only) `destinationCardId` → **400** `destination_card_required` + Persian `کارت مقصد را انتخاب کنید.`
- **FR-002**: CardToCard with non-blank id that is not an active `destination_cards` row → **400** `destination_card_invalid` + Persian `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.`
- **FR-003**: Catalog MUST contain exact keys `destination_card_required` and `destination_card_invalid` with the locked Persian (**Q1 = B**).
- **FR-004**: On FR-001/FR-002 rejection, persist **no** invoice / payment_lines / money side-effects from that confirm.
- **FR-005**: Non-blank ids MUST be `.Trim()`'d before lookup and storage on CardToCard lines (**Q3 = A**).
- **FR-006**: Active known destination still records as today (Pending).
- **FR-007**: Non-CardToCard payment lines unchanged regarding destination rules (**Q3 = A** / BC-4).
- **FR-008**: Surfaces in scope: session bill confirm + buffet-only confirm only (**Q2 = A**).
- **FR-009**: No EF migration / AppDbContext model change.
- **FR-010**: Validation in `CounterPaymentRecording` + `OperatorBillService` / `SessionCloser` — not controllers / not wallet services.
- **FR-011**: Behavioural tests only; TDD RED first; Money zero-survivor mutants; `PackageRemoval*` untouched.

### Key Entities

- **DestinationCardEntity**: `Id`, `Label`, `IsActive`.
- **PaymentLineEntity**: optional `DestinationCardId` FK; CardToCard → Pending.
- **PaymentInput / PaymentWire**: confirm payload fields.

---

## Success Criteria *(mandatory)*

- **SC-001**: AC-1/AC-2/AC-8 green (missing → required).
- **SC-002**: AC-3/AC-4/AC-9 green (unknown/inactive → invalid; never 500).
- **SC-003**: AC-5/AC-6 green (active + trim store).
- **SC-004**: AC-7/AC-10/AC-11 green (atomicity + non-C2C unchanged).
- **SC-005**: AC-12..AC-14 green (fence, TDD, no migration, mutants).
- **SC-006**: Exact-SHA CI green when Stage 3 PR opens (later).

---

## Assumptions

- Shared finalize (`SessionCloser.CreateInvoiceAsync`) is the chokepoint covering bill + buffet payment_lines.
- Inactive cards seeded via direct DB insert in tests (no deactivate API on base).
- English `ApiException` constructor text remains internal.

---

## Out of scope

- Issue **#22** allow-missing product decision.
- Wallet CardToCard top-up / `OperatorMemberServices.cs` (**Q2 = A**).
- `wwwroot/**` UI.
- Deactivate-destination-card manager API.
- Migrations / FK redesign.
- `PackageRemoval*`.
