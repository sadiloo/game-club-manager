# /speckit.clarify — 019-s51-13-14-financial-panel-settings

**Feature dir**: `specs/019-s51-13-14-financial-panel-settings`  
**Spec**: `spec.md` — Stage 1 draft. **Do not answer these questions in `spec.md`.**  
**Round**: Stage 1 clarify roster (agent must **not** pick an option).

LOCK criteria **C1..C10** + **MI-01..MI-12** are frozen. Brief **Q1** and **Q3** are settled. These questions only choose details those sources leave open, or resolve contradictions found on `main` `0e4941e2`. Nothing here adds or weakens a criterion unless a BUSINESS answer explicitly amends product behaviour (record that amendment in a later Stage 2 pass — not by the agent inventing it now).

**Sources**: locked criteria Q2; Ui/Ux v2.8 F05 / F20 / §5.6الف / §5.7 / §11; inspection of `0e4941e2` (`app.js`, `index.html`, `cp-layer.js`, `OperatorMemberControllers.cs`, `OperatorMemberServices.cs`, `OperatorRoundingSettingsController.cs`, `OperatorControllers.cs` ConfirmRequest, `BillingExceptionUserMessages.cs`).

**Settled (do not re-ask)** — see `spec.md` § Settled:

- **Q1** — `previewToken` + `409` warn+recompute (no auto-confirm) for **both** session and buffet-only bills
- **Q3** — single combined Lane 2 PR (`S51-13 + S51-14`)
- F20 Persian `set.round.*` locked in v2.8 (do not reinvent)
- Zero Lane 1 / Billing / migration / CI / `package*.json` overlap
- Mutants stay high-level until after `plan`

**STOP**: Write questions only. Do not select A/B/C. Do not implement.

---

## BUSINESS

### B1. Short-remainder group when debt flag is off (`shortRemainderToman > 0`)

**Tag**: BUSINESS

**Context**: Locked **C2** says: when `allowWalletShortBalanceDebt === false`, show the remainder group with «نسیه» disabled (`aria-disabled`), «نقد» selected, and `f11.help` under the group. Pinned Ui/Ux v2.8 F05 (lines 678–679) says the group **does not appear** when `set.round.debt` is off (remainder is cash-only, no radios). Both cannot be true literally.

**Options**

- **A)** **C2 wins**: show the group whenever `shortRemainderToman > 0`; disable «نسیه» + show `f11.help` when the server flag is false.
- **B)** **Ui/Ux wins**: hide the group entirely when `allowWalletShortBalanceDebt === false`; remainder is implicitly cash (`settleShortRemainderAsDebt = false`) with no radios.
- **C)** صادق supplies a different exact show/hide matrix (agent must not invent).

**Recommended default**: **A** (matches locked GO criterion C2; avoids silently weakening LOCK).

**Trade-off**: A educates the operator why نسیه is blocked; B matches the published Ui/Ux hide rule and is quieter.

---

## PERSIAN UI COPY

### Q2 / PC-1. Discount-cap form strings (button, title, field, helper, toast, client errors)

**Tag**: PERSIAN UI COPY (Ui/Ux; already requested in parallel per brief)

**Context**: F20 copy is fully locked (`set.round.*`). **No** discount-cap form strings exist in v2.8 §9/§11. Criteria C7 placeholder examples («سقف تخفیف» / «سقف تخفیف ترکیبی» / «حداکثر درصد تخفیف (۰ تا ۱۰۰)» / «سقف تخفیف ذخیره شد.») are **not** locked. Server catalog already has `invalid_cap` = «سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.» for API `400`. Birthday form reuses «درصد را وارد کنید.» / «درصد باید بین ۰ و ۱۰۰ باشد.» for client number errors — reuse vs new discount-cap sentences is open. **Invented Persian = defect.**

**Options**

- **A)** Ui/Ux supplies the **exact** locked set for at least: manager **button** label, form **title**, field **label**, optional **helper**, **Toast Success**, and client-side empty/range/format sentences (or an explicit “reuse these existing strings: …” list). Server `400` continues to use catalog `invalid_cap` unless Ui/Ux names a different sentence.
- **B)** Ui/Ux locks only button + title + field label + toast; client validation **reuses** birthday percent sentences (`درصد را وارد کنید.` / `درصد باید بین ۰ و ۱۰۰ باشد.` / shared number format/tooLong) and server keeps catalog `invalid_cap`.
- **C)** Ui/Ux supplies a different exact table (more/fewer keys); agent must not invent fillers.

**Recommended default**: **A** (complete lock before implement; matches brief Q2).

**Trade-off**: A needs a full Ui/Ux pass; B ships faster with reuse but may look like “birthday” wording on a cap form.

---

### PC-2. F05 cash-option label under the remainder group

**Tag**: PERSIAN UI COPY

**Context**: Locked **C2** names the pair «نقد» vs «نسیه». Ui/Ux v2.8 F05 remainder radios use option ۱ «پرداخت نقد» and option ۲ «نسیه» (`f05.short.debt`), with group label «باقی‌مانده: {n} تومان». Debt word is locked; cash wording conflicts.

**Options**

- **A)** Cash option label = **«نقد»** (literal C2); debt = **«نسیه»**; group label = v2.8 «باقی‌مانده: {n} تومان».
- **B)** Cash option label = **«پرداخت نقد»** (literal v2.8); debt = **«نسیه»**; same group label.
- **C)** Ui/Ux / صادق supplies different exact cash (and if needed group) strings; agent must not invent.

**Recommended default**: **B** (matches pinned v2.8 final copy; C2’s «نقد» read as shorthand for the cash choice).

**Trade-off**: A is shorter and matches C2 wording; B matches the published form language used elsewhere in F05.

---

### PC-3. Payment-screen `409 stale_preview` inline warning text

**Tag**: PERSIAN UI COPY

**Context**: C3 requires a clear Persian inline warning that rounding/bill settings changed and the payable was **recomputed**, then refresh preview fields — no auto-confirm. Catalog already has `stale_preview` / `stale_rounding_preview` = «تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.» That sentence does **not** explicitly say the payable was recomputed. v2.8 does not define a separate payment-screen banner string for this path.

**Options**

- **A)** **Reuse catalog** `stale_preview` exactly as the inline warning (no new sentence).
- **B)** Ui/Ux locks a **new** exact banner sentence that mentions settings changed **and** that the payable was recomputed (agent must not draft it).
- **C)** Show catalog `stale_preview` plus update visible `collectibleToman` / bill detail so “recomputed” is visible without a second sentence.

**Recommended default**: **A** (zero invention; catalog already ships; C3 “recomputed” satisfied by refreshing amounts on screen).

**Trade-off**: A/C avoid new copy; B is clearest if product wants an explicit “recomputed” clause in the banner itself.

---

## TECHNICAL

### T1. Discount-cap HTTP path

**Tag**: TECHNICAL

**Context**: Criteria C7/C8 write `GET`/`PUT /api/operator/settings/discount-cap`. On `0e4941e2`, the live endpoints are under the members controller: `GET`/`PUT /api/operator/members/settings/discount-cap` (`OperatorMemberControllers.cs` route prefix `api/operator/members` + `settings/discount-cap`). Existing tests (`WalletLoyaltyFixRound2Tests`) already call the **members** path. Moving the route would touch routing beyond the intended body/validation edit and risk breaking callers. Rounding stays at `/api/operator/settings/rounding` (different controller).

**Options**

- **A)** Panel + tests use the **existing** `/api/operator/members/settings/discount-cap` (treat criteria path as shorthand); **no** route move.
- **B)** Add/move routes to literal `/api/operator/settings/discount-cap` (still only in allowed member controller files or clarify must authorize extra files); keep or redirect old path.
- **C)** بن names the exact single path string to call from the panel and assert in tests.

**Recommended default**: **A** (matches main + existing tests; zero route churn inside the fence).

**Trade-off**: A diverges from criteria’s abbreviated path text; B matches the literal string but is more invasive.

---

### T2. F20 controls vs `cp-layer` allow-list

**Tag**: TECHNICAL

**Context**: C6 wants toggles + a two-option direction control (Ui/Ux: switch + segmented). Today's `cp-layer.js` supports `checkbox` and `radios` (and money/number/…) but **not** switch/segmented primitives. Locked **C1** allow-list braces only `{app.js,index.html}` (plus member C# + tests + specs). The Stage 1 brief fence allows `wwwroot/operator/**` (which includes `cp-layer.js`). Implementing F20 with checkbox + radios can satisfy field semantics and locked copy without new primitives; pixel-perfect switch/segmented needs `cp-layer` (or custom DOM) work.

**Options**

- **A)** **Zero `cp-layer.js` edits** (honour C1 brace): build F20 with existing `checkbox` (three toggles) + `radios` (direction Up/Down) + money fields in `app.js` / `index.html` only.
- **B)** **Minimal `cp-layer.js` additions** for switch and/or segmented direction (honour brief `wwwroot/operator/**`), still no S51-04 regression; treat C1 brace as amended for this slice.
- **C)** بن specifies an exact control mapping / file touch list that still meets C5/C6.

**Recommended default**: **A** (respects locked C1 path brace; behaviour-complete with existing primitives).

**Trade-off**: A may look less like the F20 mock visually; B matches Ui/Ux chrome more closely but widens the file fence.

---

### T3. Direction JSON values (`up`/`down` vs `Up`/`Down`)

**Tag**: TECHNICAL

**Context**: Criteria C6 wording shows direction select values `up` / `down`. Merged API stores and returns `"Up"` / `"Down"` and accepts those strings case-insensitively on PUT (`RoundingSettingsService.RequireDirection` normalizes to `"Up"`/`"Down"`). Sending lowercase works on write today, but GET prefills PascalCase; tests should match the live contract.

**Options**

- **A)** Panel prefills and submits **`Up` / `Down`** (API canonical); UI labels stay «رو به بالا» / «رو به پایین».
- **B)** Panel submits lowercase `up`/`down` and maps GET PascalCase → lowercase for the control.
- **C)** بن names an exact wire enum the panel must send/assert.

**Recommended default**: **A** (matches stored values and GET bodies on main).

**Trade-off**: A ignores the lowercase spelling in C6 prose; B matches that prose but adds mapping noise.

---

### T4. `#managerPanel` button mount order (F20 + discount-cap)

**Tag**: TECHNICAL

**Context**: C6/C7 require Manager/Owner-only buttons on `#managerPanel`. Today static order includes `mgrGiftBtn` → opening → floor → ladder → birthday → … → PC rates (`index.html:328–336`), with dynamic PLL / kioskpw / users sections appended by JS. Criteria do not name insertion order relative to those siblings. MI-12 forbids regressing PLL / kioskpw / users.

**Options**

- **A)** Insert **«رند کردن مبلغ»** then **discount-cap** (locked label from Q2) **immediately after** `mgrBirthdayBtn` (with other member-settings controls), still before temporary gift-cap/corrections/PC rates; keep dynamic PLL/kioskpw/users behaviour unchanged.
- **B)** Append both at the **end** of `#managerPanel` static block (after `mgrPcRatesBtn` / `pcRatesPanel`), still Manager-only gated in JS.
- **C)** بن names exact previous-sibling IDs / dynamic-ensure placement rules.

**Recommended default**: **A** (groups with existing member/settings forms).

**Trade-off**: A clusters settings UX; B minimizes merge conflict with dynamic sections at the bottom.

---

### T5. `409` recompute source (extras vs forced preview POST)

**Tag**: TECHNICAL

**Context**: C3 requires warn + recompute/refresh of `collectibleToman`, `roundingToman`, `previewToken`, and short-remainder controls without auto-confirm. `StalePreviewException` extras already include `unroundedPayableToman`, `roundingToman`, `collectibleToman`, `previewToken` (`OperatorBillService.cs:342–355`) but **not** `shortRemainderToman` / `allowWalletShortBalanceDebt`. A forced `POST …/bill/preview` (session or buffet-only) returns the full preview DTO including short-remainder fields.

**Options**

- **A)** On `409`, show warning, apply money + `previewToken` from **extras**, then **always** issue one `POST …/bill/preview` with current `paymentDraft` to refresh short-remainder controls (still no auto-confirm).
- **B)** On `409`, show warning and **only** `POST …/bill/preview` (ignore extras except maybe showing them until preview returns).
- **C)** بن specifies an exact refresh sequence / which fields may come from extras vs preview.

**Recommended default**: **A** (uses server extras immediately for amounts/token, then one preview to restore C2 controls).

**Trade-off**: A is one extra preview POST but complete for C2; B is simpler but amounts flicker until preview returns.

---

## End of Stage 1 clarify roster

Await answers from صادق / بن / Ui/Ux. **Do not** run `/speckit.plan` until answers are recorded and the coordinator unlocks plan.
