# Feature Specification: S51-07 Operator panel member & settings in-page forms (F10, F11, F12, F13, F14, F17)

**Feature Branch**: `cursor/s51-07-member-settings-forms` (git); SpecKit dir `specs/015-s51-07-member-settings-forms`

**Created**: 2026-12-19

**Status**: Clarify locked (Q1–Q14). **Plan + tasks written** — **HARD STOP** before `/speckit.implement`. Do **not** edit `src/**` or `tests/**`. Do **not** `git push`. Do **not** open, close, or merge any PR. Implement waits for `APPROVED: implement specs/015-s51-07-member-settings-forms` after review locks concrete mutants.

**Input**: S51-07 Stage 2 — Record clarify answers + `/speckit.plan` + `/speckit.tasks` ONLY

**Product / copy**: Artifacts English except operator-visible Persian locked in LOCK-1 / Ui/Ux v2.8 / existing `app.js`/`index.html` / § Clarifications (Q1–Q14). **Invented Persian = defect.**

**Base commit**: `09dd0f109c1b724d4f13a4074a4f1c49505ffdc4` (`main`, after PR #102 / S51-06 merge; verified `git rev-parse HEAD`)

**Criteria source**: LOCK-1 `/workspace/briefs/s51-07/criteria.md` (sha256 `12e083f719914cab995e76a12b99257193125117d58ac27e9e9b09c4613aedc5`) — attached in Stage 1 brief; C1–C13 below are **verbatim**. Do not add, rewrite, or weaken. Anything new → clarify question or later `follow-ups.md` (not invent in implement).

**Pinned Ui/Ux**: `/workspace/uiux/spec-mvp-inpage-forms.md` v2.8 (sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`; local mirror `/cursor/stores/bot/handoff-in/panellock-r7-phaseb/spec-mvp-inpage-forms.md`) — §9 F10 / F11 / F12 / F13 / F14 / F17; §4.2–4.3 money/number validation; §5.6 / §5.6الف server-error translations; §11 locked string keys (`f10.*`…`f14.*`, `f17.*`, `cp.*`).

**Scope source**: `/workspace/specs/pr51-restart/{SPLIT-PROPOSAL,RULINGS,DEFECTS}.md` — rulings `O3`, `O4`, `O5→O8`, `O6→B2`, defects `U1`, `U10`, `U16`, `U18`.

**Canonical form numbering** (pinned Ui/Ux v2.8 — **not** the loose SWAP in `SPLIT-PROPOSAL.md`):

| Form | Button ID | Meaning |
| --- | --- | --- |
| **F10** | `#mgrOpeningBtn` | مانده افتتاحیه / opening balance |
| **F11** | `#mgrFloorBtn` | سقف نسیه / debt floor |
| **F12** | `#mgrBirthdayBtn` | تنظیم تولد / birthday discount settings |
| **F13** | `#mgrCustBirthdayBtn` | تاریخ تولد عضو / member Jalali birthday |
| **F14** | `#mgrLadderBtn` | جدول سطح‌ها / level ladder table/card editor |
| **F17** | `#openShiftBtn` | باز کردن شیفت / shift open |

**Out of scope buttons**: `#mgrCorrectionsBtn` (F16), `pcInternetConfirmToggle` — do **not** modify.

**Related (read-only)**: S51-04 `cp-layer` (`specs/010-s51-04-cp-layer`); S51-05 wallet forms (`specs/012-s51-05-wallet-forms`); S51-06 bill forms (`specs/014-s51-06-bill-payment-forms`); S51-08 opening-debt server math (`specs/013-s51-08-opening-debt`, `OpeningBalanceMath.cs` on this base). **Mutant lock timing**: concrete app-code mutants drafted/locked in `/workspace/briefs/s51-07/mutants.md` **after** `/speckit.plan` and **before** `/speckit.implement` (none locked here).

---

## Goal

Replace native `window.prompt` in operator panel flows **F10** (opening balance), **F11** (debt floor), **F12** (birthday settings), **F13** (member Jalali birthday), **F14** (level ladder table/card editor), and **F17** (shift open) with `cp-layer`, closing only the `cp-layer.js` / CSS gaps those flows need (negative money, radios preselect/label/helper/visibleWhen without regressing F4, per-field `validate` errors, Jalali date row, F14 dynamic editor hosted in cp-layer chrome) — zero C# / Billing / EF / Kiosk / Guard / Shell / CI / `package*.json` edits — and prove behaviour with real-DOM jsdom selftests (`s51-07-*.mjs`) with zero native dialogs and cancel = 0 mutating HTTP.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `09dd0f109c1b724d4f13a4074a4f1c49505ffdc4`; branch `cursor/s51-07-member-settings-forms` created from that SHA |
| Feature dir | **PASS** — NEW `specs/015-s51-07-member-settings-forms` (next after `014-s51-06-bill-payment-forms` on this base) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| Criteria LOCK-1 hash | **PASS** — sha256 `12e083f719914cab995e76a12b99257193125117d58ac27e9e9b09c4613aedc5` (brief pin); C1–C13 copied verbatim |
| Ui/Ux v2.8 hash | **PASS** — sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b` (handoff mirror) |
| Remote branch empty | **PASS** — `git ls-remote origin refs/heads/cursor/s51-07-member-settings-forms` empty (no push this Stage 1 run) |
| Goal already met? | **NO** — F10–F14/F17 still use `window.prompt`; cancel bugs still send HTTP; `negative: true`, F12 radios enhancements, per-field `validate`, Jalali date row, and F14 table/card editor are absent |

---

## Scope allow-list (later implement; this run writes specs only)

**Strict Track P allow-list** — ONLY these paths may change in later implement:

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | Gaps required by F10–F14/F17 only (see §1.2); zero S51-04/05/06 regression |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only** F10, F11, F12, F13, F14, F17 handlers (not F16 / not `pcInternetConfirmToggle`; do not disturb adjacent SHF-11 close-preview at `app.js:2086+`) |
| `src/GameClub.Server/wwwroot/operator/index.html` | Only CSS classes/tokens needed for F11 negative sign, F13 date row, or F14 table/cards (and ladder button label if Q13 locks it) |
| `tests/GameClub.Server.Tests/**` | Real-DOM jsdom `Scripts/s51-07-*.mjs` + `NodeScriptRunner` xUnit facts (C11) |
| `specs/015-s51-07-member-settings-forms/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- **Zero** edits to `src/**/*.cs` (server / Billing / EF / migrations / Kiosk / Guard / Shell)
- `GameClub.Billing`, `.github/**`, `package*.json`, `PackageRemoval*`
- `#mgrCorrectionsBtn` (F16), `pcInternetConfirmToggle`
- Invented Persian copy
- `/speckit.plan` / `/speckit.tasks` / `/speckit.implement` in this Stage 1 run

### Hard rules for later implement (must remain true in this spec)

- **LOCK-1 C1–C13** are the GO criteria; clarify answers fill open slots only.
- **Safe text (anti-SEC-U1)**: dynamic values / server errors via `textContent`/`createTextNode` / `textNode` only — zero HTML injection.
- **Strict primitive JSON numbers (anti-U1)**: every money/number submitted is `typeof v === "number" && Number.isInteger(v)`.
- **R2a TDD**: behaviour proven on real DOM; regex or source-text checks never count (C11).
- **Invented Persian = defect.**

---

## GO criteria (LOCK-1 — VERBATIM, with clarify amendments noted)

Source: `/workspace/briefs/s51-07/criteria.md` sha256 `12e083f719914cab995e76a12b99257193125117d58ac27e9e9b09c4613aedc5`

**Clarify amendments** (do not weaken C1–C13; only fill open slots):

| Slot | Locked | Effect |
| --- | --- | --- |
| C3 `debtToman === 0` | **Q3 A** | Omit `debtToman` when empty or `0`; sole-zero → `"دست‌کم یک خانه را پر کنید."` |
| C3 gift+debt | **Q14 A** | Allow `giftToman > 0` and `debtToman > 0` together (server / S51-08 Q1=A) |
| C3 / C6 post-link | **Q6 A** | F10 success → `refreshWalletBalance` **no toast**; F13 `!linked` → silent return |
| C5 percent / GET fail | **Q4 A** / **Q12 A** | UI `0..100`; GET fail → no sheet + page `showError` |
| C5 hidden fields | **Q8 A** | Submit `cur.windowDays ?? 1` / `cur.anchor \|\| "on_and_after"`; restore on `day_window` |
| C4 / C6 prefill | **Q5 A** | F11 & F13 start empty (no GET) |
| C6 year | **Q2 A** | `1300 <= year <= currentJalaliYear` (Asia/Tehran) |
| C7 add-row | **Q9 B** | Name blank; hours = last+1 (or `0`); percent = `0`; focus name (supersedes “blank row” for hours/percent) |
| C7 / C10 host+CSS | **Q7 A** / **Q10 A** / **Q13 A** | `cpCustom`/`cpDialog` + scoped CSS; F14-only 560@≥768; button label `جدول سطح‌ها` |
| C8 float | **Q1 B** | Prefill `"0"` + `selectOnFocus`; `required: true`; empty rejected inline; **no toast** |
| C2 server errors | **Q11 A** | No new `ERROR_MAP`; catalog Persian via `api()` + `normalizeLayerError` |

### C1 — Zero Native Browser Dialogs & Strict Cancel = 0 HTTP (All 6 Forms)

- Clicking `#mgrOpeningBtn` (F10), `#mgrFloorBtn` (F11), `#mgrBirthdayBtn` (F12), `#mgrCustBirthdayBtn` (F13), `#mgrLadderBtn` (F14), or `#openShiftBtn` (F17) **never** invokes `window.prompt`, `window.confirm`, or `window.alert`.
- Dismissing any of the 6 sheets via «انصراف», `×`, `Esc`, scrim click, or browser Back sends **0 mutating HTTP requests** (fixes today's bugs where F11 cancel sent `floorToman: 0`, F13 cancel sent `NaN`, and F17 cancel opened a shift with `0`).

### C2 — Shared Input Parsing, Strict Primitive Integer JSON, Busy Guard, and XSS-Safe Errors

- All money/number inputs accept Persian (`۰-۹`), Arabic-Indic (`٠-٩`), and Latin (`0-9`) digits, reject invalid formats inline per §4.2 / §4.3 without silent stripping (no `Number(raw.replace(...))` coercion), and submit **strict primitive JSON integers** (`typeof v === "number" && Number.isInteger(v)`) — never strings, `NaN`, or wrapper objects (`U1`).
- While an `onSubmit` request is in flight, primary shows busy/disabled state, inputs/cancel/close/Esc/scrim are locked, and double-click cannot fire a second HTTP request.
- Server errors (400/403/409/500, including Persian + HTML payloads like `<img onerror=...>`) render inside the open sheet via `textNode` (zero HTML injection), keeping all entered values intact.

### C3 — F10 مانده افتتاحیه (`#mgrOpeningBtn`)

- If no customer is linked (`resolveLinkedCustomerForWallet()` returns falsy), calls `showError("عضو پیوسته نیست.")` and opens **no sheet**.
- Opens `cpForm` titled `"مانده افتتاحیه"`, body `"{نام عضو}. فقط خانه‌هایی را پر کنید که لازم است."`, primary `"ثبت مانده"`, cancel `"انصراف"`, with 4 **optional** empty fields:
  1. `realToman` (money, `"واقعی (تومان)"`)
  2. `giftToman` (money, `"هدیه (تومان)"`)
  3. `debtToman` (money, `"بدهی (تومان)"`, helper `"بدهی را به صورت عدد مثبت وارد کنید."`)
  4. `lifetimeHours` (number, `"ساعت بازی"`, suffix `"ساعت"`, integer `>= 0`, no decimals)
- Client-side validation (matching `OpeningBalanceMath.cs`):
  - Negative `-` on any field fails inline format validation.
  - All 4 fields empty → inline form error `"دست‌کم یک خانه را پر کنید."`, 0 POSTs.
  - Both `realToman > 0` and `debtToman > 0` → inline error under `debtToman`: `"مانده واقعی و بدهی را با هم وارد نکنید."`, 0 POSTs.
  - Blank fields are **omitted** from the JSON body (not sent as `null` or `0`); `debtToman` is sent as a **positive** integer (server negates it per `O8` / `S51-08`). **Q3 A**: omit `debtToman` when empty **or** `0`; if only `debtToman = 0` and the other three are empty → `"دست‌کم یک خانه را پر کنید."`, 0 POSTs.
  - **Q14 A**: `giftToman > 0` and `debtToman > 0` together are **allowed** (only `realToman != 0 && debtToman > 0` is mutually exclusive).
- On `POST /api/operator/members/customers/{id}/opening-balance` success: closes sheet and calls `await refreshWalletBalance()` (**Q6 A**: **no toast**). On `409 opening_exists` or `400 invalid_opening`: keeps sheet open with Persian error inline.

### C4 — F11 سقف نسیه (`#mgrFloorBtn`, `O4`)

- Opens `cpPrompt` (money, `negative: true`, optional) titled `"سقف نسیه"`, label `"سقف نسیه (تومان)"`, helper `"خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز."`, primary `"ذخیره"`, cancel `"انصراف"`.
- **Q5 A**: starts **empty** (no GET / no prefill this Track P slice).
- Control displays a fixed `−` (`U+2212`) sign; user enters non-negative digits (typing `-` or invalid characters fails inline format validation).
- Payload to `PUT /api/operator/members/settings/debt-floor`:
  - Empty `""` → `{ floorToman: null }`
  - `"0"` / `"۰"` → `{ floorToman: 0 }`
  - Positive integer `n` (e.g. `"۵۰٬۰۰۰"`) → `{ floorToman: -50000 }` (strict negative JS number).
- On success: closes sheet and shows Toast Success `"سقف نسیه ذخیره شد."`.

### C5 — F12 تنظیم تولد (`#mgrBirthdayBtn`, `B2`, `U10`)

- Fetches `GET /api/operator/members/settings/birthday` before (or on) opening; if `GET` fails (**Q12 A**): **do not open** the sheet; page-level `showError` with the `api()` / `normalizeLayerError` message.
- Opens `cpForm` titled `"تنظیم تولد"`, primary `"ذخیره"`, cancel `"انصراف"`, prefilled from `GET`:
  1. `percent` (number, `"درصد تخفیف تولد"`, suffix `"٪"`, integer `0..100`; empty → `"درصد را وارد کنید."`; out of `0..100` → `"درصد باید بین ۰ و ۱۰۰ باشد."` matching `OperatorStrictMoneyJson.ParseBirthdayPercent` & `B2`/`U10`).
  2. `windowKind` (radiogroup `"بازهٔ تخفیف"`): `birth_month` (`"کل ماه تولد"`), `exact_day` (`"فقط روز تولد"`), `day_window` (`"چند روز"`).
  3. `windowDays` (number, `"تعداد روزها"`, suffix `"روز"`, `min: 1`, error `"دست‌کم ۱ روز."`): **visible and validated ONLY when `windowKind === "day_window"`**.
  4. `anchor` (radiogroup `"حساب روزها"`: `on_and_after` `"از روز تولد به بعد"`, `around` `"دور روز تولد (نیمی پیش، نیمی پس)"`, helper `"مثلاً ۳ روز و «دور روز تولد» یعنی یک روز پیش، روز تولد و یک روز بعد."`): **visible ONLY when `windowKind === "day_window"`**.
- When `windowKind` is `birth_month` or `exact_day`, `PUT /api/operator/members/settings/birthday` sends the previously loaded `windowDays` (fallback `1`) and `anchor` (fallback `"on_and_after"`) as valid integers/enum strings (**Q8 A**: `cur.windowDays ?? 1`, `cur.anchor || "on_and_after"`; switching back to `day_window` **restores** those values into the visible controls).
- On success: closes sheet and shows Toast Success `"تنظیم تولد ذخیره شد."`.
- **Q4 A**: UI enforces `min: 0, max: 100` with `"درصد باید بین ۰ و ۱۰۰ باشد."` (stale v2.8 “unbounded” note ignored).

### C6 — F13 تاریخ تولد عضو (`#mgrCustBirthdayBtn`, `U18`)

- If no customer is linked (`resolveLinkedCustomerForWallet()` falsy), opens **no sheet** and sends 0 requests (**Q6 A**: **silent return**, matching `app.js:2009` — no `showError`).
- **Q5 A**: fields start **empty** (no GET / no prefill this Track P slice).
- Opens `cpForm` titled `"تاریخ تولد عضو"`, body `"{نام عضو}"`, primary `"ذخیره"`, cancel `"انصراف"`, with 3 number fields in one RTL row: `"سال"` (right), `"ماه"` (middle), `"روز"` (left), shared helper `"تاریخ شمسی"`.
- Client-side Jalali validation (matching `JalaliCalendar.EnsureExists` / .NET `PersianCalendar`):
  - Accepts Persian/Arabic/Latin digits; month and day accept 1–2 digits **including leading zero** (`"۰۵"` → `5`, `"۰۷"` → `7`; >2 digits rejected).
  - Month `1..12`; days `1..31` (months 1–6), `1..30` (months 7–11), `1..30` in Jalali leap years and `1..29` in non-leap years for Esfand (month 12, e.g. `1403/12/30` valid, `1402/12/30` invalid).
  - Year range **Q2 A**: `1300 <= year <= currentJalaliYear` (Asia/Tehran); out-of-range → shared `"تاریخ درست نیست."`.
  - Any empty, non-digit, or non-existent date shows shared inline error `"تاریخ درست نیست."` and sends **0 PUTs**.
- On valid submit: sends `PUT /api/operator/members/customers/{id}/birthday` with strict integers `{ year, month, day }`; on success closes sheet and shows Toast Success `"تاریخ تولد ذخیره شد."`.

### C7 — F14 جدول سطح‌ها (`#mgrLadderBtn`)

- Fetches `GET /api/operator/members/settings/level-ladder`. If `GET` fails: shows inline error `"جدول سطح‌ها بارگذاری نشد."` + `"تلاش دوباره"` button, with `"ذخیرهٔ جدول"` disabled.
- Opens inside `cp-layer` chrome titled `"جدول سطح‌ها"`, helper `"هر مشتری بالاترین سطحی را می‌گیرد که به حداقل ساعت بازی‌اش رسیده است."`, primary `"ذخیرهٔ جدول"`, cancel `"انصراف"`, `"افزودن سطح"` button (**Q7 A**: reusable `cpCustom` / `cpDialog` host; **Q10 A**: F14-only **560px** at **≥768px**, cards **<768px**; other forms keep 600/440; **Q13 A**: `#mgrLadderBtn` label = `"جدول سطح‌ها"`):
  - Desktop (≥768px): 560px dialog with semantic `<table>` (`نام سطح`, `حداقل ساعت بازی`, `درصد تخفیف`, `حذف`). Mobile (<768px): card list (`سطح {i}` in Persian digits).
  - Empty table shows empty state `"هنوز سطحی نیست."` + `"با «افزودن سطح» اولین سطح را بسازید."`.
  - Add row (**Q9 B**): name blank; `minimumLifetimeHours` = last row hours + 1 (or `0` if table empty); `discountPercent` = `0`; focus `نام سطح`. Delete row removes that row immediately (no confirm; cancel discards all edits).
  - Keyboard: `Enter` in a cell moves focus to the next cell (last cell → `افزودن سطح`), **never** submits; `Ctrl+Enter` / `Cmd+Enter` submits `ذخیرهٔ جدول`; `Esc` cancels.
- Validation on `ذخیرهٔ جدول` (shows **all** errors at once, focuses first invalid cell, sends 0 PUTs):
  - 0 rows → alert above footer: `"دست‌کم یک سطح لازم است."`.
  - Blank/whitespace `name` → `"نام سطح را وارد کنید."`.
  - Duplicate trimmed `name` (on 2nd+ occurrence) → `"این نام برای سطح دیگری هم آمده است."`.
  - Blank `minimumLifetimeHours` → `"حداقل ساعت را وارد کنید."` (non-negative integer, no decimals/commas).
  - `minimumLifetimeHours <= prev.minimumLifetimeHours` → `"باید از سطح قبلی ({h} ساعت) بیشتر باشد."`.
  - Blank `discountPercent` → `"درصد را وارد کنید."` ; outside `0..100` → `"درصد باید بین ۰ و ۱۰۰ باشد."`.
  - Summary alert above footer when ≥1 cell invalid: `"{n} خانه درست نیست. خانه‌های قرمز را درست کنید."` (`{n}` in Persian digits). Editing a cell clears its error (and related duplicate/order errors).
- On valid submit: sends `PUT /api/operator/members/settings/level-ladder` with JSON array of `{ name: trimmed, minimumLifetimeHours: int, discountPercent: int }`; on success closes sheet and shows Toast Success `"جدول سطح‌ها ذخیره شد."`.

### C8 — F17 باز کردن شیفت (`#openShiftBtn`, `O3` — **Q1 B**)

- Opens `cpPrompt` (money) titled `"باز کردن شیفت"`, primary `"باز کردن شیفت"`, cancel `"انصراف"`, label `"تنخواه (تومان)"`.
- **Q1 B (`O3`)**: prefilled `"0"` with `selectOnFocus: true`; `required: true`; empty rejected inline (`"مبلغ را وارد کنید."`); accepts typed `0` and positive integers; **no toast** on success.
- Accepts `0` and positive integers (Persian/Arabic/Latin digits with optional separators); rejects negative `-` and malformed input inline with 0 POSTs.
- Cancel sends **0 POSTs** (never opens a shift).
- On submit: sends `POST /api/operator/shift/open` with `{ openingFloatToman: int }` (strict primitive number); on success closes sheet and calls `await refreshShiftState()` (**no toast**). Must NOT disturb adjacent `SHF-11` close-preview logic (`app.js:2086+`).

### C9 — `cp-layer.js` Non-Regression (S51-04 / S51-05 / S51-06)

- All existing `s51-02`, `s51-04` (cp-layer, flows, helpers), `s51-05` (fields, wallet-flows), `s51-06` (cp-layer, bill-flows), and `s51-show-error-code` JS selftests continue to pass 100% with zero regressions (especially F4 `radios`, F5 optional `select`, danger-form focus/Enter, and `selectOnFocus`).

### C10 — Strict Track P Scope Guard

- **Zero** edits to `src/**/*.cs` (server/Billing/EF/migrations/Kiosk/Guard/Shell), `.github/**`, `package*.json`, `mgrCorrectionsBtn` (F16), or `pcInternetConfirmToggle`.
- Allowed product files: `src/GameClub.Server/wwwroot/operator/cp-layer.js`, `src/GameClub.Server/wwwroot/operator/app.js`, and `src/GameClub.Server/wwwroot/operator/index.html` (scoped CSS `.cp-ladder-*` / `.cp-date-row` / `.cp-neg-prefix` per **Q7 A**; `#mgrLadderBtn` label per **Q13 A**).
- **Q11 A**: **no** new `ERROR_MAP` / §5.6الف port in `cp-layer.js`.

### C11 — Test Proof & Anti-Flake Requirement

- Real-DOM jsdom submit-level selftests (`tests/GameClub.Server.Tests/Scripts/s51-07-*.mjs`, wired via `NodeScriptRunner` xUnit facts) exercising every form F10–F14, F17, every validation rule, cancel=0 HTTP, strict integer JSON payloads, busy guard, XSS-safe server errors, and post-success refreshes/toasts.
- **Zero** regex/source-text proof tests; **zero** `Skip =`; any post-close async refresh assertion must `await until(...)` (avoiding the `S51-06` `M-38` microtask race).
- `dotnet build tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj` compiles with 0 warnings / 0 errors.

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
| D8 | C8 |
| D9 | C9 |
| D10 | C10 |
| D11 | C11 |

---

## Evidence from main (`09dd0f10`) — confirmed file:line

Inspected on this checkout (`app.js` 4409 lines; `cp-layer.js` 1404 lines; `index.html` 341 lines).

### 1.1 Remaining `window.prompt` / cancel bugs in `app.js`

| Form | Button ID | `app.js` | Current native calls | Observed cancel / contract |
| --- | --- | --- | --- | --- |
| **F10** | `mgrOpeningBtn` | `1968–1985` | 4× `window.prompt` | Cancel on a prompt skips that field; all-cancel still `POST {}` → server `invalid_opening`. Unlinked → `showError("عضو پیوسته نیست.")` `:1970`. Body omits blank fields via `Number` coercion today (anti-U1 debt). |
| **F11** | `mgrFloorBtn` | `1987–1993` | 1× `window.prompt("سقف نسیه (منفی)", "-50000")` | Cancel → `Number(null)===0` → `PUT { floorToman: 0 }`. |
| **F12** | `mgrBirthdayBtn` | `1995–2005` | 4× `window.prompt` (English enums) | **No GET** prefill. Only `if (!windowKind) return`; cancel on other prompts coerces `Number(null)===0`. |
| **F13** | `mgrCustBirthdayBtn` | `2007–2017` | 3× `window.prompt` | Unlinked → **silent** `return` `:2009` (no `showError`). Cancel → `Number(null)===0` still PUTs. |
| **F14** | `mgrLadderBtn` | `2019–2025` | 1× JSON `window.prompt` after GET | Cancel (`raw == null`) returns before PUT (only flow that already aborts). Button label still `جدول سطح‌ها (JSON)` (`index.html:242`). |
| **F17** | `openShiftBtn` | `2079–2084` | 1× `window.prompt("تنخواه (تومان)", "0")` | `raw \|\| "0"` → cancel opens shift with float `0`. Adjacent SHF-11 close-preview starts `:2086+`. |
| *Out of scope* | `mgrCorrectionsBtn` | `2061–2067` | `window.alert` | Do not modify. |
| *Out of scope* | `pcInternetConfirmToggle` | `3540+` / call `:3508` | `window.confirm` | Do not modify. |

**Reference already migrated**: F15 `mgrGiftCapBtn` (`app.js:2027–2058`) uses `cpForm` + GET prefill + toast — pattern for F12/F11 success toasts.

### 1.2 `cp-layer.js` gap audit (on `09dd0f10`)

1. **`money` with `negative: true` (F11):** Not implemented. `cpParseMoney` (`:77–99`) accepts digits + thousand seps only; field validate passes `{ positive: !!f.positive }` only (`:906`). Needs fixed `−` (`U+2212`) visual sign, positive-digit entry, return `-n` for `n > 0`, `0` for `0`, `null` for empty `""`.
2. **`radios` with pre-selected `value`, label, helper, and conditional visibility (F12):** Current `radios` (F4) always disables primary until clicked, has no group label/helper, always renders `dir="ltr"` id/`subtitle` span, sets `values[name]=null`, and has no `onChange` / `visibleWhen` (`:976–1008`, `rebuildRadios` `:1127–1173`). Must preserve F4 behaviour 100% (C9).
3. **Per-field cross-validation in `options.validate(values)` (F10, F13):** Today routes only to `setServerError(verr._form \|\| Object.values(verr)[0])` (`:1044–1048`) — no `ctl.showError` by field name / `verr._form` split.
4. **3-column RTL Jalali date row & leading-zero month/day (F13):** Helpers `cpJalaliIsLeapYear` / `DaysInMonth` / `IsValidDate` exist (`:135–159`, export `:1374–1376`) and already require year `1000..9999`; **no** FieldSpec / RTL row / shared helper+error / 1–2-digit leading-zero month/day parse wired into `cpForm`.
5. **Level-ladder dynamic table/card editor (F14):** `cpForm` is static flat fields only. No `cpCustom` / wide-560 host. Desktop panel CSS is `width: min(440px, …)` at `@media (min-width: 600px)` (`index.html:46–63`) — conflicts with v2.8 / C7 `560px` @ `≥768px` (see **Q10**).

### 1.3 Server contracts (read-only; **zero** C# edits this slice)

| Form | Endpoint | Evidence on `09dd0f10` |
| --- | --- | --- |
| F10 | `POST /api/operator/members/customers/{id}/opening-balance` | `OperatorMemberControllers.cs:95`; math `OpeningBalanceMath.cs:6–100` (S51-08). Optional `{ realToman?, giftToman?, debtToman?, lifetimeHours? }` via `ParseOptionalMoney`. Rejects `giftToman < 0` (`invalid_gift`), `debtToman < 0` / real≠0 with debt>0 / all-empty (`invalid_opening`), second call (`409 opening_exists`). `debtToman > 0` → `realDelta = -debt`. Gift+debt together **allowed** (S51-08 clarify Q1=A). |
| F11 | `PUT /api/operator/members/settings/debt-floor` | Controllers `:104`; `SetDebtFloorAsync` `:654–668`. Body `{ floorToman: long? }` (`null`/`0`/`<0`; `>0` → `400 invalid_floor`). **No GET** on this base. `null`/`0` → `DebtPolicy.None` (`MemberSettingsMapper`). |
| F12 | `GET` & `PUT /api/operator/members/settings/birthday` | Controllers `:141–153`; `UpdateBirthdaySettingsAsync` `:681–698`; `ParseBirthdayPercent` 0..100 (`invalid_cap`), `ParseBirthdayWindowDays` ≥1 (`invalid_window_days`), `RequireBirthdayWindowKind` (`invalid_policy`). **`anchor` stored with no enum check** (`:696`). |
| F13 | `PUT /api/operator/members/customers/{id}/birthday` | Controllers `:169–174`; `SetCustomerBirthdayAsync` `:721–730` via `JalaliDate` / PersianCalendar. **No GET** customer-birthday; wallet DTO omits birth fields. |
| F14 | `GET` & `PUT /api/operator/members/settings/level-ladder` | Controllers `:113–126`; `UpdateLadderAsync` `:671–678`; `LevelLadder.Create` (`Levels.cs:26–67`) — ≥1 row, non-blank name, Ordinal-unique **without trim**, hours ≥0 strictly increasing, percent 0..100; manager/owner `403 forbidden`. |
| F17 | `POST /api/operator/shift/open` | `OperatorShiftCloseService.cs:131–174`. `{ openingFloatToman: long >= 0 }` strict; `<0` → `invalid_float`; already open → `409 shift_open`; disabled → `409 shifts_disabled`. |

**Server catalog Persian** (`BillingExceptionUserMessages.cs`) already returns Persian for these codes (examples): `invalid_floor` `:58`, `invalid_date` `:57`, `invalid_level` `:62`, `invalid_opening` `:70` (single line — no English-variant branching), `opening_exists` `:104`, `invalid_float` `:57`, `shift_open` `:119`, `shifts_disabled` `:120`. Several **diverge** from Ui/Ux §5.6الف preferred sheet copy (see **Q11**). Shipped `cp-layer` has **no** `ERROR_MAP` / `cpTranslateApiError` — `normalizeLayerError` (`:28–35`) shows Persian `err.message` as-is else `کار انجام نشد. دوباره تلاش کنید.` (same pattern as S51-06 Q11 A).

### 1.4 Tests interacting with these buttons

| Test surface | Evidence |
| --- | --- |
| `OperatorPanelE2eTests.cs` | **0** tests drive `mgrOpeningBtn` / `mgrFloorBtn` / `mgrBirthdayBtn` / `mgrCustBirthdayBtn` / `mgrLadderBtn` / `openShiftBtn` via `page.Dialog`. Only remaining `page.Dialog` at `:226` is `#confirmBtn` (manual-settle). |
| Existing selftests | `Scripts/s51-04-*.mjs`, `s51-05-*.mjs`, `s51-06-*.mjs`, `s51-02-*`, `s51-show-error-code-*` must stay green (C9). **No** `s51-07-*.mjs` on this base. |

### 1.5 Conflicts / open slots → clarify

| Topic | Pin |
| --- | --- |
| F17 float required vs optional | `O3` required+default `0` vs v2.8 optional empty→`0` + no toast → **Q1** |
| F13 year bounds | SPLIT `1300–now` vs v2.8 / `cpJalaliIsValidDate` 4-digit `1000..9999` → **Q2** |
| F10 `debtToman === 0` | v2.8 / U16 omit-zero vs send `0` → **Q3** |
| F12 percent max 100 | C5 / S51-03 `invalid_cap` vs older v2.8 “unbounded” note → **Q4** |
| F11/F13 prefill without GET | No GET endpoints; Track P forbids C# → **Q5** |
| F10 toast? / F13 unlinked messaging | v2.8 F10 no toast; F13 silent vs F10 `عضو پیوسته نیست.` → **Q6** |
| F14 host API + CSS | `cpCustom` vs other; `.cp-ladder-*` / `.cp-date-row` / `.cp-neg-prefix` → **Q7** |
| F12 hidden field fallbacks | `windowDays`/`anchor` when not `day_window` → **Q8** |
| F14 add-row defaults | C7 “blank row” vs v2.8 last+1 hours / percent 0 → **Q9** |
| F14 width / breakpoint | C7/v2.8 560@≥768 vs shipped 440@≥600 → **Q10** |
| §5.6الف vs catalog Persian | Track P no C#; no ERROR_MAP today → **Q11** |
| F12 GET failure UX | C5 “shows error cleanly” — where? → **Q12** |
| Ladder button `(JSON)` label | `index.html:242` → **Q13** |
| F10 gift+debt both >0 | Server allows (S51-08 Q1=A); C3 does not block → **Q14** |

---

## User scenarios (specify; acceptance locked by C1–C13 + clarify answers)

### US1 — Shared chrome + cp-layer gaps (P1)

Operator opens F10–F14/F17 with money/number/radios/date-row/ladder editor, inline errors, busy, cancel=0 HTTP, safe text, negative money, radios enhancements without F4 regression (C1–C2 / C9–C10).

**Independent test**: jsdom loads `cp-layer.js` + gap patches; S51-02/04/05/06/show-error-code selftests still green.

### US2 — F10 opening balance (P1)

Linked-only; optional four fields; omit blanks; debt positive; cross-field rules; POST then `refreshWalletBalance` (C3 / Q3).

### US3 — F11 debt floor (P1)

`cpPrompt` negative money; empty→`null`, `0`→`0`, `n`→`-n`; toast on success (C4 / Q5).

### US4 — F12 birthday settings (P1)

GET prefill; percent 0..100; radios + conditional `windowDays`/`anchor`; PUT with hidden fallbacks (C5 / Q4 / Q8 / Q12).

### US5 — F13 member Jalali birthday (P1)

Linked-only; RTL year/month/day; leap-aware validation; PUT integers; toast (C6 / Q2 / Q5 / Q6).

### US6 — F14 level ladder editor (P1)

GET + load-error retry; table/cards; all-errors-at-once; PUT array; toast (C7 / Q7 / Q9 / Q10 / Q13).

### US7 — F17 open shift (P1)

`cpPrompt` money; cancel=0 POST; POST `{ openingFloatToman }` then `refreshShiftState`; leave SHF-11 alone (C8 / Q1).

---

## Settled (do not re-ask)

- **Canonical numbering** F10–F14/F17 per Ui/Ux v2.8 (not SPLIT-PROPOSAL swap).
- **F16 / `pcInternetConfirmToggle`**: out of scope.
- **Track P**: zero `src/**/*.cs`, Billing, EF, Kiosk, Guard, Shell, `.github/**`, `package*.json`, `PackageRemoval*`.
- **Locked Persian** already named inside C3–C8 and Ui/Ux §11 (`f10.*`…`f14.*`, `f17.*`, §4.2/§4.3) — reuse verbatim; do not invent. **Q11 A**: no client ERROR_MAP; server catalog Persian pass-through.
- **F4 radios behaviour** must remain 100% (C9) when extending radios for F12.
- **SHF-11** close-preview block (`app.js:2086+`) undisturbed.
- **Q1–Q14** locked below (2026-12-19 Tehran).
- **Mutants**: review locks concrete app-code mutants after this plan and before Stage 3 implement (see `plan.md` candidates).
- **E2E**: no existing Playwright drivers for these six buttons on `09dd0f10` (C11 = jsdom selftests only; zero new Playwright invented this slice).

---

## Clarifications

**Status**: **LOCKED** 2026-12-19 (Tehran). Answers recorded **verbatim** below. Agent must not alter wording. Roster remains in `clarify-questions.md`.

### Q1 (BUSINESS, `O3`, صادق `t778s3003`, 2026-12-19 16:35 Tehran via بن) — F17 float required / default / toast

**B)** F17 shift float prefilled `"0"` with `selectOnFocus`, `required: true`, empty rejected inline, no toast.

### Q2 (BUSINESS, `SPLIT-PROPOSAL.md` `1300–now` / `U18`, 2026-12-19 Tehran via بن) — F13 Jalali birth year bounds

**A)** F13 Jalali birth year `1300 <= year <= currentJalaliYear` (computed in Asia/Tehran; out-of-range → `"تاریخ درست نیست."`).

### Q3 (BUSINESS, `O8` / `S51-08` + v2.8, 2026-12-19 Tehran via بن) — F10 `debtToman === 0`

**A)** F10 omit `debtToman` when empty OR `0` (if only `debtToman = 0` entered and the other 3 fields are empty, show `"دست‌کم یک خانه را پر کنید."`, 0 POSTs).

### Q4 (TECHNICAL — بن, 2026-12-19 Tehran) — F12 birthday percent upper bound

**A)** F12 enforce `0..100` in UI (`min: 0, max: 100`, `"درصد باید بین ۰ و ۱۰۰ باشد."`) matching server `ParseBirthdayPercent`.

### Q5 (TECHNICAL — بن, 2026-12-19 Tehran) — F11 & F13 prefill without GET

**A)** F11 & F13 start empty this Track P slice (no GET endpoint on `09dd0f10`).

### Q6 (BUSINESS/TECHNICAL — بن, 2026-12-19 Tehran) — F10 toast / F13 `!linked`

**A)** F10 calls `await refreshWalletBalance()` with no toast; F13 `!linked` silent return (matches `app.js:2009`).

### Q7 (TECHNICAL — بن, 2026-12-19 Tehran) — F14 hosting API + CSS

**A)** Reusable `cpCustom`/`cpDialog` host in `cp-layer.js` + scoped CSS (`.cp-ladder-*`, `.cp-date-row`, `.cp-neg-prefix`) in `index.html`.

### Q8 (TECHNICAL — بن, 2026-12-19 Tehran) — F12 hidden field fallbacks

**A)** F12 submit `cur.windowDays ?? 1` and `cur.anchor || "on_and_after"` when `windowKind !== "day_window"`, and restore them when switching back to `day_window`.

### Q9 (TECHNICAL — بن, 2026-12-19 Tehran) — F14 add-row defaults

**B)** F14 add-row defaults per Ui/Ux v2.8 (name blank, hours = last + 1 or `0`, percent = `0`, focus name).

### Q10 (TECHNICAL — بن, 2026-12-19 Tehran) — F14 width / breakpoint

**A)** F14-only wide host `560px` at `>=768px` and cards below `768px` (other forms stay 600/440).

### Q11 (TECHNICAL — بن, 2026-12-19 Tehran) — §5.6الف vs catalog

**A)** No new `ERROR_MAP` (rely on server catalog Persian via `api()` + `normalizeLayerError`, same as S51-06).

### Q12 (TECHNICAL — بن, 2026-12-19 Tehran) — F12 GET failure surface

**A)** On F12 GET failure, do not open sheet; page-level `showError` with `api()`/`normalize` message.

### Q13 (BUSINESS/PERSIAN UI COPY — بن, 2026-12-19 Tehran) — `#mgrLadderBtn` label

**A)** Update `#mgrLadderBtn` label in `index.html` to `"جدول سطح‌ها"` (drop `(JSON)`).

### Q14 (BUSINESS, `S51-08` `Q1=A`, 2026-12-19 Tehran via بن) — F10 gift+debt

**A)** Allow `giftToman > 0` AND `debtToman > 0` together in UI (matching server; only `realToman != 0 && debtToman > 0` is mutually exclusive).
