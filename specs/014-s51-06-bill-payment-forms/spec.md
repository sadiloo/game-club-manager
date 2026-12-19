# Feature Specification: S51-06 Panel bill & payment-line forms (F1, F5, F6, F7, F8)

**Feature Branch**: `cursor/s51-06-bill-payment-forms` (git); SpecKit dir `specs/014-s51-06-bill-payment-forms`

**Created**: 2026-12-19

**Status**: Clarify locked (Q1–Q13). **Plan + tasks written** — **HARD STOP** before `/speckit.implement`. Do **not** edit `src/**` or `tests/**`. Do **not** push or open a PR. Implement waits for `APPROVED: implement specs/014-s51-06-bill-payment-forms` after review locks concrete mutants.

**Input**: Lane 1 Stage 2 — S51-06 Track P bill & payment-line forms (F1, F5, F6, F7, F8): record clarify answers + `/speckit.plan` + `/speckit.tasks` ONLY

**Product / copy**: Artifacts English except operator-visible Persian locked in LOCK-1 / Ui/Ux v2.8 / existing `app.js`/`index.html` / § Clarifications (Q1–Q13). **Invented Persian = defect.**

**Base commit**: `f7cc8b7eb5287cd264bd16b40f2d3999901c924b` (`main`, after PR #96 / S51-05 merge; verified `git rev-parse HEAD`)

**Criteria source**: LOCK-1 `/workspace/briefs/s51-06/criteria.md` (sha256 `009a38c1738a2e847257f091b9032d55eabaa8adfbf703e29cb3c864f7f6b4f9`) — attached in Stage 1 brief; C1–C13 below are **verbatim**. Do not add, rewrite, or weaken. Anything new → `follow-ups.md` only (not this Stage 1 run).

**Pinned Ui/Ux**: `/workspace/uiux/spec-mvp-inpage-forms.md` v2.8 (sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`; local mirror `/cursor/stores/bot/handoff-in/panellock-r7-phaseb/spec-mvp-inpage-forms.md`) — §9 F01 / F05 / F06 / F07 / F08; §0.2 digit display; §4.2–4.3 money/number validation; §5.6الف server-error translations; §11 locked string keys.

**Scope source**: `/workspace/specs/pr51-restart/SPLIT-PROPOSAL.md` line 56 + bound rulings `O6`, `OQ-12`, `OQ-13`, `B2` (void reason) + historical defect pins `U1`, `U9` (preview render loop), `SEC-U1`.

**Related (read-only)**: S51-04 `cp-layer` (`specs/010-s51-04-cp-layer`); S51-05 wallet forms (`specs/012-s51-05-wallet-forms`) already shipped field/`cpPrompt`/`cpPick` primitives on this base. Lane 2 `S51-10` (`GameClub.Billing`) — **zero file overlap**. Concrete app-code mutants: locked by **review** after this plan and before Stage 3 implement (candidate list lives in `plan.md`).

---

## Goal

Replace native `window.prompt` in operator panel flows **F1** (custom service amount), **F5** (Cash / CardReader / CardToCard / Wallet payment draft lines), **F6** (manager void invoice with reason), **F7** (prepaid duration), and **F8** (prepaid amount) with `cp-layer`, closing only the three minimal `cp-layer.js` gaps listed in §1.2 that F5/F6 need — zero C# server product changes, zero Lane 2 / Billing overlap, zero S51-04/S51-05 regression — and prove behaviour with jsdom selftests + update the six existing `#addC2cLineBtn` Playwright E2Es to drive `cp-layer` with zero `page.Dialog`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `f7cc8b7eb5287cd264bd16b40f2d3999901c924b`; branch `cursor/s51-06-bill-payment-forms` created from that SHA |
| Feature dir | **PASS** — NEW `specs/014-s51-06-bill-payment-forms` (next after `013-s51-08-opening-debt` on this base; `015` unused) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| Criteria LOCK-1 hash | **PASS** — sha256 `009a38c1738a2e847257f091b9032d55eabaa8adfbf703e29cb3c864f7f6b4f9` (brief pin); C1–C13 copied verbatim |
| Ui/Ux v2.8 hash | **PASS** — sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b` (handoff mirror) |
| Remote branch empty | **PASS** — `git ls-remote --heads origin cursor/s51-06-bill-payment-forms` empty (no push this Stage 1 run) |
| Goal already met? | **NO** — F1/F5/F6/F7/F8 still use `window.prompt`; `promptAmount` still present; F6 empty invoice/reason unguarded; `del.onclick` double-preview; optional `select` empty-items disables primary; danger `cpForm` initial focus is first field not `انصراف` |

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only** F1, F5, F6, F7, F8 (+ `lastRenderedBill` / collectible tracking and `del.onclick` duplicate-preview guard) |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | **Strictly** the 3 gaps in §1.2 (optional `select` when `required: false` / empty items; danger-form initial focus + Enter; optional `selectOnFocus` / prefill text selection) — zero S51-04/S51-05 regression |
| `src/GameClub.Server/wwwroot/operator/index.html` | Minimal `.cp-*` CSS only if a gap above requires it |
| `tests/GameClub.Server.Tests/Scripts/s51-06-*.mjs` + C# `NodeScriptRunner` wrappers + Playwright | Real-DOM / Chromium proof (C13); update 6 existing `#addC2cLineBtn` E2Es |
| `specs/014-s51-06-bill-payment-forms/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- C# server product (`src/GameClub.Server/**/*.cs`), `src/GameClub.Billing/**`, EF migrations, Kiosk, Guard, Shell, CI/workflows, `package*.json`
- Lane 2 `S51-10` / any Billing overlap
- F05 short-remainder Cash/Debt radio group (Ui/Ux v2.8 §9 F05 lines 674–689) — **not** in S51-06 (C6)
- Other `window.prompt`/`alert`/`confirm` flows (F10–F14, F16, F17, `pcInternetConfirmToggle`)
- Rounding / `/bill/preview` / `/bill/confirm` server or payload logic changes
- Invented Persian copy

### Hard rules for later implement (must remain true in this spec)

- **LOCK-1 C1–C13** are the GO criteria; clarify answers fill open slots only.
- **Safe text (anti-SEC-U1)**: dynamic values via `textContent`/`createTextNode` only — zero `innerHTML`.
- **Strict primitive JSON numbers (anti-U1)**: every money/minute value is `typeof === "number" && Number.isInteger(v)`.
- **Anti-U9**: at most one `/bill/preview` POST per add or delete; `renderBill` never calls `renderPaymentLines`.
- **R2a TDD**: behaviour proven on real DOM / Chromium; regex or source-text checks never count (C13).
- **Invented Persian = defect.**

---

## GO criteria (LOCK-1 — VERBATIM, except C6/C7 money rule amended by Q1 B)

Source: `/workspace/briefs/s51-06/criteria.md` sha256 `009a38c1738a2e847257f091b9032d55eabaa8adfbf703e29cb3c864f7f6b4f9`

**Amendment**: clarify **Q1 B** (صادق `t1730s6816`) requires F5 lines `> 0` / `positive: true`. C6 and C7 money rules below supersede the pre-clarify LOCK-1 wording that allowed `0` / `allowZero`.

- **C1 (Zero native dialogs in F1/F5/F6/F7/F8; `cp-layer` chrome):**
  F1, F5 (`promptAmount` removed), F6, F7, and F8 never call `window.prompt`, `window.alert`, or `window.confirm`. All open in `cp-layer` preserving S51-04/S51-05 responsive chrome (`< 600 px` bottom sheet, `>= 600 px` dialog, `390 px`-safe with no horizontal overflow, single active layer, focus trap, Back/history).

- **C2 (Shared field validation, keyboard, XSS safety, and busy guard):**
  - Money fields use `cpParseMoney` (reject-only, Persian/Arabic-Indic/ASCII digits & valid thousands separators, `<= 15` digits, no leading zero on multi-digit) with standardized §4.2 inline errors (`aria-invalid="true"`, `aria-describedby`, first-invalid focus, zero HTTP on invalid input).
  - Number field (F7 minutes) uses `cpParseInt` (reject-only, no thousands separators, `<= 15` digits, `>= 1`).
  - All dynamic values (service name, invoice number, wallet balance, destination card IDs, Persian server errors) render via `textContent`/`createTextNode` only — zero `innerHTML` (anti-`SEC-U1`).
  - In-flight `onSubmit` (F1, F6, F7, F8) activates `busy` guard (preventing double submit); 4xx/5xx/timeout keeps layer open with Persian-safe in-layer error and intact input.

- **C3 (Strict primitive JSON numbers — anti-`U1` & S51-03):**
  Every money/minute value sent by F1 (`customAmountToman`), F5 (`amountToman` in `paymentDraft` → `/bill/preview` & `/confirm`), F7 (`minutes`), and F8 (`amountToman`) is a JS primitive integer (`typeof v === "number" && Number.isInteger(v)`), never a string, `{ value }` object, `NaN`, or `null`.

- **C4 (Cancel / close / Back sends zero mutating requests or draft pushes):**
  Cancelling F1, F5, F6, F7, or F8 via Cancel, `×`, scrim, Escape, or browser Back sends **zero** `POST` requests and (for F5) pushes **zero** lines to `paymentDraft` and triggers **zero** `/bill/preview` calls.

- **C5 (F1 — Custom service amount `addCatalogLine`):**
  - For `item.kind === "ServiceCustom"`, opens `cpPrompt` titled `{item.name}` (fallback `"خدمت دلخواه"` if missing), money field `"مبلغ (تومان)"` (`positive: true`, empty initially — no `"20000"` default), primary `"افزودن"`.
  - Rejects empty/invalid/`0` inline (`"مبلغ باید عدد صحیح مثبت باشد."` for `0`) with zero POSTs.
  - Submits `POST /api/operator/buffet-only/${buffetOpenSaleId}/lines` (buffet-only mode) or `POST /api/operator/sessions/${selectedSessionId}/sale/lines` (session mode) with `{ catalogItemId: item.id, customAmountToman: <positive int> }`.
  - Non-custom catalog items continue to POST immediately without opening a layer. Post-success refreshes `renderBuffetSale()` (and session `#bill` if visible), no toast.

- **C6 (F5 — Cash / CardReader / Wallet payment lines):**
  - Opens `cpPrompt` money with **`positive: true` / `> 0`** (clarify **Q1 B** — overrides v2.8 §9 F05 «صفر برای یک خط پذیرفته است» for this slice): empty/invalid/`0` rejected inline (`"مبلغ باید عدد صحیح مثبت باشد."` for `0` via locked §11 `cp.err.positive`); negative/`-` rejected as format error; **zero** draft pushes on invalid/`0`. Primary `"افزودن"`, **no `onSubmit`** (local `paymentDraft.push` + `renderPaymentLines()` only after a positive integer).
  - Titles & labels: `"پرداخت نقد"` / `"مبلغ نقد (تومان)"`, `"پرداخت کارتخوان"` / `"مبلغ کارتخوان (تومان)"`, `"پرداخت کیف پول"` / `"مبلغ کیف پول (تومان)"`.
  - **Prefill remaining (`OQ-12`/`t6` / Q4 B / Q8 A / Q9 A):** computes `remaining = Math.max(0, lastBillCollectibleToman - sum(paymentDraft.amountToman))` with `lastBillCollectibleToman` set on every `renderBill`; if `remaining > 0`, prefills the input with `remaining` and passes `selectOnFocus: true`; if `remaining === 0`, leaves input empty and **hides** the helper; when shown, helper is `"باقی‌مانده: {remaining} تومان"` with `{remaining}` in Persian digits + thousands separator `٬`.
  - **Wallet line (`OQ-13` / Q3 B / Q10 A):** guards `!linked` with `showError("برای پرداخت کیف پول، عضو را پیوند دهید.")` (no layer); on open, `GET /api/operator/members/customers/${linked.id}/wallet` then shows body `"موجودی کیف پول: {spendable} تومان"` (Persian digits + `٬`) under the title and above the amount field **without capping** the prefilled remaining or rejecting typed amounts greater than the balance; on GET failure keep `api()`/`showError` page-level error, do not open the sheet, push zero draft lines.
  - **Out of scope:** spec v2.8 §9 F05 lines 674–689 short-remainder Cash/Debt radio group is NOT implemented in S51-06.

- **C7 (F5 — CardToCard payment line, `O6` card optional):**
  - Opens `cpForm` titled `"پرداخت کارت‌به‌کارت"`, primary `"افزودن"`, **no `onSubmit`** (local draft push).
  - Fields: (1) money `"مبلغ کارت‌به‌کارت (تومان)"` (same remaining prefill/helper & **`> 0` / `positive: true`** rule as C6 / Q1 B), (2) optional `select` `"کارت مقصد"` (`required: false`; options `id` LTR from init-loaded `destinationCards`; **Q2 A**: always includes a blank option value `""` labelled **`بدون انتخاب`** (Q12 C), default selection = blank; **Q13 A**: when `destinationCards` is empty, no `emptyText` / empty-state sentence — primary stays enabled; omit/`undefined` `destinationCardId` when blank), (3) optional `text` `"ارجاع"` (omitted/`undefined` when blank).
  - Pushes `{ method: "CardToCard", amountToman, destinationCardId, reference }` to `paymentDraft` and calls `renderPaymentLines()`.

- **C8 (F5 — Zero render/preview network loop — anti-`U9`):**
  - Adding one payment line via F5 triggers **at most 1** `POST .../bill/preview` request; removing one payment line via `حذف` triggers **at most 1** `POST .../bill/preview` request (and `0` when `paymentDraft` becomes empty).
  - `renderBill(bill)` never calls `renderPaymentLines()`, preventing any `renderPaymentLines ↔ refreshBillPreview` request storm.
  - **No preview/confirm rounding logic changes:** `main`'s existing `/bill/preview` and `/bill/confirm` payloads and rounding display stay unchanged.

- **C9 (F6 — Manager-only void invoice with reason, `B2`):**
  - If `#invoiceNumber` is empty/whitespace, sheet does NOT open and `showError("شمارهٔ فاکتور را وارد کنید.")` runs.
  - Opens `cpForm` with `tone: "danger"` (`role="alertdialog"`), title `"باطل کردن فاکتور {n}؟"` (safe text), body `"این فاکتور باطل می‌شود."` (no extra money claims), required `textarea` `"دلیل باطل"` (inline empty error `"دلیل باطل را وارد کنید."`), primary `"باطل کن"` (danger), cancel `"انصراف"`.
  - Initial focus is on `"انصراف"`; Enter on `"انصراف"` or `×` cancels; Enter in `textarea` inserts a newline (never submits).
  - Submits `POST /api/operator/invoices/${n}/void` with `{ reason: trimmed }` (manager/owner permission enforced by server; button role gating unchanged). Post-success sets `#invoiceDetail.textContent = "باطل شد."` (no toast).

- **C10 (F7 — Prepaid duration `prepaidDurationBtn`):**
  - If `!selectedSessionId`, sheet does NOT open.
  - Opens `cpPrompt` (`kind: "number"`), title `"رزرو زمان"`, label `"دقیقه"`, suffix `"دقیقه"`, empty initially (no `"60"` default), primary `"ثبت رزرو"`.
  - Validates via `cpParseInt` + `min: 1` with exact inline errors: empty `"دقیقه را وارد کنید."`, format `"عدد درست نیست؛ فقط رقم بنویسید."`, >15 digits `"عدد نباید بیشتر از ۱۵ رقم باشد."`, `0` `"دقیقه باید بیشتر از صفر باشد."`.
  - Submits `POST /api/operator/sessions/${selectedSessionId}/prepaid/duration` with `{ minutes: <positive int> }`, then `await refreshPrepaidStatus()`.

- **C11 (F8 — Prepaid amount `prepaidAmountBtn`):**
  - If `!selectedSessionId`, sheet does NOT open.
  - Opens `cpPrompt` (`kind: "money"`), title `"رزرو مبلغ"`, label `"مبلغ (تومان)"`, `positive: true`, empty initially (no `"55000"` default), primary `"ثبت رزرو"`.
  - Rejects empty/invalid/`0` inline (`"مبلغ باید عدد صحیح مثبت باشد."` for `0`) with zero POSTs.
  - Submits `POST /api/operator/sessions/${selectedSessionId}/prepaid/amount` with `{ amountToman: <positive int> }`, then `await refreshPrepaidStatus()`.

- **C12 (Scope guard — Track P only; zero overlap with Lane 2 `S51-10`):**
  - Zero edits to C# server product code (`src/GameClub.Server/**/*.cs`), `GameClub.Billing/**`, EF migrations, Kiosk, Guard, Shell, CI/workflows, or `package*.json`.
  - In `wwwroot/operator/app.js`, ONLY F1, F5, F6, F7, F8 (plus `lastRenderedBill` tracking and `del.onclick` duplicate-preview guard) are changed; F10–F14, F16, F17, `pcInternetConfirmToggle`, and rounding/preview/confirm server logic remain untouched.
  - Minimal `cp-layer.js` (and CSS if needed in `index.html`) changes are strictly limited to the 3 gaps in §1.2 with zero regression to S51-04/S51-05.

- **C13 (Test proof):**
  - Real-DOM jsdom submit-level selftests (`tests/GameClub.Server.Tests/Scripts/s51-06-*.mjs`, wired via xUnit `NodeScriptRunner`) covering F1, F5 (Cash/Card/C2C optional card & empty cards/Wallet balance shown not capped/prefill remaining/anti-U9 request count <= 1 per add or delete), F6 (danger focus, empty invoice guard, required reason, POST body), F7 (number validation incl. `0`, POST body), F8 (positive money, POST body), cancel=0 requests, `typeof === "number"`, busy/in-layer Persian XSS error.
  - Update the 6 existing `OperatorPanelE2eTests.cs` `#addC2cLineBtn` Playwright tests to drive `cp-layer` with zero `page.Dialog` (+ real-Chromium check for F5/F6 layout/Back if added).
  - Zero regex/source-text proof tests; zero `Skip =`; all S51-04 and S51-05 selftests remain green.

Out of scope (criteria footer / hard scope): short-remainder Cash/Debt radio; other prompt flows; C# server product; Billing / Lane 2; kiosk/Guard/Shell/CI; `package*.json`; mutants locked after plan and before implement (not this run).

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
| D12 | C12 |
| D13 | C13 |

---

## Evidence from main (`f7cc8b7e`) — confirmed file:line

Inspected on this checkout (`app.js` 4248 lines; `cp-layer.js` 1367 lines; `index.html` 341 lines; `OperatorPanelE2eTests.cs` 1952 lines).

### 1.1 F1 / F5 / F6 / F7 / F8 in `app.js` & `index.html`

| Flow | Evidence |
| --- | --- |
| F1 `addCatalogLine` | `app.js:240–263` — `window.prompt("مبلغ (تومان)", "20000")` `:243` when `item.kind === "ServiceCustom"`; body `{ catalogItemId, customAmountToman }`; buffet-only `POST …/buffet-only/${buffetOpenSaleId}/lines` else `POST …/sessions/${selectedSessionId}/sale/lines`; post-success `renderBuffetSale()` (+ session bill refresh if `#bill` visible); no toast |
| F5 `promptAmount` | `app.js:1450–1454` — `window.prompt(label, "0")` |
| F5 Cash | `#addCashLineBtn` `:1456–1460` — label `"مبلغ نقد (تومان)"`; push `{ method: "Cash", amountToman }`; `index.html:262` |
| F5 CardReader | `#addCardLineBtn` `:1463–1467` — label today `"مبلغ کارتخوان"` (**no** `(تومان)`; C6/v2.8 add it); `index.html:263` |
| F5 C2C | `#addC2cLineBtn` `:1470–1477` — amount + `window.prompt("کارت مقصد", destinationCards[0]?.id \|\| "")` `:1473` + `window.prompt("ارجاع", "")` `:1474`; `index.html:264` |
| F5 Wallet | `#addWalletLineBtn` `:1479–1490` — `resolveLinkedCustomerForWallet()`; `showError("برای پرداخت کیف پول، عضو را پیوند دهید.")` if `!linked`; label today `"مبلغ کیف پول"`; `index.html:265` |
| F5 draft + preview | `paymentDraft` `:4`; `renderPaymentLines` `:1211–1232` — on add path calls `refreshBillPreview` when `paymentDraft.length > 0` `:1229–1231`; `del.onclick` `:1221–1225` calls **both** `renderPaymentLines()` **and** `refreshBillPreview()` (duplicate — anti-U9 / Q7) |
| F5 `refreshBillPreview` | `:400–425` — POST buffet-only or session `…/bill/preview` then `renderBuffetOnlyCheckoutBill` / `renderBill` |
| F5 `renderBill` | `:1171–1209` — does **not** call `renderPaymentLines` (must stay so); no `lastBillCollectibleToman` variable yet (C6 needs tracking) |
| F5 wallet balance today | `refreshWalletBalance` `:380–385` — GET `…/customers/${linked.id}/wallet`; paints `#walletBalance` as `کیف پول: واقعی … · هدیه … · کل ${w.spendableToman}` — **not** shown inside payment sheet |
| F6 void | `#voidInvoiceBtn` `:1561–1566` — `window.prompt("دلیل باطل", "")`; **bugs**: empty `#invoiceNumber` unguarded; empty/cancelled reason still POSTs `{ reason: "" }`; success `#invoiceDetail.textContent = "باطل شد."`; `index.html:331–333` |
| F7 prepaid duration | `#prepaidDurationBtn` `:1654–1663` — guard `!selectedSessionId`; `window.prompt("دقیقه", "60")`; POST `…/prepaid/duration` `{ minutes }`; `index.html:183` button label `رزرو زمان (دقیقه)` (sheet title per C10/v2.8 is `رزرو زمان` without `(دقیقه)`) |
| F8 prepaid amount | `#prepaidAmountBtn` `:1665–1674` — guard `!selectedSessionId`; `window.prompt("مبلغ", "55000")`; POST `…/prepaid/amount` `{ amountToman }`; `index.html:184` |
| Destination cards | init `GET /api/operator/destination-cards` → `destinationCards` `:814` |

### 1.2 `cp-layer.js` reuse & 3 gaps (C12)

Shipped `cp-layer.js` (1367 lines; no separate `cp-fields.js`) already provides `cpForm`, `cpPrompt`, `cpPick`, `cpParseMoney`, `cpParseInt`, `money`/`number`/`text`/`textarea`/`select` fields, inline `aria-invalid`/`aria-describedby` errors, `textNode` XSS safety, busy guard, and single-entry history (S51-04 + S51-05).

| Gap | Evidence | Needed for |
| --- | --- | --- |
| 1. Optional `select` when items empty | `kind === "select"` empty-items path `:810–824` sets `ctl.empty = true`; mount `:1011` sets `st.primaryDisabled = true` — **blocks** O6 optional C2C when `destinationCards` is empty | C7 / O6 |
| 2. Danger-form initial focus + Enter | `focusFormInitial` `:1054–1064` focuses first input/textarea, **not** `[data-cp="cancel"]`; `cpConfirm` danger already focuses cancel `:705–709`; `onDocKeyDown` danger special-case only for `active.kind === "confirm"` `:311–318` — form+danger still hits INPUT/BUTTON → `activatePrimary` `:320–322` | C9 / Q6 |
| 3. Prefill text selection | No `selectOnFocus` (or equivalent) on money/`cpPrompt` — C6/v2.8 §9 F05 line 665 requires selecting prefilled remaining on initial focus | C6 / OQ-12 |

Non-empty `select` today always selects first option (`:847`) with no blank option — conflicts with O6 “blank selection MUST NOT block” unless Q2 adds a blank option (clarify).

### 1.3 Server contracts (read-only; zero server edits this slice)

| Route | Evidence (criteria / controllers) |
| --- | --- |
| Sale line custom amount | `SaleLineRequest(string CatalogItemId, JsonElement? CustomAmountToman)` — strict positive integer `CustomAmountToman` |
| Bill confirm payments | `ConfirmRequest(IReadOnlyList<PaymentWire> Payments)` — `{ method, amountToman (integer >= 0), destinationCardId?, reference? }` |
| Void invoice | `VoidInvoice` — manager/owner only; non-whitespace `reason` required (`reason_required`) |
| Prepaid duration | `PrepaidDurationBody(int Minutes)` — positive integer `minutes` |
| Prepaid amount | `PrepaidAmountBody(JsonElement AmountToman)` — strict positive integer `amountToman` |

### 1.4 Tests interacting with F5

| Test | Evidence |
| --- | --- |
| 6× C2C bill payment E2Es | `OperatorPanelE2eTests.cs` lines ~159–170, 1272–1283, 1435–1446, 1628–1639, 1743–1754, 1869–1906 — click `#addC2cLineBtn` + `page.Dialog` accepts `["80000", "", ""]` (empty destination card + empty reference) |
| S51-04 / S51-05 must stay green | `S51_04_*`, `S51_05_*` + `Scripts/s51-04-*.mjs`, `s51-05-*.mjs` |

### 1.5 Ui/Ux v2.8 conflicts / open slots → clarify

| Topic | Pin |
| --- | --- |
| F05 single-line `0` | v2.8 §9 F05 allowed `0` («منتظر تأیید صاحب کار»); **Q1 B locked** → UI `> 0` / `cp.err.positive` |
| F05 C2C card optional vs ت‌۳ «کارت اول از پیش انتخاب» | **O6** optional on bill payment vs v2.8 ت‌۳ first-card default; E2Es pass `""` destination → **Q2** |
| F05 wallet balance source + Persian line | OQ-13 requires show-without-cap; no locked §11 key for wallet-balance-in-sheet → **Q3** (+ PERSIAN if new sentence) |
| F05 remaining helper digits / hide-at-zero | §0.2 Persian+`٬` vs ASCII; helper when `remaining === 0` → **Q4** |
| F06 invoice number shape + `{n}` digits | v2.8 empty-string guard + «n با رقم فارسی» → **Q5** |
| Danger `cpForm` focus / Enter | v2.8 §9 F06 focus on `انصراف`; gap in `focusFormInitial` / `onDocKeyDown` → **Q6** |
| `del.onclick` double preview | `app.js:1221–1225` vs C8 ≤1 preview → **Q7** |

---

## User scenarios (specify; acceptance locked by C1–C13)

### US1 — Shared chrome + cp-layer gaps (P1)

Operator opens F1/F5/F6/F7/F8 with money/number/text/textarea/select, inline errors, busy (mutating submits), cancel, safe text, optional select, danger focus, and remaining select-on-focus per C1–C4 / C12.

**Independent test**: jsdom loads shipped `cp-layer.js` + gap patches; S51-04/S51-05 selftests still green.

### US2 — F1 custom service amount (P1)

`ServiceCustom` opens `cpPrompt`; validates positive money; POSTs integer `customAmountToman`; cancel = zero POST (C5).

**Independent test**: submit-level body `typeof === "number"`; invalid/0/cancel zero requests.

### US3 — F5 payment draft lines + anti-U9 (P1)

Cash/Card/Wallet `cpPrompt` and C2C `cpForm` push local draft; remaining prefill; wallet balance shown not capped; optional card; ≤1 preview per add/delete (C6–C8).

**Independent test**: request-count asserts; updated 6 Playwright C2C E2Es without `page.Dialog`.

### US4 — F6 void danger form (P1)

Empty invoice guard; danger `cpForm`; focus `انصراف`; required reason; POST trimmed reason (C9).

**Independent test**: focus + Enter matrix; POST body; cancel zero request.

### US5 — F7 / F8 prepaid (P1)

Duration number + amount money prompts; empty defaults; exact F7 error order; POST then `refreshPrepaidStatus` (C10–C11).

**Independent test**: validation matrix incl. `0`; typeof-number bodies; cancel zero requests.

---

## Settled (do not re-ask)

- **Short-remainder Cash/Debt radio** (v2.8 F05 lines 674–689): out of S51-06 (C6).
- **F5 Card/Wallet labels** gain `(تومان)` per v2.8 §9 F05 / C6 (today's prompts omit it for Card/Wallet).
- **F7 sheet title** is `رزرو زمان` (strip `(دقیقه)` from button label) per C10 / v2.8.
- **F8 money label** is `مبلغ (تومان)` per C11 / v2.8 (today's prompt is bare `مبلغ`).
- **F1/F5/F6/F7/F8 locked Persian** already named inside C5–C11 and Ui/Ux §11 (`f01.*`, `f05.title/label/remaining`, `f06.*`, `f07.*`, `f08.*`, §4.2/§4.3 errors) — reuse verbatim; do not invent.
- **Non-custom catalog lines** still POST immediately (C5).
- **Server / Billing / Lane 2**: zero edits (C12).
- **Mutants**: review locks concrete app-code mutants after this plan and before Stage 3 implement (see `plan.md` candidates).

---

## Clarifications

**Status**: **LOCKED** 2026-12-19 (Tehran). Answers recorded **verbatim** below. Agent must not alter wording. Roster remains in `clarify-questions.md`.

### Q1 (BUSINESS, صادق `t1730s6816`, 2026-12-19 14:23 Tehran) — F5 single-line zero amount

**B)** Enforce **`> 0` (`positive: true`)** on every F5 payment line (Cash, Card, CardToCard, Wallet). Entering `0` is rejected inline in the form using the already-locked §11 `cp.err.positive` string (`مبلغ باید عدد صحیح مثبت باشد.`), pushing 0 draft lines.

*(C6 / C7 updated to match Q1 = B.)*

### Q2 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — F5 C2C optional select shape

**A)** Optional F5 C2C `کارت مقصد` `<select>` always includes a blank/unselected option (value `""`) even when `destinationCards` is non-empty; default selection = blank (`""`); empty list keeps primary enabled and omits `destinationCardId`.

### Q3 (PERSIAN UI COPY, Ui/Ux, 2026-12-19 14:20 Tehran) — F5 wallet balance display

**B)** Exact verbatim string `موجودی کیف پول: {spendable} تومان` (Persian digits + `٬`), placed in **`body`** (under «پرداخت کیف پول» title, above the amount field, so it does not collide with `helper`).

### Q4 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — F5 remaining helper format / visibility

**B)** Format `{n}` in `باقی‌مانده: {n} تومان` with Persian digits + thousands separator `٬`; **hide** the helper when `remaining === 0` (leaving input empty).

### Q5 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — F6 invoice number validation / `{n}`

**A)** Non-empty trimmed string guard on `#invoiceNumber` before opening F6 danger sheet (else `showError("شمارهٔ فاکتور را وارد کنید.")`, no layer); `{n}` in `"باطل کردن فاکتور {n}؟"` formatted with Persian digits when numeric (else safe text).

### Q6 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — Danger-form focus & Enter

**A)** Update both `focusFormInitial` (focus `[data-cp="cancel"]` first when `tone === "danger"`) and `onDocKeyDown` (for `form` + `tone === "danger"`, `Enter` activates primary only when focus is on `[data-cp="primary"]`; `Enter` on cancel/× cancels; `Enter` in `<textarea>` = newline).

### Q7 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — F5 delete duplicate preview

**A)** Remove duplicate `refreshBillPreview()` from `del.onclick` (`app.js:1224`), relying on `renderPaymentLines()`'s single call (0 POSTs when draft becomes empty).

### Q8 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — `lastBillCollectibleToman` tracking

**A)** Store `lastBillCollectibleToman = Number(bill.collectibleToman) || 0` on every `renderBill(bill)`.

### Q9 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — Prefill `selectOnFocus`

**A)** Add optional `selectOnFocus: true` flag in `cp-layer` so initial focus calls `input.select()` once when prefilled; F5 money fields pass it when `remaining > 0`.

### Q10 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — F5 wallet balance source

**A)** GET `/api/operator/members/customers/${linked.id}/wallet` on every F5 wallet open (after `!linked` guard), display `spendableToman` without capping; on GET failure keep existing `api()`/`showError` page-level error, do not open sheet, push 0 draft lines.

### Q11 (TECHNICAL, بن `ask-jielz4`, 2026-12-19 14:24 Tehran) — Server-error map scope

**A)** No new §5.6الف server-error code map in `S51-06`; rely on `api()` + `normalizeLayerError`.

### Q12 (PERSIAN UI COPY, Ui/Ux, 2026-12-19 14:20 Tehran) — Blank C2C option label

**C)** Exact verbatim blank-option label: `بدون انتخاب` (value `""`).

### Q13 (PERSIAN UI COPY, Ui/Ux, 2026-12-19 14:20 Tehran) — Empty `destinationCards` chrome

**A)** No empty-state sentence when `destinationCards` is empty (omit `emptyText` / empty string; primary stays enabled; `destinationCardId` omitted).

---

## Assumptions (non-criteria; superseded by clarify answers above)

- S51-04/S51-05 chrome contracts (600 px breakpoint, focus trap, one keydown listener, busy re-push, toast lifetimes, field primitives) remain as merged on `f7cc8b7e` and are not reopened here except the three §1.2 gaps (+ Q6/Q9 extensions).
- Server sale/bill/void/prepaid routes stay byte-compatible; this slice only changes operator wwwroot + tests (Q11 A: no new ERROR_MAP).
- Buffet-only and session bill targets both feed F5 remaining via `lastBillCollectibleToman` on every `renderBill` (Q8 A).
- All operator-visible Persian for this slice is locked inside C5–C11 / §11 / § Clarifications Q1–Q13; inventing further copy is a defect.
