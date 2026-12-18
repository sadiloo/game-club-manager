# Implementation Plan: S51-03 strict server check of money inputs

**Branch**: `cursor/s51-03-strict-money` | **Date**: 2026-12-18 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/009-s51-03-strict-money-input/spec.md` (LOCK-1 C1–C7 + clarify Q1–Q5 locked).

**Plan model**: plain Auto / `Auto معمولی` (صادق 2026-12-18 04:03 Tehran, card `t1627s6490`) — **plan stage only**. Do not tasks/implement until `APPROVED: implement specs/009-s51-03-strict-money-input`.

**Base**: git tip `4f5b5dd1dbf3fec9d10a019d63840591d111cd72` on `cursor/s51-03-strict-money` (ancestor `main` `661d55088a67d356ce02be3de9ffb55c1ca5cbd1`). File:line citations are for that main tree.

## Summary

Add a **domain strict money/count JSON parser** next to `OperatorMoneyValidation` and wire every in-scope **operator write** money field through services that consume raw `JsonElement` tokens (controllers only delegate). Reject JSON strings, decimals, integers with more than 15 digits, and money magnitudes `> MaxToman` with HTTP 400 `{code,error,message}` and locked `invalid_money` Persian — without coercing, without changing money calculation (including negative opening balance). Separately, harden `UpdateBirthdaySettingsAsync` for C4 with locked `invalid_cap` / `invalid_policy` / `invalid_window_days` messages. No UI, no kiosk, no invented Persian.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / .NET 10 (`GameClub.Server`); also net48 where solution multi-targets (compile on Linux; run net48 in Windows CI only) |
| Storage | PostgreSQL via EF Core — **no new tables/columns** expected (validation only) |
| Testing | xUnit via `scripts/agent/test.sh`; domain/service unit tests **without** HTTP host; HTTP integration via existing `GameClub.Server.Tests` factory |
| Stack | No new NuGet dependencies |
| Allowed (later implement) | Domain parser + service validation; operator controllers/DTOs that currently bind money as `long`/`int` → raw `JsonElement` (or equivalent raw-token handoff); rate parsers that today accept strings; `UpdateBirthdaySettingsAsync`; `tests/GameClub.Server.Tests/**`; this feature dir |
| Forbidden | UI (`wwwroot/operator/**`, kiosk clients); money **calculation** / rounding engine / settlement behaviour / opening-debt **behaviour**; inventing Persian; `PackageRemoval*`; CI yaml; shell/firewall |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A (صادق) | C1/C2 → «مبلغ را درست وارد کنید.» / `invalid_money` | Domain money/count rejects throw `ApiException(400, "invalid_money", that exact sentence)` (catalog already has it) |
| Q2 B (صادق) | Birthday percent → `invalid_cap`; bad kind → `invalid_policy`; `windowDays < 1` → `invalid_window_days` (exact catalog sentences) | `UpdateBirthdaySettingsAsync` (or extracted validator it calls) throws those codes before any write |
| Q3 C (بن) | Every operator write whose JSON body carries a money field is in scope | Full matrix in § Route & field matrix; kiosk / non-operator out |
| Q4 A limited (بن) | Only extra C1 count = `playerCount` on game-title rate rows; birthday under C4 only; stock/ladder/session/prepaid-minutes FOLLOW-UP | Do not C1-scan every integer property |
| Q5 A (بن) | Domain strict parser beside `OperatorMoneyValidation`; services use it; controllers pass `JsonElement`; default `long` binding must not be the reject path | No global silent coerce; C6 shape preserved |

## Locked error codes & Persian (verbatim — zero invented copy)

| Case | `code` | Exact `message` |
| --- | --- | --- |
| C1/C2 money or in-scope count token reject (string, decimal, >15 digits, magnitude > MaxToman) | `invalid_money` | `مبلغ را درست وارد کنید.` |
| C4 percent outside 0–100 inclusive | `invalid_cap` | `سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.` |
| C4 `windowKind` not in `{exact_day, birth_month, day_window}` | `invalid_policy` | `تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.` |
| C4 `windowDays < 1` | `invalid_window_days` | `تعداد روزهای بازه باید دست‌کم ۱ باشد.` |

Response shape (C6): existing `ApiMiddleware.WriteJsonErrorAsync` keys `error`, `code`, `message` (`ApiMiddleware.cs:175–188`). Do not introduce `problem+json` or binder-default bodies for these rejects.

Catalog already contains these strings (`BillingExceptionUserMessages.cs:53`, `67`, `74`, `84`). Throw-site messages must match so middleware pass-through / overwrite still shows the locked text.

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec LOCK-1 unchanged | PASS — plan does not rewrite C1–C7 |
| DDD / TDD (C7, Q5 A) | PASS — domain parser + service tests without HTTP host |
| No invented Persian | PASS — only Q1/Q2 locked sentences |
| No UI / kiosk | PASS |
| Money calculation unchanged (C3) | PASS — validation only |
| Complexity | No extra projects; single domain helper + service call sites |

---

## Approach

### 1. Domain strict parser (Q5 A, C1, C2, C7)

Place a static helper **next to** `OperatorMoneyValidation` (same folder/namespace), e.g. extend `OperatorMoneyValidation.cs` or add `OperatorStrictMoneyJson.cs` beside it under `src/GameClub.Server/Operator/`.

**Reuse** `OperatorMoneyValidation.MaxToman = 999_999_999_999_999L` (`OperatorMoneyValidation.cs:5`) — do not redefine.

#### Money parse (`ParseMoneyToman(JsonElement) -> long`)

Reject with `invalid_money` + locked Q1 sentence when any of:

| Rule | Example |
| --- | --- |
| `ValueKind` is `String` (any string, including digit strings) | `"100"` |
| `ValueKind` is `Number` but raw text is not a strict optional-sign ASCII integer (`^-?[0-9]+$`) | `10.5`, `1e3`, `01` policy: treat non-canonical raw as reject if not matching integer regex — prefer reject decimals and exponents; leading zeros: reject if raw has more than one digit and leading `0` (align with “not coerced”) |
| Digit count of the absolute decimal representation (excluding sign) **> 15** | `1000000000000000` (16 digits) |
| Parsed magnitude `> MaxToman` | `MaxToman + 1` when representable |

Accept and return `long` when the token is a JSON number whose raw text is a plain integer within digit/magnitude rules — **including negatives** required for C3 opening-debt / negative opening paths.

After a successful strict parse, **existing** service rules still apply unchanged (positivity for top-up, non-negative gift, rate `> 0`, etc.). Strict parse does **not** replace those rules and does **not** change billing math.

#### Count parse for game-title `playerCount` only (Q4 A)

`ParseCount(JsonElement) -> int` (or `long` then range-check with existing game-tariff rules): same JSON-kind / decimal / >15-digit rejects as money (`invalid_money`). No separate MaxToman money-magnitude rule unless the integer’s magnitude also exceeds MaxToman (C2 is money amounts; for counts, C1’s >15-digit clause is enough). Null optional `playerCount` stays allowed where today’s DTO allows null.

#### Birthday numerics (C4 only — not C1 matrix)

Parse `percent` / `windowDays` from `JsonElement` as plain JSON integers (reject string/decimal so binder cannot own the failure). Then:

- percent ∉ `[0,100]` → `invalid_cap` + locked sentence  
- `windowDays < 1` → `invalid_window_days` + locked sentence  
- non-integer token for percent → `invalid_cap` (same locked sentence; no new copy)  
- non-integer token for windowDays → `invalid_window_days` (same locked sentence; no new copy)  
- `windowKind` not exactly one of `exact_day` / `birth_month` / `day_window` → `invalid_policy` + locked sentence  

`anchor` remains unchecked this slice (FOLLOW-UP F1).

#### Rate routes vs `GameRateTomanParser`

Today `GameRateTomanParser` **accepts strings** (`GameRateTomanParser.cs:27–35`) and PC MaxToman uses `invalid_rate` + «عدد معتبر وارد کنید.» (`OperatorPcRatesController.cs:103–105`). For in-scope C1/C2 rejects, **switch wire validation** to the domain strict money parser (`invalid_money`). After a successful strict `long`, keep existing rate positivity / offline-pair / mode rules. Do not keep a string-accepting path on in-scope rate fields (would violate C1).

### 2. Service-layer validation (no HTTP host)

Services own throws; controllers never interpret money tokens.

| Service area | Change |
| --- | --- |
| `OperatorMemberWalletService` / gift-correction partial | `TopUpAsync`, `CorrectTopUpAsync`, `IssueGiftAsync`, `RecordOpeningBalanceAsync`, `SetDebtFloorAsync`, `SetOperatorGiftCapAsync` accept already-parsed `long` **from** a service entry that first ran strict parse, **or** accept `JsonElement` and parse internally — prefer parse at the service boundary so unit tests call the same method controllers use |
| `UpdateBirthdaySettingsAsync` | Validate percent / kind / windowDays **before** mutate; return/throw without `SaveChanges` on reject (C4) |
| PC rates | Move parse + MaxToman out of controller into a service (new thin `OperatorPcRatesService` **or** existing rate helper) that takes `JsonElement` fields |
| `GameTariffService.SaveTitleAsync` | Accept strict-parsed rate lines / parse `JsonElement` rates + `playerCount` inside service (`OperatorGameTariffController.MapRates` must not remain the reject owner) |
| `OperatorPrepaidService.StartAmountAsync` | Strict money at boundary |
| `OperatorBillService` confirm/preview paths | Strict-parse each `payments[].amountToman` before tender math (math unchanged) |
| Buffet sale line / catalog put | Strict money for `customAmountToman` / `unitPriceToman` |
| Shift open/close | Strict money for `openingFloatToman`, `actualCashToman`, `actualCardReaderToman` (behaviour of settlement/close math unchanged — C3 / out-of-scope settlement) |

### 3. Controllers only delegate (raw `JsonElement`)

Replace `long` / `long?` money properties on in-scope request DTOs with `JsonElement` / `JsonElement?` (or read those properties from a parent `JsonElement` body). Controllers pass tokens to services and return service results. **Do not** rely on ASP.NET model binding of `long` to reject bad JSON (wrong body shape → fails C6).

Nested `payments[]`: each payment object’s `amountToman` must arrive as `JsonElement` (change `PaymentInput` wire DTO used by controllers; keep internal long after parse).

### 4. No UI / no calculation change

- No edits under `wwwroot/operator/**`, kiosk UI, shell, firewall, CI.  
- No changes to Billing rounding/settlement formulas; only reject bad inputs earlier.  
- Negative opening balance remains allowed when JSON integers are in today’s accepted range (C3).

---

## Route & field matrix (Q3 = C, Q4 = A limit)

Base citations: `main` `661d5508`.

### In scope — money fields (C1/C2 → `invalid_money`)

| HTTP | Money JSON fields | Controller evidence | Service / notes |
| --- | --- | --- | --- |
| `POST /api/operator/members/customers/{id}/wallet/top-up` | `amountToman`, `giftToman` | `OperatorMemberControllers.cs:18–36` | `TopUpAsync` `OperatorMemberServices.cs:117+` |
| `POST /api/operator/members/wallet/top-ups/{topUpGroupId}/correct` | `newAmountToman`, `newGiftToman` | `OperatorMemberControllers.cs:55–64` | `CorrectTopUpAsync` `OperatorMemberWalletGiftCorrection.cs:203–214` (**N1**) |
| `POST /api/operator/members/customers/{id}/wallet/gift` | `giftToman` | `OperatorMemberControllers.cs:85–91` | `IssueGiftAsync` |
| `POST /api/operator/members/customers/{id}/opening-balance` | `realToman`, `giftToman`, `debtToman` | `OperatorMemberControllers.cs:94–98`; DTO `OperatorMemberServices.cs:482–487` | `RecordOpeningBalanceAsync` — negatives allowed per C3 after strict int parse |
| `PUT /api/operator/members/settings/debt-floor` | `floorToman` | `OperatorMemberControllers.cs:101–107` | `SetDebtFloorAsync` |
| `PUT /api/operator/members/settings/operator-gift-cap` | `maxToman` | `OperatorMemberControllers.cs:38–48` | `SetOperatorGiftCapAsync` `OperatorMemberWalletGiftCorrection.cs:82+` (`maxPercent` not C1 — Q4) |
| `PUT /api/operator/pc-rates/{groupId}` | `onlineDay`, `onlineNight`, `offlineDay`, `offlineNight` | `OperatorPcRatesController.cs:39–68`, `94–106` | Move MaxToman + kind checks to domain/service; C1/C2 use `invalid_money` |
| `POST /api/operator/game-titles` / `PUT /api/operator/game-titles/{id}` | `rates[].hourlyToman`, `rates[].nightHourlyToman` | `OperatorGameTariffController.cs:49–54`, `82–101` | Via `GameTariffService`; stop string accept |
| `POST /api/operator/sessions/{id}/prepaid/amount` | `amountToman` | `OperatorControllers.cs:283–287` | `OperatorPrepaidService.StartAmountAsync` |
| `POST .../bill/confirm`, bill preview, buffet-only confirm/preview | `payments[].amountToman` | `OperatorControllers.cs:275`, `202`, `301`, `490`, `510`; `PaymentInput` `OperatorBillService.cs:403` | Parse each tender amount before existing bill logic |
| `POST .../sale/lines`, buffet-only lines | `customAmountToman` | `OperatorControllers.cs:460–464`, `482` | `OperatorBuffetServices` add-line |
| `PUT /api/operator/catalog/items/{id}` | `unitPriceToman` | `OperatorControllers.cs:439–445` | Catalog upsert service |
| `POST /api/operator/shift/open` | `openingFloatToman` | `OperatorShiftControllers.cs:27–31` | `OpenShiftAsync` |
| `POST /api/operator/shift/close` | `actualCashToman`, `actualCardReaderToman` | `OperatorShiftControllers.cs:50–66` | `CloseAsync` — input check only; close/settlement behaviour unchanged |

### In scope — count field under C1 (Q4 A only)

| HTTP | Count JSON field | Evidence |
| --- | --- | --- |
| `POST/PUT /api/operator/game-titles` | `rates[].playerCount` | `OperatorGameTariffController.cs:54`, `101` |

### In scope — birthday (C4 codes, not C1)

| HTTP | Fields | Evidence |
| --- | --- | --- |
| `PUT /api/operator/members/settings/birthday` | `percent`, `windowKind`, `windowDays` (+ `anchor` unchecked) | `OperatorMemberControllers.cs:144–150`; `UpdateBirthdaySettingsAsync` `OperatorMemberServices.cs:673–682` |

### Explicitly out of scope

| Item | Reason |
| --- | --- |
| Kiosk APIs (e.g. `StartGuestBody.AmountToman` `KioskControllers.cs:183–197`) | Q3 / criteria: kiosk out |
| Non-operator writes / session API outside `/api/operator` | Q3 |
| Operator UI / kiosk UI / shell / firewall / CI | C5 + criteria footer |
| `POST .../prepaid/duration` `minutes` | Q4 FOLLOW-UP (not money; not named count) |
| `POST .../catalog/.../stock-adjust` `delta`; catalog `stockQuantity` / `lowStockWarningThreshold` | Q4 FOLLOW-UP |
| Level ladder `minimumLifetimeHours` / `discountPercent` | Q4 FOLLOW-UP |
| Session `playerCount` body (`OperatorControllers.cs:219–222`) | Q4 — only game-title rate row `playerCount` |
| Gift-cap `maxPercent`; birthday `anchor` validation | Q4 / FOLLOW-UP F1 |
| Rounding settings, rounding engine, settlement **behaviour**, opening-debt **behaviour** | Criteria out-of-scope; C3 |
| `PackageRemoval*` | Untouched; stay 59/59 |

---

## TDD test plan (mandatory red → green in later implement)

### Domain / service unit tests (no HTTP host) — C1, C2, C3, C4, C7

| Test focus | Assert |
| --- | --- |
| Strict money string | `"100"` → `ApiException` 400 `invalid_money` exact Q1 message; no coerce |
| Strict money decimal | `10.5` → same |
| Strict money >15 digits | 16-digit integer → same (C1) |
| Strict money MaxToman | `MaxToman` accepted by C2; `MaxToman+1` (if in `long` range) → `invalid_money` (C2) |
| Strict money negative | Negative integer within digit/magnitude rules **parses**; opening-balance path still allows today’s negative cases (C3) |
| Game-title `playerCount` | String/decimal/>15 digits → `invalid_money` |
| Birthday percent | `-1` / `101` → `invalid_cap` exact Q2 sentence; DB unchanged |
| Birthday kind | `nope` → `invalid_policy` exact Q2 sentence; DB unchanged |
| Birthday days | `0` → `invalid_window_days` exact Q2 sentence; DB unchanged |
| Birthday valid | `percent=10`, `windowKind=birth_month`, `windowDays=1` still saves |
| Parser lives in domain | Tests construct/call parser/service **without** `WebApplicationFactory` (C7) |

### HTTP integration tests — shape + persistence + C3 regressions

| Test focus | Assert |
| --- | --- |
| Wallet correction bad token | `"100"` / `10.5` / over-MaxToman → HTTP 400 body has `code`/`error`/`message`; ledger/wallet unchanged |
| Wallet correction / top-up / gift valid int | Accepted; stored money result matches pre-slice behaviour (C3) |
| Opening balance negative debt/real patterns accepted today | Still 2xx with same stored result (C3) |
| PC / game rates | String rate rejected `invalid_money`; valid integer rate still saves |
| Bill/buffet `payments[].amountToman` | Bad token 400 + no invoice write; valid tender still confirms |
| Prepaid amount / shift open-close cash / catalog `unitPriceToman` / sale `customAmountToman` | Same reject/accept pattern |
| Birthday HTTP | Bad percent/kind/days → 400 + settings row unchanged; valid save OK |
| Error shape | Every reject above → `{code, error, message}` (and `code` equals locked code) |

### Build / test commands (later rounds)

```bash
export PATH="$HOME/.dotnet:$PATH"
scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj
# Release + net10 (Linux CI shape):
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~StrictMoney|FullyQualifiedName~S51_03|FullyQualifiedName~BirthdaySettings"
scripts/agent/test.sh all   # once at end; net10.0 on Linux
```

- **net48**: compile via `scripts/agent/build.sh` where applicable; **do not run** net48 tests on Linux. Windows CI covers net48.  
- **`PackageRemoval*`**: must remain **59/59** and untouched — run/filter that suite as a regression gate after implement.

---

## Candidate app-code mutants (review/بن lock before implement)

Mutants are **planned** here; lock after plan review / before implement (not locked in this plan commit).

| Mutant id | App-code fault | Killed by |
| --- | --- | --- |
| **M-ACCEPT-STRING** | Strict parser accepts JSON string digits (old rate behaviour) | Domain string reject + HTTP wallet/rates string tests |
| **M-ACCEPT-DECIMAL** | Accepts `10.5` / coerces | Domain decimal + HTTP tests |
| **M-SKIP-15DIGITS** | Allows 16-digit integer that fits `long` | >15-digit domain + HTTP tests |
| **M-MAXTOMAN-OFF** | Skips magnitude `> MaxToman` (or uses wrong cap) | MaxToman boundary domain + HTTP (incl. correction) |
| **M-MAXTOMAN-EQ-REJECT** | Rejects exactly `MaxToman` | MaxToman-equal accept test (C2) |
| **M-NEG-OPENING-BLOCK** | Strict layer forbids negatives globally | C3 opening-balance negative regression |
| **M-BDAY-PERCENT** | Allows percent `101` / `-1` | Birthday percent unit + HTTP |
| **M-BDAY-KIND** | Stores unknown `windowKind` | Birthday kind unit + HTTP |
| **M-BDAY-DAYS** | Allows `windowDays=0` | Birthday days unit + HTTP |
| **M-BDAY-WRITE-ON-REJECT** | Writes settings then throws | Birthday “DB unchanged” assert |
| **M-WRONG-CODE-MONEY** | Throws `invalid_rate` (or other) for C1/C2 | HTTP assert `code == invalid_money` + exact Q1 message |
| **M-WRONG-MSG-MONEY** | Wrong/invented Persian on money reject | Exact message assert |
| **M-WRONG-BDAY-CODES** | Swaps `invalid_cap` / `invalid_policy` / `invalid_window_days` | Per-case code+message asserts |
| **M-BINDER-REJECT** | Leaves `long` binding as reject path (non-C6 body) | HTTP shape test on string body (`code`/`error`/`message` present) |
| **M-CONTROLLER-PARSE** | Controller parses/rejects instead of domain/service | Architecture/unit: reject thrown from service/parser type under test without HTTP; optional source allow-list review |
| **M-PLAYERCOUNT-SKIP** | Game-title `playerCount` string accepted | playerCount C1 tests |
| **M-CORRECTION-SKIP** | Wallet correction bypasses strict check | Correction-focused HTTP tests (N1) |

---

## Project structure (feature)

```text
specs/009-s51-03-strict-money-input/
├── spec.md                 # locked (do not edit in plan run)
├── clarify-questions.md    # locked
├── follow-ups.md           # locked
├── plan.md                 # this file
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── strict-money-input.md
└── tasks.md                # NOT this run (/speckit.tasks later)

# Later implement (not this run) — illustrative:
src/GameClub.Server/Operator/OperatorMoneyValidation.cs   # MaxToman (+ parser beside)
src/GameClub.Server/Operator/OperatorStrictMoneyJson.cs   # or equivalent name
src/GameClub.Server/Operator/OperatorMemberServices.cs
src/GameClub.Server/Operator/OperatorMemberWalletGiftCorrection.cs
src/GameClub.Server/Operator/OperatorBillService.cs
src/GameClub.Server/Operator/OperatorBuffetServices.cs
src/GameClub.Server/Operator/OperatorPrepaidService.cs
src/GameClub.Server/Operator/OperatorShiftCloseService.cs
src/GameClub.Server/Services/GameTariffService.cs
src/GameClub.Server/Services/GameRateTomanParser.cs        # stop string-accept on wire path
src/GameClub.Server/Controllers/OperatorMemberControllers.cs
src/GameClub.Server/Controllers/OperatorPcRatesController.cs
src/GameClub.Server/Controllers/OperatorGameTariffController.cs
src/GameClub.Server/Controllers/OperatorControllers.cs
src/GameClub.Server/Controllers/OperatorShiftControllers.cs
tests/GameClub.Server.Tests/**                            # new strict-money / birthday tests
```

**Structure decision**: Keep validation in `GameClub.Server` Operator/domain layer (C7). No new project. Controllers thin. Tests in `GameClub.Server.Tests`.

## Complexity tracking

No constitution violations requiring extra justification. Route surface is wide (Q3 C) but mechanism is one shared parser + delegated call sites.

## Stop

Plan stage complete. **Do not** create `tasks.md`, implement, push, or open a PR in this run.
