# Research — S51-03 strict money input

## Current behaviour (main `661d5508`)

- Most operator money DTOs bind `long` / `long?` via System.Text.Json (`TopUpRequest`, `CorrectTopUpBody`, `PaymentInput.AmountToman`, shift cash fields, etc.). Binding failures do **not** guarantee `{code,error,message}` (C6 risk).
- `OperatorMoneyValidation.MaxToman` exists (`OperatorMoneyValidation.cs:5`) but is enforced only in `OperatorPcRatesController.ValidatePcRate` (`OperatorPcRatesController.cs:101–106`) with `invalid_rate` + «عدد معتبر وارد کنید.» — not wallet correction.
- `GameRateTomanParser` accepts JSON **strings** with digit/grouping rules (`GameRateTomanParser.cs:27–35`) — conflicts with C1 string reject on in-scope rate fields.
- `UpdateBirthdaySettingsAsync` (`OperatorMemberServices.cs:673–682`) stores percent/kind/days/anchor with **no** range/kind checks. Catalog already has `invalid_policy` / `invalid_window_days` / `invalid_cap` Persian unused for this path.
- Discount cap already validates 0–100 (`OperatorMemberServices.cs:688–690`) — pattern to mirror for birthday percent with Q2 B codes.

## Clarify decisions (locked)

| Topic | Decision |
| --- | --- |
| C1/C2 Persian (Q1 A) | `invalid_money` → «مبلغ را درست وارد کنید.» |
| C4 Persian (Q2 B) | percent `invalid_cap`; kind `invalid_policy`; days `invalid_window_days` (exact catalog sentences) |
| Route set (Q3 C) | Every operator write JSON money field, incl. tenders, prepaid amount, shift cash, catalog prices, wallet correction |
| Counts (Q4 A limited) | Only game-title `rates[].playerCount` under C1 besides money; birthday under C4 only |
| Mechanism (Q5 A) | Domain strict parser beside `OperatorMoneyValidation`; services validate; controllers pass `JsonElement` |

## Why not alternatives

| Rejected | Why |
| --- | --- |
| Rely on default `long` model binding | Wrong error shape (breaks C6); Q5 forbids |
| Global JsonConverter silent coerce | Q5: no global silent coercion |
| Keep `GameRateTomanParser` string accept | Violates C1 |
| Keep PC MaxToman as `invalid_rate` for C1/C2 | Q1 locks `invalid_money` for those rejects |
| C1 every integer on money routes (Q4 B) | Not chosen; widens into FOLLOW-UP fields |
| Kiosk money JSON | Explicitly out |

## TDD / DDD placement

- **Domain:** strict token → `long`/`int` + MaxToman/digit rules; birthday validators.
- **Service:** call domain before mutate; unit-test without HTTP.
- **Controller:** raw `JsonElement` only; no money interpretation.
- **UI / Billing math / PackageRemoval*:** untouched.

## Out of scope confirmation

Settlement/opening-debt **behaviour**, rounding engine, UI, kiosk, shell, firewall, CI, non-money FOLLOW-UP counts (stock delta, ladder hours, session integers, prepaid minutes).
