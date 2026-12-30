# /speckit.clarify — 012-s51-05-wallet-forms

**Feature dir**: `specs/012-s51-05-wallet-forms`  
**Spec**: `spec.md` § Clarifications — **answers locked** from `/workspace/briefs/s51-05/clarify-answers.md` sha256 `d9b1dc9baf04807cd0ca753d7063dc1f540c4863ad7e1a4e860d86038670974d` (2026-12-19 06:27 Tehran, `ask-sdtee6`).  
**Round**: clarify complete. This file remains the question roster; do not edit options to “pick” winners here.

LOCK-1 criteria C1–C13 are frozen. Questions below chose values C1–C13 left open. Nothing here adds or weakens a criterion.

Any new user-visible Persian sentence or copy choice is **BUSINESS**.

---

## 1. O2 vs Ui/Ux v2.8 line 721 for F9 manager gift

**Tag**: BUSINESS (صادق)

**Context**: Locked owner ruling **O2** (and S51-05 brief / `SPLIT-PROPOSAL`) requires manager gift UI `> 0` / `positive: true`. Pinned Ui/Ux v2.8 §9 F09 (~line 721) says zero is allowed because the server only rejects negatives (`OperatorMemberServices.cs:447–449`). LOCK-1 **C10** already states O2 overrides v2.8; this question only confirms product intent so implement does not weaken C10.

**Options**

- **A)** **O2 wins (`> 0`)**: F9 rejects `0` inline with zero HTTP; matches C10 / O2; server still unchanged.
- **B)** **v2.8 wins (allow `0`)**: F9 accepts `0` like today’s server; would require a later LOCK-1 change (not silently in implement).
- **C)** صادق supplies a different exact rule + Persian zero-error sentence (agent must not invent).

**Trade-off**: A matches LOCK-1 and the brief; B matches Ui/Ux literal but conflicts with C10 unless criteria are revised; C only if neither document wins.

---

## 2. F2 CardToCard empty `destinationCards` Persian copy

**Tag**: BUSINESS (صادق)

**Context**: **O6** + **C6** require a destination card on C2C top-up and block submit when `destinationCards` is empty, with an empty-state message. Ui/Ux v2.8 §9 F02 gives no empty-list Persian (unlike F04’s «ایستگاه آزادی از همین نوع نیست.»). Invented Persian = defect.

**Options**

- **A)** Empty-state text **«کارت مقصدی تعریف نشده است.»**; footer cancel-only (primary hidden/absent); zero POST.
- **B)** Same text as A, but primary **«ثبت شارژ»** remains visible and **disabled**; cancel enabled; zero POST.
- **C)** صادق supplies the **exact** Persian empty-state sentence (and whether primary is absent vs disabled). Agent must not draft further alternatives.

**Trade-off**: A matches F04 empty pattern; B keeps button layout stable; C is authoritative copy.

---

## 3. `cp-layer.js` + `index.html` CSS primitives scope (pre-approved technical scope)

**Tag**: TECHNICAL (بن)

**Context**: On `main` `4a944dfc`, `cpForm` only renders `radios`/`checkbox` (`cp-layer.js:782–828`); `cpPrompt`/`cpPick` are no-op stubs (`:940–945`). Brief + LOCK-1 **C12** authorize minimal additions for F2/F3/F9/F15. Confirm the exact primitive set so implement does not grow into F05–F17 widgets.

**Options**

- **A)** **Pre-approved minimal set**: add `money` / `number` / `text` / `textarea` / `select` field rendering, per-field inline errors (`aria-invalid` / `aria-describedby`), real `cpPrompt`, real `cpPick`, and U5 pick→form step/Back inside one active layer — plus matching `.cp-*` CSS in `index.html` only. No other field kinds (password, Jalali triple, nested host sheets).
- **B)** Same as A, but also ship any extra FieldSpec kinds already sketched in Ui/Ux §4 that F2/F3/F9/F15 do **not** call (still unused by `app.js`) — wider surface, still zero other flow migrations.
- **C)** بن names a **narrower** subset (exact list) that still satisfies C2/C6–C11; agent must not invent a third API shape.

**Trade-off**: A matches the brief’s authorized scope and C12; B may reduce later S51-06/07 churn but widens review risk; C only if A is too wide for this PR.

---

## 4. F3 U5/U6 history state machine (pick→form)

**Tag**: TECHNICAL (بن)

**Context**: **C9** requires: at most one history entry on Step 1 open; Step 2 Back (in-layer or browser) returns to Step 1 without leaving `/operator/` and without double-pop; every exit leaves zero dead entries; busy+Back on Step 2 is safe. Ui/Ux v2.8 §5.8 says F03 **swaps content inside the same sheet** (does not open a second layer). S51-04 already uses single-entry + busy re-push.

**Options**

- **A)** **Single-entry content swap** (Ui/Ux §5.8): one history entry for the whole F3 layer; Step 2 Back / `popstate` restores Step 1 content and re-pushes/keeps that single entry; close/success removes it (anti-U6).
- **B)** **Two-entry stack**: Step 1 push + Step 2 push; Back pops Step 2→1; implement must still prove zero dead entries on every exit and never leave `/operator/` (stricter Chromium proof).
- **C)** بن specifies another exact state machine that still satisfies C9 in real Chromium; agent must not invent one.

**Trade-off**: A matches Ui/Ux and S51-04’s one-entry model; B is more “wizard-like” but easier to leave dead entries; C only if neither works with existing `popstate` code.

---

## 5. F2/F3/F9/F15 money validation copy harmonization

**Tag**: BUSINESS (صادق) — unless بن chooses “reuse only strings already locked inside C6–C11 / §4.2 with no new sentence,” then TECHNICAL

**Context**: Ui/Ux v2.8 §4.2 locks standardized `cpParseMoney` inline errors:

1. «مبلغ را وارد کنید.»
2. «مبلغ درست نیست؛ فقط رقم بنویسید.»
3. «مبلغ نباید با صفر شروع شود.»
4. «مبلغ نباید بیشتر از ۱۵ رقم باشد.»
5. «مبلغ باید عدد صحیح مثبت باشد.» (when `positive`)

§9 F02 (~line 602) also mentions today’s legacy `showError` strings «مبلغ نامعتبر است.» / «هدیه نامعتبر است.» (`app.js:441`, `:448`). C2 requires inline errors via `cpParseMoney` reasons; exact Persian mapping is open.

**Options**

- **A)** **§4.2 uniformly** for all money fields in F2, F3, F9, F15 (map each `cpParseMoney` reason to the §4.2 sentence above; optional empty gift has no error).
- **B)** **Legacy F02 strings** for F2 amount/gift only («مبلغ نامعتبر است.» / «هدیه نامعتبر است.»); §4.2 for F3/F9/F15.
- **C)** صادق supplies an exact reason→Persian table for money (and whether gift-empty uses a distinct sentence). Agent must not invent.

**Trade-off**: A matches the shared parser design; B preserves familiar F2 wording; C is authoritative if neither table wins.

---

## 6. F15 `maxPercent` range error Persian

**Tag**: BUSINESS (صادق)

**Context**: **C11** requires `maxPercent` integer `0..100` with inline reject for `< 0` / `> 100` / separators / decimals / non-digits. Ui/Ux §9 F15 does not name the `> 100` sentence; nearby F14 catalog uses «درصد باید بین ۰ و ۱۰۰ باشد.» Invented Persian = defect.

**Options**

- **A)** Use **«درصد باید بین ۰ تا ۱۰۰ باشد.»** for out-of-range (including `> 100` and `< 0` after parse).
- **B)** Use **«درصد باید بین ۰ و ۱۰۰ باشد.»** (F14 wording with «و»).
- **C)** صادق supplies the exact Persian sentence(s) for range (and whether empty/format reuse §4.3 «عدد درست نیست؛ فقط رقم بنویسید.» / a form-specific empty line). Agent must not invent.

**Trade-off**: A is the brief’s example; B reuses an existing nearby catalog sentence; C locks copy authoritatively.

---

## 7. F2 `destinationCards` freshness

**Tag**: TECHNICAL (بن)

**Context**: Today F2 C2C reads the init-loaded `destinationCards` array (`app.js:773`, `:453`) and does not re-fetch inside `walletTopUp`. **C6** says populate select from `destinationCards` but does not say whether to refresh.

**Options**

- **A)** **Init-loaded only** (same as `main` today): use the in-memory `destinationCards` array; empty → empty-state (Q2); no extra GET on open.
- **B)** **Re-fetch on every F2 C2C open**: `GET /api/operator/destination-cards` before building the select; then apply empty-state / first-preselect rules.
- **C)** Re-fetch **only when** the in-memory array is empty; otherwise use cache.

**Trade-off**: A is minimal and matches today’s behaviour; B is freshest if cards change mid-shift; C is a cheap middle ground.

---

## 8. Destination-card `<select>` option visible text

**Tag**: TECHNICAL (بن) — becomes BUSINESS only if Ben chooses new Persian beyond `id`/`label` strings already returned by the API

**Context**: **C6** requires a `کارت مقصد` select from `destinationCards`. Ui/Ux v2.8 §9 F02/F05 ت‌۳ says options show the card **`id`** (`dir="ltr"`), matching today’s prompt default (`destinationCards[0]?.id`). Entity also has `Label` (`DestinationCardEntity`, `Entities.cs:397–404`; list ordered by `Label` in `DestinationCardService.ListAsync`).

**Options**

- **A)** **`id` only** (Ui/Ux ت‌۳ / today’s prompt value), `dir="ltr"`.
- **B)** **`label` as visible text**, value/`destinationCardId` still `id` (fallback to `id` if label empty).
- **C)** Visible text **`label (id)`** (or Ben-exact format); value still `id`.

**Trade-off**: A matches pinned Ui/Ux and today’s typed value; B is more operator-friendly if labels are meaningful; C is denser but clearer when labels collide.

---

## 9. F3 / F15 pre-open GET failure handling

**Tag**: TECHNICAL (بن)

**Context**: F3 always `GET …/wallet/top-ups` before pick (`app.js:526`); F15 always `GET …/operator-gift-cap` before prompts (`app.js:1817`). **C7/C11** specify empty-list / success paths, not network/4xx/5xx before the layer opens. Today `api()` paints `#error` via `showError` and the handler throws/stops.

**Options**

- **A)** **Keep today’s `api()`/`showError` behaviour**: on GET failure, do **not** open the layer; page-level error remains; zero mutating requests.
- **B)** Open a layer (or toast Error) and show the failure inside `cp-layer` / `cpToast` Error instead of `#error`.
- **C)** بن specifies a hybrid (e.g. F3 toast Error + no layer; F15 stay on `#error`).

**Trade-off**: A is smallest and matches main; B is more consistent with in-layer errors but expands toast/error routing; C only if flows should differ.

---

## 10. F15 `maxPercent` empty / format inline copy (non-range)

**Tag**: BUSINESS (صادق)

**Context**: Q6 covers range. **C11** also rejects empty, separators, decimals, non-digits for `سقف درصد هدیه`. Ui/Ux §4.3 gives shared number format/too-long sentences; form-specific empty text for F15 is unnamed (F07/F14 name their own empty lines).

**Options**

- **A)** Empty → **«درصد را وارد کنید.»**; format/too-long → §4.3 «عدد درست نیست؛ فقط رقم بنویسید.» / «عدد نباید بیشتر از ۱۵ رقم باشد.»; range → Q6 answer.
- **B)** Empty and format both use §4.3 number sentences only (empty uses a Ben/صادق-named single shared line if different from «مبلغ را وارد کنید.»).
- **C)** صادق supplies the exact empty + format + too-long Persian strings for this field.

**Trade-off**: A reuses F14-style empty wording; B maximises shared §4.3; C locks copy if neither fits.
