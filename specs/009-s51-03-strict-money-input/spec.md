# Feature Specification: S51-03 strict server check of money inputs

**Feature Branch**: `cursor/s51-03-strict-money` (git); SpecKit dir `specs/009-s51-03-strict-money-input`

**Created**: 2026-12-17

**Status**: Draft — specify done; clarify questions unanswered (see `clarify-questions.md`). Do not plan/tasks/implement until the coordinator writes `APPROVED: implement specs/009-s51-03-strict-money-input`.

**Input**: KERNEL-SK v1 Checkpoint v2.1 / v3 — S51-03 strict server check of money inputs: specify + clarify ONLY

**Product / copy**: Artifacts English; operator-visible `message` Persian. Invented Persian = defect. Any new operator-visible Persian rejection sentence is BUSINESS clarify for صادق (agent must not decide).

**Base commit**: `661d55088a67d356ce02be3de9ffb55c1ca5cbd1` (`origin/main`, verified `git ls-remote`)

**Criteria source**: LOCK-1 `/workspace/briefs/s51-03/criteria.md` (sha256 `852d9f663571e91c363fc9754d2df61cc6ccc33e230c16dd07c1c351422b74da`) — attached upload used in this environment; C1–C7 below are **verbatim**. Do not add, rewrite, or weaken. Anything new → `follow-ups.md` only.

**Related (read-only)**: PR #89 merge `661d5508`; `OperatorMoneyValidation.MaxToman`; wallet top-up / correction / gift; `UpdateBirthdaySettingsAsync`. Rulings already made: brief §11 addendum (B2) overrides §8-ب.9 (O6) so the server also rejects; birthday percent outside 0–100 is rejected by the server.

---

## Goal

On every in-scope money route, reject money/count JSON inputs that are JSON strings, decimals, or integers with more than 15 digits, and reject money amounts whose magnitude exceeds `MaxToman`, with HTTP 400 and the existing `{code, error, message}` shape — without coercing or storing bad values, and without changing money calculation. Separately, birthday-settings save must reject percent outside 0–100, unknown `windowKind`, and `windowDays < 1`, storing nothing on reject. Server only; no UI.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA vs `origin/main` | **PASS** — `git ls-remote origin refs/heads/main` = `661d55088a67d356ce02be3de9ffb55c1ca5cbd1`; local branch `cursor/s51-03-strict-money` created from that SHA |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| Criteria LOCK-1 | **PASS** — C1–C7 copied verbatim from attached criteria (sha256 match) |
| Goal already met? | **NO** — gaps in § Evidence |

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| Domain/service strict money/count validation (and birthday save validation) | Testable without HTTP host (C7); controllers only delegate |
| Operator money write routes named in § Field inventory (final set after TECHNICAL clarify Q3) | Reject bad JSON; do not change calculation (C3) |
| `UpdateBirthdaySettingsAsync` path | C4 range/kind checks; store nothing on reject |
| `tests/GameClub.Server.Tests/**` | Behavioural tests from criteria worked examples |
| `specs/009-s51-03-strict-money-input/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- How money is calculated (billing engine, rounding engine, settlement math)
- Operator-panel or kiosk **UI** (C5); kiosk / shell / firewall / CI workflow
- Wallet forms, rounding settings, opening-debt **behaviour** changes (type/range reject only)
- `PackageRemoval*` must stay untouched
- Invented Persian copy

### Hard rules for later implement (must remain true in this spec)

- **R2a TDD / R2b DDD**: validation lives in domain/service code testable without the HTTP host; controllers only delegate (C7). Red→green per behaviour; never delete/skip/loosen tests to get green.
- **MONEY**: do not change how money is calculated (C3), including negative opening balance allowed today.
- **Invented Persian = defect.** Final rejection `message` strings locked in § Clarifications after BUSINESS answers (Q1/Q2).

---

## GO criteria (LOCK-1 — VERBATIM)

Source: `/workspace/briefs/s51-03/criteria.md` sha256 `852d9f663571e91c363fc9754d2df61cc6ccc33e230c16dd07c1c351422b74da`

C1. On every money route, including wallet top-up correction, a money or count JSON field that is a JSON string (example "100"), a decimal (example 10.5), or an integer with more than 15 digits is rejected with HTTP 400. It is not coerced and not stored.
C2. A money amount whose magnitude is greater than MaxToman (999_999_999_999_999, 15 digits) is rejected with HTTP 400 on every money route, including wallet correction. The 15-digit cap is the same MaxToman already on main.
C3. A request that is accepted today with a JSON integer inside the existing allowed range stays accepted, and the stored money result is unchanged. This slice does not change how money is calculated, including the existing rule that a negative opening balance is allowed.
C4. Saving birthday settings rejects a percent outside 0–100 inclusive, a windowKind other than the kinds the product already accepts (exact_day, birth_month, day_window), and windowDays < 1. A rejected save stores nothing.
C5. No operator-panel or kiosk UI change. Server only.
C6. A rejection uses the existing API error shape {code, error, message}. If the operator-visible Persian sentence for these rejections is new copy, the coding agent must not invent it: it is a BUSINESS clarify question for صادق. Reuse an existing Persian invalid-amount sentence only if the spec shows that sentence already exists for this case.
C7. The check lives in domain/service code that can be tested without the HTTP host. Controllers only delegate. DDD and TDD.

Out of scope: wallet forms, rounding settings, rounding engine, settlement, opening-debt behaviour changes, UI, kiosk, shell, firewall, CI workflow changes.

- Mutants: app code only, locked after plan and before implement, not in this run.

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 |
| D2 | C2 |
| D3 | C3 |
| D4 | C4 |
| D5 | C5 |
| D6 | C6 |
| D7 | C7 |

---

## Evidence from main (`661d5508`)

### MaxToman today

| Piece | Evidence |
| --- | --- |
| Constant | `OperatorMoneyValidation.MaxToman = 999_999_999_999_999L` — `OperatorMoneyValidation.cs:5` |
| Call sites on main | **Only** `OperatorPcRatesController.ValidatePcRate` — `OperatorPcRatesController.cs:101–106` (`toman > MaxToman` → `invalid_rate` + «عدد معتبر وارد کنید.») |
| Game tariff rates | Use `GameRateTomanParser` — **no** `MaxToman` check on main |
| Wallet top-up / correction / gift | Bind `long`; no MaxToman / strict JSON-kind check in service |

### Birthday settings save today (no range/kind check)

| Piece | Evidence |
| --- | --- |
| HTTP | `PUT /api/operator/members/settings/birthday` — `OperatorMemberControllers.cs:144–150` (`BirthdaySettingsBody`: `Percent`, `WindowKind`, `WindowDays`, `Anchor`) |
| Service | `UpdateBirthdaySettingsAsync` — `OperatorMemberServices.cs:673–682` stores `BirthdayPercent`, `BirthdayWindowKind`, `BirthdayWindowDays`, `BirthdayWindowAnchor` with **no** range or kind check |
| Accepted kinds (product comment / mapper) | Entity comment `exact_day \| birth_month \| day_window` — `MemberEntities.cs:41–42`; mapper — `MemberSettingsMapper.cs:30–35` (`birth_month`, `day_window`+anchor, else ExactDay). Unknown kind currently **silently** maps to ExactDay on read, and is still **stored** on write |
| Contrast | Combined discount cap already rejects `<0`/`>100` — `OperatorMemberServices.cs:688–690` (`invalid_cap`) |

### Wallet money routes (bind as `long` today)

| Route | Fields | Evidence |
| --- | --- | --- |
| `POST .../wallet/top-up` | `amountToman`, `giftToman` | `OperatorMemberControllers.cs:18–36` |
| `POST .../wallet/top-ups/{id}/correct` | `newAmountToman`, `newGiftToman` | `OperatorMemberControllers.cs:55–64`; service `CorrectTopUpRequest` — `OperatorMemberWalletGiftCorrection.cs:203–214` |
| `POST .../wallet/gift` | `giftToman` | `OperatorMemberControllers.cs:85–91` |
| `POST .../opening-balance` | `realToman`, `giftToman`, `debtToman` (+ `lifetimeHours`) | `OpeningBalanceRequest` — `OperatorMemberServices.cs:482–487`; controller `OperatorMemberControllers.cs:94–98` |
| `PUT .../settings/debt-floor` | `floorToman` | `OperatorMemberControllers.cs:101–107` |
| `PUT .../settings/operator-gift-cap` | `maxToman`, `maxPercent` | `OperatorMemberControllers.cs:38–48` |

Existing positivity / non-negativity checks (calculation/policy, not JSON-kind): top-up `amountToman <= 0` → `invalid_amount` (`OperatorMemberServices.cs:130–132`); correction non-negative (`OperatorMemberWalletGiftCorrection.cs:214`).

### Rate money routes (JsonElement parsers; strings accepted today)

| Route | Fields | Evidence |
| --- | --- | --- |
| `PUT /api/operator/pc-rates/{groupId}` | `onlineDay`, `onlineNight`, `offlineDay`, `offlineNight` | `OperatorPcRatesController.cs:39–68`, `94–106` |
| `POST/PUT /api/operator/game-titles` | `rates[].hourlyToman`, `rates[].nightHourlyToman`; count `rates[].playerCount` | `OperatorGameTariffController.cs:49–54`, `82–101` |
| Parser | **Accepts JSON strings** (digit / grouped) and rejects non-digit number raw text | `GameRateTomanParser.cs:27–35` (string path), `39–54` (number path) |

C1 requires JSON **strings** to be rejected (not coerced). On rate routes this is a behaviour change vs main’s string-accepting parser. Persian for that rejection is BUSINESS if not an existing sentence already shown for this case (Q1).

### Other operator money / count JSON write fields on main (route-set pending Q3)

Listed for inventory completeness; inclusion in C1/C2 “every money route” is **TECHNICAL clarify Q3** (settlement / catalog / prepaid / payments sit near out-of-scope labels in the criteria footer).

| Route | Money / count JSON fields | Evidence |
| --- | --- | --- |
| `POST .../prepaid/amount` | `amountToman` | `OperatorControllers.cs:283–287` |
| `POST .../prepaid/duration` | `minutes` (count) | `OperatorControllers.cs:277–280` |
| `POST .../bill/confirm`, preview, buffet-only confirm/preview | `payments[].amountToman` | `ConfirmRequest` / `PaymentInput` — `OperatorControllers.cs:275`, `301`, `490`, `510`; `OperatorBillService.cs:403` |
| `POST .../sale/lines`, buffet-only lines | `customAmountToman` | `OperatorControllers.cs:460–464`, `482` |
| `PUT .../catalog/items/{id}` | `unitPriceToman`; counts `stockQuantity`, `lowStockWarningThreshold` | `OperatorControllers.cs:439–445` |
| `POST .../catalog/items/{id}/stock-adjust` | `delta` (count) | `OperatorControllers.cs:454` |
| `POST /api/operator/shift/open` | `openingFloatToman` | `OperatorShiftControllers.cs:27–31` |
| `POST /api/operator/shift/close` | `actualCashToman`, `actualCardReaderToman` | `OperatorShiftControllers.cs:50–66` |
| `PUT .../settings/level-ladder` | `minimumLifetimeHours` (count-like); `discountPercent` | `OperatorMemberControllers.cs:110–115` |
| Session `playerCount` body | `playerCount` | `OperatorControllers.cs:219–222` |

**Kiosk** money JSON (e.g. `StartGuestBody.AmountToman` — `KioskControllers.cs:183–197`) is **out of scope** (criteria out-of-scope: kiosk).

### Existing Persian sentences (candidates for reuse — C6; agent must not invent)

| Code | Persian `message` in catalog | File:line | Notes |
| --- | --- | --- | --- |
| `invalid_money` | «مبلغ را درست وارد کنید.» | `BillingExceptionUserMessages.cs:67` | General invalid money |
| `invalid_rate` | «عدد معتبر وارد کنید.» | `BillingExceptionUserMessages.cs:75`; also thrown at `OperatorPcRatesController.cs:49–54`, `105` | Used for PC rate parse/MaxToman today |
| `invalid_policy` | «تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.» | `BillingExceptionUserMessages.cs:74` | Catalog only; **not thrown** on birthday save today |
| `invalid_window_days` | «تعداد روزهای بازه باید دست‌کم ۱ باشد.» | `BillingExceptionUserMessages.cs:84` | Catalog only; **not thrown** on birthday save today |
| `invalid_cap` | «سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.» | `BillingExceptionUserMessages.cs:53` | Used by discount-cap save (`OperatorMemberServices.cs:688–690`), not birthday |
| `invalid_amount` | «مبلغ رزرو باید مثبت باشد.» | `BillingExceptionUserMessages.cs:51` | Prepaid-oriented; poor fit for generic type/MaxToman reject |
| Parser const | «مقدار نرخ نامعتبر است؛ فقط رقم با جداکننده هزارگان مجاز است.» | `GameRateTomanParser.cs:12` | Thrown for bad rate shapes today; **encourages strings** — conflicts with C1 string reject |

Reuse is allowed **only** when the spec shows the sentence already exists for this case (C6). Whether these catalog lines count as “this case” is BUSINESS Q1/Q2 — agent does not pick.

### Error shape (C6)

`ApiExceptionMiddleware.WriteJsonErrorAsync` writes `error`, `code`, `message` — `ApiMiddleware.cs:175–188`. Rejections in this slice must use that shape (HTTP 400), not ASP.NET default model-binding / `problem+json` bodies.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Strict money/count JSON on wallet correction and peers (Priority: P1)

An operator (or integration client) posts a wallet top-up correction (and other in-scope money routes). If a money/count field is a JSON string, a decimal, or an integer with more than 15 digits, or a money amount’s magnitude exceeds `MaxToman`, the server returns HTTP 400 with `{code, error, message}`, does not coerce, and does not store. Valid JSON integers in today’s allowed range still succeed with unchanged stored money results.

**Why this priority**: Criteria goal + N1 (wallet correction); closes DEFECTS U10/U12/U13 class gaps where MaxToman is PC-rates-only today.

**Independent Test**: Domain/service unit tests with raw JSON tokens / long values (no HTTP host), plus one HTTP smoke per route class after clarify locks the route set.

**Acceptance Scenarios**:

1. **Given** a correctable top-up, **When** `newAmountToman` is JSON `"100"`, **Then** HTTP 400, nothing stored (C1).
2. **Given** the same, **When** `newAmountToman` is `10.5`, **Then** HTTP 400, nothing stored (C1).
3. **Given** the same, **When** `newAmountToman` is an integer with more than 15 digits, **Then** HTTP 400, nothing stored (C1).
4. **Given** the same, **When** magnitude `> MaxToman` (15 nines), **Then** HTTP 400, nothing stored (C2).
5. **Given** a JSON integer inside today’s allowed range, **When** correction (or peer route) runs, **Then** accepted and stored money result unchanged vs pre-slice behaviour (C3).

---

### User Story 2 — Birthday settings save validation (Priority: P1)

A manager saves birthday settings. Percent outside 0–100, unknown `windowKind`, or `windowDays < 1` is rejected with HTTP 400; settings row unchanged.

**Why this priority**: Explicit C4; currently unconstrained write at `OperatorMemberServices.cs:673–682`.

**Independent Test**: Service-level tests calling `UpdateBirthdaySettingsAsync` (or extracted validator) without HTTP host.

**Acceptance Scenarios**:

1. **Given** valid auth, **When** `percent` is `-1` or `101`, **Then** HTTP 400 and DB birthday fields unchanged (C4).
2. **Given** valid auth, **When** `windowKind` is not `exact_day` / `birth_month` / `day_window`, **Then** HTTP 400 and nothing stored (C4).
3. **Given** valid auth, **When** `windowDays` is `0`, **Then** HTTP 400 and nothing stored (C4).
4. **Given** `percent=10`, `windowKind=birth_month`, `windowDays=1` (valid today), **When** saved, **Then** accepted as today (C3 spirit for non-money settings).

---

### User Story 3 — Error shape and no UI (Priority: P2)

Rejections expose `{code, error, message}` only; no operator-panel or kiosk UI files change.

**Why this priority**: C5 + C6; keeps panel/kiosk clients on the existing error contract.

**Independent Test**: Diff allow-list excludes `wwwroot/operator/**`, kiosk projects; HTTP assert body keys.

**Acceptance Scenarios**:

1. **Given** any C1/C2/C4 rejection, **When** response is read, **Then** JSON has `code`, `error`, `message` (C6).
2. **Given** the implement diff, **When** reviewed, **Then** no operator UI / kiosk UI changes (C5).

---

### Edge Cases

- JSON integer with 15 digits equal to `MaxToman` (999_999_999_999_999): **accepted** by C2 (reject only when magnitude **greater than** MaxToman), subject to existing route rules (e.g. positivity).
- JSON integer with 16 digits that still fits in `Int64`: rejected by C1 (>15 digits) and/or C2 if magnitude > MaxToman.
- Negative money where today allowed (opening debt / negative opening): still allowed when JSON is a plain integer in range (C3); still reject string/decimal/>15 digits/over MaxToman magnitude.
- Rate routes that today accept digit **strings** via `GameRateTomanParser`: after this slice, strings must be rejected (C1) if those routes are in the locked route set (Q3).
- Birthday `anchor`: C4 does not require validation; unknown anchor behaviour stays FOLLOW-UP unless clarify extends (do not invent).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST reject in-scope money/count JSON fields that are JSON strings, decimals, or integers with more than 15 digits with HTTP 400; MUST NOT coerce or store (C1).
- **FR-002**: System MUST reject in-scope money amounts whose magnitude is greater than `OperatorMoneyValidation.MaxToman` with HTTP 400 (C2); MUST reuse the same constant already on main (`OperatorMoneyValidation.cs:5`).
- **FR-003**: System MUST keep accepting requests that are accepted today with JSON integers inside existing allowed ranges, with unchanged stored money results / calculation (C3).
- **FR-004**: System MUST reject birthday settings save when percent ∉ [0,100], `windowKind` ∉ {`exact_day`,`birth_month`,`day_window`}, or `windowDays < 1`, and MUST store nothing on reject (C4).
- **FR-005**: Implement diff MUST NOT change operator-panel or kiosk UI (C5).
- **FR-006**: Rejections MUST use `{code, error, message}`; Persian `message` MUST come from BUSINESS clarify or an existing sentence the spec cites for this case (C6).
- **FR-007**: Validation MUST live in domain/service code testable without the HTTP host; controllers only delegate (C7).

### Key Entities

- **Strict money/count token**: a JSON value that must be a plain integer literal within digit/magnitude rules before domain money rules apply.
- **MaxToman**: `999_999_999_999_999` (`OperatorMoneyValidation.MaxToman`).
- **Birthday settings**: `Percent`, `WindowKind`, `WindowDays`, `Anchor` on `BranchMemberSettings` via `UpdateBirthdaySettingsAsync`.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: For each in-scope money route locked by clarify, string / decimal / >15-digit examples return HTTP 400 and leave storage unchanged.
- **SC-002**: Magnitude `MaxToman+1` (where representable) returns HTTP 400 on those routes; `MaxToman` integer does not fail C2 itself.
- **SC-003**: Characterization of a pre-slice accepted integer request still passes with identical stored money result.
- **SC-004**: Birthday save rejects percent 101, kind `nope`, `windowDays=0` with no DB change; valid save still works.
- **SC-005**: Domain/service tests cover C1/C2/C4 without `WebApplicationFactory`; controller tests only assert delegation/HTTP shape.

---

## Assumptions

- Base remains `661d55088a67d356ce02be3de9ffb55c1ca5cbd1` for file:line citations.
- “Count” JSON fields means integer quantity-like inputs on in-scope money routes (e.g. `playerCount`, `windowDays`, stock deltas) — exact set locked by TECHNICAL Q3/Q4; percentages may be money-adjacent but birthday percent is governed by C4.
- Kiosk HTTP APIs stay out of this slice’s acceptance claims.
- `PackageRemoval*` remains 59/59 and untouched.
- No plan/tasks/implement in this run.

---

## Clarifications

Recorded 2026-12-17 18:55 Tehran (بن relay). Answers below are verbatim.

### BUSINESS (صادق)

#### Q1. Persian message for C1/C2 money/count rejections

Q1 BUSINESS, صادق, 2026-12-17 18:54 Tehran, card t1627s6480, verbatim:
برای رد عدد پول نامعتبر جملهٔ «مبلغ را درست وارد کنید.» نشان داده شود
Option A. Sentence «مبلغ را درست وارد کنید.» (catalog invalid_money).

#### Q2. Persian message for C4 birthday-settings rejections

Q2 BUSINESS, صادق, 2026-12-17 18:55 Tehran, card t1627s6484, verbatim:
برای درصد بیرون از ۰ تا ۱۰۰ «سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.»، برای نوع بازهٔ نامعتبر «تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.»، و برای تعداد روز کمتر از ۱ «تعداد روزهای بازه باید دست‌کم ۱ باشد.»
Option B.
- percent outside 0–100: invalid_cap «سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.»
- bad windowKind: invalid_policy «تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.»
- windowDays < 1: invalid_window_days «تعداد روزهای بازه باید دست‌کم ۱ باشد.»

### TECHNICAL (بن)

#### Q3. Which operator write routes are “every money route”

Q3 TECHNICAL, بن: C. Every operator write route whose JSON body carries a money field is in scope, including bill tender payments[].amountToman, prepaid amount, shift open/close cash, catalog prices, and wallet correction. Settlement and opening-debt behaviour stay unchanged (C3); only the input check is added. Kiosk stays out. Routes that are not operator writes stay out.

#### Q4. What counts as a count JSON field

Q4 TECHNICAL, بن: A, with a limit. Count means a quantity the operator types as an integer on an in-scope route, and the named one is playerCount on game-title rate rows. Birthday windowDays, percent and windowKind stay under C4 only. Do not apply C1 to every integer property. Stock delta, ladder hours, session integers and prepaid minutes are follow-ups unless they are money amounts, in which case Q3 C already covers them.

#### Q5. Mechanism so C1 applies to long-bound bodies and stays DDD

Q5 TECHNICAL, بن: A. A domain strict parser next to OperatorMoneyValidation, used from the services. Controllers pass the raw JSON token (JsonElement) and only delegate. Default long binding must not be the thing that rejects, because its body is not {code, error, message} and that would break C6. No global silent coercion. Valid JSON integers accepted today stay accepted (C3).

---

## FOLLOW-UPS (non-criteria)

See `follow-ups.md`. Nothing here weakens C1–C7.
