# Implementation Plan: S51-05 Panel wallet forms (F2, F3, F9, F15)

**Branch**: `cursor/s51-05-wallet-forms` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/012-s51-05-wallet-forms/spec.md` (LOCK-1 C1–C13 + clarify Q1–Q10 locked).

**Plan stage only.** Do not tasks/implement until `APPROVED: implement specs/012-s51-05-wallet-forms`.

**Base**: git tip after clarify-record + this plan commit on `cursor/s51-05-wallet-forms` (ancestor `main` `4a944dfc1d137bb1a3319fce2b21f2e35bf42aa9`). File:line citations are for that main tree unless noted.

**Clarify answers source**: `/workspace/briefs/s51-05/clarify-answers.md` sha256 `d9b1dc9baf04807cd0ca753d7063dc1f540c4863ad7e1a4e860d86038670974d` (LOCKED 2026-12-19 06:27 Tehran, `ask-sdtee6`).

## Summary

Extend shipped S51-04 `cp-layer.js` with the **minimal** field primitives F2/F3/F9/F15 need (`money` / `number` / `text` / `textarea` / `select`, inline errors, real `cpPrompt` / `cpPick`, U5 pick→form step/Back inside one active layer) plus matching `.cp-*` CSS; migrate only those four wallet flows in `app.js` off `window.prompt`/`alert`; prove with jsdom submit-level selftests + Playwright C9 (U5/U6) history; update the two wallet idempotency E2Es to drive `cp-layer` with zero `page.Dialog`. Zero C# server product / Billing / migrations / kiosk / Shell / CI / `package*.json` edits; no pending top-up UI; zero invented Persian; zero S51-04 regression.

## Technical context

| Item | Value |
| --- | --- |
| Language | Browser JS (operator `wwwroot`) + C# **tests only** |
| Runtime | Served static files from ASP.NET; jsdom ^24 (existing) for selftests; Playwright 1.49.0 for Chromium |
| Breakpoint | **600 px** (S51-04 Q1 A — unchanged) |
| Storage | N/A (no DB / no EF) |
| Testing | `Scripts/s51-05-*.mjs` via `NodeScriptRunner`; Playwright under `tests/GameClub.Server.Tests/` |
| Dependencies | No new npm/NuGet; no `package*.json` edits (C12) |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A | F9 `> 0`; zero → «مبلغ باید عدد صحیح مثبت باشد.» | `positive: true` on F9 money; no HTTP on `0` |
| Q2 B | Empty cards: «کارت مقصدی تعریف نشده است.»; primary visible **disabled** | C2C empty-state footer keeps disabled «ثبت شارژ» + «انصراف» |
| Q3 A | Minimal primitives only | Field kinds + `cpPrompt`/`cpPick`/U5 step; no unused FieldSpec |
| Q4 A | Single-entry content swap | One `historyId` for whole F3; Step 2 Back/`popstate` → Step 1 content |
| Q5 A | §4.2 money errors everywhere | Map `cpParseMoney` reasons → §4.2 strings; empty F2 gift silent → `0` |
| Q6 B | «درصد باید بین ۰ و ۱۰۰ باشد.» | F15 range inline |
| Q7 A | Init-loaded cards only | No GET inside F2 open |
| Q8 A | Select option text = `id` LTR | Value and label both `id` |
| Q9 A | Pre-open GET fail → `#error`, no layer | F3/F15 catch/`api()` path unchanged for GET failures |
| Q10 A | F15 percent empty/format/tooLong strings | Exact §4.3 + F14 empties listed in § Locked copy |

## Locked Persian copy (verbatim — zero invention)

### Shared money inline (§4.2 / Q5 A)

| `cpParseMoney` reason | Exact string |
| --- | --- |
| `empty` (required) | `مبلغ را وارد کنید.` |
| `format` | `مبلغ درست نیست؛ فقط رقم بنویسید.` |
| `leadingZero` | `مبلغ نباید با صفر شروع شود.` |
| `tooLong` | `مبلغ نباید بیشتر از ۱۵ رقم باشد.` |
| `zero` (when `positive: true`) | `مبلغ باید عدد صحیح مثبت باشد.` |

Optional F2 gift empty: **no** inline error (Q5 A / O1 → `giftToman: 0`).

### Shared number inline (F15 `maxPercent` — Q10 A / Q6 B)

| Case | Exact string |
| --- | --- |
| Empty | `درصد را وارد کنید.` |
| Format | `عدد درست نیست؛ فقط رقم بنویسید.` |
| Too long (>15 digits) | `عدد نباید بیشتر از ۱۵ رقم باشد.` |
| Range `< 0` / `> 100` | `درصد باید بین ۰ و ۱۰۰ باشد.` |

### F2 (C6 / Q2 B)

| Key | Exact string |
| --- | --- |
| No linked | `عضوی پیوسته نیست.` (`showError`) |
| Titles | Button labels: `شارژ نقدی کیف پول` / `شارژ کارتخوان` / `شارژ کارت‌به‌کارت` |
| Amount label | `مبلغ شارژ (تومان)` |
| Gift label | `اعتبار هدیه (تومان)` |
| Gift helper | `خالی = ۰` |
| Destination label | `کارت مقصد` |
| Empty cards | `کارت مقصدی تعریف نشده است.` |
| Reference label | `ارجاع` |
| Primary | `ثبت شارژ` |
| Cancel | `انصراف` |

### F3 (C7–C8)

| Key | Exact string |
| --- | --- |
| No linked | `عضوی پیوسته نیست.` (`showError`) |
| Empty list toast | `شارژ قابل اصلاحی نیست.` (Info) |
| Pick/form title | `اصلاح شارژ (موقت)` |
| Pick prompt | `شارژی را که می‌خواهید اصلاح کنید انتخاب کنید.` |
| Method map | `Cash`→`نقد`, `CardReader`→`کارتخوان`, `CardToCard`→`کارت‌به‌کارت` |
| Row subtitle | `{تاریخ و ساعت تهران} · هدیه {gift} تومان` |
| Row trailing | `{amount} تومان` |
| Form subtitle | `{روش} · {مبلغ فعلی} تومان + هدیه {هدیهٔ فعلی} تومان` |
| Amount label | `مبلغ پرداختی درست (تومان)` |
| Gift label | `هدیه درست (تومان)` |
| Description label | `توضیح` |
| Description empty | `توضیح الزامی است.` |
| Primary | `ثبت اصلاح` |
| Success toast | `اصلاح ثبت شد.` (Success) |
| Back `aria-label` | `برگشت` (Ui/Ux §0.6) |

### F9 (C10 / Q1 A)

| Key | Exact string |
| --- | --- |
| No linked | `عضو پیوسته نیست.` (`showError`) |
| Title | `اعتبار هدیه` |
| Field | `هدیه (تومان)` |
| Primary | `ثبت هدیه` |
| Zero / positive reject | `مبلغ باید عدد صحیح مثبت باشد.` |

### F15 (C11 / Q6 / Q10)

| Key | Exact string |
| --- | --- |
| Title | `سقف هدیه اپراتور (موقت)` |
| Money label | `سقف مبلغ هدیه (تومان)` |
| Percent label | `سقف درصد هدیه` |
| Percent suffix | `٪` |
| Primary | `ذخیره` |
| Success toast | `سقف هدیه ذخیره شد.` |

### Chrome (reuse S51-04)

| Key | Exact string |
| --- | --- |
| Cancel | `انصراف` |
| Busy timeout | `زمان درخواست تمام شد؛ دوباره تلاش کنید.` |
| Layer English fallback | `کار انجام نشد. دوباره تلاش کنید.` |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec LOCK-1 C1–C13 unchanged | PASS — plan does not rewrite criteria |
| No invented Persian | PASS — only locked strings above / in C6–C11 |
| C12 scope | PASS — allow-list below; no server product C# |
| Safe text C4 | PASS — textContent / createTextNode only |
| TDD C13 | PASS — jsdom + Playwright matrix; no regex proof |
| S51-04 non-regression | PASS — extend primitives; keep confirm/alert/toast/radios/checkbox/history |
| Complexity | Extend one JS file + CSS hooks + targeted `app.js` + tests |

---

## Exact file allow-list (later implement)

### Product (only these)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | Add field kinds + inline errors; implement `cpPrompt` / `cpPick`; U5 step/Back API inside one active layer; **do not** regress S51-04 APIs |
| `src/GameClub.Server/wwwroot/operator/index.html` | Minimal `.cp-*` CSS for fields, suffixes, inline errors, pick list rows, step Back control |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only** migrate `walletTopUp` (F2), `walletCorrectTopUp` (F3), `#mgrGiftBtn` (F9), `#mgrGiftCapBtn` (F15) |

### Tests

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/Scripts/s51-05-fields-selftest.mjs` | Field render + validate + aria + XSS + busy/error (cp-layer primitives) |
| `tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs` | Submit-level F2/F3/F9/F15 (load shipped `app.js` patterns or harness equivalent) |
| `tests/GameClub.Server.Tests/S51_05_*JsTests.cs` | `NodeScriptRunner` wrappers |
| `tests/GameClub.Server.Tests/S51_05_WalletFormsHistoryE2eTests.cs` (new Playwright) | C9 U5/U6 pick→form Back/history + busy+Back |
| `tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs` | Update `pr37_fix_r4_wallet_top_up_uses_fallback_command_id_and_retries_same_id` (~961–1050) and `pr37_fix_r4_wallet_correction_uses_fallback_command_id_and_retries_same_id` (~1053–1177): drive `cp-layer`, **zero** `page.Dialog`; keep `commandId` idempotency asserts |

### Spec dir

| Path | This stage |
| --- | --- |
| `specs/012-s51-05-wallet-forms/**` | clarify record + plan |

### Forbidden (zero edits)

- Any `src/GameClub.Server/**/*.cs` product code, `GameClub.Billing/**`, EF migrations, kiosk, Shell, installer, CI/workflows
- `package.json` / `package-lock.json` (root or Scripts)
- Other `window.prompt`/`alert`/`confirm` flows (F1, F5–F8, F10–F14, F16, F17, `pcInternetConfirmToggle`)
- Pending top-up UI / «در انتظار تأیید» wording
- `PackageRemoval*`
- Unused FieldSpec kinds (password, Jalali triple, nested host sheets) — Q3 A

---

## Architecture — `cp-layer.js` primitives (Q3 A)

### Review / plan-fix deltas (Stage 3)

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **B1** (M-11) | `Enter` on `[data-cp="back"]` → Back; `Enter` on `.cp-pick-row` → activate that row; never `activatePrimary()` | Patch `onDocKeyDown` before the generic INPUT/BUTTON primary path; keep S51-04 cancel/close Enter → cancel |
| Review #1 | Multi-field submit validates **all** fields | Every invalid field gets its own inline error (`aria-invalid` + `aria-describedby`); focus **first** invalid only |
| Review #2 | Wallet idempotency E2E retry | After 503 leaves layer open with values, retry by clicking `[data-cp="primary"]` inside the open layer (not re-opening via page button alone) |

### Field rendering inside `cpForm` (extend existing `fields` loop at `:782+`)

Keep existing `radios` / `checkbox` paths byte-behavioural. Add:

| `kind` | DOM | Validation |
| --- | --- | --- |
| `money` | `<input type="text" inputmode="numeric" dir="ltr" autocomplete="off">` + suffix `تومان` (muted) | `cpParseMoney(raw, { positive })`; reject-only; no live rewrite |
| `number` | same input shape; optional suffix (e.g. `٪`) | `cpParseInt` then flow bounds |
| `text` | `<input type="text" dir="auto">` (or `ltr` when caller sets) | trim on submit; required → non-empty after trim |
| `textarea` | `<textarea>` min ~3 rows; Enter = newline | trim; required → non-empty |
| `select` | `<select>` options from `items[{id,title}]`; first selected when provided | required → non-empty value |

**Inline errors (C2):** on primary submit, first failing field gets message node below it, `aria-invalid="true"`, `aria-describedby` pointing at the error id; focus first invalid; **zero** HTTP. Clear field error on subsequent input/change.

**Helpers already shipped:** reuse `cpParseMoney` / `cpParseInt` (do not fork). Map money reasons → Q5 strings; number empty/format/tooLong/range → Q10/Q6 for F15 (callers may pass `errorMessages` or a small mapper used by F15).

### `cpPrompt(options)` (replace stub `:940–942`)

Thin wrapper over single-field `cpForm` (or shared renderer): `{ title, field, confirmLabel, onSubmit, … }`. Resolves `null` on cancel; on success resolves parsed value(s). Busy + in-layer error via existing `onSubmit` path (S51-04).

### `cpPick(options)` (replace stub `:940–945`)

List UI: title, prompt body, rows `{ id, title, subtitle, trailing }`, cancel only in footer; row activate = resolve chosen row (or invoke `onPick`). Safe text only. Opening pushes **one** history entry (same chrome as other layers).

### U5 step API (single active layer)

- `setBusy` disables primary, cancel, close, **and** `[data-cp="back"]` (M-12 / C4 / C9).

Expose a step controller used by F3 (and only as needed elsewhere):

- `active.setStep({ kind: "pick"|"form", … })` **or** `cpPick` + in-layer transition API that **re-renders panel content** without `closeActive` / without a second `pushState`.
- Step 2 header includes Back control (`aria-label` «برگشت») that returns to Step 1 content.
- Busy disables primary, cancel, close, **and Back** (C4 / C9).

### Matching `.cp-*` CSS (`index.html`)

Add only: `.cp-field`, label, control row, suffix, `.cp-field-error`, `.cp-select`, `.cp-pick-list` / `.cp-pick-row` (title/subtitle/trailing), `.cp-back` (header Back). Preserve existing scrim/panel/footer/radio/toast rules. 390 px: no horizontal overflow.

### Non-regression (S51-04)

- `cpConfirm` / `cpAlert` / `cpToast` / radios / checkbox / queue / one keydown / busy re-push / `normalizeLayerError` unchanged in behaviour.
- Existing `Scripts/s51-04-*.mjs` + `S51_04_*` Playwright stay green.

---

## F3 single-entry history state machine (C9 / Q4 A)

Extends S51-04 history (one `historyId` per open layer; busy re-push; programmatic drop). **Do not** push a second entry when entering Step 2.

| Event | Behaviour |
| --- | --- |
| Open Step 1 (`cpPick`) | One `pushState({ cpLayer: historyId })` (≤1 entry for F3). |
| Pick row → Step 2 | Swap panel content to correction `cpForm` **in place**; **no** new `pushState`; keep same `historyId` / `active`. |
| In-layer Back (Step 2 → 1) | Restore Step 1 pick content; keep/re-assert the same history entry (no `history.back()`). |
| Browser/phone Back on Step 2 (not busy) | `popstate` with token ≠ leaving permanently: restore Step 1 content and **re-push** the same `{ cpLayer: historyId }` so one entry remains and path stays `/operator/` (anti-U5). |
| Browser Back on Step 1 (not busy) | Close layer as cancel (S51-04 C9b); stay `/operator/`. |
| Cancel / `×` / scrim / Esc / success from Step 1 or 2 | Close + drop history entry (existing `closeActive` drop); **zero dead entries** (anti-U6). |
| Back while Step 2 **busy** | Do not close; do not leave `/operator/`; re-push same entry (S51-04 busy rule); after busy ends, history clean. |
| GET empty list | No layer open → toast Info only (no history). |
| Pre-open GET failure (Q9 A) | No layer; `#error`; no history. |

Prove every exit path in real Chromium (see test matrix).

---

## Exact `app.js` function plan

### Shared

- Keep `buildWalletTopUpDraftKey`, `ensureWalletTopUpCommandIdForDraft`, `ensureWalletCorrectCommandIdForDraft`, `resetWalletTopUpForm`, `resetWalletCorrectForm`, `walletTopUpInFlight`, `setWalletTopUpButtonsDisabled`, `newCommandId`.
- All money/int JSON fields: `typeof v === "number" && Number.isInteger(v)` (C3).
- Dynamic customer name / card ids / errors / pick rows: `textContent` only (C4).

### F2 — `walletTopUp(method)` (`app.js:427–490`)

1. `resolveLinkedCustomerForWallet`; if missing → `showError("عضوی پیوسته نیست.")`; return (no layer).
2. Open `cpForm`: title = clicked button label; body = linked name (safe).
3. Fields: amount money required `positive`; gift money optional helper `خالی = ۰`; if `CardToCard`: select from **init** `destinationCards` (Q7 A) with options `id`/`id` LTR (Q8 A), first preselected when non-empty; reference text optional.
4. Empty cards (Q2 B): show empty-state «کارت مقصدی تعریف نشده است.»; primary «ثبت شارژ» visible **disabled**; cancel enabled; never POST.
5. `onSubmit`: parse → draft key → `ensureWalletTopUpCommandIdForDraft` → body `{ method, amountToman, giftToman: gift||0, commandId }` (+ `destinationCardId`, `reference` only if non-blank) → POST; preserve in-flight button disable; success → `renderCustomerChip` + `resetWalletTopUpForm` (no toast).
6. Cancel/close/Back → `resetWalletTopUpForm`; zero POST.
7. No pending-top-up UI wording.

### F3 — `walletCorrectTopUp()` (`app.js:520–601`)

1. No linked → `showError("عضوی پیوسته نیست.")`; return.
2. `GET …/wallet/top-ups`. On failure (Q9 A): no layer; `#error`; return. On empty: `cpToast` Info «شارژ قابل اصلاحی نیست.»; return.
3. Open `cpPick` (Step 1) with C7 row formatting (`fa-IR` / `Asia/Tehran`); never show GUID.
4. On pick → Step 2 `cpForm` (same layer): prefill amounts; description required «توضیح الزامی است.»; primary «ثبت اصلاح».
5. `onSubmit`: draft key + `ensureWalletCorrectCommandIdForDraft`; disable `#walletCorrectBtn`; POST correct body with integer amounts + trimmed description + `commandId`; success → chip + Success toast «اصلاح ثبت شد.» + `resetWalletCorrectForm`.
6. History per Q4 A table above.

### F9 — `#mgrGiftBtn` (`app.js:1635–1642`)

1. No linked → `showError("عضو پیوسته نیست.")`.
2. `cpPrompt`/`cpForm` title «اعتبار هدیه»; field «هدیه (تومان)» money required `positive: true` (Q1 A); empty start; primary «ثبت هدیه».
3. Cancel → zero POST (fixes `Number(null)===0` bug).
4. Submit → POST `{ giftToman }` integer > 0 → `refreshWalletBalance()`; no toast.

### F15 — `#mgrGiftCapBtn` (`app.js:1816–1824`)

1. GET cap. Failure (Q9 A): no layer; `#error`.
2. `cpForm` title «سقف هدیه اپراتور (موقت)»; prefill `maxToman`/`maxPercent`; money `>=0`; number `٪` with Q10/Q6 messages; primary «ذخیره».
3. Cancel → zero PUT (fixes cancel→`{0,0}` bug).
4. Submit → PUT integers → Success toast «سقف هدیه ذخیره شد.».

---

## Test matrix (C13) — maps C1–C13 + Q1–Q10

Regex / source-text greps **never** count as proof. Zero `Skip =`. Existing S51-04 tests must stay green.

### jsdom selftests

| ID | Asserts | Maps |
| --- | --- | --- |
| Fields money/number/text/textarea/select render | Correct input attrs, suffix, select options | C2, Q3 A, Q8 A |
| Money validate table | §4.2 strings; `positive` zero; no rewrite; focus + aria | C2, Q5 A, Q1 A |
| Number validate (percent) | empty/format/tooLong/range strings | Q6 B, Q10 A, C11 |
| Inline error → 0 HTTP | Primary click with bad input never calls fetch | C2, C5 |
| Busy + in-layer error | Double submit → 1 request; 4xx keeps values + alert | C4 |
| XSS | Hostile name/id/error/row → text only | C4 |
| `cpPrompt` / `cpPick` | Real UI (not stub null); cancel → null | C1, Q3 A |
| F2 Cash/CardReader/CardToCard | Exact POST URL/body; integers `typeof number`; gift empty → `0`; reference omitted when blank | C3, C6, Q5, Q7, Q8 |
| F2 empty cards | Disabled primary; empty text; 0 POST | C6, Q2 B |
| F2 cancel | 0 POST; draft reset | C5 |
| F2 503 retry same draft | Same `commandId` | C6, C13 |
| F3 empty | Toast Info; no layer | C7 |
| F3 pick→form→submit | POST correct body integers; success toast | C7, C8, C3 |
| F3 Back Step2→1 (in-layer) | Pick restored; no second history push (mock History) | C9, Q4 A |
| F3 cancel either step | 0 POST; draft reset | C5 |
| F3 503 retry | Same `commandId` | C8, C13 |
| F9 | Rejects 0/empty; POST positive int; cancel 0 POST | C10, Q1 A |
| F15 | Prefill; PUT ints; toast; cancel 0 PUT; percent errors | C11, Q6, Q10 |
| F3/F15 GET fail harness | No layer; `#error` path / thrown api | Q9 A |
| No native dialogs | In migrated flows, `window.prompt/alert/confirm` not called (spy) | C1 |

### Playwright (real Chromium)

| ID | Viewport | Asserts | Maps |
| --- | --- | --- | --- |
| F3 open Step1 → Back | 390 | Closes; stays `/operator/`; no dead entry | C9, Q4 A |
| F3 Step2 in-layer Back | 390 | Returns to pick; stays `/operator/` | C9 U5 |
| F3 Step2 browser Back | 390 | Returns to pick (not leave); one entry | C9 U5, Q4 A |
| F3 exit paths (×, scrim, Esc, cancel, success) from Step1 and Step2 | 390 + ≥600 | Zero dead entries; next Back = pre-open | C9 U6 |
| F3 Step2 busy + Back | 390 | No close / no leave; after busy, clean | C9, Q4 A |
| Layout | 390 / ≥600 | Sheet vs dialog; no horizontal overflow | C1 |
| E2E top-up idempotency | as today | Update `pr37_fix_r4_wallet_top_up_*`: fill cp-layer fields + submit; **no** `page.Dialog`; keep same-`commandId` asserts | C6, C13 |
| E2E correction idempotency | as today | Update `pr37_fix_r4_wallet_correction_*`: pick row + form via cp-layer; **no** `page.Dialog`; keep asserts | C8, C13 |

---

## Candidate app-code mutants (for review to lock before implement)

Mutants target **wwwroot** app code only (not tests). Final lock after plan / before implement.

| ID | Intent | Suggested kill |
| --- | --- | --- |
| M-PROMPT-LEFT | Leave a `window.prompt` in F2/F3/F9/F15 | C1 / dialog spy selftest |
| M-GIFT-ZERO | F9 accepts `0` or cancel posts `0` | Q1 / F9 selftest |
| M-GIFT-CAP-CANCEL | F15 cancel still PUTs | C5 / F15 cancel |
| M-MONEY-STRING | Serialize money as string in JSON | C3 typeof assert |
| M-GIFT-OMIT-EMPTY | Omit `giftToman` instead of `0` on empty F2 gift | C3 / C6 |
| M-CMD-NEWID | New `commandId` on 503 retry same draft | idempotency E2E/selftest |
| M-HIST-SECOND-PUSH | `pushState` on F3 Step 2 | C9 / Playwright U5 |
| M-HIST-BACK-LEAVE | Step 2 browser Back leaves `/operator/` | C9 Playwright |
| M-HIST-DEAD | Close leaves dead entry | C9 U6 Playwright |
| M-BUSY-BACK-CLOSE | Busy Back closes Step 2 | C9 busy+Back |
| M-EMPTY-CARDS-POST | C2C empty cards still POSTs | Q2 / C6 |
| M-EMPTY-CARDS-HIDE-PRIMARY | Hide primary instead of disabled (Q2=B) | Q2 B assert |
| M-SELECT-LABEL | Show `label` instead of `id` | Q8 A |
| M-CARDS-REFETCH | Extra GET on F2 open | Q7 A (spy fetch) |
| M-INNERHTML | Interpolate name/error via `innerHTML` | C4 XSS |
| M-ERR-LEGACY | Use «مبلغ نامعتبر است.» instead of §4.2 | Q5 A |
| M-PCT-RANGE-COPY | Wrong percent range sentence | Q6 B |
| M-PCT-EMPTY-COPY | Wrong percent empty sentence | Q10 A |
| M-NO-ARIA | Skip `aria-invalid` / `aria-describedby` | C2 |
| M-PENDING-UI | Add «در انتظار تأیید» copy/toggle | C6 ruling |
| M-TOUCH-OTHER-FLOW | Migrate an out-of-scope prompt | C12 |
| M-STUB-PICK | Leave `cpPick` as null stub | C7 / Q3 |

---

## Project structure (this feature)

```text
specs/012-s51-05-wallet-forms/
├── spec.md
├── clarify-questions.md
├── follow-ups.md
└── plan.md                 # this file

# Later implement (not this commit):
src/GameClub.Server/wwwroot/operator/{cp-layer.js,index.html,app.js}
tests/GameClub.Server.Tests/Scripts/s51-05-*.mjs
tests/GameClub.Server.Tests/S51_05_*Tests.cs
tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs  # two wallet idempotency tests only
```

**Structure decision**: extend operator static JS + existing Server.Tests harness; no new projects.

## Complexity tracking

None — no constitution violations.

## Stop

Plan complete. **Do not** run `/speckit.tasks` or `/speckit.implement` in this stage. **Do not** push or open a PR.
