# /speckit.clarify — 009-s51-03-strict-money-input (unanswered)

**Feature dir**: `specs/009-s51-03-strict-money-input`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C7 are frozen. These questions only choose copy/route/mechanism details that C1–C7 leave open. Nothing here adds or weakens a criterion. Agent must not pick an option.

---

## 1. Persian `message` for C1/C2 money/count rejections (string, decimal, >15 digits, magnitude > MaxToman)

**Tag**: BUSINESS (صادق)

**Context**: C6 requires `{code, error, message}` and forbids inventing operator-visible Persian. Catalog already has candidates (evidence in `spec.md` § Evidence):

- `invalid_money` → «مبلغ را درست وارد کنید.» (`BillingExceptionUserMessages.cs:67`)
- `invalid_rate` → «عدد معتبر وارد کنید.» (`BillingExceptionUserMessages.cs:75`; also PC MaxToman today at `OperatorPcRatesController.cs:105`)
- `GameRateTomanParser` const → «مقدار نرخ نامعتبر است؛ فقط رقم با جداکننده هزارگان مجاز است.» (`GameRateTomanParser.cs:12`) — describes allowing grouped digit **strings**, which C1 must reject on in-scope routes

C1/C2 cover wallet correction and every in-scope money route. Same sentence vs per-family sentences is product copy.

**Options**

- **A)** Reuse **one** existing catalog sentence for all C1/C2 money/count type + MaxToman rejections: «مبلغ را درست وارد کنید.» with code `invalid_money` (or the same sentence under another existing code بن maps in TECHNICAL work).
- **B)** Reuse «عدد معتبر وارد کنید.» (`invalid_rate`) for all C1/C2 type + MaxToman rejections (matches today’s PC MaxToman text).
- **C)** صادق supplies **exact** Persian sentence(s) and code name(s) in the answer (one shared, or a small table by route family). Agent must not draft alternatives beyond what you write.

**Trade-off**: A is general money wording; B matches PC rates wording already shown for MaxToman; C is authoritative copy but blocks implement until named.

---

## 2. Persian `message` for C4 birthday-settings rejections

**Tag**: BUSINESS (صادق)

**Context**: C4 rejects percent outside 0–100, unknown `windowKind`, and `windowDays < 1`. Catalog already has unused/nearby birthday-related Persian (not thrown by `UpdateBirthdaySettingsAsync` today):

- `invalid_policy` → «تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.» (`BillingExceptionUserMessages.cs:74`)
- `invalid_window_days` → «تعداد روزهای بازه باید دست‌کم ۱ باشد.» (`BillingExceptionUserMessages.cs:84`)
- `invalid_cap` → «سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.» (`BillingExceptionUserMessages.cs:53`) — used today for **discount-cap**, not birthday

**Options**

- **A)** Reuse `invalid_policy` for bad percent **and** bad `windowKind`; reuse `invalid_window_days` for `windowDays < 1` (exact catalog sentences above).
- **B)** Reuse `invalid_cap` for percent outside 0–100; `invalid_policy` for bad `windowKind`; `invalid_window_days` for `windowDays < 1`.
- **C)** صادق supplies exact Persian sentence(s) + code(s) for the three reject cases (agent must not invent).

**Trade-off**: A keeps birthday wording in one family; B reuses the existing 0–100 percent sentence from discount-cap; C is new copy authority.

---

## 3. Which operator write routes are in C1/C2 “every money route”

**Tag**: TECHNICAL (بن)

**Context**: Criteria name wallet top-up **correction** and “every money route”, and require listing every money/count JSON field. Criteria footer also marks settlement / opening-debt **behaviour** / wallet forms / rounding out of scope. On main, money JSON write fields exist beyond wallet+rates (payments, prepaid, shift open/close cash, catalog prices) — see `spec.md` § Field inventory. Kiosk stays out.

**Options**

- **A)** **Core set**: wallet top-up, correction, gift, opening-balance money fields, debt-floor, operator-gift-cap `maxToman`, PC rates, game-title rate toman fields, plus birthday save (C4). Other operator money JSON → FOLLOW-UP.
- **B)** **Core + bill tender + prepaid amount**: A, plus `payments[].amountToman` on bill/buffet confirm+preview and `prepaid/amount` `amountToman`. Shift close cash, catalog prices, stock delta stay FOLLOW-UP.
- **C)** **All operator JSON money fields** listed in `spec.md` inventory (including shift open/close cash floats, catalog `unitPriceToman` / `customAmountToman`, stock `delta`, prepaid `minutes` if treated as count). Still no kiosk, no UI, no calculation changes.

**Trade-off**: A is smallest and matches named defects; B covers payment tenders that operators type; C maximises “every money route” literal reading but widens test/surface near “settlement” wording.

---

## 4. What counts as a “count” JSON field under C1 (vs money-only + C4)

**Tag**: TECHNICAL (بن)

**Context**: C1 says “money or count JSON field”. C4 already governs birthday `windowDays` / percent / kind. Inventory includes `playerCount` (game rates / session), `stockQuantity`, `delta`, prepaid `minutes`, ladder `minimumLifetimeHours`, gift-cap `maxPercent`, etc.

**Options**

- **A)** **Narrow counts**: on in-scope money routes from Q3, C1 also applies to `playerCount` on game-title rate rows; birthday `windowDays` stays under C4 only. Stock / ladder / session / prepaid-duration integers stay FOLLOW-UP.
- **B)** **Wide counts**: C1 applies to every integer JSON property on an in-scope money route body except string enums (`windowKind`, `anchor`, `method`, …), including percent fields on those bodies when not already covered by C4.
- **C)** **Money-only for C1/C2**: only `*Toman` / rate toman JSON elements; birthday integers only via C4; all other integers (including `playerCount`) are FOLLOW-UP unless the answer explicitly adds named fields.

**Trade-off**: A is narrow and testable; B is strictest JSON hygiene; C minimises non-money churn.

---

## 5. Mechanism so C1 applies to `long`-bound bodies and stays DDD (C7)

**Tag**: TECHNICAL (بن)

**Context**: Wallet and most money DTOs bind `long` / `int` via System.Text.Json today (`TopUpRequest`, `CorrectTopUpBody`, …). Default model binding can fail with a **non-**`{code,error,message}` body, which would violate C6. PC/game rates already use `JsonElement` + `GameRateTomanParser` (controllers parse today — C7 wants domain/service). C1 must reject strings/decimals/>15 digits without coercion.

**Options**

- **A)** **Domain strict parser** (new or extended next to `OperatorMoneyValidation` / rate parser) used from **services**; controllers pass `JsonElement` (or pre-parsed domain tokens) and only delegate. Prefer replacing string-accepting paths so C1 holds. No global silent coerce.
- **B)** **ASP.NET `JsonConverter` / input formatter** registered for money/count types that calls the same domain parser and throws `ApiException` (400 + shape). Services still enforce MaxToman / birthday rules for C7 tests without HTTP where possible.
- **C)** **Hybrid**: keep `JsonElement` on rate routes moved into domain service; for `long` DTOs add an explicit domain re-parse of raw request body fields named in the inventory (reject if binder coerced or if raw token was string/decimal). Binder-only rejection without domain tests is **not** offered (fails C7).

**Trade-off**: A clearest DDD; B fewer controller signature changes; C least route churn but more raw-token plumbing. All must keep C6 shape and C3 non-break for valid integers.
