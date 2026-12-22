# Feature Specification: S51-03 strict-money follow-ups (Issue #91)

**Feature Branch**: `cursor/s51-03-strict-money-followups` (git); SpecKit dir `specs/041-s51-03-strict-money-followups`

**Created**: 2026-12-22

**Status**: Stage 3 implement — Stage 2 **PLAN GO WITH ADJUSTMENTS (ADJ-1..ADJ-6)**. Single push of Stage 3 changes; **no PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-03-strict-money-followups/criteria.md`, sha256 `6c0e5a9e57aadde8fd8e2a4d16ecc4a56907724459987a2cb9e15135bdeb4af7`) — non-blocking follow-ups **F-1..F-4** + mutants.md hygiene from PR #90 / S51-03. Issue **#91**. Gate: **FULL gate / `speed-1`**. Frozen mutants table sha256 `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`.

**Base commit (Stage 1 branch root)**: `9cd993d3e2515c8832be54551d75d626cd97431a` (`main`, Merge PR #131).

**Classification (Stage 3)**: **FULL gate / `speed-1`** — surgical product fixes in Server money/API code (F-1 birthday `windowKind` binder shape, F-2 PC-rate parse helpers move + delete redundant `ValidatePcRate`, F-4 `ParsePaymentWires(null)` empty-list guard) plus additive `S51_03_*` test coverage (F-3) and `specs/009-…` mutants hygiene (item 5 / **OC-6**). Exact-SHA `pull_request` CI **5/5** green + zero surviving app mutants on changed behaviour + QA/test mutant kills → `speed-1` auto-merge.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `src/GameClub.Server/Controllers/OperatorMemberControllers.cs` — only `BirthdaySettingsBody.WindowKind` (`:145`).
  - `src/GameClub.Server/Operator/OperatorMemberServices.cs` — only `UpdateBirthdaySettingsAsync` `windowKind` parameter nullability (`:683`), if needed for `string?` without nullable warning.
  - `src/GameClub.Server/Controllers/OperatorPcRatesController.cs` — F-2 (delete local parse helpers + `ValidatePcRate` / calls; delegate to domain helper).
  - `src/GameClub.Server/Operator/OperatorStrictMoneyJson.cs` — F-2 helper home only (add `ParseRequiredPcRate` / `ParseOptionalPcRate`; existing methods unchanged).
  - `src/GameClub.Server/Operator/OperatorBillService.cs` — only `ParsePaymentWires` (`:551–556`) and its signature nullability.
  - `tests/GameClub.Server.Tests/S51_03_*.cs` (existing 4) and optionally new `tests/GameClub.Server.Tests/S51_03_*.cs` files.
  - `specs/009-s51-03-strict-money-input/mutants.md` (item 5 / **OC-6** only), and new sibling `specs/009-s51-03-strict-money-input/mutant-kill-report.md`.
  - `specs/041-s51-03-strict-money-followups/**`
- **Forbidden**:
  - Lane 2 (Issue #87) files: `GameClubPrefixedTestDatabase.cs`, `GameClubTestDatabaseLeftoverGateFixture.cs`, `GameClubTestDatabaseRequiredTests.cs`, `TestDatabaseGuardTests.cs`, `KioskAttachPathSeamTestDatabase.cs`, `OperatorGridFenceTestDatabase.cs`, `Pr52R4HttpLastSeenTestDatabase.cs`, any `*TestDb*` / `*TestDatabase*` / `*AssemblyInfo*` / `*Collection*` file, `GameClubWebApplicationFactory.cs`, `.github/workflows/**`, `specs/003-forms-s51-01-testdb/**`, `scripts/**` CI helpers.
  - `src/GameClub.Server/wwwroot/**`, kiosk/shell/installer, `BillingExceptionUserMessages.cs`, `ServerApplication.cs` (no global model-state factory change), `RoundingSettingsService.cs` / `S51_09_*`, `OperatorBuffetServices.cs`, `OperatorControllers.cs`, any other `src/**` or `tests/**` file not listed as allowed.
  - Weakening, deleting, renaming-to-skip, or changing expected values of existing tests.
  - Zero user-visible UI copy / label / design changes.

**Stage 1 file fence (this commit)**: **ONLY** `specs/041-s51-03-strict-money-followups/**`. Zero edits to `src/**`, `tests/**`, `specs/009-*`, `.github/**`, `wwwroot/**`.

**Product / UX**: **Zero** user-visible UI copy, label, or design changes. Operator panel never sends `windowKind: null` (`app.js:2629` defaults to `cur?.windowKind || "birth_month"`; submit `:2684–2692` sends radio value). Existing `invalid_policy` Persian «تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.» reused verbatim. ⇒ `@Ui/Ux` review **not needed**.

**Stage 3 Gate Profile (`speed-1` / FULL)**:
- Exact-SHA **5/5 `pull_request` CI green**
- App mutants **MI-A1..MI-A9** killed (0 survivors on changed behaviour); regression intents `M-BDAY-KIND`, `M-RATE-LEGACY-PARSER`, `M-BILL-PAYMENT-SKIP`, `M-BINDER-REJECT` still killed
- Test-kill intents **T-F1-*** / **T-F2-*** / **T-F3-*** / **T-F4-1** killed
- RED proof: AC-1 (`windowKind: null` → `problem+json` on base); AC-5/AC-9 helper/null gaps; then GREEN
- `dotnet build -warnaserror` clean; pure domain tests local (no Postgres); DB-backed via `agent/scratch/*` CI
- Diff limited to § Scope fence allow-list; `git diff --name-only` shows **zero** Lane 2 / `wwwroot/**` files

---

## Goal

Close Issue #91 follow-ups for S51-03 strict money input:

1. **F-1 (birthday `windowKind` null/omitted shape)**: `PUT …/settings/birthday` with `windowKind: null` (and omitted, **OC-4**) returns `400` `{code,error,message}` with `invalid_policy` — **not** `application/problem+json`. Settings unchanged. `anchor: null` stays out of scope.
2. **F-2 (PcRates cleanup)**: Move `ParseRequiredPcRate` / `ParseOptionalPcRate` into `OperatorStrictMoneyJson` (**OC-2**); delete redundant `ValidatePcRate` + calls at `:81–82` (**OC-1**); controller delegates. Behaviour (codes/messages) preserved.
3. **F-3 (test hardening)**: Add string/decimal/null assertions for top-up `giftToman` and birthday `percent`/`windowDays`; one string-token rejection per remaining OC-5 route/field group; stored state unchanged on reject.
4. **F-4 (`ParsePaymentWires` null)**: `ParsePaymentWires(null)` returns empty list (**OC-3**), same as empty input; non-null behaviour unchanged.
5. **Item 5 (mutants hygiene)**: Restore `specs/009-…/mutants.md` byte-for-byte to frozen table (**OC-6**); move current kill report to `mutant-kill-report.md`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `9cd993d3e2515c8832be54551d75d626cd97431a` |
| Criteria hash | **PASS** — sha256 `6c0e5a9e57aadde8fd8e2a4d16ecc4a56907724459987a2cb9e15135bdeb4af7` |
| Frozen mutants hash | **PASS** — sha256 `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573` |
| Feature dir | **PASS** — `specs/041-s51-03-strict-money-followups` (next free after `040`) |
| Git branch | **PASS** — `cursor/s51-03-strict-money-followups` |
| Goal already met on base? | **NO** — `WindowKind` still non-nullable `string` (`:145`) → `null`/omitted → `problem+json`; PC parse helpers still private on controller; `ValidatePcRate` still at `:81–82`/`:121–127`; `ParsePaymentWires` has no null guard; no string `giftToman` / birthday token / remaining-route asserts; `mutants.md` is kill report (sha256 `aec786dd…`) not frozen table |
| Lane 2 / wwwroot overlap | **PASS** — Stage 3 allow-list has **0** Lane 2 / `wwwroot/**` paths |
| Business / UI clarify | **PASS** — **0** open (**OC-1..OC-6** locked; zero new copy) |

### Observed `main` (`9cd993d3`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `BirthdaySettingsBody` | `OperatorMemberControllers.cs:145` — `JsonElement Percent, string WindowKind, JsonElement WindowDays, string Anchor` |
| Birthday PUT | `:147–152` → `UpdateBirthdaySettingsAsync(body.Percent, body.WindowKind, …)` |
| `UpdateBirthdaySettingsAsync` | `OperatorMemberServices.cs:681–699`; param `string windowKind` `:683`; `RequireBirthdayWindowKind(windowKind)` `:690` |
| `RequireBirthdayWindowKind` | `OperatorStrictMoneyJson.cs:111–119` — `null`/unknown → `400 invalid_policy` + `InvalidPolicyMessage` |
| Nullable context | `GameClub.Server.csproj:5` + `Directory.Build.props:5` `<Nullable>enable</Nullable>` → non-nullable `string` DTO property is implicitly required → binder `problem+json` for JSON `null` / omitted |
| Model-state factory | `ServerApplication.cs:125–145` — only custom branch for `/api/operator/game-titles`; birthday uses default → `problem+json` |
| `Anchor` | Also non-nullable `string` — **out of scope** (OC-4) |
| PC rates Put | `OperatorPcRatesController.cs:39–92`; parse calls `:57,:58,:63,:68`; `ValidatePcRate` `:81–82`; helpers `:94–103`, `:105–119`, `:121–127` |
| Redundant positivity | `ParseOptionalPcRate` already rejects `<= 0` with `invalid_rate` (`:112–116`); `:81–82` never throws |
| No `OperatorPcRatesService` | Controller talks to `AppDbContext` directly (pre-existing) |
| `ParsePaymentWires` | `OperatorBillService.cs:551–556` — `wires.Select(...)`; null → `ArgumentNullException` from LINQ |
| Callers | Bill `:774,:782,:936`; buffet `OperatorBuffetServices.cs:477,:485,:557` (buffet file **forbidden**) |
| `ConfirmRequest.Payments` | `OperatorControllers.cs:275–278` non-nullable — HTTP `payments: null` → `[ApiController]` 400 (unchanged; controllers file **forbidden**) |
| Existing F-4 test | `S51_03_StrictMoneyServiceTests.cs:120–130` string amount → `invalid_money` |
| Top-up gift | Only omitted-default HTTP (`HttpTests:46–61`); no string/decimal/null `giftToman` |
| Birthday tokens | HTTP percent `101` (`HttpTests:114–126`); domain percent/kind/days integers only — **no** string/decimal/null for `percent`/`windowDays` |
| `mutants.md` | 28 lines, kill report, sha256 `aec786dd2d2edd4114efd77c5531d92ca7c60d572715d765b06f1316995a414f` |
| Panel UI | `app.js:2629` radio default; submit `:2684–2692` always sends string `windowKind` — no UI change needed |

---

## Clarifications

### `/speckit.clarify` — 2026-12-22

**0 open clarify questions.**

Rationale (locked criteria + pre-locked technical choices; status: locked after clarify). Recorded **verbatim**:

- **OC-1:** Delete redundant `ValidatePcRate` + calls at `:81–82`, keeping `invalid_rate` for `<= 0`.
- **OC-2:** Place moved PC-rate helpers in `OperatorStrictMoneyJson` (no new service).
- **OC-3:** `ParsePaymentWires(null)` returns empty list (matching empty-list behaviour) rather than throwing `invalid_money` / `ArgumentNullException`.
- **OC-4:** Accept omitted `windowKind` returning `invalid_policy`; keep `anchor: null` out of scope.
- **OC-5:** Add one string-token rejection test per F-3 route/field group listed in `criteria.md`.
- **OC-6:** Restore `specs/009-s51-03-strict-money-input/mutants.md` byte-for-byte to frozen table (`/workspace/briefs/s51-03/mutants.md`, sha256 `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`) and move the kill report to `specs/009-s51-03-strict-money-input/mutant-kill-report.md`.

Additional locks (criteria; no new ambiguity):

- **AC-1..AC-11**, file fence, UI = zero copy/design, and mutant intents **MI-A*** / **T-F*** are fully locked.
- OC-5 route/field groups (from criteria §3 / §1 scan): top-up `giftToman`; `wallet/gift` `giftToman`; correction `newGiftToman`; opening-balance `realToman`/`giftToman`; debt-floor `floorToman`; operator-gift-cap `maxToman`; sale/buffet-only lines `customAmountToman`; bill preview `payments[].amountToman`; buffet-only preview/confirm `payments[].amountToman`; shift close `actualCashToman`/`actualCardReaderToman`; game-title `nightHourlyToman`. (Stage 3 re-confirms coverage; one string-token reject + stored-unchanged per group.)
- No business, Persian UI copy, or non-obvious technical ambiguity remains beyond OC-1..OC-6.
- No `[NEEDS CLARIFICATION]` markers remain.
- No `clarify-questions.md` produced.

### Stage 2 binding adjustments (ADJ-1..ADJ-6) — 2026-12-22

| ADJ | Binding implement rule |
| --- | --- |
| **ADJ-1** | `UpdateBirthdaySettingsAsync` `windowKind` → `string?`; `ParsePaymentWires(IReadOnlyList<PaymentWire>?)` |
| **ADJ-2** | MI-A2 at controller `:150` (`?? "birth_month"`); MI-A3 at service before `RequireBirthdayWindowKind` (null-only `invalid_cap`) |
| **ADJ-3** | AC-5 asserts required `0`/`-1` → `invalid_rate` (local MI-A4 killer) |
| **ADJ-4** | Separate string-token + stored-unchanged per distinct OC-5 parse site (no and/or) |
| **ADJ-5** | Honest RED: AC-1/AC-2 scratch on base; AC-9 local ArgumentNullException; AC-5 compile RED; F-3 via T-F3 |
| **ADJ-6** | AC-3 map: `""`, `"nope"`, `"EXACT_DAY"`, `" exact_day "`, 3 valid kinds, 403 |

Proceed through implement under ADJ-1..ADJ-6. **STOP before PR.**

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **F-1** | `windowKind: null` → `problem+json` | **AC-1** + nullable `WindowKind` → service/`RequireBirthdayWindowKind` |
| **F-1 omit** | Omitted also binder-rejected | **AC-2** + **OC-4** → same `invalid_policy` shape |
| **F-1 regress** | Risk of weakening kind allow-list / success path | **AC-3** |
| **F-2** | Local PC parse + redundant `ValidatePcRate` | **AC-4** + **OC-1/OC-2**; **AC-5** direct helper tests |
| **F-3 gift** | No string/decimal/null `giftToman` assert | **AC-6** |
| **F-3 bday tokens** | No string/decimal/null percent/days | **AC-7** |
| **F-3 routes** | Missing string reject on remaining matrix | **AC-8** + **OC-5** |
| **F-4** | `ParsePaymentWires(null)` throws | **AC-9** + **OC-3** empty list |
| **Item 5** | `mutants.md` is kill report | **AC-10** + **OC-6** |
| **Process** | TDD/DDD / non-weakening / fence | **AC-11** |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — F-1 birthday `windowKind` null/omitted shape (Priority: P1)

As Manager/Owner calling `PUT /api/operator/members/settings/birthday` with `windowKind: null` or omitted, the API MUST return HTTP 400 with content type **not** `application/problem+json`, body `code`/`error` = `invalid_policy`, message exactly «تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.», and birthday settings columns unchanged. Valid kinds still succeed; bad kinds still `invalid_policy`; non-manager still 403. `anchor: null` remains out of scope (**OC-4**).

**Why this priority**: Product binder-shape defect; FULL gate mutants MI-A1..MI-A3.

**Independent test**: HTTP (+ optional service) asserts (**AC-1..AC-3**).

**Acceptance Scenarios**:

1. **Given** Manager/Owner and body `{"percent":10,"windowKind":null,"windowDays":1,"anchor":"on_and_after"}`, **When** PUT birthday, **Then** 400 `invalid_policy` shape (not problem+json); GET/DB unchanged (**AC-1**).
2. **Given** same but `windowKind` omitted, **When** PUT, **Then** same 400 `invalid_policy` shape; nothing stored (**AC-2**, **OC-4**).
3. **Given** `""` / `"nope"` / `"EXACT_DAY"` / `" exact_day "`, **When** PUT, **Then** still 400 `invalid_policy`; valid `exact_day`/`birth_month`/`day_window` still 204; non-manager 403 (**AC-3**).

---

### User Story 2 — F-2 PC-rate helpers in domain (Priority: P1)

As Manager/Owner updating PC rates, every current reject/accept outcome MUST be preserved after moving parse helpers into `OperatorStrictMoneyJson` and deleting `ValidatePcRate` + calls. Controller contains no PC-rate parsing of its own. Helpers are unit-tested without HTTP/DB.

**Why this priority**: Behaviour-preserving refactor + DDD (C7/Q5); mutants MI-A4..MI-A7.

**Independent test**: Existing PC-rate HTTP regressions + new direct helper tests (**AC-4**, **AC-5**).

---

### User Story 3 — F-3 test hardening (Priority: P1)

Production already rejects invalid money tokens; tests MUST assert:

- Top-up `giftToman` string `"5000"` / decimal `5000.5` / explicit `null` → 400 `invalid_money` shape; wallet/ledger unchanged; omitted still → 0 (**AC-6**).
- Birthday `percent` = `"50"` / `10.5` / `null` → 400 `invalid_cap`; `windowDays` = `"1"` / `1.5` / `null` → 400 `invalid_window_days`; settings unchanged (**AC-7**).
- One JSON string money token → 400 `invalid_money` + stored unchanged per OC-5 route/field group (**AC-8**).

**Why this priority**: Kill QA survivors / close coverage gaps; test-kill intents T-F3-*.

**Independent test**: Additive `S51_03_*` tests only.

---

### User Story 4 — F-4 `ParsePaymentWires(null)` (Priority: P1)

Direct `OperatorBillService.ParsePaymentWires(null)` MUST return an empty `IReadOnlyList<PaymentInput>` (same as empty array), without `NullReferenceException` / `ArgumentNullException`. String amount still `invalid_money`; valid wires map field-for-field. HTTP `payments: null` unchanged.

**Why this priority**: Service null-safety; **OC-3**; mutant MI-A8/MI-A9.

**Independent test**: Service/domain unit test (**AC-9**); no HTTP host required.

---

### User Story 5 — Item 5 mutants.md hygiene (Priority: P2)

`specs/009-s51-03-strict-money-input/mutants.md` MUST equal the frozen table byte-for-byte (sha256 `f6762e69…`). Current kill report content MUST live in `mutant-kill-report.md` unchanged.

**Why this priority**: Spec doc hygiene (**OC-6**, **AC-10**); no runtime behaviour.

**Independent test**: `sha256sum` equality vs frozen store file.

---

### User Story 6 — Preservation + fence + gate (Priority: P2)

TDD RED-first; DDD validation in domain/service helpers; no existing assertion weakened; zero UI change; diff only allow-list; zero Lane 2 / `wwwroot/**`; mutants killed; exact-SHA CI 5/5 (**AC-11**).

---

### Edge Cases

- Making `WindowKind` `string?` also admits omitted property → must be `invalid_policy`, not silent default (**OC-4**, MI-A2).
- Do not change `Anchor` nullability (**OC-4**).
- Do not invent `invalid_money` for `ParsePaymentWires(null)` (**OC-3**).
- PC `<= 0` stays `invalid_rate` (not `invalid_money`); string `"0"` stays `invalid_money` via `ParseMoney` (**OC-1**, AC-4/AC-5).
- Optional offline `null`/`Undefined` → `null` (clearing behaviour preserved).
- HTTP `payments: null` remains binder 400; only direct service null is in scope.
- Do not edit `BillingExceptionUserMessages.cs` or `wwwroot/**`.

---

## Requirements *(mandatory)*

### Functional requirements

- **FR-001**: `BirthdaySettingsBody.WindowKind` MUST be `string?` so JSON `null` and omitted reach `RequireBirthdayWindowKind` → `400 invalid_policy` `{code,error,message}` not `problem+json`; settings unchanged (**F-1**, **AC-1**, **AC-2**, **OC-4**).
- **FR-002**: `UpdateBirthdaySettingsAsync` `windowKind` parameter MAY become `string?` solely to avoid nullable warnings; validation stays in `RequireBirthdayWindowKind` (**DDD**).
- **FR-003**: Existing birthday kind/percent/days success and reject paths MUST remain unchanged (**AC-3**). `anchor: null` out of scope.
- **FR-004**: Move `ParseRequiredPcRate` / `ParseOptionalPcRate` to `OperatorStrictMoneyJson` with identical semantics/messages; controller delegates; delete `ValidatePcRate` + `:81–82` (**F-2**, **OC-1**, **OC-2**, **AC-4**).
- **FR-005**: Direct unit tests for moved helpers covering required/optional null/Undefined/string/decimal/`0`/`-1`/valid (**AC-5**).
- **FR-006**: Top-up `giftToman` string/decimal/`null` reject + omitted→0 (**AC-6**).
- **FR-007**: Birthday `percent`/`windowDays` string/decimal/`null` reject with verbatim codes/messages (**AC-7**).
- **FR-008**: One string-token `invalid_money` reject + stored unchanged per OC-5 route/field group (**AC-8**, **OC-5**).
- **FR-009**: `ParsePaymentWires(null)` returns empty list; non-null behaviour unchanged (**AC-9**, **OC-3**).
- **FR-010**: Restore `specs/009-…/mutants.md` to frozen table; move kill report to `mutant-kill-report.md` (**AC-10**, **OC-6**).
- **FR-011**: TDD RED-first (RED proof on `agent/scratch/*` for DB-backed); DDD — no parse logic left in controllers beyond delegation; non-weakening; zero UI (**AC-11**).
- **FR-012**: Kill MI-A1..MI-A9 and T-F* intents; keep S51-03 regression mutants killed.
- **FR-013**: Exact-SHA `pull_request` CI 5/5 green; fence diff clean.

### Non-weakening / forbidden

- Do not delete, skip, or loosen existing asserts / expected values.
- Do not touch `wwwroot/**`, `BillingExceptionUserMessages.cs`, `ServerApplication.cs`, `OperatorBuffetServices.cs`, `OperatorControllers.cs`, Lane 2 files, `.github/**`.
- Do not open a PR in Stage 1.
- Stage 1 commit: **only** `specs/041-s51-03-strict-money-followups/**`.

### Locked product mutants (from criteria §5)

| ID | Intent | Must kill |
| --- | --- | --- |
| **MI-A1** | Revert `WindowKind` to non-nullable `string` | AC-1 (`problem+json`) |
| **MI-A2** | Map null `windowKind` to default `"birth_month"` | AC-1 DB-unchanged |
| **MI-A3** | Null kind → wrong code (`invalid_money`/`invalid_cap`) | AC-1 |
| **MI-A4** | Required helper drops `<= 0` check | AC-4/AC-5 |
| **MI-A5** | Optional helper treats null as `0` / stops mapping null | AC-5 |
| **MI-A6** | `invalid_rate`→`invalid_money` for numeric `<= 0`, or boundary `< 0` | AC-4/AC-5 |
| **MI-A7** | Required helper skips `ParseMoney` (legacy) | AC-4 string |
| **MI-A8** | Null guard returns synthetic payment or throws `invalid_money` | AC-9 |
| **MI-A9** | Guard swallows null element / changes string-amount reject | existing + AC-9 |

Regression: `M-BDAY-KIND`, `M-RATE-LEGACY-PARSER`, `M-BILL-PAYMENT-SKIP`, `M-BINDER-REJECT` still killed.

### Locked test-kill intents

| ID | Intent |
| --- | --- |
| **T-F1-1** | Drop "not problem+json" in AC-1 |
| **T-F1-2** | Drop DB/GET-unchanged in AC-1 |
| **T-F2-1** | PC regression asserts status only |
| **T-F2-2** | Remove optional-null helper case |
| **T-F3-1** | giftToman test sends string in `amountToman` |
| **T-F3-2** | Birthday token asserts 400 only |
| **T-F3-3** | Drop stored-unchanged on remaining-route test |
| **T-F4-1** | Null test asserts only "does not throw" |

---

## Success criteria *(mandatory)*

- **SC-001**: AC-1/AC-2 green — null and omitted `windowKind` → `invalid_policy` shape; RED→GREEN on base.
- **SC-002**: AC-3 green — no birthday kind/percent/days regression.
- **SC-003**: AC-4/AC-5 green — PC rates behaviour preserved; helpers in `OperatorStrictMoneyJson`; `ValidatePcRate` gone.
- **SC-004**: AC-6/AC-7/AC-8 green — F-3 coverage including all OC-5 groups.
- **SC-005**: AC-9 green — `ParsePaymentWires(null)` empty list.
- **SC-006**: AC-10 — `mutants.md` sha256 `f6762e69…`; kill report preserved separately.
- **SC-007**: AC-11 — TDD/DDD/fence/non-weakening/UI=0; mutants killed; CI 5/5.
- **SC-008**: Stage 1 ships specs only; **no implement**, **no PR** this stage.

---

## Out of scope (this lane)

- `anchor: null` binder shape (S51-03 follow-ups F1 / separate).
- Any `wwwroot/**` / Persian UI copy / layout / CSS.
- Lane 2 Issue #87 test-DB / CI files.
- Global `InvalidModelStateResponseFactory` changes (`ServerApplication.cs`).
- Editing `OperatorBuffetServices.cs` / `OperatorControllers.cs` / `BillingExceptionUserMessages.cs`.
- Opening a PR in Stage 1.
- Implementing product/test code in Stage 1.
