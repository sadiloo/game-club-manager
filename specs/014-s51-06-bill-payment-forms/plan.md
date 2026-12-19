# Implementation Plan: S51-06 Panel bill & payment-line forms (F1, F5, F6, F7, F8)

**Branch**: `cursor/s51-06-bill-payment-forms` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/014-s51-06-bill-payment-forms/spec.md` (LOCK-1 C1–C13 + clarify Q1–Q13 locked; C6/C7 money rule amended by Q1 B).

**Plan + tasks stage only.** Do **not** `/speckit.implement` until `APPROVED: implement specs/014-s51-06-bill-payment-forms`. **Review** locks concrete app-code mutants from the candidate list below before Stage 3.

**Base**: `main` `f7cc8b7eb5287cd264bd16b40f2d3999901c924b`; Stage 1 commit `088fb196a4bafce3fbf2ffe0f1d803d87c899823`. File:line citations are for that main tree unless noted.

**Clarify answers**: recorded verbatim in `spec.md` § Clarifications (Q1 B `t1730s6816` 14:23; Q2/Q4–Q11 A `ask-jielz4` 14:24; Q3 B / Q12 C / Q13 A Ui/Ux 14:20 Tehran).

## Summary

Migrate operator panel **F1, F5, F6, F7, F8** off `window.prompt` onto shipped S51-04/S51-05 `cp-layer`, closing only three `cp-layer.js` gaps (optional empty/`required:false` select without disabling primary; danger-form focus + Enter; `selectOnFocus`). Track remaining via `lastBillCollectibleToman` on `renderBill`; F5 money is **`> 0`** (Q1 B); C2C select always has blank option labelled `بدون انتخاب`; wallet sheet GETs balance and shows locked body copy; remove duplicate delete-preview POST (anti-U9). Prove with jsdom `s51-06-*.mjs` + update six `#addC2cLineBtn` Playwright E2Es (zero `page.Dialog`). Zero C# / Billing / Lane 2 / EF / Kiosk / Guard / Shell / CI / `package*.json`; zero invented Persian; zero S51-04/S51-05 regression.

## Technical context

| Item | Value |
| --- | --- |
| Language | Browser JS (operator `wwwroot`) + C# **tests only** |
| Runtime | Served static files from ASP.NET; jsdom ^24 (existing) for selftests; Playwright 1.49.0 for Chromium |
| Breakpoint | **600 px** (S51-04 — unchanged) |
| Storage | N/A (no DB / no EF) |
| Testing | `Scripts/s51-06-*.mjs` via `NodeScriptRunner`; Playwright under `tests/GameClub.Server.Tests/` |
| Dependencies | No new npm/NuGet; no `package*.json` edits (C12) |
| CSS home | On this base, `.cp-*` rules live in `index.html` (no `cp-layer.css` file). Allow-list uses `index.html` for any CSS; do **not** create a new `cp-layer.css` unless review explicitly requires it |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 B | F5 every line `> 0` / `positive: true`; `0` → `مبلغ باید عدد صحیح مثبت باشد.`; 0 draft pushes | Cash/Card/C2C/Wallet money fields `positive: true` |
| Q2 A | Blank select option always; default `""`; empty list primary enabled | C2C select + optional-empty gap |
| Q3 B | Body `موجودی کیف پول: {spendable} تومان` (Persian+`٬`) | Wallet `cpPrompt` `body` above amount |
| Q4 B | Remaining helper Persian+`٬`; **hide** when `remaining === 0` | Helper only if `remaining > 0` |
| Q5 A | Non-empty trimmed `#invoiceNumber`; `{n}` Persian when numeric | F6 open guard + title format |
| Q6 A | Danger `focusFormInitial` → cancel; form+danger Enter matrix | Gap 2 in `cp-layer.js` |
| Q7 A | Remove duplicate `refreshBillPreview` on delete | `del.onclick` surgical |
| Q8 A | `lastBillCollectibleToman` on every `renderBill` | Module-level var + assign |
| Q9 A | `selectOnFocus: true` → `input.select()` once | Gap 3; F5 when prefilled |
| Q10 A | GET wallet on every F5 wallet open; fail → no sheet | Wallet handler |
| Q11 A | No new §5.6الف ERROR_MAP | `api()` + `normalizeLayerError` only |
| Q12 C | Blank option label `بدون انتخاب` | Exact option text |
| Q13 A | No empty-state sentence when cards empty | Omit `emptyText` |

## Locked Persian copy (verbatim — zero invention)

### Shared money inline (§4.2)

| `cpParseMoney` reason | Exact string |
| --- | --- |
| `empty` (required) | `مبلغ را وارد کنید.` |
| `format` | `مبلغ درست نیست؛ فقط رقم بنویسید.` |
| `leadingZero` | `مبلغ نباید با صفر شروع شود.` |
| `tooLong` | `مبلغ نباید بیشتر از ۱۵ رقم باشد.` |
| `zero` (when `positive: true`) | `مبلغ باید عدد صحیح مثبت باشد.` (`cp.err.positive`) |

### Shared number inline (F7)

| Case | Exact string |
| --- | --- |
| Empty | `دقیقه را وارد کنید.` |
| Format | `عدد درست نیست؛ فقط رقم بنویسید.` |
| Too long (>15) | `عدد نباید بیشتر از ۱۵ رقم باشد.` |
| Zero / `< 1` | `دقیقه باید بیشتر از صفر باشد.` |

### F1

| Key | Exact string |
| --- | --- |
| Title fallback | `خدمت دلخواه` |
| Label | `مبلغ (تومان)` |
| Primary | `افزودن` |
| Cancel | `انصراف` |

### F5

| Key | Exact string |
| --- | --- |
| Titles | `پرداخت نقد` / `پرداخت کارتخوان` / `پرداخت کیف پول` / `پرداخت کارت‌به‌کارت` |
| Labels | `مبلغ نقد (تومان)` / `مبلغ کارتخوان (تومان)` / `مبلغ کیف پول (تومان)` / `مبلغ کارت‌به‌کارت (تومان)` |
| Remaining helper | `باقی‌مانده: {n} تومان` (`{n}` Persian+`٬`; hidden when `n === 0`) |
| Wallet no-link | `برای پرداخت کیف پول، عضو را پیوند دهید.` (`showError`) |
| Wallet body | `موجودی کیف پول: {spendable} تومان` (Persian+`٬`) |
| Destination | `کارت مقصد` |
| Blank option | `بدون انتخاب` (value `""`) |
| Reference | `ارجاع` |
| Primary | `افزودن` |
| Delete line | `حذف` (existing) |

### F6

| Key | Exact string |
| --- | --- |
| Empty number | `شمارهٔ فاکتور را وارد کنید.` (`showError`) |
| Title | `باطل کردن فاکتور {n}؟` (`{n}` Persian when numeric) |
| Body | `این فاکتور باطل می‌شود.` |
| Reason label | `دلیل باطل` |
| Reason empty | `دلیل باطل را وارد کنید.` |
| Primary | `باطل کن` |
| Cancel | `انصراف` |
| Success | `باطل شد.` (`#invoiceDetail`) |

### F7 / F8

| Key | Exact string |
| --- | --- |
| F7 title / label / suffix / primary | `رزرو زمان` / `دقیقه` / `دقیقه` / `ثبت رزرو` |
| F8 title / label / primary | `رزرو مبلغ` / `مبلغ (تومان)` / `ثبت رزرو` |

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
| Spec LOCK-1 + Q1–Q13 | PASS — C6/C7 money amended only by Q1 B |
| No invented Persian | PASS — tables above + § Clarifications |
| C12 scope / Lane 2 zero overlap | PASS — allow-list below |
| Safe text anti-SEC-U1 | PASS — textContent / createTextNode only |
| TDD C13 | PASS — jsdom + Playwright; no regex proof |
| S51-04/S51-05 non-regression | PASS — only three gaps + F1/F5–F8 app.js |
| Q11 A | PASS — no ERROR_MAP port |
| Complexity | Extend shipped cp-layer gaps + targeted `app.js` + tests |

---

## Exact file allow-list (later implement)

### Product (only these)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | Gap 1: optional `select` (`required: false`) must **not** set `ctl.empty` / disable primary when `items` empty or blank; support blank option rendering when caller supplies it. Gap 2: `focusFormInitial` + `onDocKeyDown` for `form`+`danger` (Q6 A). Gap 3: optional `selectOnFocus: true` (Q9 A). Zero S51-04/S51-05 regression. **No** new §5.6الف ERROR_MAP (Q11 A). |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only** F1 (`addCatalogLine`), F5 (payment buttons + `promptAmount` removal + remaining helpers + `lastBillCollectibleToman` + `del.onclick` Q7 A), F6 (`voidInvoiceBtn`), F7 (`prepaidDurationBtn`), F8 (`prepaidAmountBtn`) |
| `src/GameClub.Server/wwwroot/operator/index.html` | Minimal `.cp-*` CSS only if a gap above needs it (CSS already largely present). **Do not** invent a new `cp-layer.css` file unless review requires |

### Tests

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/Scripts/s51-06-*.mjs` (new) | Real-DOM jsdom submit-level coverage per C13 / matrix below |
| `tests/GameClub.Server.Tests/S51_06_*JsTests.cs` (new) | `NodeScriptRunner` wrappers |
| `tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs` | Update **6** existing `#addC2cLineBtn` tests (~159–170, 1272–1283, 1435–1446, 1628–1639, 1743–1754, 1869–1906): drive `cp-layer`, **zero** `page.Dialog` |
| Optional `S51_06_*E2eTests.cs` | Real-Chromium F5/F6 layout/Back **only if** added; not required to invent beyond C13 |

### Spec dir

| Path | This stage |
| --- | --- |
| `specs/014-s51-06-bill-payment-forms/**` | clarify record + plan + tasks |

### Forbidden (zero edits)

- Any `src/GameClub.Server/**/*.cs` **product** code, `src/GameClub.Billing/**`, EF migrations, Kiosk, Guard, Shell, installer, CI/workflows
- `package.json` / `package-lock.json` (root or Scripts)
- Lane 2 `S51-10` / any Billing overlap
- F10–F14, F16, F17, `pcInternetConfirmToggle`, short-remainder Cash/Debt radio (F05 lines 674–689)
- Rounding / `/bill/preview` / `/bill/confirm` server or payload logic changes
- Invented Persian

---

## Architecture — `cp-layer.js` extensions (gaps only)

### Gap 1 — Optional select (Q2 A / Q13 A / C7)

Today empty `items` → `ctl.empty = true` → primary disabled (`:810–824`, `:1011`). Change:

- When `kind === "select"` and `required === false`: **never** set `ctl.empty` / `primaryDisabled` solely because `items` is empty or selection is blank.
- Empty items + optional: render an empty `<select>` (or select containing only the caller-supplied blank option) with **no** empty-state paragraph unless `emptyText` is non-empty (F5 passes none — Q13 A).
- Validate: blank / `""` → `{ ok: true, value: undefined }` (or `null`); required select behaviour for other flows (F2) **unchanged**.
- Callers may prepend `{ id: "", label: "بدون انتخاب" }` (or equivalent); option visible text for blank is caller-controlled. Non-blank options remain `id` LTR (ت‌۳).

### Gap 2 — Danger form focus + Enter (Q6 A / C9)

- `focusFormInitial`: if active layer `tone === "danger"`, focus `[data-cp="cancel"]` first (mirror `cpConfirm` danger).
- `onDocKeyDown`: when `active.kind === "form" && active.tone === "danger"`:
  - `Enter` on `[data-cp="primary"]` → activate primary
  - `Enter` on cancel/× → cancel (already)
  - `Enter` in `<textarea>` → newline (already)
  - `Enter` elsewhere → **do not** activate primary
- Preserve existing confirm+danger and non-danger form Enter behaviour.

### Gap 3 — `selectOnFocus` (Q9 A / C6)

- Field / `cpPrompt` option `selectOnFocus: true`: after initial focus lands on that control, call `input.select()` **once**.
- Coordinate with danger focus: F5 is not danger; F6 has no money prefill. When both cancel-focus and selectOnFocus would conflict, danger cancel wins (F6).

### `cpPrompt` / `cpForm` body

- Already supports `options.body` as safe text (`cp-body`). F5 wallet passes Q3 B string as `body`. F6 passes locked void body.

### Non-regression

- S51-04 confirm/alert/toast/history/busy; S51-05 F2/F3/F9/F15 field behaviour; F2 **required** C2C select empty → still disables primary.
- Existing `Scripts/s51-04-*.mjs`, `s51-05-*.mjs` + Playwright stay green.

---

## Exact `app.js` flow plans

### Shared helpers

- `let lastBillCollectibleToman = 0;` — set in `renderBill(bill)`: `lastBillCollectibleToman = Number(bill.collectibleToman) || 0` (Q8 A). Covers buffet-only via `renderBuffetOnlyCheckoutBill` → `renderBill`.
- `paymentDraftRemaining()` → `Math.max(0, lastBillCollectibleToman - sum(paymentDraft.amountToman))`.
- `formatFaToman(n)` — Persian digits + `٬` for helpers/body (reuse `ss14FmtToman` or equivalent; display only).
- Money/int JSON: `typeof v === "number" && Number.isInteger(v)` (C3).
- Dynamic values: `textContent` / `createTextNode` only (anti-SEC-U1).
- Remove `promptAmount` once all F5 callers migrated (C1).

### F1 — `addCatalogLine` (`app.js:240–263`)

1. Non-`ServiceCustom`: POST immediately (unchanged).
2. `ServiceCustom`: `cpPrompt` title = `item.name` or `خدمت دلخواه`; money `مبلغ (تومان)` `positive: true`, empty start; primary `افزودن`; `onSubmit` → POST buffet-only or session lines with `{ catalogItemId, customAmountToman }` integer; then `renderBuffetSale()` (+ session bill if visible); no toast.
3. Cancel/close/Back → zero POST (C4). Busy + in-layer error on 4xx/5xx/timeout (C2).

### F5 — Cash / CardReader / Wallet / CardToCard

**Remaining (all four):** compute `remaining`; if `> 0` prefill money `value` + `selectOnFocus: true` + helper `باقی‌مانده: {fa} تومان`; if `0` empty value, **no** helper (Q4 B).

**Cash / CardReader** (`#addCashLineBtn` / `#addCardLineBtn`):

1. `cpPrompt` title/label per locked table; money `positive: true`; primary `افزودن`; **no** `onSubmit`.
2. On resolve with positive int → `paymentDraft.push({ method, amountToman })` → `renderPaymentLines()` (≤1 preview).
3. Cancel → zero push / zero preview.

**Wallet** (`#addWalletLineBtn`):

1. `resolveLinkedCustomerForWallet`; if `!linked` → `showError("برای پرداخت کیف پول، عضو را پیوند دهید.")`; return.
2. `GET …/wallet` (Q10 A). On failure: page `#error`, no sheet, zero push.
3. `cpPrompt` title `پرداخت کیف پول`; `body` = `موجودی کیف پول: {fa(spendable)} تومان` (Q3 B); money label `مبلغ کیف پول (تومان)` `positive: true` + remaining prefill rules; **do not** cap or reject amount > spendable.
4. Push `{ method: "Wallet", amountToman }` → `renderPaymentLines()`.

**CardToCard** (`#addC2cLineBtn`):

1. `cpForm` title `پرداخت کارت‌به‌کارت`; fields: money (same as above); select `کارت مقصد` `required: false` with items = `[{ id: "", /* visible */ }, ...destinationCards.map(id)]` — blank label **`بدون انتخاب`**, default `""` (Q2 A / Q12 C); no `emptyText` (Q13 A); text `ارجاع` optional.
2. On primary: push `{ method: "CardToCard", amountToman, destinationCardId?: omitted if blank, reference?: omitted if blank }` → `renderPaymentLines()`.

**Delete / anti-U9 (Q7 A / C8):**

- `del.onclick`: splice + `renderPaymentLines()` only — **remove** the extra `refreshBillPreview()` call.
- `renderPaymentLines` keeps single preview when `paymentDraft.length > 0`; `refreshBillPreview` early-returns when empty.
- `renderBill` never calls `renderPaymentLines`.

### F6 — `#voidInvoiceBtn` (`app.js:1561–1566`)

1. `n = trim(#invoiceNumber.value)`; if empty → `showError("شمارهٔ فاکتور را وارد کنید.")`; return (Q5 A).
2. `cpForm` `tone: "danger"`; title `باطل کردن فاکتور {faOrSafe(n)}؟`; body `این فاکتور باطل می‌شود.`; textarea `دلیل باطل` required empty → `دلیل باطل را وارد کنید.`; primary `باطل کن`; cancel `انصراف`.
3. Initial focus cancel; Enter matrix per Q6 A.
4. `onSubmit` → POST `…/invoices/${n}/void` `{ reason: trimmed }`; success → `#invoiceDetail.textContent = "باطل شد."`; no toast.
5. Cancel → zero POST.

### F7 — `#prepaidDurationBtn`

1. If `!selectedSessionId` return (no sheet).
2. `cpPrompt` number: title `رزرو زمان`; label/suffix `دقیقه`; empty start; `min: 1` + F7 `errorMessages`; primary `ثبت رزرو`.
3. `onSubmit` → POST `{ minutes }` integer → `refreshPrepaidStatus()`.

### F8 — `#prepaidAmountBtn`

1. If `!selectedSessionId` return.
2. `cpPrompt` money: title `رزرو مبلغ`; label `مبلغ (تومان)` `positive: true`; empty start; primary `ثبت رزرو`.
3. `onSubmit` → POST `{ amountToman }` → `refreshPrepaidStatus()`.

### Native dialog proof (C1)

After migration, F1/F5/F6/F7/F8 call sites must never invoke `window.prompt` / `alert` / `confirm` (spy in selftests). `promptAmount` deleted or unused.

---

## Test matrix (C13)

Regex / source-text greps **never** count as proof. Zero `Skip =`. S51-04 + S51-05 stay green.

### jsdom selftests (`Scripts/s51-06-*.mjs`)

| ID | Asserts | Maps |
| --- | --- | --- |
| Optional select empty items | Primary enabled; blank → omit id; no emptyText | C7, Q2 A, Q13 A |
| Optional select with cards | Default blank `بدون انتخاب`; can submit without card | C7, Q12 C |
| Danger focus + Enter | Initial focus cancel; Enter textarea = newline; Enter primary submits; Enter on input does not | C9, Q6 A |
| `selectOnFocus` | Prefill selects text once on focus | C6, Q9 A |
| F1 custom amount | POST body int; cancel/0/invalid → 0 POST; title fallback | C5, C3, C4 |
| F5 Cash/Card | Push positive int; `0` → inline `cp.err.positive`, 0 push; cancel 0 push/preview | C6, Q1 B, C4 |
| F5 remaining | Prefill + helper Persian; hide helper at 0; `lastBillCollectibleToman` | C6, Q4 B, Q8 A |
| F5 Wallet | No-link showError; GET then body copy; no cap; GET fail no sheet | C6, Q3 B, Q10 A |
| F5 C2C | Optional card; blank omit; E2E-shaped empty card | C7, Q2, Q12, Q13 |
| F5 anti-U9 | Add → ≤1 preview; delete → ≤1; empty draft → 0; `renderBill` ↛ `renderPaymentLines` | C8, Q7 A |
| F6 | Empty invoice guard; danger focus; reason required; POST trimmed; cancel 0 | C9, Q5 A, Q6 A |
| F7 | Empty/format/tooLong/0 errors; POST `{ minutes }` number | C10, C3 |
| F8 | Positive money; POST `{ amountToman }` number | C11, C3 |
| Busy + in-layer error | F1/F6/F7/F8 double-submit + 4xx keeps layer | C2 |
| XSS | Hostile name/invoice/spendable/card/error → text only | C2, SEC-U1 |
| No native dialogs | Spy prompt/alert/confirm never called in these flows | C1 |
| typeof number | All posted money/minutes | C3 |

### Playwright

| ID | Asserts | Maps |
| --- | --- | --- |
| 6× existing C2C bill E2Es | Fill cp-layer amount (+ optional blank card / reference); **no** `page.Dialog`; keep prior billing asserts | C7, C13 |
| Optional F5/F6 layout/Back | 390 / ≥600 sheet vs dialog; Back cancel; no overflow — **only if** added | C1, C9 |

---

## Candidate app-code mutants (for **review** to lock before implement)

Mutants target **wwwroot** app code only (not tests). **Review** selects/locks the concrete set after this plan; Stage 3 kills the locked set. This list is not yet authoritative.

| ID | Intent | Suggested kill |
| --- | --- | --- |
| M-PROMPT-LEFT | Leave `window.prompt` in F1/F5/F6/F7/F8 | C1 dialog spy |
| M-F5-ZERO | Accept `0` on F5 line / push zero | Q1 B / C6 |
| M-F5-ALLOW-ZERO-FLAG | `positive: false` on F5 money | Q1 B |
| M-MONEY-STRING | Serialize money/minutes as string | C3 |
| M-PREFILL-NO-SELECT | Skip `selectOnFocus` / no text select | Q9 A |
| M-HELPER-ASCII | Remaining helper ASCII / show at 0 | Q4 B |
| M-NO-LAST-BILL | Forget `lastBillCollectibleToman` update | Q8 A |
| M-DEL-DOUBLE-PREVIEW | Keep duplicate `refreshBillPreview` on delete | Q7 A / C8 |
| M-RENDERBILL-LOOP | `renderBill` calls `renderPaymentLines` | C8 / U9 |
| M-C2C-FIRST-CARD | Default first card / no blank option | Q2 A |
| M-C2C-EMPTY-DISABLE | Empty cards disables primary | Q2 A / Q13 A |
| M-C2C-BLANK-COPY | Wrong blank label (not `بدون انتخاب`) | Q12 C |
| M-WALLET-NO-GET | Skip wallet GET / use stale chip only | Q10 A |
| M-WALLET-CAP | Cap amount to spendable | C6 / OQ-13 |
| M-WALLET-BODY-COPY | Wrong / invented wallet body | Q3 B |
| M-F6-NO-GUARD | Open void with empty invoice number | C9 / Q5 A |
| M-F6-FOCUS-FIELD | Danger form focuses textarea first | Q6 A |
| M-F6-ENTER-SUBMIT | Enter outside primary submits danger form | Q6 A |
| M-F6-EMPTY-REASON-POST | Empty reason still POSTs | C9 |
| M-INNERHTML | Interpolate dynamic via `innerHTML` | SEC-U1 |
| M-ERROR-MAP | Add broad ERROR_MAP contrary to Q11 A | Q11 A / C12 |
| M-TOUCH-OTHER-FLOW | Migrate F10+ / short-remainder radio | C12 |
| M-BILLING-TOUCH | Edit Billing / server `.cs` | C12 / Lane 2 |

**Explicit note:** Stage 3 does not start until (1) review locks mutants, (2) develop writes `APPROVED: implement specs/014-s51-06-bill-payment-forms`.

---

## Project structure (this feature)

```text
specs/014-s51-06-bill-payment-forms/
├── spec.md
├── clarify-questions.md
├── plan.md                 # this file
└── tasks.md                # /speckit.tasks

# Later implement (not this commit):
src/GameClub.Server/wwwroot/operator/{cp-layer.js,app.js,index.html?}
tests/GameClub.Server.Tests/Scripts/s51-06-*.mjs
tests/GameClub.Server.Tests/S51_06_*JsTests.cs
tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs  # six C2C tests only (+ optional new E2E)
```

**Structure decision**: extend operator static JS + existing Server.Tests harness; no new projects; zero Lane 2 overlap.

## Complexity tracking

None — no constitution violations.

## Stop

**HARD STOP.** Do not implement. Do not push. Do not open a PR. Await review mutant lock + `APPROVED: implement specs/014-s51-06-bill-payment-forms`.
