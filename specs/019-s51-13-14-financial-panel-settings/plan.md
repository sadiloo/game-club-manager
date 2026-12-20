# Implementation Plan: S51-13 + S51-14 Financial panel settings

**Branch**: `cursor/s51-13-14-financial-panel-settings` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/019-s51-13-14-financial-panel-settings/spec.md` (C1–C10; Q1/Q3; B1 + Q2/PC-1 + PC-2/PC-3 + T1–T5 locked).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until `APPROVED: implement specs/019-s51-13-14-financial-panel-settings`. **Review** locks concrete mutants from the candidate list below before Stage 3.

**Base**: `main` `0e4941e2cb08e14a3e29c423840c3a083423ae45`; Stage 1 commit on this branch (specify + clarify roster).

**Clarify answers**: recorded verbatim in `spec.md` § Clarifications — Stage 1 Q1/Q3; Stage 2 **B1 A**, **Q2/PC-1 A**, **PC-2 B**, **PC-3 A**, **T1–T5 A**, **2026-12-20 01:24 Tehran**, message id **`ask-f22wwj`** (Ui/Ux copy lock **2026-12-20 01:16 Tehran**).

## Summary

**S51-13:** On the existing payment screen, store `previewToken` / short-remainder fields from bill GET + preview POST (session and buffet-only), render F05 cash/debt radios under wallet draft lines when `shortRemainderToman > 0` (**B1 A**, **PC-2 B**), forward `{ payments, previewToken, settleShortRemainderAsDebt }` on confirm (both targets), handle `409 stale_preview` with catalog warning (**PC-3 A**) + extras apply + one preview refresh (**T5 A**), busy-lock confirm, and kill `U9` preview loops.

**S51-14:** Add Manager/Owner `#managerPanel` buttons after `mgrBirthdayBtn` (**T4 A**) for F20 «رند کردن مبلغ» and discount-cap «سقف مجموع تخفیف»; F20 `cpForm` via checkbox + radios + money only (**T2 A**, **T3 A** `Up`/`Down`); discount-cap form with locked Q2 strings on `/api/operator/members/settings/discount-cap` (**T1 A**); close O10 with `JsonElement` + `EnsureManager` on GET + strict `0..100` parse in `OperatorMemberServices`. Prove with `s51-13-*.mjs` / `s51-14-*.mjs`, `S51_14_DiscountCapTests.cs`, Playwright `S51_13_14_PaymentAndSettingsE2eTests.cs`. **Zero** `cp-layer.js`, Billing, bill services, EF, CI, `package*.json`.

## Technical context

| Item | Value |
| --- | --- |
| Language | Browser JS (`wwwroot/operator`) + C# (`OperatorMemberControllers` / `OperatorMemberServices`) + C# tests |
| Runtime | ASP.NET static files; jsdom ^24 (existing) |
| Layout | Mobile-first 390; cp-layer chrome 600; ≥44px targets |
| Storage | Existing `branch_member_settings.MaxCombinedDiscountPercent` / `branch_rounding` — **no** new migration |
| Testing | `Scripts/s51-13-*.mjs`, `s51-14-*.mjs` via `NodeScriptRunner`; xUnit `S51_14_DiscountCapTests`; Playwright new E2E file |
| Dependencies | No new npm/NuGet; no `package*.json` edits |
| CSS home | Minimal scoped styles in `index.html` if needed for remainder radios / manager buttons — **no** `cp-layer.js` |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 | Session + buffet-only | Same token/flag/`409` wiring on both confirm paths |
| Q3 | Single Lane 2 PR | One implement branch later |
| B1 A | Always show group when shortRemainder > 0; disable نسیه when flag false | Remainder UI under wallet line |
| Q2/PC-1 A | Locked discount-cap Persian table | `CAP_COPY` / form fields exact |
| PC-2 B | Cash label `پرداخت نقد` | Radio titles |
| PC-3 A | Catalog `stale_preview` | Inline warning text exact |
| T1 A | `/api/operator/members/settings/discount-cap` | Panel + all tests |
| T2 A | Zero `cp-layer.js` | checkbox + radios + money; app.js field-deps binder |
| T3 A | Wire `Up`/`Down` | radios ids `Up`/`Down` |
| T4 A | After `mgrBirthdayBtn` | Static buttons in `index.html` |
| T5 A | Extras then one preview POST | `onConfirm409` sequence |

## Locked Persian copy

Identical to `spec.md` § Locked Persian — **zero invention** in product or tests.

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec C1–C10 + Stage 2 locks | PASS |
| No invented Persian | PASS — locked tables + catalog |
| File fence / T2 A | PASS — zero `cp-layer.js`; zero Billing / bill services |
| Safe text SEC-U1 | PASS — textContent only |
| TDD C9 | PASS — jsdom + xUnit + Playwright; no Skip; no regex-proof |
| DDD C8 | PASS — parse/role in `OperatorMemberServices` |
| PLL / kioskpw / users coexistence | PASS — T4 A leaves dynamic sections untouched |
| Ui/Ux F20 / F05 / §5.7 | PASS — locked copy; toast on settings save |

---

## Exact file allow-list (later implement)

### Product (Stage 3 ONLY)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/app.js` | S51-13 payment + S51-14 forms |
| `src/GameClub.Server/wwwroot/operator/index.html` | `mgrRoundingBtn` + `mgrDiscountCapBtn` after `mgrBirthdayBtn`; minimal CSS |
| `src/GameClub.Server/Controllers/OperatorMemberControllers.cs` | `DiscountCapBody(JsonElement MaxCombinedPercent)` |
| `src/GameClub.Server/Operator/OperatorMemberServices.cs` | GET `EnsureManager()`; `UpdateCombinedDiscountCapAsync(JsonElement)` strict parse |

### Tests (Stage 3)

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/Scripts/s51-13-*.mjs` (new) | Payment / U9 / 409 / remainder |
| `tests/GameClub.Server.Tests/Scripts/s51-14-*.mjs` (new) | F20 + discount-cap forms |
| `tests/GameClub.Server.Tests/S51_13_*JsTests.cs` / `S51_14_*JsTests.cs` (new) | `NodeScriptRunner` wrappers |
| `tests/GameClub.Server.Tests/S51_14_DiscountCapTests.cs` (new) | HTTP + enforcement |
| `tests/GameClub.Server.Tests/S51_13_14_PaymentAndSettingsE2eTests.cs` (new) | Playwright |

### Spec dir

| Path | This stage |
| --- | --- |
| `specs/019-s51-13-14-financial-panel-settings/**` | clarify record + plan + tasks + analyze |

### Forbidden (zero edits)

- `cp-layer.js` (**T2 A**)
- `src/GameClub.Billing/**`, `OperatorBillService.cs`, `MemberBillComposer.cs`, `OperatorBuffetServices.cs`, `CounterPaymentRecording.cs`, `OperatorControllers.cs`
- `OperatorRoundingSettingsController.cs`, `RoundingSettingsService.cs`
- EF / `.github/**` / `package*.json`
- `OperatorPanelE2eTests.cs`
- `#pllIpLocksSection` / `#kioskPasswordsSection` / `#usersAdminSection` logic
- Invented Persian

---

## Architecture — S51-13 payment screen (`app.js`)

### Module state (new / extended)

| Symbol | Role |
| --- | --- |
| `lastPreviewToken` | `string\|null` — latest token from GET bill / preview / 409 extras |
| `settleShortRemainderAsDebt` | `boolean` — default `false`; reset when group hidden |
| `lastShortRemainderToman` | `number` — from latest preview |
| `lastAllowWalletShortBalanceDebt` | `boolean` — from latest preview |
| `confirmBillInFlight` | `boolean` — busy-lock for `#confirmBtn` |
| `billPreviewFromResponse` | `boolean` or generation flag — suppress preview POST inside render-from-preview |

Keep existing `paymentDraft`, `billTarget`, `buffetOpenSaleId`, `lastBillCollectibleToman`.

### Preview / render

| Function | Responsibility |
| --- | --- |
| `storeBillPreviewMeta(bill)` | Read `previewToken`, `shortRemainderToman`, `allowWalletShortBalanceDebt`, money fields into module state; update `lastBillCollectibleToman` |
| `refreshBillPreview` | Unchanged routes: session `POST …/sessions/{id}/bill/preview`, buffet `POST …/buffet-only/{id}/bill/preview`; on success call `renderBill` / `renderBuffetOnlyCheckoutBill` with **full** payload (fix buffet strip bug) |
| `renderBuffetOnlyCheckoutBill` | Pass through `previewToken`, `shortRemainderToman`, `allowWalletShortBalanceDebt`, money fields into `renderBill` / shared path |
| `renderBill` | Update `#billDetail` via `textContent`; call `storeBillPreviewMeta`; **never** call `refreshBillPreview` / `renderPaymentLines` in a way that posts preview (C4) — payment lines refresh is separate |
| `renderPaymentLines` | Rebuild `#paymentLines`; for each Wallet line, if `lastShortRemainderToman > 0`, append remainder group (**B1 A**); then if draft non-empty and call site is a **draft mutation**, at most one `refreshBillPreview` (not when re-rendering after preview) |
| `renderShortRemainderGroup(host, lineIdx)` | Label `باقی‌مانده: {n} تومان` (Persian digits + `٬`); radios `پرداخت نقد` / `نسیه` (**PC-2 B**); default cash; if `!lastAllowWalletShortBalanceDebt` disable نسیه + `aria-disabled` + helper `f11.help`; change handler sets `settleShortRemainderAsDebt` only — **0** preview POSTs preferred; must not loop |
| `fmtFaRemainder(n)` | Reuse existing Persian toman display helpers if present (`formatFaTomanDisplay` / `ss14FmtToman`) |

**U9 call graph:** Draft add/delete → `renderPaymentLines({ preview: true })` → ≤1 POST. Preview response → `renderBill` → `renderPaymentLines({ preview: false })` → 0 POST. Remainder radio → state only → 0 POST (unless review later requires 1; never infinite).

### Confirm + 409 (**C3**, **T5 A**, **PC-3 A**, **Q1**)

| Function | Responsibility |
| --- | --- |
| `confirmBillPayments()` | Busy-lock `#confirmBtn`; build `payments` as today; body `{ payments, previewToken: lastPreviewToken, settleShortRemainderAsDebt }`; session → `POST …/sessions/{id}/bill/confirm`; buffet → `POST …/buffet-only/{id}/confirm`; on success existing cleanup; finally clear busy |
| `handleStalePreview409(err)` | If `status===409` and `code==="stale_preview"` (or equivalent): show inline warning via `textContent` with exact `تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.`; apply extras `collectibleToman` / `roundingToman` / `unroundedPayableToman` / `previewToken` into UI + state; **then** exactly one `refreshBillPreview()` with current draft (**T5 A**); **do not** re-POST confirm; keep bill screen open |
| Warning host | Prefer a dedicated `#billStalePreviewWarn` (or reuse an existing bill-panel alert node) created/ensured in `app.js` / `index.html` — never `innerHTML` with server text |

Double-click: if `confirmBillInFlight` return immediately (0 second POST).

### Integration points (surgical)

| Site | Change |
| --- | --- |
| `#confirmBtn` onclick (~1620) | Replace body builder with `confirmBillPayments` |
| Wallet / cash / card / c2c add handlers | Keep draft push + `renderPaymentLines` preview once |
| Delete line | Single preview path (no duplicate POST) |
| `openBillScreen` / open bill / GET bill | `storeBillPreviewMeta` from GET response if token present |
| Buffet checkout render | Fix field pass-through |

Do **not** edit server bill services.

---

## Architecture — S51-14 manager forms (`app.js` + `index.html`)

### DOM (`index.html`, **T4 A**)

Immediately after `#mgrBirthdayBtn`:

```html
<button id="mgrRoundingBtn" type="button">رند کردن مبلغ</button>
<button id="mgrDiscountCapBtn" type="button">سقف مجموع تخفیف</button>
```

Role visibility: same pattern as other manager buttons (hidden panel for Operator via existing `managerPanel` / role refresh). Ensure **0** `GET /api/operator/settings/rounding` and **0** `GET /api/operator/members/settings/discount-cap` for Operator (do not prefetch on Operator login).

### F20 form (**C6**, **T2 A**, **T3 A**)

| Step | Detail |
| --- | --- |
| Open | Manager click → `GET /api/operator/settings/rounding` → `cpForm` |
| Fields | (1) checkbox `enabled` label/help locked; (2) money `stepToman` positive; (3) radios `direction` ids `Up`/`Down`, titles `رو به بالا`/`رو به پایین`, `hideId: true`, helper locked; (4) checkbox `applyToWallet`; (5) money `walletMinBillToman` allow 0; (6) checkbox `allowWalletShortBalanceDebt` |
| Deps | After `cpForm(...)` starts (sync microtask), `f20BindDeps(activePanel)`: on `enabled` false → disable fields 2–5 (`disabled` + `aria-disabled` on controls/wraps); on `applyToWallet` false (and enabled) → disable field 5; field 6 never disabled by 1–5; values not cleared; disabled fields skipped in client validation; PUT still sends last values for disabled fields |
| Submit | PUT body all six keys; `stepToman`/`walletMinBillToman` as JSON numbers; `direction` `Up`\|`Down`; booleans JSON true/false; busy via cpForm; toast `تنظیم رند کردن ذخیره شد.`; map `invalid_rounding` under step; `403`/`500` inline Persian via existing layer normalize |
| Cancel | 0 PUT |

### Discount-cap form (**C7**, **Q2**, **T1 A**)

| Step | Detail |
| --- | --- |
| Open | `GET /api/operator/members/settings/discount-cap` → prefill `maxCombinedPercent` |
| Field | `kind: "number"`, name `maxCombinedPercent`, label `حداکثر درصد تخفیف`, helper locked, suffix `٪`, `min: 0`, `max: 100`, errorMessages empty/format/tooLong/range locked |
| Submit | PUT same path with `{ maxCombinedPercent: <number> }`; toast `سقف مجموع تخفیف ذخیره شد.`; server `invalid_cap` inline |
| Operator | Button hidden/unusable; 0 GET |

Constants object `S51_14_COPY` / `F20_COPY` / `CAP_COPY` holding only locked strings.

---

## Architecture — O10 server (**C8**)

### `OperatorMemberControllers.cs`

```csharp
public sealed record DiscountCapBody(JsonElement MaxCombinedPercent);

[HttpPut("settings/discount-cap")]
public async Task<IActionResult> DiscountCap(DiscountCapBody body, CancellationToken ct)
{
    await wallet.UpdateCombinedDiscountCapAsync(body.MaxCombinedPercent, ct);
    return NoContent();
}
```

GET unchanged shape `{ maxCombinedPercent }` — service gains role check.

### `OperatorMemberServices.cs`

| Method | Change |
| --- | --- |
| `GetCombinedDiscountCapAsync` | Call `EnsureManager()` before load (Operator → 403) |
| `UpdateCombinedDiscountCapAsync` | Signature `JsonElement maxCombinedPercentEl`; `EnsureManager()`; parse via `OperatorStrictMoneyJson.ParseBirthdayPercent(el)` (strict int + `0..100` + `invalid_cap` message) **or** identical private helper; persist; audit `settings.discount_cap`; SaveChanges |

No edits to `MemberSettingsMapper` / Billing (already enforces stored cap).

---

## API contracts (consume / tighten)

### Rounding (consume only)

- `GET`/`PUT /api/operator/settings/rounding` — body/response: `enabled`, `stepToman`, `direction` (`Up`/`Down`), `applyToWallet`, `walletMinBillToman`, `allowWalletShortBalanceDebt`

### Discount-cap (**T1 A**)

- `GET`/`PUT /api/operator/members/settings/discount-cap`
- GET 200 `{ maxCombinedPercent: number }` — Manager/Owner only after C8
- PUT body `{ maxCombinedPercent: <JSON integer> }` → 204
- Reject `"50"`, `50.5`, bool, null, missing, `<0`, `>100` → 400 `invalid_cap`
- Operator → 403

### Bill confirm / preview (consume only — panel wiring)

- Preview POST returns token + short-remainder fields
- Confirm POST body includes `previewToken`, `settleShortRemainderAsDebt`
- 409 `stale_preview` extras: money + `previewToken`

---

## Test plan (C9)

Regex / source-text greps **never** count. Zero `Skip =`.

### jsdom — `Scripts/s51-13-*.mjs`

| Assert | Maps |
| --- | --- |
| Remainder group under wallet when `shortRemainderToman > 0` | C2, B1 A |
| Labels `پرداخت نقد` / `نسیه` / `باقی‌مانده: {n} تومان` | PC-2 B |
| Flag false → نسیه disabled + `f11.help`; cash selected | C2, B1 A, MI-04 |
| Confirm body includes `previewToken` + `settleShortRemainderAsDebt` (session + buffet) | C3, Q1, MI-02 |
| `409` → catalog warning text; extras applied; exactly one preview POST; no auto-confirm | C3, PC-3 A, T5 A, MI-03 |
| Confirm busy-lock → single POST | C3 |
| Draft add/delete ≤1 preview; renderBill from preview → 0; radio flip no loop | C4, MI-01 |
| XSS: warning / amounts via textContent | C5, MI-11 |
| Buffet pass-through of preview meta | Q1 |

### jsdom — `Scripts/s51-14-*.mjs`

| Assert | Maps |
| --- | --- |
| Buttons after `mgrBirthdayBtn`; Operator hidden + 0 GETs | C6/C7, T4 A, MI-06 |
| F20 prefill + PUT numeric types + all 6 fields + `Up`/`Down` | C6, T3 A, MI-05 |
| F20 deps disable rows 2–5 / row 5; row 6 active; toast saved | C6 / Ui/Ux |
| Discount-cap prefill + number payload + locked copy + toast | C7, Q2, MI-07 |
| Inline server errors; cp Back/busy; no `cp-layer.js` file change | C5, T2 A |
| PLL / kioskpw / users sections untouched when exercised | MI-12 |

### Server — `S51_14_DiscountCapTests.cs`

| Assert | Maps |
| --- | --- |
| Operator GET/PUT → 403 | C8, MI-08 |
| Reject `"50"`, `50.5`, `-1`, `101`, `null`, missing | C8, MI-09 |
| Accept `0` and `100`; persist; audit action | C8 |
| Cap update enforced on member bill discounts | C8, MI-10 |
| Paths under `/api/operator/members/settings/discount-cap` | T1 A |

### Playwright — `S51_13_14_PaymentAndSettingsE2eTests.cs`

| Assert | Maps |
| --- | --- |
| Manager saves F20 + discount-cap; reload/GET reflects | C9 |
| Operator settles short remainder cash vs debt | C2/C9 |
| Trigger `409` path → warning + recompute + confirm succeeds once | C3/C9 |
| Zero preview loop during flow | C4/C9 |

---

## Candidate mutants (for **review** to lock before implement)

| ID | Intent (maps MI) | Suggested kill |
| --- | --- | --- |
| M-U9-RENDER | `renderBill` calls `refreshBillPreview` (MI-01) | s51-13 network counter |
| M-CONFIRM-OMIT | Omit token or settle flag (MI-02) | confirm body assert |
| M-409-AUTO | Auto-confirm or skip warn/refresh (MI-03) | 409 sequence |
| M-DEBT-ENABLE | نسیه enabled when flag false / default debt (MI-04) | remainder UI |
| M-F20-STRING | String money / missing field (MI-05) | F20 PUT spy |
| M-OP-GET | Operator sees buttons or GETs (MI-06) | role tests |
| M-CAP-CLIENT | Cap allows out of range / string (MI-07) | s51-14 form |
| M-CAP-ROLE | GET/PUT without EnsureManager (MI-08) | S51_14_DiscountCapTests |
| M-CAP-STRICT | Accept `"50"` / `50.5` (MI-09) | same |
| M-CAP-ENFORCE | Cap not applied on bill (MI-10) | enforcement test |
| M-XSS | `innerHTML` on warning/errors (MI-11) | jsdom XSS |
| M-REGRESS-ADMIN | Break PLL/kioskpw/users (MI-12) | coexistence assert |
| M-CP-LAYER | Edit `cp-layer.js` (T2 A) | diff allow-list |
| M-BILL-SVC | Edit bill/Billing files | diff allow-list |
| M-409-TWO-PREVIEW | T5 issues >1 preview POST | network counter |
| M-DIR-LOWER | Submit `up`/`down` only / break GET prefill (T3 A) | F20 wire assert |

**Explicit note:** Stage 3 does not start until (1) review locks mutants, (2) develop writes `APPROVED: implement specs/019-s51-13-14-financial-panel-settings`.

---

## Project structure (this feature)

```text
specs/019-s51-13-14-financial-panel-settings/
├── spec.md
├── clarify-questions.md
├── plan.md                 # this file
├── tasks.md
└── analyze.md

# Later implement (not this commit):
src/GameClub.Server/wwwroot/operator/{app.js,index.html}   # NOT cp-layer.js
src/GameClub.Server/Controllers/OperatorMemberControllers.cs
src/GameClub.Server/Operator/OperatorMemberServices.cs
tests/GameClub.Server.Tests/Scripts/s51-13-*.mjs
tests/GameClub.Server.Tests/Scripts/s51-14-*.mjs
tests/GameClub.Server.Tests/S51_13_*JsTests.cs
tests/GameClub.Server.Tests/S51_14_*JsTests.cs
tests/GameClub.Server.Tests/S51_14_DiscountCapTests.cs
tests/GameClub.Server.Tests/S51_13_14_PaymentAndSettingsE2eTests.cs
```

## Complexity tracking

| Topic | Why needed | Simpler rejected |
| --- | --- | --- |
| F20 deps binder in `app.js` | Ui/Ux disable-not-hide without `cp-layer` edits (**T2 A**) | Editing cp-layer for switch/`disabledWhen` — forbidden |
| T5 extras + preview | 409 extras lack short-remainder fields | Extras-only would break C2 controls |

## Stop

**HARD STOP.** Do not implement. Do not push. Do not open a PR. Await review mutant lock + `APPROVED: implement specs/019-s51-13-14-financial-panel-settings`.
