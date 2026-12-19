# Implementation Plan: S51-07 Operator panel member & settings forms (F10, F11, F12, F13, F14, F17)

**Branch**: `cursor/s51-07-member-settings-forms` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/015-s51-07-member-settings-forms/spec.md` (LOCK-1 C1–C13 + clarify Q1–Q14 locked).

**Plan + tasks stage only.** Do **not** `/speckit.implement` until `APPROVED: implement specs/015-s51-07-member-settings-forms`. **Review** locks concrete app-code mutants from the candidate list below before Stage 3.

**Base**: `main` `09dd0f109c1b724d4f13a4074a4f1c49505ffdc4`; Stage 1 commit `2ba377c6f2d557be15936d5dc43e9dc3ac9c14e5`. File:line citations are for that main tree unless noted.

**Clarify answers**: recorded verbatim in `spec.md` § Clarifications (Q1 B `t778s3003` 16:35; Q2–Q14 via بن 2026-12-19 Tehran).

## Summary

Migrate operator panel **F10, F11, F12, F13, F14, F17** off `window.prompt` onto `cp-layer`, closing only the gaps those flows need: `money` `negative: true` (F11); radios preselect/label/helper/`visibleWhen`/`onChange` without regressing F4 (F12); per-field `options.validate` errors (F10/F13); Jalali date row + leading-zero month/day + Q2 A year bounds (F13); reusable `cpCustom`/`cpDialog` host + F14-only 560@≥768 table/cards editor (Q7 A / Q9 B / Q10 A). F17 follows **O3 / Q1 B** (prefill `0`, required, `selectOnFocus`, no toast). Cancel = 0 mutating HTTP on all six. Prove with jsdom `s51-07-*.mjs` + xUnit wrappers. Zero C# / Billing / EF / Kiosk / Guard / Shell / CI / `package*.json`; zero invented Persian; zero S51-04/05/06 regression; **no** new `ERROR_MAP` (Q11 A); **no** new Playwright (none drive these buttons today).

## Technical context

| Item | Value |
| --- | --- |
| Language | Browser JS (operator `wwwroot`) + C# **tests only** |
| Runtime | Served static files from ASP.NET; jsdom ^24 (existing) for selftests |
| Breakpoint | Global chrome **600 px** / desktop width **440** (S51-04 — unchanged). **F14-only**: **768 px** + **560** width (Q10 A) |
| Storage | N/A (no DB / no EF) |
| Testing | `Scripts/s51-07-*.mjs` via `NodeScriptRunner`; **no** Playwright updates required (C11) |
| Dependencies | No new npm/NuGet; no `package*.json` edits (C10) |
| CSS home | `.cp-*` in `index.html` — add scoped `.cp-ladder-*` / `.cp-date-row` / `.cp-neg-prefix` (Q7 A); do **not** create `cp-layer.css` |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 B | F17 prefill `"0"` + `selectOnFocus`; required; empty rejected; no toast | `cpPrompt` money required; success → `refreshShiftState` only |
| Q2 A | Year `1300..currentJalaliYear` Asia/Tehran | F13 client year check → `"تاریخ درست نیست."` |
| Q3 A | Omit `debtToman` when empty or `0`; sole-zero → at-least-one error | F10 body builder |
| Q4 A | Percent UI `0..100` | F12 number `min`/`max` + range message |
| Q5 A | F11/F13 start empty | No GET / no prefill |
| Q6 A | F10 no toast; F13 `!linked` silent | Match `app.js:2009` / v2.8 F10 |
| Q7 A | `cpCustom`/`cpDialog` + scoped CSS | F14 host + F11/F13 CSS hooks |
| Q8 A | Hidden fallbacks + restore on `day_window` | F12 values + visibility |
| Q9 B | Add-row: blank name, last+1 hours (or 0), percent 0 | F14 editor |
| Q10 A | F14-only 560@≥768 / cards <768 | CSS + host class; global 600/440 intact |
| Q11 A | No ERROR_MAP | `api()` + `normalizeLayerError` only |
| Q12 A | F12 GET fail → no sheet + page `showError` | Handler early return |
| Q13 A | Button label `جدول سطح‌ها` | `index.html` text only |
| Q14 A | Allow gift+debt both >0 | No UI block beyond real+debt |

## Locked Persian copy (verbatim — zero invention)

### Shared money inline (§4.2)

| `cpParseMoney` reason | Exact string |
| --- | --- |
| `empty` (required) | `مبلغ را وارد کنید.` |
| `format` | `مبلغ درست نیست؛ فقط رقم بنویسید.` |
| `leadingZero` | `مبلغ نباید با صفر شروع شود.` |
| `tooLong` | `مبلغ نباید بیشتر از ۱۵ رقم باشد.` |
| `zero` (when `positive: true`) | `مبلغ باید عدد صحیح مثبت باشد.` |

### Shared number inline (§4.3)

| Case | Exact string |
| --- | --- |
| Format | `عدد درست نیست؛ فقط رقم بنویسید.` |
| Too long (>15) | `عدد نباید بیشتر از ۱۵ رقم باشد.` |
| Empty (when required / field empty msgs in C5/C7) | per-field locked strings below |
| Range (percent) | `درصد باید بین ۰ و ۱۰۰ باشد.` |

### F10

| Key | Exact string |
| --- | --- |
| Title / primary / cancel | `مانده افتتاحیه` / `ثبت مانده` / `انصراف` |
| Body | `{نام عضو}. فقط خانه‌هایی را پر کنید که لازم است.` |
| Labels | `واقعی (تومان)` / `هدیه (تومان)` / `بدهی (تومان)` / `ساعت بازی` |
| Debt helper | `بدهی را به صورت عدد مثبت وارد کنید.` |
| Hours suffix | `ساعت` |
| At-least-one | `دست‌کم یک خانه را پر کنید.` |
| Real+debt | `مانده واقعی و بدهی را با هم وارد نکنید.` |
| Unlinked | `عضو پیوسته نیست.` (`showError`) |

### F11

| Key | Exact string |
| --- | --- |
| Title / label / helper / primary / cancel | `سقف نسیه` / `سقف نسیه (تومان)` / `خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز.` / `ذخیره` / `انصراف` |
| Toast | `سقف نسیه ذخیره شد.` |

### F12

| Key | Exact string |
| --- | --- |
| Title / primary / cancel / toast | `تنظیم تولد` / `ذخیره` / `انصراف` / `تنظیم تولد ذخیره شد.` |
| Percent label / suffix / empty / range | `درصد تخفیف تولد` / `٪` / `درصد را وارد کنید.` / `درصد باید بین ۰ و ۱۰۰ باشد.` |
| Kind group | `بازهٔ تخفیف` — `کل ماه تولد` / `فقط روز تولد` / `چند روز` |
| Days label / suffix / min | `تعداد روزها` / `روز` / `دست‌کم ۱ روز.` |
| Anchor group | `حساب روزها` — `از روز تولد به بعد` / `دور روز تولد (نیمی پیش، نیمی پس)` |
| Anchor helper | `مثلاً ۳ روز و «دور روز تولد» یعنی یک روز پیش، روز تولد و یک روز بعد.` |

### F13

| Key | Exact string |
| --- | --- |
| Title / body / primary / cancel / toast | `تاریخ تولد عضو` / `{نام عضو}` / `ذخیره` / `انصراف` / `تاریخ تولد ذخیره شد.` |
| Labels / helper / error | `سال` / `ماه` / `روز` / `تاریخ شمسی` / `تاریخ درست نیست.` |

### F14

| Key | Exact string |
| --- | --- |
| Title / help / primary / cancel / add / delete | `جدول سطح‌ها` / `هر مشتری بالاترین سطحی را می‌گیرد که به حداقل ساعت بازی‌اش رسیده است.` / `ذخیرهٔ جدول` / `انصراف` / `افزودن سطح` / `حذف` |
| Button label (index) | `جدول سطح‌ها` (Q13 A) |
| Cols / units / row | `نام سطح` / `حداقل ساعت بازی` / `درصد تخفیف` / `ساعت` / `٪` / `سطح {i}` |
| Empty / load / retry / saving aria / toast | `هنوز سطحی نیست.` / `با «افزودن سطح» اولین سطح را بسازید.` / `در حال بارگذاری…` / `جدول سطح‌ها بارگذاری نشد.` / `تلاش دوباره` / `در حال ذخیره…` / `جدول سطح‌ها ذخیره شد.` |
| Validation | `دست‌کم یک سطح لازم است.` / `نام سطح را وارد کنید.` / `این نام برای سطح دیگری هم آمده است.` / `حداقل ساعت را وارد کنید.` / `باید از سطح قبلی ({h} ساعت) بیشتر باشد.` / `درصد را وارد کنید.` / `درصد باید بین ۰ و ۱۰۰ باشد.` / `{n} خانه درست نیست. خانه‌های قرمز را درست کنید.` |
| Number format in cells | `عدد درست نیست؛ فقط رقم بنویسید.` / `عدد نباید بیشتر از ۱۵ رقم باشد.` |

### F17

| Key | Exact string |
| --- | --- |
| Title / label / primary / cancel | `باز کردن شیفت` / `تنخواه (تومان)` / `باز کردن شیفت` / `انصراف` |
| Empty (required) | `مبلغ را وارد کنید.` |
| No toast | (none) |

### Chrome (reuse)

| Key | Exact string |
| --- | --- |
| Cancel / close aria | `انصراف` / `بستن` |
| Busy timeout | `زمان درخواست تمام شد؛ دوباره تلاش کنید.` |
| Layer English fallback | `کار انجام نشد. دوباره تلاش کنید.` |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec LOCK-1 + Q1–Q14 | PASS — open slots filled only |
| No invented Persian | PASS — tables above + § Clarifications |
| C10 Track P scope | PASS — allow-list below |
| Safe text anti-SEC-U1 | PASS — textContent / textNode only |
| TDD C11 | PASS — jsdom only; no regex proof; no Skip |
| S51-04/05/06 non-regression | PASS — gaps preserve F4 radios / optional select / danger / selectOnFocus |
| Q11 A | PASS — no ERROR_MAP port |
| Complexity | Extend shipped cp-layer + targeted `app.js` + CSS + tests |

---

## Exact file allow-list (later implement)

### Product (only these)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | Gaps: `negative: true` money; radios label/helper/preselect/`onChange`/`visibleWhen` (F4 behaviour 100%); per-field `options.validate` → `ctl.showError` + `verr._form`; Jalali date-row FieldSpec (leading-zero m/d; Q2 A year); `cpCustom`/`cpDialog` host (busy/scrim/history/focus-trap); export any small helpers needed. **No** ERROR_MAP (Q11 A). Zero S51-04/05/06 regression. |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only** `#mgrOpeningBtn`, `#mgrFloorBtn`, `#mgrBirthdayBtn`, `#mgrCustBirthdayBtn`, `#mgrLadderBtn`, `#openShiftBtn` handlers. Do **not** touch `#mgrCorrectionsBtn`, `pcInternetConfirmToggle`, or SHF-11 block (`:2086+`). |
| `src/GameClub.Server/wwwroot/operator/index.html` | Scoped CSS `.cp-neg-prefix` / `.cp-date-row` / `.cp-ladder-*` (+ F14-only `@media (min-width: 768px)` wide 560). **Q13 A**: `#mgrLadderBtn` text → `جدول سطح‌ها`. |

### Tests

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/Scripts/s51-07-*.mjs` (new) | Real-DOM jsdom submit-level coverage per C11 / matrix below |
| `tests/GameClub.Server.Tests/S51_07_*JsTests.cs` (new) | `NodeScriptRunner` wrappers |
| `tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs` | **No change required** — zero existing drivers for these six buttons |

### Spec dir

| Path | This stage |
| --- | --- |
| `specs/015-s51-07-member-settings-forms/**` | clarify record + plan + tasks |

### Forbidden (zero edits)

- Any `src/**/*.cs` product code, `src/GameClub.Billing/**`, EF migrations, Kiosk, Guard, Shell, installer, CI/workflows
- `package.json` / `package-lock.json` (root or Scripts)
- F16 / `pcInternetConfirmToggle` / SHF-11 close-preview logic
- Invented Persian; new ERROR_MAP; new Playwright invented beyond C11

---

## Architecture — `cp-layer.js` extensions

### Gap A — Money `negative: true` (F11 / C4)

- Field option `negative: true`: render fixed `−` (`U+2212`) prefix (`.cp-neg-prefix`), `dir="ltr"` input for positive digits only.
- Parse via `cpParseMoney` on the digit string (no typed minus). Empty optional → `null`. `"0"` → `0`. `n > 0` → value `-n`.
- Typing `-` / invalid → format error (`مبلغ درست نیست؛ فقط رقم بنویسید.`).
- `cpPrompt({ kind: "money", negative: true, required: false, … })` wires through.

### Gap B — Radios enhancements without F4 regression (F12 / C5 / C9)

- Extend `kind: "radios"` FieldSpec:
  - Optional group `label` + `helper`
  - Optional `value` preselect (enables primary when preselected; F4 continues to omit `value` → primary disabled until click)
  - Optional `hideId: true` (or omit subtitle) so F12 Persian options do not show LTR id spans; F4 keeps subtitle/id
  - Optional `onChange(values)` and/or `visibleWhen` on sibling fields to show/hide `windowDays` / `anchor`
- `rebuildRadios` / F4 path must keep: no preselect, primary disabled until click, subtitle/id span, empty → cancel-only.

### Gap C — Per-field `options.validate` (F10 / F13)

- When `options.validate(values)` returns an object:
  - `verr._form` → `setServerError`
  - other keys matching control `name` → `ctl.showError(msg)` and focus first such field
- Still block `onSubmit` when any error present.

### Gap D — Jalali date row (F13 / C6 / Q2 A)

- New field kind or composite (e.g. `kind: "jalaliDate"` / three linked number inputs in `.cp-date-row` RTL: year | month | day).
- Shared helper `تاریخ شمسی`; shared error `تاریخ درست نیست.`
- Month/day: 1–2 digits, leading zero OK (`۰۵`→5); >2 digits reject.
- Leap: reuse `cpJalaliIsLeapYear` / `cpJalaliDaysInMonth` / `cpJalaliIsValidDate`, **plus** year `1300..currentJalaliYear` (Asia/Tehran) per Q2 A.
- Submit values: strict ints `{ year, month, day }`.

### Gap E — `cpCustom` / `cpDialog` host (F14 / Q7 A / Q10 A)

- Reusable host that reuses panel/scrim/focus-trap/history/busy/scroll-lock/footer primary+cancel.
- Caller mounts body content; primary runs async with busy; cancel/×/Esc/scrim/Back → resolve null / cancel, 0 HTTP.
- F14-only wide class: `@media (min-width: 768px)` width **560px**; below 768 → bottom sheet + cards (global 600/440 unchanged for other forms).

### Non-regression

- S51-04 confirm/alert/toast/history/busy; S51-05 F2/F3/F9/F15; S51-06 optional select / danger focus / `selectOnFocus`; F4 radios.
- Existing `Scripts/s51-02-*`, `s51-04-*`, `s51-05-*`, `s51-06-*`, `s51-show-error-code-*` stay green.

---

## Exact `app.js` flow plans

### F10 — `#mgrOpeningBtn` (`app.js:1968–1985`)

1. `linked = await resolveLinkedCustomerForWallet()`; if falsy → `showError("عضو پیوسته نیست.")`; return.
2. `cpForm` title `مانده افتتاحیه`; body `{name}. فقط خانه‌هایی را پر کنید که لازم است.`; primary `ثبت مانده`; four optional fields per C3.
3. `validate`: all empty → `_form: دست‌کم یک خانه را پر کنید.`; `realToman > 0 && debtToman > 0` → `debtToman` field error `مانده واقعی و بدهی را با هم وارد نکنید.`; gift+debt OK (Q14 A).
4. Body: omit blanks; **Q3 A** omit `debtToman` when `0`; send positive debt as positive int.
5. `onSubmit` → `POST …/opening-balance` → `await refreshWalletBalance()` (**no toast**, Q6 A). Busy + in-layer error; cancel = 0 POST.

### F11 — `#mgrFloorBtn` (`app.js:1987–1993`)

1. `cpPrompt` money `negative: true`, optional, empty start (Q5 A); title/label/helper/primary per locked table.
2. Map: `null` → `{ floorToman: null }`; `0` → `{ floorToman: 0 }`; `-n` already from control → `{ floorToman: -n }`.
3. Success → toast `سقف نسیه ذخیره شد.`; cancel = 0 PUT.

### F12 — `#mgrBirthdayBtn` (`app.js:1995–2005`)

1. `GET …/settings/birthday`. On fail → page `showError` (Q12 A); **no sheet**.
2. `cpForm` prefilled: percent 0..100 (Q4 A); radios kind; conditional days/anchor with helper (Q8 A visibility + restore).
3. PUT all four fields; when not `day_window`, send `cur.windowDays ?? 1` and `cur.anchor || "on_and_after"`.
4. Success → toast `تنظیم تولد ذخیره شد.`; cancel = 0 PUT.

### F13 — `#mgrCustBirthdayBtn` (`app.js:2007–2017`)

1. If `!linked` → **silent return** (Q6 A); 0 HTTP.
2. `cpForm` title `تاریخ تولد عضو`; body name; jalali date row empty (Q5 A); validate per C6 + Q2 A.
3. PUT `{ year, month, day }` ints → toast `تاریخ تولد ذخیره شد.`; cancel = 0 PUT.

### F14 — `#mgrLadderBtn` (`app.js:2019–2025`)

1. Open `cpCustom`/`cpDialog` immediately (loading state); GET ladder.
2. Load fail → inline `جدول سطح‌ها بارگذاری نشد.` + `تلاش دوباره`; primary disabled.
3. Table (≥768) / cards (<768); empty state; add-row Q9 B; delete no confirm; Enter→next; Ctrl/Cmd+Enter save; Esc cancel.
4. Validate all-at-once per C7; PUT trimmed array of ints; toast `جدول سطح‌ها ذخیره شد.`.
5. Cancel / close / Back = 0 PUT (discard edits).

### F17 — `#openShiftBtn` (`app.js:2079–2084`)

1. `cpPrompt` money required; value `0`; `selectOnFocus: true` (Q1 B); label `تنخواه (تومان)`; primary `باز کردن شیفت`.
2. Empty → `مبلغ را وارد کنید.`; accept `0` and positives; reject minus/format.
3. `onSubmit` → `POST …/shift/open` `{ openingFloatToman }` int → `await refreshShiftState()` (**no toast**).
4. Cancel = 0 POST (never open shift). Do not alter `:2086+` SHF-11.

### Native dialog proof (C1)

After migration, the six handlers never call `window.prompt` / `alert` / `confirm` (spy in selftests). F16 / internet confirm remain native (out of scope).

---

## Test matrix (C11)

Regex / source-text greps **never** count as proof. Zero `Skip =`. Post-close async asserts use `await until(...)`. S51-02/04/05/06/show-error-code stay green.

### jsdom selftests (`Scripts/s51-07-*.mjs`)

| ID | Asserts | Maps |
| --- | --- | --- |
| Money `negative: true` | Sign UI; empty→null; 0→0; n→-n; typed `-` format fail | C4, Gap A |
| Radios F4 non-regression | No preselect → primary disabled until click; subtitle present | C9, Gap B |
| Radios F12 | Preselect enables primary; label/helper; visibleWhen toggles days/anchor; restore (Q8 A) | C5, Q8 A |
| `validate` per-field | Named keys → field errors; `_form` → server-error box | C3, Gap C |
| Jalali row | Leading-zero m/d; leap Esfand; Q2 A year bounds; shared error | C6, Q2 A |
| `cpCustom` host | Busy lock; cancel 0; Esc/scrim/Back; F14-only 560@768 | C7, Q7 A, Q10 A |
| F10 | Unlinked showError; omit blanks; Q3 A omit debt 0; real+debt block; gift+debt allow; POST ints; no toast; cancel 0 | C3, Q3 A, Q6 A, Q14 A |
| F11 | Empty→null; 0→0; 50000→-50000; toast; cancel 0 | C4, Q5 A |
| F12 | GET fail no sheet; percent range; PUT fallbacks; toast; cancel 0 | C5, Q4 A, Q8 A, Q12 A |
| F13 | Silent !linked; invalid date 0 PUT; valid PUT ints; toast; cancel 0 | C6, Q2 A, Q5 A, Q6 A |
| F14 | Load error+retry; empty state; add-row defaults Q9 B; all-errors-at-once; PUT array; toast; cancel 0 | C7, Q9 B |
| F17 | Prefill 0 + selectOnFocus; empty rejected; cancel 0 POST; POST int; refreshShiftState; no toast | C8, Q1 B |
| Busy + XSS | Double primary → 1 req; hostile error → textNode only | C2 |
| No native dialogs | Spy prompt/alert/confirm never from F10–F14/F17 | C1 |
| typeof number | All posted money/ints | C2 / U1 |

### Playwright

| ID | Asserts | Maps |
| --- | --- | --- |
| Existing E2Es | **Unchanged** — none drive these six buttons; leave `#confirmBtn` Dialog alone | C11 |

---

## Candidate app-code mutants (for **review** to lock before implement)

Mutants target **wwwroot** app code only (not tests). **Review** selects/locks the concrete set after this plan; Stage 3 kills the locked set. This list is not yet authoritative.

| ID | Intent | Suggested kill |
| --- | --- | --- |
| M-PROMPT-LEFT | Leave `window.prompt` in F10–F14/F17 | C1 dialog spy |
| M-CANCEL-HTTP | Cancel still POSTs/PUTs (F11 0 / F13 NaN / F17 0) | C1 cancel=0 |
| M-F17-OPTIONAL | Empty allowed / no prefill / toast added | Q1 B / C8 |
| M-F13-YEAR-LOOSE | Accept year outside 1300..now | Q2 A |
| M-F10-DEBT-ZERO | Send `debtToman: 0` | Q3 A |
| M-F12-UNBOUNDED | Percent without max 100 | Q4 A |
| M-F11-PREFILL / M-F13-PREFILL | Invent GET or fake prefill | Q5 A |
| M-F10-TOAST / M-F13-SHOWERROR | Toast on F10 or showError on F13 !linked | Q6 A |
| M-NO-CPCUSTOM | Hack F14 into flat cpForm only / wrong host | Q7 A |
| M-F12-NO-RESTORE | Hidden fields not restored on day_window | Q8 A |
| M-F14-BLANK-ADD | Add-row leaves hours/percent blank | Q9 B |
| M-F14-GLOBAL-WIDTH | Change global 600/440 chrome | Q10 A / C9 |
| M-ERROR-MAP | Add ERROR_MAP contrary to Q11 A | Q11 A / C10 |
| M-F12-OPEN-ON-GET-FAIL | Open sheet after failed GET | Q12 A |
| M-LADDER-JSON-LABEL | Leave `(JSON)` on button | Q13 A |
| M-F10-BLOCK-GIFT-DEBT | Block gift+debt in UI | Q14 A |
| M-MONEY-STRING | Serialize money/ints as string | C2 / U1 |
| M-NEG-MONEY-MISSING | No `negative: true` / wrong sign | C4 |
| M-RADIOS-F4-REGRESS | Break F4 primary-disabled / subtitle | C9 |
| M-VALIDATE-FORM-ONLY | Cross-field errors only in server-error box | Gap C / C3 |
| M-INNERHTML | Interpolate dynamic via `innerHTML` | SEC-U1 / C2 |
| M-TOUCH-F16 | Edit corrections / internet confirm / SHF-11 | C10 |
| M-CS-TOUCH | Edit any `src/**/*.cs` / Billing | C10 |

**Explicit note:** Stage 3 does not start until (1) review locks mutants, (2) develop writes `APPROVED: implement specs/015-s51-07-member-settings-forms`.

---

## Project structure (this feature)

```text
specs/015-s51-07-member-settings-forms/
├── spec.md
├── clarify-questions.md
├── plan.md                 # this file
└── tasks.md                # /speckit.tasks

# Later implement (not this commit):
src/GameClub.Server/wwwroot/operator/{cp-layer.js,app.js,index.html}
tests/GameClub.Server.Tests/Scripts/s51-07-*.mjs
tests/GameClub.Server.Tests/S51_07_*JsTests.cs
```

**Structure decision**: extend operator static JS + existing Server.Tests harness; no new projects; no Playwright churn.

## Complexity tracking

None — no constitution violations. F14 editor is the largest surface; isolated behind `cpCustom` (Q7 A).

## Stop

**HARD STOP.** Do not implement. Do not push. Do not open a PR. Await review mutant lock + `APPROVED: implement specs/015-s51-07-member-settings-forms`.
