# Tasks: S51-03 strict server check of money inputs

**Input**: `specs/009-s51-03-strict-money-input/` (spec + plan + clarify Q1–Q5 locked)  
**Branch**: `cursor/s51-03-strict-money`  
**Tasks model**: plain Auto / `Auto معمولی` (صادق 2026-12-18 08:44 Tehran, card `t1629s6500`) — **tasks stage only**. Do not implement until `APPROVED: implement specs/009-s51-03-strict-money-input`.

**Base citations**: `main` `661d55088a67d356ce02be3de9ffb55c1ca5cbd1`  
**Locked mutants**: review freeze sha256 `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573` (19 mutants — all mapped below).

## Format

`- [ ] Txxx [P?] [USx] Description` with exact paths. **Strict TDD**: every behaviour has **RED** (failing) before **GREEN**. Never delete/skip/loosen tests. Zero invented Persian — only locked Q1/Q2 sentences.

### Locked Persian (copy into asserts verbatim)

| Case | `code` | `message` |
| --- | --- | --- |
| C1/C2 money/count | `invalid_money` | `مبلغ را درست وارد کنید.` |
| C4 percent | `invalid_cap` | `سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.` |
| C4 windowKind | `invalid_policy` | `تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.` |
| C4 windowDays | `invalid_window_days` | `تعداد روزهای بازه باید دست‌کم ۱ باشد.` |

---

## Phase 1: Setup (docs only at implement start)

- [ ] T001 Create `specs/009-s51-03-strict-money-input/mutants.md` listing all **19** locked mutants (ids below) with killing test ids from this file
- [ ] T002 [P] Create `specs/009-s51-03-strict-money-input/red-green-log.md` header for the implement run

**Checkpoint**: scaffolding ready — no `src/`/`tests/` yet except RED test files in Phase 2+

---

## Phase 2: Domain/service RED (no HTTP host) — C1 C2 C3 C4 C7 🎯

**Goal**: Failing unit tests that call domain parser + services directly (C7).  
**Independent Test**: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~S51_03_StrictMoney|FullyQualifiedName~S51_03_Birthday"` fails RED before GREEN.

### Domain strict money/count parser RED

Target test file: `tests/GameClub.Server.Tests/S51_03_StrictMoneyDomainTests.cs`  
Target production (later GREEN): `src/GameClub.Server/Operator/OperatorStrictMoneyJson.cs` (or equivalent) next to `src/GameClub.Server/Operator/OperatorMoneyValidation.cs`

- [ ] T010 [P] [US1] **RED** string rejects: JSON `"100"` and `"150,000"` → `ApiException` Status 400, `Code == "invalid_money"`, **`ex.Message == "مبلغ را درست وارد کنید."`** (kill **M-ACCEPT-STRING**, **M-WRONG-MSG-MONEY**, **M-WRONG-CODE-MONEY**) — assert on throw-site message **without HTTP** (middleware would overwrite)
- [ ] T011 [P] [US1] **RED** decimal/exponent rejects: `10.5`, `10.0`, `1e3` → same `invalid_money` + exact message (kill **M-ACCEPT-DECIMAL**)
- [ ] T012 [P] [US1] **RED** 16-digit positive `1_000_000_000_000_000` → `invalid_money` (kill **M-MAXTOMAN-OFF** / >15-digit clause)
- [ ] T013 [P] [US1] **RED** negative magnitude `-1_000_000_000_000_000` → `invalid_money` (kill **M-NEG-MAXTOMAN-SKIP**)
- [ ] T014 [P] [US1] **RED** `+MaxToman` (`999_999_999_999_999`) and `-MaxToman` (`-999_999_999_999_999`) **accepted** by parser (kill **M-MAXTOMAN-EQ-REJECT**)
- [ ] T015 [P] [US1] **RED** negative integers inside ±MaxToman (e.g. opening-debt style) **accepted** by parser (supports kill **M-NEG-OPENING-BLOCK** at service layer)
- [ ] T016 [P] [US1] **RED** game-title `playerCount` string/decimal/>15-digit → `invalid_money` + exact message via domain count parse (kill **M-PLAYERCOUNT-SKIP**)

### Service invocation RED (behavioural — no source-text/regex)

Target: `tests/GameClub.Server.Tests/S51_03_StrictMoneyServiceTests.cs`  
Call real services with DI/db fixture **without** `WebApplicationFactory` HTTP pipeline where practical (or service + db scope only).

- [ ] T020 [US1] **RED** service path that must call domain parser: invoke wallet correction / top-up entry with raw `JsonElement` `"100"` → throws `invalid_money` with exact message; proves service owns parse (kill **M-CONTROLLER-PARSE** — behavioural only, never grep controllers)
- [ ] T021 [US1] **RED** `CorrectTopUpAsync` (or service boundary used by correction) rejects bad `newAmountToman`/`newGiftToman` tokens; valid path still works later (kill **M-CORRECTION-SKIP**)
- [ ] T022 [US1] **RED** negative opening-balance money fields (JSON integers) still accepted by service rules that allow them today; parser must not blanket-reject negatives (kill **M-NEG-OPENING-BLOCK**)
- [ ] T023 [US1] **RED** debt-floor negative JSON integer still allowed by existing floor rules after strict parse (same mutant family)

### Birthday C4 service RED (no HTTP host)

Target: `tests/GameClub.Server.Tests/S51_03_BirthdaySettingsDomainTests.cs`  
Service: `UpdateBirthdaySettingsAsync` in `src/GameClub.Server/Operator/OperatorMemberServices.cs`

- [ ] T030 [P] [US2] **RED** percent `-1` and `101` → `invalid_cap` + «سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.»; percent `0` and `100` accepted (kill **M-BDAY-PERCENT**)
- [ ] T031 [P] [US2] **RED** bad/empty `windowKind` → `invalid_policy` + «تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.»; allow-list only `exact_day`/`birth_month`/`day_window` (kill **M-BDAY-KIND**, **M-WRONG-BDAY-CODES**)
- [ ] T032 [P] [US2] **RED** `windowDays` `0` and `-1` → `invalid_window_days` + «تعداد روزهای بازه باید دست‌کم ۱ باشد.»; `1` accepted (kill **M-BDAY-DAYS**, **M-WRONG-BDAY-CODES**)
- [ ] T033 [US2] **RED** on reject, `BranchMemberSettings` birthday columns unchanged (reload DB) (kill **M-BDAY-WRITE-ON-REJECT**)
- [ ] T034 [P] [US2] **RED** per-case exact `Code` + `Message` for the three C4 failures (kill **M-WRONG-BDAY-CODES**)

**Checkpoint**: All Phase 2 tests exist and are RED (or blocked only by missing types — still fail compile/assert). No GREEN production code yet except minimal stubs if required to compile (prefer failing asserts).

---

## Phase 3: HTTP integration RED — shape, matrix, C3 regressions

**Goal**: HTTP 400 `{code,error,message}` (not `problem+json`), no persistence on reject, valid-integer regressions (C3).  
Target files (split OK):  
`tests/GameClub.Server.Tests/S51_03_StrictMoneyHttpTests.cs`,  
`tests/GameClub.Server.Tests/S51_03_BirthdaySettingsHttpTests.cs`

### Shape + binder (C6, Q5)

- [ ] T040 [US3] **RED** POST/PUT with money field as JSON string on a representative wallet route → 400 body has `code`, `error`, `message`; `Content-Type` not `problem+json`; `code == invalid_money`; message exact Q1 (kill **M-BINDER-REJECT**)

### Wallet / member money routes (Q3 C)

- [ ] T041 [P] [US1] **RED** top-up `amountToman`/`giftToman` string/decimal/over-cap → 400 `invalid_money`; wallet unchanged
- [ ] T042 [P] [US1] **RED** correction `newAmountToman`/`newGiftToman` string/decimal/over-cap → 400; no correction stored (kill **M-CORRECTION-SKIP**)
- [ ] T043 [P] [US1] **RED** gift `giftToman` bad token → 400 `invalid_money`
- [ ] T044 [P] [US1] **RED** opening-balance money fields bad token → 400; **C3** valid negative opening/debt patterns still succeed with same stored result as today
- [ ] T045 [P] [US1] **RED** debt-floor `floorToman` bad token → 400; valid negative floor still OK
- [ ] T046 [P] [US1] **RED** gift-cap `maxToman` bad token → 400 (`maxPercent` not under C1)

### Rates + playerCount

- [ ] T050 [P] [US1] **RED** PC rates string/decimal/>MaxToman → 400 `invalid_money` + Q1 message; nothing saved (kill **M-RATE-LEGACY-PARSER** with game-title below)
- [ ] T051 [P] [US1] **RED** game-title `hourlyToman`/`nightHourlyToman` string/decimal → 400 `invalid_money` (kill **M-RATE-LEGACY-PARSER**, **M-ACCEPT-STRING**)
- [ ] T052 [P] [US1] **RED** game-title `rates[].playerCount` string/decimal → 400 `invalid_money` (kill **M-PLAYERCOUNT-SKIP**)

### Bill / buffet / prepaid / shift / catalog

- [ ] T060 [P] [US1] **RED** bill confirm + preview and buffet-only confirm + preview: `payments[].amountToman` string/decimal → 400 `invalid_money`; no invoice write (kill **M-BILL-PAYMENT-SKIP**)
- [ ] T061 [P] [US1] **RED** prepaid `amountToman` bad token → 400
- [ ] T062 [P] [US1] **RED** shift open `openingFloatToman` and close `actualCashToman`/`actualCardReaderToman` bad tokens → 400 (settlement behaviour unchanged for valid ints)
- [ ] T063 [P] [US1] **RED** catalog `unitPriceToman` and sale `customAmountToman` bad tokens → 400

### Birthday HTTP + C3 valid-integer regressions

- [ ] T070 [US2] **RED** birthday HTTP percent/kind/days cases → 400 with locked codes/messages; settings unchanged
- [ ] T071 [US1] **RED→characterization** valid JSON integers on wallet/rates/tenders/shift/catalog/birthday that succeed today still succeed with unchanged money results (C3) — author as RED only where currently would fail after DTO move; otherwise mark CHARACTERIZATION then keep green

**Checkpoint**: HTTP RED suite in place covering every in-scope operator write route from plan matrix.

---

## Phase 4: Update conflicting rate tests on main (must schedule before GREEN rates)

These tests on `661d5508` conflict with C1/Q1 and must be updated in implement (not weakened — retarget to new contract).

- [ ] T080 [US1] Update `tests/GameClub.Server.Tests/Ss14FixR1eRateGroupingApiTests.cs:14–46` — assert `invalid_money` / `"مبلغ را درست وارد کنید."` instead of `invalid_rate` / `"عدد معتبر وارد کنید."` for invalid grouped **string** rates
- [ ] T081 [US1] Update `tests/GameClub.Server.Tests/Ss14FixR1eRateGroupingApiTests.cs:48–73` `FixR1e_valid_grouped_rate_string_saved` — strings `"150000"`, `"150,000"`, `"1,500,000"` must assert **400** `invalid_money` / `"مبلغ را درست وارد کنید."` (C1 forbids string rates; was 201)
- [ ] T082 [US1] Update `tests/GameClub.Server.Tests/Ss14FixR1RateInputTests.cs:19–66` — string and decimal `1.5` cases assert `invalid_money` / Q1 message (was `invalid_rate`)
- [ ] T083 [US1] Update four `L5_PcRates_Manager_rejects_string_zero_*` tests in `tests/GameClub.Server.Tests/PcRatesApiTests.cs:53–65, 95–137` — string `"0"` → `invalid_money` (C1). **Do not** change integer `0L` / empty `{}` cases that correctly remain `invalid_rate` (positivity / missing fields)

---

## Phase 5: GREEN — domain parser + services + controllers (after RED)

**Order**: parser → services → controllers (`JsonElement` delegation) → birthday validation.

### Domain GREEN

- [ ] T100 [US1] **GREEN** implement strict money/count parser next to `OperatorMoneyValidation` (`src/GameClub.Server/Operator/OperatorStrictMoneyJson.cs` or extend `OperatorMoneyValidation.cs`); reuse `MaxToman`; Q1 throw text exact; make T010–T016 green

### Service GREEN

- [ ] T110 [US1] **GREEN** wire wallet top-up / correction / gift / opening-balance / debt-floor / gift-cap `maxToman` to parse `JsonElement` via domain (kill **M-CORRECTION-SKIP**, **M-CONTROLLER-PARSE**)
- [ ] T111 [US1] **GREEN** PC rates service path uses domain parser (not legacy string-accept `GameRateTomanParser` for C1/C2) (kill **M-RATE-LEGACY-PARSER**)
- [ ] T112 [US1] **GREEN** `GameTariffService` / rate save parses `hourlyToman`/`nightHourlyToman`/`playerCount` via domain (kill **M-RATE-LEGACY-PARSER**, **M-PLAYERCOUNT-SKIP**)
- [ ] T113 [US1] **GREEN** bill/buffet payment tenders parse each `payments[].amountToman` (kill **M-BILL-PAYMENT-SKIP**)
- [ ] T114 [P] [US1] **GREEN** prepaid amount, shift open/close cash, catalog `unitPriceToman`, sale `customAmountToman`
- [ ] T115 [US2] **GREEN** `UpdateBirthdaySettingsAsync` C4 checks before mutate; exact Q2 codes/messages; T030–T034 green

### Controller GREEN (`JsonElement` — C6/Q5)

Preserve **C3 DTO defaults/nullables** when moving fields:

| Field | Preserve |
| --- | --- |
| `TopUpRequest.GiftToman` (`OperatorMemberControllers.cs:21`) | Omitted → treat as `0` (today’s default) |
| `OpeningBalanceRequest` `RealToman`/`GiftToman`/`DebtToman` | Omitted or JSON `null` → `null` |
| `DebtFloorRequest.FloorToman` | Omitted or JSON `null` → `null` |
| `SaleLineRequest.CustomAmountToman` | Omitted or JSON `null` → `null` |
| PC `offlineDay`/`offlineNight` | Omitted/null → null optional |
| Game-title `NightHourlyToman`, `PlayerCount` | Omitted/null → null optional |

- [ ] T120 [US3] **GREEN** change in-scope money DTOs to `JsonElement`/`JsonElement?`; controllers only pass tokens to services — `OperatorMemberControllers.cs`, `OperatorControllers.cs`, `OperatorShiftControllers.cs`, `OperatorPcRatesController.cs`, `OperatorGameTariffController.cs` (kill **M-BINDER-REJECT**)
- [ ] T121 [US3] **GREEN** nested bill/buffet `PaymentInput.amountToman` as `JsonElement` on wire (kill **M-BILL-PAYMENT-SKIP**)
- [ ] T122 [US1] **GREEN** add/adjust tests that omitted `giftToman` still tops up with `0`; omitted nullables stay null (C3 DTO preservation)
- [ ] T123 Make Phase 3 HTTP RED tests green; confirm no `problem+json` on rejects

**Checkpoint**: US1+US2+US3 behaviours green; conflicting rate tests updated (T080–T083).

---

## Phase 6: Locked mutants — verify 0 survivors

All **19** mutants from freeze `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`:

| Mutant | Killed by tasks |
| --- | --- |
| **M-ACCEPT-STRING** | T010, T051, T080–T083 |
| **M-ACCEPT-DECIMAL** | T011, T051, T082 |
| **M-MAXTOMAN-OFF** | T012 (+ HTTP over-cap cases T041–T050) |
| **M-NEG-MAXTOMAN-SKIP** | T013 |
| **M-MAXTOMAN-EQ-REJECT** | T014 |
| **M-NEG-OPENING-BLOCK** | T015, T022, T023, T044 |
| **M-BDAY-PERCENT** | T030, T070 |
| **M-BDAY-KIND** | T031, T070 |
| **M-BDAY-DAYS** | T032, T070 |
| **M-BDAY-WRITE-ON-REJECT** | T033, T070 |
| **M-WRONG-CODE-MONEY** | T010 (+ HTTP code asserts) |
| **M-WRONG-MSG-MONEY** | T010 (domain `ex.Message` exact — no HTTP) |
| **M-WRONG-BDAY-CODES** | T031, T032, T034, T070 |
| **M-BINDER-REJECT** | T040, T120 |
| **M-CONTROLLER-PARSE** | T020 (direct service; behavioural only) |
| **M-PLAYERCOUNT-SKIP** | T016, T052 |
| **M-CORRECTION-SKIP** | T021, T042 |
| **M-RATE-LEGACY-PARSER** | T050, T051, T111, T112 |
| **M-BILL-PAYMENT-SKIP** | T060, T113, T121 |

- [ ] T130 Run mutant apply/revert (or review checklist) for all 19; record KILLED in `mutants.md` / `red-green-log.md`; **0 survivors** required

---

## Phase 7: Regression gate + polish

- [ ] T140 Confirm no UI (`wwwroot/operator/**`), kiosk, shell, firewall, CI workflow, money-calculation, or `PackageRemoval*` source edits
- [ ] T141 `PackageRemoval*` still **59/59** untouched
- [ ] T142 Release build: `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` (net10; net48 compile where solution requires)
- [ ] T143 `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~S51_03|FullyQualifiedName~StrictMoney|FullyQualifiedName~Birthday|FullyQualifiedName~Ss14FixR1|FullyQualifiedName~PcRates"`
- [ ] T144 `scripts/agent/test.sh all` on Linux **net10.0**
- [ ] T145 Final-newline scan on touched files; local commit only when implement GO given (this tasks run does **not** implement)

---

## Dependencies & execution order

1. Phase 1 docs → Phase 2 domain/service **RED** → Phase 3 HTTP **RED** → Phase 4 conflicting-test retarget (can land with GREEN rates) → Phase 5 **GREEN** (parser → services → controllers → birthday) → Phase 6 mutants → Phase 7 gates.  
2. **Never** GREEN before corresponding RED fails for that behaviour.  
3. US1 (strict money) and US2 (birthday) REDs can author in parallel `[P]`; GREEN shares parser/DTO patterns.  
4. US3 (error shape / no UI) proven by T040 + T120 and allow-list review in T140.

## Out of scope (do not task-implement)

Kiosk money JSON; stock delta / ladder hours / session integers / prepaid minutes (FOLLOW-UP); birthday `anchor` validation; inventing Persian; plan/tasks/spec edits during implement beyond logs/mutants evidence.

## Stop

`/speckit.tasks` complete when this `tasks.md` is committed. **Do not implement** in the tasks stage.
