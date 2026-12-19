# Feature Specification: S51-13 + S51-14 Financial panel settings (payment-screen UI + F20 rounding form + discount-cap)

**Feature Branch**: `cursor/s51-13-14-financial-panel-settings` (git); SpecKit dir `specs/019-s51-13-14-financial-panel-settings`

**Created**: 2026-12-19

**Status**: Stage 1 draft — `/speckit.specify` + `/speckit.clarify` roster only. **HARD STOP** before `/speckit.plan`. Do **not** answer open questions in this file. Do **not** edit `src/**` or `tests/**`. Do **not** `git push`. Do **not** open, close, or merge any PR. Plan waits for clarify answers + coordinator approval.

**Input**: S51-13 + S51-14 Stage 1 Brief — `/speckit.specify` + `/speckit.clarify` ONLY (STOP before `plan`)

**Product / copy**: Artifacts English except operator-visible Persian locked from pinned Ui/Ux v2.8 (`set.round.*`, F05 short-remainder) / catalog reuse / § Clarifications after answers. **Invented Persian = defect.** Discount-cap form copy is **open** (`clarify-questions.md` Q2 / PC-*).

**Base commit**: `0e4941e2cb08e14a3e29c423840c3a083423ae45` (`main`, verified `git rev-parse HEAD`)

**Criteria source**: LOCK `/cursor/stores/bot/s51-13-14/criteria.md` (sha256 `3e78a9a181e3f8f1d8d93c44692b18f2e792295db73eb73b061f91b378f6f0f1`) — **C1..C10 + MI-01..MI-12** below are **verbatim**. Do not add, rewrite, or weaken. Anything new → clarify roster or (later) `follow-ups.md`.

**Pinned Ui/Ux**: `/cursor/stores/bot/s51-13-14/spec-mvp-inpage-forms.md` **v2.8** (sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`) — F05 short-wallet remainder, F20 rounding settings, §5.6الف, §5.7, §11 `set.round.*` / `f05.short.debt`.

**Scope source**: Brief Strict File Fence + criteria §0 / §1. Lane 1 (`S51-12 + S51-15` / `018-*`) runs in parallel — **zero** Billing / bill-service overlap.

**Related (read-only on base)**: Merged S51-09/S51-11 rounding + previewToken contracts; S51-04 `cp-layer`; S51-06 payment draft forms; S51-07 member settings forms. Concrete mutants locked after `plan` review, before implement.

---

## Goal

Ship one combined Lane 2 slice that (1) completes the operator **payment screen** for short-wallet remainder choice, `previewToken` forwarding, and `409 stale_preview` warn+recompute without auto-confirm / without preview loops (**S51-13**), and (2) adds Manager/Owner **F20 rounding** + **discount-cap** in-page settings forms plus `O10` strict discount-cap server validation (**S51-14**) — against already-merged server rounding/bill contracts, touching only the Lane 2 fence — proven by jsdom selftests, `S51_14_DiscountCapTests`, and Playwright E2E.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `0e4941e2cb08e14a3e29c423840c3a083423ae45`; branch `cursor/s51-13-14-financial-panel-settings` |
| Criteria hash | **PASS** — sha256 `3e78a9a181e3f8f1d8d93c44692b18f2e792295db73eb73b061f91b378f6f0f1` |
| Ui/Ux v2.8 hash | **PASS** — sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b` |
| Feature dir | **PASS** — NEW `specs/019-s51-13-14-financial-panel-settings` (Lane 1 uses `018-*`; zero `specs/` collision) |
| `.specify/` present | **PASS** — present (no edits this run) |
| Goal already met? | **NO** — see ground truth below |

### Observed `main` (`0e4941e2`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Session bill preview returns `previewToken`, `shortRemainderToman`, `allowWalletShortBalanceDebt`, money fields | `OperatorBillService.cs` preview payload (~934–966) |
| Session + buffet-only confirm accept `PreviewToken` + `SettleShortRemainderAsDebt`; stale → `409` `stale_preview` + extras | `ConfirmRequest` (`OperatorControllers.cs:275–278`); `StalePreviewException` (`OperatorBillService.cs:342–355`); buffet confirm (`OperatorControllers.cs:518–526`, `OperatorBuffetServices.cs:493–527`) |
| Buffet-only confirm route | `POST /api/operator/buffet-only/{openSaleId}/confirm` (not `…/bill/confirm`) |
| Panel confirm body today | `{ payments }` only — **no** `previewToken` / `settleShortRemainderAsDebt`; **no** `409` warn+recompute; **no** confirm busy-lock (`app.js` `#confirmBtn` ~1620–1650) |
| Short-remainder UI | **Absent** — `renderPaymentLines` shows method+amount+حذف only (`app.js:1294–1314`) |
| `U9` risk | `renderPaymentLines` → `refreshBillPreview` → `renderBill` / `renderBuffetOnlyCheckoutBill`; buffet helper currently **drops** preview/short-remainder fields when wrapping into `renderBill` (`app.js:340–357`) |
| F20 rounding API | `GET`/`PUT /api/operator/settings/rounding` already merged (`OperatorRoundingSettingsController.cs`); direction stored `"Up"`/`"Down"`; **no** panel button/form |
| Discount-cap API | `GET`/`PUT /api/operator/members/settings/discount-cap` (`OperatorMemberControllers.cs:154–164` under `[Route("api/operator/members")]`) — **not** `/api/operator/settings/discount-cap` |
| Discount-cap gaps (`O10`) | `DiscountCapBody(int MaxCombinedPercent)` plain int (vs `BirthdaySettingsBody` `JsonElement`); `UpdateCombinedDiscountCapAsync` has `EnsureManager()` + range `0..100` but **not** strict `JsonElement` integer parse; `GetCombinedDiscountCapAsync` has **no** `EnsureManager()` (`OperatorMemberServices.cs:701–718`) |
| `#managerPanel` | Has gift/opening/floor/ladder/birthday/… buttons; **no** «رند کردن مبلغ» / discount-cap button (`index.html:305–343`) |
| `cp-layer` field kinds | `money` / `number` / `text` / `textarea` / `select` / `jalaliDate` / `radios` / `checkbox` — **no** native switch or segmented control |
| Catalog `stale_preview` | «تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.» (`BillingExceptionUserMessages.cs:122–123`) |
| Catalog `invalid_cap` | «سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.» (`BillingExceptionUserMessages.cs:53`) |
| Discount enforcement path | `MemberSettingsMapper` → `DiscountPolicy(row.MaxCombinedDiscountPercent, …)` already wired (criteria §0) |

---

## Settled PO decisions (do **not** re-ask)

| ID | Decision | Effect |
| --- | --- | --- |
| **Q1** | `previewToken` + `409` warn+recompute (no auto-confirm) covers **both** session bills and buffet-only bills | S51-13 confirm/preview wiring for both targets |
| **Q3** | Single combined Lane 2 PR (`S51-13 + S51-14`) | One branch / one implement PR later; this Stage 1 does not open it |
| Brief fence | Zero overlap with Lane 1 Billing / `OperatorBillService` / migrations / CI / `package*.json` | Spec allow-list below |

Open slots: see `clarify-questions.md` (agent must **not** pick winners here).

---

## Clarifications

**Stage 1 roster only** — answers not written. Full options live in `clarify-questions.md`.

| ID | Topic | Category |
| --- | --- | --- |
| **Q2 / PC-1..** | Discount-cap Persian button / title / field / toast / client errors | PERSIAN UI COPY |
| **PC-2** | F05 cash-option label «نقد» (C2) vs «پرداخت نقد» (v2.8) | PERSIAN UI COPY |
| **PC-3** | `409` inline warning sentence (catalog vs new) | PERSIAN UI COPY |
| **B1** | When `allowWalletShortBalanceDebt === false` and `shortRemainderToman > 0`: C2 show disabled «نسیه» vs Ui/Ux hide group | BUSINESS |
| **T1** | Discount-cap HTTP path (`/members/settings/…` vs criteria shorthand `/settings/…`) | TECHNICAL |
| **T2** | F20 controls: extend `cp-layer` vs reuse checkbox/radios under C1 allow-list | TECHNICAL |
| **T3** | Direction JSON casing (`up`/`down` in C6 wording vs API `"Up"`/`"Down"`) | TECHNICAL |
| **T4** | `#managerPanel` mount order for F20 + discount-cap buttons | TECHNICAL |
| **T5** | `409` recompute: apply response extras vs forced `POST …/bill/preview` refresh | TECHNICAL |

No `[NEEDS CLARIFICATION]` may be closed by the coding agent before answers land.

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/app.js` | S51-13 payment UI + S51-14 manager forms (C1) |
| `src/GameClub.Server/wwwroot/operator/index.html` | Manager buttons / minimal CSS (C1) |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | **Only if** clarify **T2** authorizes; otherwise **zero** edits (tension with C1 brace `{app.js,index.html}` — see clarify) |
| `src/GameClub.Server/Controllers/OperatorMemberControllers.cs` | `DiscountCapBody` → strict `JsonElement` (C8) |
| `src/GameClub.Server/Operator/OperatorMemberServices.cs` | `EnsureManager()` on GET; strict int `0..100` parse (C8) |
| `tests/GameClub.Server.Tests/Scripts/s51-13-*.mjs`, `s51-14-*.mjs` + xUnit wrappers | Real-DOM jsdom (C9) |
| `tests/GameClub.Server.Tests/S51_14_DiscountCapTests.cs` | Server strict/role/enforcement (C9) |
| `tests/GameClub.Server.Tests/S51_13_14_PaymentAndSettingsE2eTests.cs` | Playwright; **new file** — do not edit `OperatorPanelE2eTests.cs` (C1/C9) |
| `specs/019-s51-13-14-financial-panel-settings/**` | This feature dir |

### Forbidden (0 edits in implement)

- `src/GameClub.Billing/**`
- `OperatorBillService.cs`, `MemberBillComposer.cs`, `OperatorBuffetServices.cs`, `CounterPaymentRecording.cs`, `OperatorControllers.cs`
- `OperatorRoundingSettingsController.cs`, `RoundingSettingsService.cs` (consume only)
- EF migrations, `.github/**`, `package*.json`
- Existing `#pllIpLocksSection` / `#kioskPasswordsSection` / `#usersAdminSection` logic
- `OperatorPanelE2eTests.cs`
- Invented Persian copy

### Hard rules for later implement

- **LOCK C1–C10** are the GO criteria; clarify fills open slots only.
- **Anti-SEC-U1**: dynamic text via `textContent` / `createTextNode` only — zero untrusted `innerHTML`.
- **Anti-U9**: `renderBill` / `renderBuffetOnlyCheckoutBill` never re-enter `refreshBillPreview` in a loop; ≤1 preview POST per draft mutation; 0 when draft empty.
- **No silent auto-confirm** on `409`.
- **R2a TDD / R2b DDD**: discount-cap parse/role in service; tests red→green; never skip/loosen.
- **Invented Persian = defect.**

---

## GO criteria (LOCK — VERBATIM)

Source: `/cursor/stores/bot/s51-13-14/criteria.md` sha256 `3e78a9a181e3f8f1d8d93c44692b18f2e792295db73eb73b061f91b378f6f0f1`

### C1 — Allowed & Forbidden Paths

- **Allowed:** `src/GameClub.Server/wwwroot/operator/{app.js,index.html}`, `src/GameClub.Server/Controllers/OperatorMemberControllers.cs`, `src/GameClub.Server/Operator/OperatorMemberServices.cs`, `tests/GameClub.Server.Tests/**`, `specs/<s51-13-14-dir>/**`.
- **Forbidden (0 edits):** `src/GameClub.Billing/**`, `src/GameClub.Server/Operator/OperatorBillService.cs`, `OperatorRoundingSettingsController.cs`, `RoundingSettingsService.cs`, EF migrations, `.github/**`, `package*.json`, existing `#pllIpLocksSection` / `#kioskPasswordsSection` / `#usersAdminSection` logic, and existing `OperatorPanelE2eTests.cs`.

### C2 — Short-Wallet Remainder Choice (Cash vs Debt, Strictly Server-Flag Gated)

- When the latest bill preview reports `shortRemainderToman > 0` for a wallet draft line, display the F05 remainder choice group («نقد» vs «نسیه») directly under the wallet draft line, defaulting to **«نقد»** (`settleShortRemainderAsDebt = false`).
- **Strict server-flag gate (spec F05):** UI must **never** recompute debt floor, PC rules, or remainder thresholds locally. Enable/disable the «نسیه» option strictly from the server flag `allowWalletShortBalanceDebt`.
- When `allowWalletShortBalanceDebt === false`, «نسیه» is disabled (`disabled` / `aria-disabled="true"`), «نقد» stays selected (`settleShortRemainderAsDebt = false`), and the existing `f11.help` text («خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز.») is shown under the group.
- When `shortRemainderToman <= 0` or the wallet draft line is removed, hide the remainder choice group and reset `settleShortRemainderAsDebt = false`.

### C3 — `previewToken` Forwarding & `409` Settings-Changed Warning + Recompute

- Store the latest `previewToken` returned by `GET /bill` / `POST /bill/preview` (for both session bills and buffet-only bills if applicable) and forward `{ payments, previewToken, settleShortRemainderAsDebt }` on `POST /api/operator/sessions/{sessionId}/bill/confirm`.
- On `409 Conflict` (stale preview / rounding settings changed):
  - Do **not** silently auto-confirm.
  - Display a clear Persian inline warning that rounding/bill settings changed and the payable was recomputed.
  - Recompute/refresh the bill preview (updating `collectibleToman`, `roundingToman`, `previewToken`, and short-remainder controls) so the operator explicitly reviews the updated amount and clicks confirm again.
- Enforce busy-lock on confirm so double-clicking cannot fire duplicate `POST /bill/confirm`.

*(Settled **Q1**: same `previewToken` + `409` behaviour for buffet-only confirm (`POST /api/operator/buffet-only/{openSaleId}/confirm`) as for session confirm.)*

### C4 — `U9` Zero Preview-Request Loop Guard

- Rendering a preview response (`renderBill` / `renderBuffetOnlyCheckoutBill`) must **never** re-trigger `refreshBillPreview()` recursively or in a loop.
- Adding, editing, or deleting a payment draft line triggers **at most 1** `POST …/bill/preview` request (and 0 preview requests when `paymentDraft.length === 0` or when `renderBill` runs from a preview response).
- Switching the short-wallet remainder radio («نقد» ↔ «نسیه») must not trigger an infinite preview loop.

### C5 — `cp-layer` Back Contract, Safe DOM & Responsive Layout

- Any in-page form/sheet honors the `cp-layer` Back/Esc/backdrop/Cancel contract (one Back closes one layer, never leaves `/operator/`, blocked while busy).
- **Anti-XSS (`SEC-U1`):** All dynamic text (errors, warnings, amounts, labels) rendered via `textContent`/`createTextNode` only; zero untrusted data in `innerHTML`.
- Clean layout at `390px` mobile viewport (44px touch targets, no horizontal overflow) and desktop.

### C6 — Rounding Settings Form (`F20` — Manager/Owner Only)

- Mounted as a `#managerPanel` button («رند کردن مبلغ») visible only to `Manager`/`Owner` (hidden/unusable for `Operator`, 0 `GET /api/operator/settings/rounding` calls for `Operator`).
- Opens a `cpForm` (`CP/Dialog` desktop, `CP/Bottom sheet` `< 600px`) prefilled from `GET /api/operator/settings/rounding` with all 6 F20 fields from `spec-mvp-inpage-forms.md` v2.8:
  1. `enabled` (toggle)
  2. `stepToman` (money/number)
  3. `direction` (select: `up` / `down` using locked `set.round.direction` / `.up` / `.down` copy)
  4. `applyToWallet` (toggle)
  5. `walletMinBillToman` (money)
  6. `allowWalletShortBalanceDebt` (toggle — short-wallet remainder debt option)
- Submits `PUT /api/operator/settings/rounding` with exact numeric JSON types (never strings for `stepToman` / `walletMinBillToman`), busy-locked, closes with Toast Success per spec §5.7, and surfaces server `400`/`403`/`500` errors inline in Persian inside the sheet.

### C7 — Discount-Cap Form (Manager/Owner Only)

- Mounted as a `#managerPanel` button («سقف تخفیف» / locked Ui/Ux label) visible only to `Manager`/`Owner` (0 `GET /api/operator/settings/discount-cap` calls for `Operator`).
- Opens a `cpForm` prefilled from `GET /api/operator/settings/discount-cap` (`maxCombinedPercent`), validates integer `0..100` client-side, submits `PUT /api/operator/settings/discount-cap` with `typeof maxCombinedPercent === "number"`, busy-locked, closes with Toast Success on `204`, and surfaces server errors inline in Persian inside the sheet.

*(HTTP path spelling vs main: open **T1**. Persian strings: open **Q2**.)*

### C8 — `O10` Discount-Cap Server Validation & Enforcement (DDD + TDD)

- **Role gate:** Both `GET /api/operator/settings/discount-cap` and `PUT /api/operator/settings/discount-cap` enforce `EnsureManager()` in `OperatorMemberServices.cs` (domain/service layer, not controller) → `403 Forbidden` for `Operator`.
- **Strict JSON & bounds validation:** `DiscountCapBody` accepts `JsonElement MaxCombinedPercent` (and validates strict integer JSON via `OperatorMoneyValidation` / strict parser in `OperatorMemberServices.cs`):
  - Rejects non-integer strings (`"50"`), booleans, `null`, decimals (`50.5`), missing field, negative values (`< 0`), and values `> 100` (and any money bound `> MaxToman` if applicable) with `400 Bad Request` + Persian error message.
  - Accepts valid integers `0..100` inclusive, persists `settings.MaxCombinedDiscountPercent`, and writes audit entry `settings.discount_cap`.
- **Enforced on discount apply:** Integration test proves that updating the combined discount cap via `PUT /api/operator/settings/discount-cap` is immediately enforced when calculating a member bill with combined level + birthday discounts (via `MemberSettingsMapper` → `DiscountPolicy`).

### C9 — Tests (0 `Skip =`, 0 Regex/Source-Text Proof)

- **Real-DOM `jsdom` selftests (`Scripts/s51-13-*.mjs`, `Scripts/s51-14-*.mjs` + xUnit wrappers):**
  - Network-request counter proving **`U9`** (≤ 1 `POST /bill/preview` per draft mutation; 0 recursive loops).
  - Short-wallet remainder radio gating strictly by `allowWalletShortBalanceDebt`, `previewToken` forwarded on confirm, `409` warning + recompute without auto-confirm.
  - `F20` rounding form & discount-cap form submit real payloads (`typeof number` for numeric fields), prefill from `GET`, inline server errors, `cp-layer` Back/busy contract, anti-XSS.
- **Server xUnit tests (`S51_14_DiscountCapTests.cs`):** `403` for `Operator` on `GET` & `PUT`, strict JSON rejection (`"50"`, `50.5`, `-1`, `101`, `null`), `0` and `100` boundary acceptance, and end-to-end enforcement on member bill discount apply.
- **Playwright Chromium E2E (`S51_13_14_PaymentAndSettingsE2eTests.cs`, 0 `Skip =`):** manager saves F20 rounding + discount-cap, operator settles short-wallet remainder (cash vs debt), triggers `409` settings-changed warning + recompute, and confirms updated bill with zero preview loop.

### C10 — High-Level Mutant Intents (Concrete Mutants Locked After `plan`, Before `implement`)

- `MI-01`: `U9` preview loop — `renderBill` re-triggers `refreshBillPreview()`.
- `MI-02`: Confirm omits `previewToken` or omits `settleShortRemainderAsDebt`.
- `MI-03`: `409` stale preview silently auto-confirms or fails to recompute/warn.
- `MI-04`: Short-wallet «نسیه» enabled when `allowWalletShortBalanceDebt === false`, or defaults to debt instead of cash.
- `MI-05`: `F20` form sends string instead of number for `stepToman`/`walletMinBillToman`, or omits any of the 6 fields.
- `MI-06`: `F20` or discount-cap button visible to `Operator` or fires `GET` for `Operator`.
- `MI-07`: Discount-cap form allows `< 0` or `> 100` or sends string instead of number.
- `MI-08`: `O10` server `GET` or `PUT /api/operator/settings/discount-cap` omits `EnsureManager()` (`403` bypassed for `Operator`).
- `MI-09`: `O10` server accepts string `"50"`, decimal `50.5`, `-1`, or `101`.
- `MI-10`: Discount-cap update not persisted or not enforced on member discount apply.
- `MI-11`: XSS via `innerHTML` on `409` warning or settings error banner.
- `MI-12`: Regression on `#pllIpLocksSection`, `#kioskPasswordsSection`, or `#usersAdminSection`.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Short-wallet remainder on payment screen (Priority: P1)

Operator settles a bill with a wallet line that leaves `shortRemainderToman > 0`. Under that wallet draft line, a cash-vs-debt choice appears, gated only by `allowWalletShortBalanceDebt`, defaulting to cash. Confirm sends `previewToken` and `settleShortRemainderAsDebt`. If settings changed, `409` warns and refreshes amounts; operator confirms again. No preview request loops.

**Why this priority**: Money integrity + closes `U9` / stale-preview defects on the live payment path.

**Independent Test**: jsdom + Playwright: wallet short remainder cash/debt; `409` path; network counters; buffet-only and session.

**Acceptance Scenarios**:

1. **Given** preview `shortRemainderToman > 0` and `allowWalletShortBalanceDebt === true`, **When** the wallet draft line is shown, **Then** the remainder group appears under it with cash selected and نسیه enabled.
2. **Given** `allowWalletShortBalanceDebt === false` and `shortRemainderToman > 0`, **When** the group is shown per **C2** (pending **B1** vs Ui/Ux hide), **Then** نسیه is disabled, cash stays selected, and `f11.help` is shown.
3. **Given** a stale `previewToken`, **When** confirm is clicked, **Then** `409` shows a Persian warning, preview fields refresh, and **no** second confirm fires automatically; busy-lock prevents double POST.
4. **Given** draft mutations, **When** lines are added/removed or remainder radio toggled, **Then** ≤1 preview POST per mutation and render-from-preview causes 0 recursive preview POSTs.

---

### User Story 2 — Manager F20 rounding settings (Priority: P1)

Manager/Owner opens «رند کردن مبلغ», prefills six fields from `GET …/settings/rounding`, edits, and saves via `PUT` with numeric JSON types; Operator never sees the button and never GETs.

**Why this priority**: Exposes already-merged O13 settings; drives S51-13 remainder flag.

**Independent Test**: jsdom form submit/prefill/errors/role; Playwright manager save.

**Acceptance Scenarios**:

1. **Given** Manager, **When** F20 opens, **Then** all six fields match GET and use locked `set.round.*` copy.
2. **Given** valid edits, **When** Save succeeds, **Then** toast `set.round.saved`, sheet closes, busy-lock held during PUT.
3. **Given** Operator, **When** manager panel refreshes, **Then** F20 button absent and 0 rounding GETs.

---

### User Story 3 — Discount-cap form + O10 server (Priority: P1)

Manager/Owner edits combined discount cap `0..100`; server rejects non-strict JSON and Operator GETs/PUTs with 403; new cap applies on member bill discounts.

**Why this priority**: Closes `O10` gap; UI depends on locked Persian (**Q2**).

**Independent Test**: `S51_14_DiscountCapTests` + jsdom form + Playwright.

**Acceptance Scenarios**:

1. **Given** Manager, **When** PUT sends integer `0` or `100`, **Then** `204`, audit `settings.discount_cap`, GET returns the value.
2. **Given** `"50"` / `50.5` / `-1` / `101` / `null`, **When** PUT, **Then** `400` + Persian `invalid_cap` (or locked equivalent) and nothing stored.
3. **Given** Operator, **When** GET or PUT discount-cap, **Then** `403`.
4. **Given** cap lowered via PUT, **When** a member bill applies level+birthday discounts, **Then** combined discount respects the new cap.

---

### Edge Cases

- Wallet line removed or `shortRemainderToman <= 0` → hide group; reset `settleShortRemainderAsDebt = false`.
- Remainder radio change must not loop preview (C4); whether it triggers 0 or 1 preview is implementation detail as long as no loop / C4 holds.
- F20: `enabled === false` disables dependent fields per Ui/Ux F20 (rows 2–5 disabled, values retained); row 6 always active.
- F20: `applyToWallet === false` disables `walletMinBillToman` while enabled.
- `walletMinBillToman === 0` allowed; `stepToman` must be positive.
- Confirm with empty payments / zero collectible keeps existing panel total rules; still forwards token/flags when a preview token exists (detail may follow plan once clarify closes).
- Buffet-only confirm uses its real route and the same token/flag/`409` contract (Q1).

---

## Locked Persian copy (verbatim where already final)

### F20 (`set.round.*`) — Ui/Ux v2.8 (بن ۲۰۲۶-۱۱-۲۳)

| Key | Exact string |
| --- | --- |
| `set.round.title` / button | رند کردن مبلغ |
| `set.round.enabled` label | رند کردن مبلغ فاکتور |
| `set.round.enabled` help | اگر روشن باشد، مبلغ قابل دریافت رند می‌شود. |
| `set.round.step` label | گام رند کردن (تومان) |
| `set.round.step` help | مبلغ به مضرب این عدد رند می‌شود، مثلاً ۵٬۰۰۰. |
| `set.round.direction` label | جهت رند کردن |
| `set.round.direction` help | رو به بالا مبلغ را بیشتر می‌کند و رو به پایین کمتر. |
| `set.round.direction.up` | رو به بالا |
| `set.round.direction.down` | رو به پایین |
| `set.round.wallet` label | رند کردن پرداخت از کیف پول |
| `set.round.wallet` help | اگر خاموش باشد، پرداخت از کیف پول رند نمی‌شود. |
| `set.round.walletBelow` label | رند نکردن پرداخت کیف پول کمتر از (تومان) |
| `set.round.walletBelow` help | پرداخت از کیف پول کمتر از این مبلغ رند نمی‌شود. |
| `set.round.debt` label | ثبت باقی‌مانده به‌صورت نسیه |
| `set.round.debt` help | اگر موجودی کیف پول کم باشد، اپراتور باقی‌مانده را نقد یا نسیه می‌گیرد. اگر خاموش باشد، باقی‌مانده فقط نقد است. |
| `set.round.saved` | تنظیم رند کردن ذخیره شد. |
| Primary / cancel | ذخیره / انصراف |
| Money empty / format / leading zero / too long / positive | `cp.err.*` / §4.2 locked strings (reuse; no invention) |
| `invalid_rounding` field map | مبلغ باید عدد صحیح مثبت باشد. (under step) |
| Generic server | کار انجام نشد. دوباره تلاش کنید. |

### F05 short-remainder (partial — label conflict open)

| Key | Exact string | Notes |
| --- | --- | --- |
| Group label pattern | باقی‌مانده: {n} تومان | v2.8; `{n}` Persian digits + `٬` |
| Debt option | نسیه | `f05.short.debt` |
| Cash option | **open PC-2** | C2 says «نقد»; v2.8 option ۱ «پرداخت نقد» |
| `f11.help` under disabled debt | خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز. | C2 / existing F11 |

### Discount-cap

**All operator-visible discount-cap form strings are open — see `clarify-questions.md` Q2.** Do not invent. Server catalog `invalid_cap` may be reused for API `400` if clarify accepts.

### `409` warning

Catalog `stale_preview` exists; whether the payment-screen inline warning reuses it or needs a distinct sentence is **PC-3**.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Panel MUST implement C2–C5 payment-screen behaviour for session and buffet-only bills (Q1).
- **FR-002**: Panel MUST implement C6 F20 form with locked `set.round.*` copy and numeric JSON PUT body matching server field names (`enabled`, `stepToman`, `direction`, `applyToWallet`, `walletMinBillToman`, `allowWalletShortBalanceDebt`).
- **FR-003**: Panel MUST implement C7 discount-cap form after Persian copy lock (Q2) and path lock (T1).
- **FR-004**: Server MUST close O10 gaps per C8 without touching Billing or bill services.
- **FR-005**: Tests MUST satisfy C9; mutant intents C10 remain high-level until plan review.
- **FR-006**: System MUST NOT invent Persian; open copy stays in clarify until locked.

### Key Entities

- **Bill preview DTO**: `previewToken`, `shortRemainderToman`, `allowWalletShortBalanceDebt`, `collectibleToman`, `roundingToman`, `unroundedPayableToman`.
- **Confirm body**: `{ payments, previewToken, settleShortRemainderAsDebt }`.
- **Rounding settings DTO**: six F20 fields (API already).
- **Discount cap**: `maxCombinedPercent` integer `0..100` on branch member settings; audit `settings.discount_cap`.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: All C1–C10 behaviours have failing-then-passing behavioural tests (C9); 0 `Skip =`; 0 regex-as-proof.
- **SC-002**: Operator cannot open or fetch F20 / discount-cap settings (0 GETs); Manager can complete both forms with toast success.
- **SC-003**: Stale confirm never auto-succeeds; operator always re-reviews after `409`.
- **SC-004**: Preview network counters prove anti-`U9` for draft add/delete and remainder radio.
- **SC-005**: Strict discount-cap JSON rejects `"50"` / `50.5` / out-of-range; `0`/`100` accept; enforcement visible on member bill discounts.
- **SC-006**: No regressions on PLL / kiosk passwords / users admin sections (MI-12).

---

## Assumptions

- Server rounding + previewToken contracts on this base remain the source of truth; this slice does not re-implement billing math.
- Buffet-only confirm route stays `…/buffet-only/{id}/confirm` while still carrying Q1 behaviour.
- Existing `cpToast` / `cpForm` busy / Back contracts from S51-04/07 are reused.
- `invalid_cap` / `stale_preview` / `invalid_rounding` / `forbidden` catalog Persian may be reused where clarify does not lock a different sentence.
- Concrete mutant needles are deferred to post-plan review (C10).

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 |
| D2 | C2 + C4 + C5 (payment UI) |
| D3 | C3 (token + 409 + busy) |
| D4 | C6 (F20) |
| D5 | C7 (discount-cap UI) |
| D6 | C8 (O10 server) |
| D7 | C9 + C10 |

---

## Out of scope / Not done this Stage 1

- `/speckit.plan`, `/speckit.tasks`, `/speckit.implement`
- Any `src/**` or `tests/**` edits
- Push / PR
- Answering clarify questions
- Concrete mutant patches
- Lane 1 Billing work
