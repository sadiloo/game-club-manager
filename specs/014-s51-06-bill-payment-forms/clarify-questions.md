# /speckit.clarify — 014-s51-06-bill-payment-forms (unanswered)

**Feature dir**: `specs/014-s51-06-bill-payment-forms`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS**; بن answers **TECHNICAL**; صادق / Ui/Ux via بن answer **PERSIAN UI COPY**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C13 are frozen. These questions only choose details that C1–C13 leave open. Nothing here adds or weakens a criterion. Agent must not pick an option.

**Sources**: LOCK-1 clarify candidates Q1–Q7 + ambiguities found on `main` `f7cc8b7e` during Stage 1 inspection (`app.js`, `index.html`, `cp-layer.js`, `OperatorPanelE2eTests.cs`, pinned Ui/Ux v2.8).

**Settled (do not re-ask)** — see `spec.md` § Settled clarifications: short-remainder radio out of scope; F5 Card/Wallet `(تومان)` labels; F7 title without `(دقیقه)`; F8 `مبلغ (تومان)`; locked C5–C11 / §11 Persian strings; zero server/Billing edits; mutants after plan.

---

## BUSINESS (صادق via بن)

### Q1. F5 single-line zero amount (`>= 0` vs `> 0`)

**Tag**: BUSINESS (صادق)

**Context**: Spec v2.8 §9 F05 line 669 allows `0` on a **single** payment line (server validates total / non-zero lines at confirm), marked «منتظر تأیید صاحب کار». `main` today accepts `0` into `paymentDraft` via `promptAmount` (no client reject of zero). LOCK-1 **C6** already states `allowZero` / `positive: false`. This question only confirms product intent so implement does not silently enforce `> 0`.

**Options**

- **A)** **Keep `>= 0`** (allow `0` on a single F5 line): matches `main` server + v2.8 F05 + C6; zero rejected only as format if `-` / negative; `payment_invalid` stays a confirm-time concern.
- **B)** **Enforce `> 0`** on every F5 line in the UI (reject `0` inline with a locked §4.2 positive sentence); would require a later LOCK-1 change if C6 stays as written (not silently in implement).
- **C)** صادق supplies a different exact rule + the exact Persian zero-error sentence (agent must not invent).

**Recommended default**: **A** (matches C6 / v2.8 / main).

**Trade-off**: A preserves confirm-time total rules; B catches useless zero lines earlier but conflicts with C6 unless criteria are revised.

---

## TECHNICAL (بن)

### Q2. F5 C2C optional `destinationCards` `<select>` shape under O6

**Tag**: TECHNICAL (بن)

**Context**: **O6** + **C7** make destination card **optional** on bill payment: empty `destinationCards` or blank selection must not disable primary; omit/`undefined` when blank. Ui/Ux v2.8 §9 F05 ت‌۳ says options show card `id` (`dir="ltr"`) and «کارت اول از پیش انتخاب است» (same as F02). Existing `OperatorPanelE2eTests.cs` C2C bill tests accept empty destination `""` via `page.Dialog` (`["80000", "", ""]`). Current `cp-layer` select always selects index 0 when items exist (`cp-layer.js:847`) and sets `ctl.empty` / disables primary when items are empty (`:810–824`, `:1011`).

**Options**

- **A)** **Blank / «unselected» option always present** when building the optional select (including when `destinationCards` is non-empty); default selection = blank; first real card is not auto-selected; empty list → select still submittable with `destinationCardId` omitted (fix primary enabled).
- **B)** **First card preselected when list non-empty** (literal ت‌۳), but primary stays enabled when list is empty; operator can still clear to blank **only if** a blank option is also offered (otherwise blank is impossible once a card exists).
- **C)** بن names an exact select contract (blank option yes/no, default selection, empty-list chrome) that still satisfies C7 / O6 and the six E2Es; agent must not invent a third API shape.

**Recommended default**: **A** (makes O6 blank selection testable and matches E2E empty-card accepts).

**Trade-off**: A matches optional-card semantics and current E2E empty destination; B matches ت‌۳ first-card default but needs an explicit clear path for “no card”; C only if neither fits.

---

### Q4. F5 remaining helper format and visibility when `remaining === 0`

**Tag**: TECHNICAL (بن) — becomes **PERSIAN UI COPY** only if Ben chooses a helper sentence other than locked `f05.remaining` (`باقی‌مانده: {n} تومان`)

**Context**: **C6** / OQ-12 require helper `"باقی‌مانده: {n} تومان"`. Ui/Ux §0.2 and the F05 short-remainder example use **Persian digits + `U+066C` (٬)**. Prefill input value when `remaining > 0` is a separate concern (ASCII digits in the LTR money field are fine for `cpParseMoney`). When `remaining === 0`, C6 leaves the money input empty; helper show/hide is open.

**Options**

- **A)** Helper `{n}` formatted with **Persian digits + thousands `٬`** (reuse `ss14FmtToman` / `toLocaleString("fa-IR")` style); when `remaining === 0`, **still show** `باقی‌مانده: ۰ تومان` (or `۰`).
- **B)** Same Persian+`٬` formatting; when `remaining === 0`, **hide** the helper (empty input only).
- **C)** Helper `{n}` as **plain ASCII digits** (no thousands sep); Ben states show vs hide at zero.

**Recommended default**: **B** (Persian display per §0.2; hide at zero avoids noise when nothing remains).

**Trade-off**: A always shows the locked sentence; B reduces clutter at zero; C is simplest but weaker vs §0.2.

---

### Q5. F6 invoice number validation and `{n}` in the danger title

**Tag**: TECHNICAL (بن)

**Context**: **C9** / v2.8 §9 F06: if `#invoiceNumber` is empty/whitespace, do not open the sheet; `showError("شمارهٔ فاکتور را وارد کنید.")`. Title `"باطل کردن فاکتور {n}؟"` with v2.8 note «n با رقم فارسی» and FSI marks in the pinned text. Today's `#invoiceNumber` is `<input type="number">` (`index.html:331`); current handler reads `.value` with no guard (`app.js:1562`).

**Options**

- **A)** **Non-empty trimmed string only** (literal v2.8 / C9): any non-whitespace value opens the sheet; `{n}` in the title is the trimmed raw string rendered as **Persian digits** where the value is numeric, else safe text of the raw value.
- **B)** **Positive integer required** before open (reject non-digits / `0` / negatives with the same `شمارهٔ فاکتور را وارد کنید.` or a Ben-named sentence); `{n}` always Persian-digit formatted integer.
- **C)** بن specifies the exact validation predicate + exact title formatting (including whether FSI `⁨…⁩` wraps `{n}`); agent must not invent.

**Recommended default**: **A** (matches C9 / v2.8 empty-guard wording; server still owns number existence).

**Trade-off**: A is minimal and matches the locked empty-guard copy; B catches junk earlier; C if title/FSI rules need a precise house style.

---

### Q6. `cp-layer.js` danger-form focus & Enter (gap 2)

**Tag**: TECHNICAL (بن)

**Context**: Spec v2.8 §9 F06 line 699 + **C9** require initial focus on `"انصراف"`. Today `cpConfirm` danger already focuses cancel (`cp-layer.js:705–709`), but `focusFormInitial` for `cpForm` focuses the first field (`:1054–1064`). `onDocKeyDown` danger Enter special-case applies only when `active.kind === "confirm"` (`:311–318`); for `form` + `tone: "danger"`, Enter on `INPUT`/`BUTTON` still calls `activatePrimary` (`:320–322`). Textarea Enter already returns early (`:293`). C12 limits cp-layer edits to the three §1.2 gaps.

**Options**

- **A)** **Update both**: `focusFormInitial` focuses `[data-cp="cancel"]` first when `tone === "danger"`; `onDocKeyDown` treats `form`+`danger` like confirm (Enter activates primary **only** if focus is on `[data-cp="primary"]`; Enter on cancel/× cancels; Enter in textarea = newline). Scope limited to this gap; no other keyboard changes.
- **B)** **Focus only**: change `focusFormInitial` for danger forms; leave `onDocKeyDown` as today (F6 has only textarea + buttons, so Enter-from-input is unlikely).
- **C)** بن names a narrower/wider keyboard matrix that still satisfies C9 in real Chromium; agent must not invent.

**Recommended default**: **A** (full C9 / v2.8 danger contract).

**Trade-off**: A closes the confirm/form inconsistency; B is smaller diff but leaves a latent Enter-submit path if danger forms gain non-textarea fields later.

---

### Q7. F5 `del.onclick` duplicate `/bill/preview` (anti-U9)

**Tag**: TECHNICAL (بن)

**Context**: On `main` (`app.js:1221–1225`), deleting a payment line calls `renderPaymentLines()` (which already calls `refreshBillPreview()` when `paymentDraft.length > 0` at `:1229–1231`) **and then** calls `refreshBillPreview()` again. **C8** requires ≤1 preview POST per delete (and 0 when draft becomes empty).

**Options**

- **A)** **Remove the duplicate** `refreshBillPreview()` from `del.onclick`; rely on `renderPaymentLines()`'s single call (and its empty-draft early return inside `refreshBillPreview`).
- **B)** Keep an explicit preview call on delete but **stop** `renderPaymentLines` from auto-previewing (preview only from add/delete call sites) — larger behaviour change.
- **C)** بن specifies another exact call graph that still guarantees ≤1 POST per add and ≤1 per delete (0 when empty); agent must not invent.

**Recommended default**: **A** (smallest fix; matches C8).

**Trade-off**: A is surgical; B re-architects preview triggers; C only if A races with future callers.

---

### Q8. F5 `lastBillCollectibleToman` / remaining source tracking

**Tag**: TECHNICAL (بن)

**Context**: **C6** / OQ-12 compute `remaining = Math.max(0, lastBillCollectibleToman - sum(paymentDraft.amountToman))` from the last rendered bill. Today `renderBill` (`app.js:1171–1209`) does not stash collectible; buffet-only checkout goes through `renderBuffetOnlyCheckoutBill` → `renderBill` (`:265–281`). No `lastBill*` variable exists yet (allow-listed in C12).

**Options**

- **A)** On every `renderBill(bill)`, set `lastBillCollectibleToman = Number(bill.collectibleToman) || 0` (covers session + buffet-only via the existing wrapper); F5 prefills from that + current `paymentDraft` sum.
- **B)** Stash the whole `lastRenderedBill` object on `renderBill` and read `.collectibleToman` at open time (same coverage; slightly more state).
- **C)** بن names exact field(s) and which render paths must update them (must stay inside the C12 allow-list); agent must not invent.

**Recommended default**: **A** (minimal state; matches C6 naming).

**Trade-off**: A is enough for remaining; B helps if later helpers need more bill fields; C if buffet-only / open-bill paths need special cases.

---

### Q9. Prefill `selectOnFocus` API shape (gap 3)

**Tag**: TECHNICAL (بن)

**Context**: C6 / v2.8 §9 F05 require: when `remaining > 0`, prefill the money input and **select its text on initial focus** so new typing replaces it. `cp-layer` has no `selectOnFocus` today. C12 allows only this gap (plus optional select + danger focus).

**Options**

- **A)** Add optional field/cpPrompt flag `selectOnFocus: true` (or equivalent) that, on initial focus of that control, calls `input.select()` once; F5 money fields pass it when prefilled.
- **B)** App.js calls `input.select()` after `cpPrompt`/`cpForm` opens via a returned handle / `requestAnimationFrame` without extending `cp-layer` (if Ben accepts app-only selection).
- **C)** بن names the exact primitive (flag name + when it runs) that still satisfies C6 without regressing S51-05; agent must not invent.

**Recommended default**: **A** (keeps selection inside cp-layer chrome; reusable).

**Trade-off**: A is reusable and testable in jsdom; B avoids cp-layer API growth but is easier to race with focusFormInitial; C if naming must match a house FieldSpec doc.

---

### Q10. F5 wallet balance **source** (OQ-13) — fetch vs cache

**Tag**: TECHNICAL (بن)

**Context**: **C6** / OQ-13: wallet sheet shows available balance **without capping** prefill or typed amount. Today `refreshWalletBalance` (`app.js:380–385`) GETs `/api/operator/members/customers/${linked.id}/wallet` and paints `#walletBalance`. No dedicated in-memory `spendableToman` cache variable beyond the DOM text. Exact Persian display line is **Q11** (PERSIAN UI COPY).

**Options**

- **A)** **GET on every F5 wallet open**: `GET …/customers/${linked.id}/wallet` after the linked guard; use `spendableToman` from the response for the sheet display; on GET failure do not open the sheet (keep today's `api()`/`showError` page-level behaviour); zero draft push.
- **B)** **Reuse last painted chip**: parse or cache `spendableToman` from the latest successful `refreshWalletBalance` / customer chip path; no extra GET on F5 open (stale risk).
- **C)** بن names exact source + failure behaviour (must not invent Persian; display copy stays Q11).

**Recommended default**: **A** (fresh balance; matches “available” wording).

**Trade-off**: A is freshest; B is cheaper/offline-friendly but can show stale spendable; C if a hybrid is required.

---

### Q11. Form-scoped server-error mapping for F1/F6/F7/F8 in this slice

**Tag**: TECHNICAL (بن)

**Context**: **C2** requires 4xx/5xx/timeout to keep the layer open with Persian-safe in-layer error. On this base, `api()` throws `Error(msg)` and `showError` routes into `setServerError` while busy (`app.js:89–96`); `normalizeLayerError` shows Persian as-is else `کار انجام نشد. دوباره تلاش کنید.` (`cp-layer.js:28–35`). Ui/Ux §5.6الف maps codes (`invalid_money`, `reason_required`, `forbidden`/`F06`, `prepaid_exists`, `invalid_minutes`, …). There is **no** `ERROR_MAP` / `cpTranslateApiError` in shipped `cp-layer.js` on `f7cc8b7e`. C12 lists only three cp-layer gaps — not a full §5.6الف port.

**Options**

- **A)** **No new code→Persian map in S51-06**: rely on `api()` message + `normalizeLayerError` (Persian server/middleware messages pass through; English → generic fallback). Full §5.6الف catalog is a follow-up.
- **B)** Add a **minimal** code→Persian map **only** for codes F1/F6/F7/F8 can hit in this slice (from §5.6الف rows for those forms), inside `app.js` or a tiny helper — still zero C# edits; must use §5.6الف strings verbatim.
- **C)** بن names the exact allow-listed mapping surface (file + code list) that still respects C12; agent must not invent Persian.

**Recommended default**: **A** (keeps cp-layer gaps to the three named; avoids scope creep).

**Trade-off**: A is smallest and C12-true; B improves English-code UX for void/prepaid/custom-amount; C if Ben wants a specific subset.

---

## PERSIAN UI COPY (صادق / Ui/Ux via بن)

### Q3. F5 wallet balance display sentence (OQ-13)

**Tag**: PERSIAN UI COPY (صادق / Ui/Ux via بن)

**Context**: **C6** requires showing the member's available wallet balance in the F5 wallet sheet without capping. Locked §11 has `f05.title.wallet`, `f05.label.wallet`, `f05.remaining`, but **no** key for an in-sheet wallet-balance line. Today's chip text (`کیف پول: واقعی {real} · هدیه {gift} · کل {spendable}` at `app.js:384`) is page chrome, not a sheet body. Invented Persian = defect. Balance **source** is Q10.

**Options**

- **A)** Reuse the **exact chip sentence** as sheet body/helper: `کیف پول: واقعی {real} · هدیه {gift} · کل {spendable}` (digits formatting per Q4/§0.2 or as today).
- **B)** Use the brief example shape **only if** صادق/Ui/Ux confirm it verbatim: `موجودی کیف پول: {spendable} تومان` (Persian digits + `٬` for `{spendable}`).
- **C)** صادق / Ui/Ux supply the **exact** Persian sentence (and whether it is `body`, money `helper`, or a non-field note). Agent must not draft further alternatives.

**Recommended default**: **C** if A is too dense for the sheet; otherwise **A** avoids new copy.

**Trade-off**: A reuses existing Persian; B is shorter but is new unless confirmed; C is authoritative.

---

### Q12. Blank option visible label for optional F5 C2C `کارت مقصد` (depends on Q2)

**Tag**: PERSIAN UI COPY (صادق / Ui/Ux via بن)

**Context**: If Q2 chooses a blank/unselected option (A, or B-with-clear), the blank `<option>` needs visible text. Ui/Ux §11 has `cp.optional` = `(اختیاری)` but no dedicated “no card selected” label for F05. Invented Persian = defect. If Q2 chooses a shape with **no** blank option, this question is **N/A** (record as skipped).

**Options**

- **A)** Blank option label is exactly **`(اختیاری)`** (`cp.optional` from §11).
- **B)** Blank option label is an **empty string** (visible blank row; value `""`).
- **C)** صادق / Ui/Ux supply the exact Persian blank-option label (agent must not invent).

**Recommended default**: **A** if a blank option exists (reuses locked key); else skip.

**Trade-off**: A reuses §11; B is visually quiet; C if product wants a clearer empty label.

---

### Q13. Empty `destinationCards` list chrome copy for optional F5 C2C (depends on Q2)

**Tag**: PERSIAN UI COPY (صادق / Ui/Ux via بن)

**Context**: When `destinationCards` is empty, C7 / O6 require primary to stay enabled (no block). Today's empty-select path can render `f.emptyText` (`cp-layer.js:816–818`). F02 empty-card copy from S51-05 (`کارت مقصدی تعریف نشده است.`) is for **required** top-up cards, not optional bill payment — reusing it may wrongly imply the operator cannot proceed. Invented Persian = defect.

**Options**

- **A)** **No empty-state sentence**: optional select with zero items shows no `emptyText` (or empty string); primary remains enabled; `destinationCardId` omitted.
- **B)** Reuse F02 empty text **`کارت مقصدی تعریف نشده است.`** as informational only (primary still enabled — unlike F02).
- **C)** صادق / Ui/Ux supply the exact Persian empty-list sentence **or** confirm “no sentence”; agent must not invent.

**Recommended default**: **A** (optional + no new copy).

**Trade-off**: A is safest for O6; B may confuse operators into thinking C2C is blocked; C if a soft hint is desired.

---

## Coverage checklist

| Criteria candidate | This file |
| --- | --- |
| Q1 F5 zero amount | Q1 BUSINESS |
| Q2 C2C select shape | Q2 TECHNICAL |
| Q3 wallet balance source & copy | Q10 TECHNICAL (source) + Q3 PERSIAN UI COPY (sentence) |
| Q4 remaining helper format | Q4 TECHNICAL |
| Q5 F6 invoice number / `{n}` | Q5 TECHNICAL |
| Q6 danger focus & Enter | Q6 TECHNICAL |
| Q7 delete duplicate preview | Q7 TECHNICAL |
| Extra: lastBill tracking | Q8 TECHNICAL |
| Extra: selectOnFocus API | Q9 TECHNICAL |
| Extra: server-error map scope | Q11 TECHNICAL |
| Extra: blank option label | Q12 PERSIAN UI COPY |
| Extra: empty cards chrome | Q13 PERSIAN UI COPY |
