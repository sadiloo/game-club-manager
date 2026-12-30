# S51-03 Strict Server Check of Money Inputs — Locked App-Code Mutants

- **Locked against:** `plan-output.md` (sha256 `43f6df7f0b3fdcc0c41c13ce3215b109be7554ae882d99d2330d7239539b2db3`), `criteria.md` (C1–C7, sha256 `852d9f663571e91c363fc9754d2df61cc6ccc33e230c16dd07c1c351422b74da`), `clarifications-block.md` (Q1–Q5, sha256 `0b7d680221adc2b4a7560db4ea6967dbd1381122e832f51ca83f45cb258627a3`)
- **Reachability verified against:** `main` `661d55088a67d356ce02be3de9ffb55c1ca5cbd1`
- **Bar:** App-code mutants only (zero survivors; every mutant must be killed by a behavioural test — never source-text or regex checks). Nothing new after lock.
- **Total locked mutants:** **19** (from 17 candidates: 16 kept/tightened after 1 merge + 3 added).

---

## 1. Verdict on the 17 Plan Candidates

| Candidate ID | Verdict | Reason |
| --- | --- | --- |
| `M-ACCEPT-STRING` | **Kept (tightened)** | Real C1 fault; specify JSON string digits like `"100"` / `"150,000"`. |
| `M-ACCEPT-DECIMAL` | **Kept (tightened)** | Real C1 fault; covers fractional/exponent JSON numbers (`10.5`, `10.0`, `1e3`). |
| `M-SKIP-15DIGITS` | **Merged → `M-MAXTOMAN-OFF`** | `OperatorMoneyValidation.MaxToman = 999_999_999_999_999L = 10^15 - 1`. For canonical JSON integers (no leading zeros — RFC 8259 forbids `01` at syntax level), `digits > 15` and `|v| > MaxToman` are mathematically identical. Locking both as separate single-line deletions creates an equivalent-mutant pair. Merged into `M-MAXTOMAN-OFF` for positive overflow, and split negative-side magnitude into `M-NEG-MAXTOMAN-SKIP`. |
| `M-MAXTOMAN-OFF` | **Kept (tightened)** | Unified 15-digit / `> MaxToman` upper-bound cap fault (`1_000_000_000_000_000` = `MaxToman + 1`). |
| `M-MAXTOMAN-EQ-REJECT` | **Kept (tightened)** | Off-by-one boundary (`>= MaxToman` or `>= 15` digits) rejecting `999_999_999_999_999` (and `-999_999_999_999_999` on negative-allowed routes). |
| `M-NEG-OPENING-BLOCK` | **Kept (tightened)** | Real C3 fault; strict parser rejecting negatives globally breaks negative opening balance and negative debt floor. |
| `M-BDAY-PERCENT` | **Kept (tightened)** | Real C4/Q2 fault; allows `-1` or `101` (killer also asserts `0` and `100` inclusive are accepted). |
| `M-BDAY-KIND` | **Kept** | Real C4/Q2 fault; stores unknown/empty `windowKind` outside `{exact_day, birth_month, day_window}`. |
| `M-BDAY-DAYS` | **Kept (tightened)** | Real C4/Q2 fault; allows `windowDays = 0` / `-1` (killer also asserts `1` is accepted). |
| `M-BDAY-WRITE-ON-REJECT` | **Kept** | Real C4 fault; mutates/persists `BranchMemberSettings` before throwing on invalid birthday input. |
| `M-WRONG-CODE-MONEY` | **Kept** | Real Q1 fault; throws `invalid_rate` or `invalid_amount` instead of `invalid_money`. |
| `M-WRONG-MSG-MONEY` | **Kept (tightened)** | **Reachability note:** `ApiExceptionMiddleware.MapOperatorMessage` (`ApiMiddleware.cs:143–156`) overwrites `ex.Message` with `BillingExceptionUserMessages.ForCode(code)` on all non-auth `/api/operator/*` routes. A throw-site message mutation is therefore **only killable by domain/service unit tests** (without HTTP); HTTP tests kill a catalog mutation in `BillingExceptionUserMessages.cs:67`. Locked specifically as throw-site message fault killed by domain/service unit test. |
| `M-WRONG-BDAY-CODES` | **Kept** | Real Q2 fault; swaps any two of `invalid_cap` / `invalid_policy` / `invalid_window_days`. |
| `M-BINDER-REJECT` | **Kept (tightened)** | Real Q5/C6 fault; leaving a controller DTO money/birthday field as `long`/`int` makes ASP.NET Core return `problem+json` instead of `{code, error, message}`. |
| `M-CONTROLLER-PARSE` | **Tightened (behavioural only)** | Removed "optional source allow-list review" (source-text/regex never counts as proof). Fault is purely behavioural: service skips calling domain strict parser internally (relying on controller), killed by calling service directly without HTTP host (C7). |
| `M-PLAYERCOUNT-SKIP` | **Kept (tightened)** | Real Q4 A fault; `rates[].playerCount` on `POST/PUT /api/operator/game-titles` bypasses strict count parse. |
| `M-CORRECTION-SKIP` | **Kept** | Real N1/C1/C2 fault; `CorrectTopUpAsync` bypasses strict money check. |

### Added (3 real, non-equivalent app-code faults)

| Added ID | Criterion/Q | Reason |
| --- | --- | --- |
| `M-NEG-MAXTOMAN-SKIP` | C2, Q1 | C2 specifies **magnitude** `> MaxToman`. Writing `value > MaxToman` (as `OperatorPcRatesController.cs:103` currently does) without `value < -MaxToman` passes positive `MaxToman+1` tests but allows `-1_000_000_000_000_000` on negative opening balance or debt floor. |
| `M-RATE-LEGACY-PARSER` | C1, C2, Q1, Q3 | `OperatorPcRatesController` and `OperatorGameTariffController` currently call `GameRateTomanParser`, which **accepts strings** (`"150,000"`) and throws `invalid_rate`. Leaving either rate route on `GameRateTomanParser` is not caught by mutating the new shared parser alone. |
| `M-BILL-PAYMENT-SKIP` | C1, C2, Q3, Q5 | `PaymentInput.AmountToman` (`OperatorBillService.cs:403`) is a nested array item shared across 4 bill/buffet confirm & preview routes; easy to leave as `long` or skip strict parsing while converting top-level DTOs. |

---

## 2. Final Locked Mutant Table (19 Mutants)

| ID | Criterion / Q | Target Area | Concrete Fault (Needle) | Behavioural Killer |
| --- | --- | --- | --- | --- |
| **M-ACCEPT-STRING** | C1, Q1 | Domain strict money parser | Parser accepts `JsonValueKind.String` numeric strings (e.g. `"100"`, `"150,000"`) and coerces to `long`. | Domain unit test (no HTTP) asserting `"100"` throws `ApiException(400, "invalid_money", Q1)` + HTTP wallet/rates string reject tests. |
| **M-ACCEPT-DECIMAL** | C1, Q1 | Domain strict money parser | Parser accepts non-integer JSON numbers (e.g. `10.5`, `10.0`, or `1e3`) by truncating/parsing via `decimal`/`double` instead of strict integer raw-text check. | Domain unit test (no HTTP) asserting `10.5` (and `1e3`) throws `invalid_money` + HTTP decimal reject tests. |
| **M-MAXTOMAN-OFF** | C1, C2, Q1 | Domain strict money parser | Disables the 15-digit / `> MaxToman` positive cap check (or raises cap above `999_999_999_999_999L`), allowing `1_000_000_000_000_000` (16 digits). | Domain unit test (no HTTP) + HTTP test (incl. wallet correction) sending `1_000_000_000_000_000` and asserting 400 `invalid_money`. |
| **M-NEG-MAXTOMAN-SKIP** | C2, Q1 | Domain strict money parser | Enforces upper bound only (`v > MaxToman`) and skips negative magnitude bound (`v < -MaxToman`), allowing `-1_000_000_000_000_000`. | Domain unit test (no HTTP) + HTTP test on `opening-balance` or `debt-floor` sending `-1_000_000_000_000_000` and asserting 400 `invalid_money`. |
| **M-MAXTOMAN-EQ-REJECT** | C2, C3 | Domain strict money parser | Uses `>= MaxToman` (or `digits >= 15`), rejecting exact `999_999_999_999_999` (or `-999_999_999_999_999`). | Domain unit test (no HTTP) asserting `999_999_999_999_999` and `-999_999_999_999_999` parse cleanly (plus HTTP boundary accept test where valid). |
| **M-NEG-OPENING-BLOCK** | C3 | Domain strict money parser | Strict parser rejects all negative JSON integers globally (`v < 0`). | Domain unit test parsing `-50_000` + HTTP C3 regression test saving negative `realToman` on `opening-balance` (and negative `floorToman` on `debt-floor`). |
| **M-BDAY-PERCENT** | C4, Q2 | `OperatorMemberWalletService.UpdateBirthdaySettingsAsync` | Omits or widens `percent < 0 || percent > 100` check so `-1` or `101` is accepted. | Service unit test (no HTTP) + HTTP `PUT /api/operator/members/settings/birthday` asserting `-1` and `101` return 400 `invalid_cap` + Q2 message, while `0` and `100` succeed. |
| **M-BDAY-KIND** | C4, Q2 | `OperatorMemberWalletService.UpdateBirthdaySettingsAsync` | Omits `windowKind` allow-list check (`exact_day`, `birth_month`, `day_window`), storing unknown/empty `windowKind`. | Service unit test (no HTTP) + HTTP test sending `windowKind: "nope"` asserting 400 `invalid_policy` + Q2 message. |
| **M-BDAY-DAYS** | C4, Q2 | `OperatorMemberWalletService.UpdateBirthdaySettingsAsync` | Omits `windowDays < 1` check so `0` (or `-1`) is accepted. | Service unit test (no HTTP) + HTTP test sending `windowDays: 0` asserting 400 `invalid_window_days` + Q2 message, while `1` succeeds. |
| **M-BDAY-WRITE-ON-REJECT** | C4 | `OperatorMemberWalletService.UpdateBirthdaySettingsAsync` | Mutates/saves `BranchMemberSettings` before validating/throwing on invalid birthday input. | HTTP (and/or service) test asserting DB / `GET /api/operator/members/settings/birthday` values remain identical to pre-call state after a 400 reject. |
| **M-WRONG-CODE-MONEY** | C1, C2, Q1 | Domain strict money parser | Throws `"invalid_rate"` or `"invalid_amount"` instead of `"invalid_money"` on C1/C2 token reject. | Domain unit test + HTTP tests asserting `code == "invalid_money"` and `error == "invalid_money"`. |
| **M-WRONG-MSG-MONEY** | C6, Q1 | Domain strict money parser | Throw-site `ApiException("invalid_money", ...)` uses wrong/invented Persian instead of `"مبلغ را درست وارد کنید."` (note: `ApiMiddleware` overwrites over HTTP from catalog, so unit test is the required killer). | Domain/service unit test (no HTTP) asserting `ex.Message == "مبلغ را درست وارد کنید."` codepoint-for-codepoint (HTTP test also asserts wire `message` matches catalog). |
| **M-WRONG-BDAY-CODES** | C4, C6, Q2 | `OperatorMemberWalletService.UpdateBirthdaySettingsAsync` | Swaps any two of `invalid_cap`, `invalid_policy`, `invalid_window_days` (or their messages). | Per-case service unit + HTTP tests asserting exact `code` AND exact Q2 Persian `message` for each of the 3 failure modes. |
| **M-BINDER-REJECT** | C6, Q5 | In-scope operator controller DTOs | Leaves a money (or birthday numeric) DTO property typed as `long`/`int` instead of `JsonElement`, so ASP.NET model binding rejects `"100"` with `problem+json` lacking `{code, error, message}`. | HTTP test sending string `"100"` and asserting HTTP 400 JSON contains `code == "invalid_money"`, `error == "invalid_money"`, and Q1 `message` (not `problem+json`). |
| **M-CONTROLLER-PARSE** | C7, Q5 | Service boundary (`OperatorMemberWalletService` / `GameTariffService` / PC rates service) | Service skips calling domain strict parser internally (relying on controller to reject). | Service unit test calling the service boundary directly **without** HTTP host with `"100"` / `10.5` / `MaxToman+1` and asserting `ApiException(400, "invalid_money", ...)` (purely behavioural; no source-text/regex check). |
| **M-PLAYERCOUNT-SKIP** | C1, Q4 | `GameTariffService` / `OperatorGameTariffController` | `rates[].playerCount` bypasses strict count parsing (accepts `"1"`, `1.5`, or lets binder return `problem+json`). | Service unit + HTTP tests on `POST /api/operator/game-titles` sending `playerCount: "1"`, `1.5`, and 16-digit integer → 400 `invalid_money`, while `null` (Online) and valid `1..4` succeed. |
| **M-CORRECTION-SKIP** | C1, C2, Q3, N1 | `OperatorMemberWalletService.CorrectTopUpAsync` | Wallet top-up correction bypasses strict money check on `newAmountToman` / `newGiftToman`. | HTTP + service tests on `POST /api/operator/members/wallet/top-ups/{id}/correct` with `"100"`, `10.5`, `1_000_000_000_000_000` → 400 `invalid_money` + ledger/wallet unchanged. |
| **M-RATE-LEGACY-PARSER** | C1, C2, Q1, Q3 | `OperatorPcRatesController` (new service) & `OperatorGameTariffController` / `GameTariffService` | Either PC rates or game-title rates still calls legacy `GameRateTomanParser` (accepting string `"150000"` or throwing `invalid_rate` on C1/C2 rejects). | HTTP tests on `PUT /api/operator/pc-rates/{groupId}` and `POST /api/operator/game-titles` sending `"150000"`, `10.5`, and `1_000_000_000_000_000` → 400 `invalid_money` + Q1 message, nothing saved. |
| **M-BILL-PAYMENT-SKIP** | C1, C2, Q3, Q5 | `OperatorBillService` & `OperatorBuffetServices` (`PaymentInput`) | Nested `payments[].amountToman` remains `long` or skips strict parser on bill/buffet confirm or preview. | HTTP tests on `bill/confirm` (and `bill/preview` / `buffet-only/.../confirm`) sending `payments: [{ method: "Cash", amountToman: "100" }]` and `1_000_000_000_000_000` → 400 `invalid_money` + no invoice written. |

---

## 3. Reachability & Implement Caveats (Verified on `main` `661d5508`)

1. **Route & Field Matrix complete (Q3 C, Q4 A):** All 7 `Operator*.cs` controllers and `ApiControllers.cs` were audited. Every operator write route carrying a money field is in `plan-output.md`'s matrix (14 route groups, plus `rates[].playerCount` under Q4 A and `PUT /api/operator/members/settings/birthday` under C4). No kiosk or non-operator route slipped in.
2. **Catalog strings match Q1/Q2 verbatim (codepoint-for-codepoint):** Verified in `src/GameClub.Server/Services/BillingExceptionUserMessages.cs`:
   - Line 67: `["invalid_money"] = "مبلغ را درست وارد کنید."`
   - Line 53: `["invalid_cap"] = "سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید."`
   - Line 74: `["invalid_policy"] = "تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید."`
   - Line 84: `["invalid_window_days"] = "تعداد روزهای بازه باید دست‌کم ۱ باشد."`
3. **`ApiMiddleware` overwrites `ex.Message` over HTTP (`ApiMiddleware.cs:143–156`):** For all non-auth `/api/operator/*` routes, `MapOperatorMessage` replaces `ex.Message` with `BillingExceptionUserMessages.ForCode(ex.Code)` (none of the 4 codes above are in `IsMoneySliceLater`). Domain/service unit tests MUST assert `ex.Message` directly to kill `M-WRONG-MSG-MONEY`.
4. **Existing tests on `main` `661d5508` that conflict with C1/Q1 (must be updated in implement):**
   - `tests/GameClub.Server.Tests/Ss14FixR1eRateGroupingApiTests.cs:48–73`: `FixR1e_valid_grouped_rate_string_saved` posts JSON strings (`"150000"`, `"150,000"`, `"1,500,000"`) to `POST /api/operator/game-titles` and expects **201 Created** — directly conflicts with C1.
   - `tests/GameClub.Server.Tests/Ss14FixR1eRateGroupingApiTests.cs:14–46`: asserts `invalid_rate` / `"عدد معتبر وارد کنید."` on string rates — under Q1 becomes `invalid_money` / `"مبلغ را درست وارد کنید."`.
   - `tests/GameClub.Server.Tests/Ss14FixR1RateInputTests.cs:19–66`: sends JSON string and decimal `1.5` to `POST /api/operator/game-titles` and asserts `invalid_rate` — under Q1 becomes `invalid_money`.
   - `tests/GameClub.Server.Tests/PcRatesApiTests.cs:53–65, 95–137`: four `L5_PcRates_Manager_rejects_string_zero_*` tests send `"0"` as a JSON string and assert `invalid_rate` — under Q1 becomes `invalid_money`. (Integer `0L` and empty `{}` tests in `PcRatesApiTests.cs` and `Ss14FixR1QaTests.cs` remain `invalid_rate` because `0L` is a valid JSON integer failing rate positivity.)
5. **Optional / nullable money fields (C3 compatibility):**
   - `TopUpRequest.GiftToman` currently defaults to `0` when omitted (`OperatorMemberControllers.cs:21`). When converted to `JsonElement?`, omitted (`null`/`Undefined`) must still default to `0`, while explicit string/decimal/`null`-if-disallowed is handled cleanly.
   - `OpeningBalanceRequest` (`RealToman`, `GiftToman`, `DebtToman`), `DebtFloorRequest.FloorToman`, `SaleLineRequest.CustomAmountToman`, PC `offlineDay`/`offlineNight`, and game-title `NightHourlyToman` & `PlayerCount` are nullable/optional — omitted or JSON `null` must stay `null` (C3).
6. **RFC 8259 leading zeros:** JSON syntax itself rejects leading zeros like `01` before `JsonElement` is created; `1e3` and `10.0` are valid JSON numbers that the strict integer regex `^-?(0|[1-9][0-9]*)$` must reject.
