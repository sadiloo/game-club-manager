# Feature Specification: S51-13 + S51-14 Financial panel settings (payment-screen UI + F20 rounding form + discount-cap)

**Feature Branch**: `cursor/s51-13-14-financial-panel-settings` (git); SpecKit dir `specs/019-s51-13-14-financial-panel-settings`

**Created**: 2026-12-19

**Status**: Clarify locked (B1, Q2/PC-1, PC-2, PC-3, T1–T5). **Plan + tasks + analyze written** — **HARD STOP** before `/speckit.implement`. Do **not** edit `src/**` or `tests/**` this stage. Do **not** `git push`. Do **not** open, close, or merge any PR. Implement waits for review mutant lock + `APPROVED: implement specs/019-s51-13-14-financial-panel-settings`.

**Input**: S51-13 + S51-14 Stage 2 — Record clarifications + `/speckit.plan` + `/speckit.tasks` + `/speckit.analyze` ONLY (STOP before `implement`)

**Product / copy**: Artifacts English except operator-visible Persian locked in § Clarifications / § Locked Persian / Ui/Ux v2.8 (`set.round.*`, F05) / catalog reuse (`stale_preview`, `invalid_cap`). **Invented Persian = defect.**

**Base commit**: `0e4941e2cb08e14a3e29c423840c3a083423ae45` (`main`, verified at Stage 1)

**Criteria source**: LOCK `/cursor/stores/bot/s51-13-14/criteria.md` (sha256 `3e78a9a181e3f8f1d8d93c44692b18f2e792295db73eb73b061f91b378f6f0f1`) — **C1..C10 + MI-01..MI-12** verbatim.

**Pinned Ui/Ux**: `/cursor/stores/bot/s51-13-14/spec-mvp-inpage-forms.md` **v2.8** (sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`) — F05, F20, §5.6الف, §5.7, §11.

**Scope source**: Brief Strict File Fence + criteria §0 / §1 + Stage 2 locks (**T2 A** → zero `cp-layer.js`). Lane 1 (`018-*`) parallel — zero Billing overlap.

**Related (read-only on base)**: S51-09/S51-11 rounding + previewToken; S51-04 `cp-layer` (consume only); S51-06 payment drafts; S51-07 member settings forms. Concrete mutants locked after plan review, before implement.

---

## Goal

Ship one combined Lane 2 slice that (1) completes the operator **payment screen** for short-wallet remainder choice, `previewToken` forwarding, and `409 stale_preview` warn+recompute without auto-confirm / without preview loops (**S51-13**), and (2) adds Manager/Owner **F20 rounding** + **discount-cap** in-page settings forms plus `O10` strict discount-cap server validation (**S51-14**) — against already-merged server rounding/bill contracts, touching only the Lane 2 fence — proven by jsdom selftests, `S51_14_DiscountCapTests`, and Playwright E2E.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — Stage 1 on `0e4941e2cb08e14a3e29c423840c3a083423ae45`; branch `cursor/s51-13-14-financial-panel-settings` |
| Criteria / Ui/Ux hashes | **PASS** — as pinned above |
| Feature dir | **PASS** — `specs/019-s51-13-14-financial-panel-settings` |
| Stage 2 brief | **PASS** — `/cursor/stores/bot/s51-13-14/stage2-plan-tasks.md` sha256 `f3d70fb607a9b8dabe584acf9342444d045efb2cf80ec556d26ed8c22796c574` |
| Goal already met? | **NO** — see ground truth (Stage 1); locks close open slots only |

### Observed `main` (`0e4941e2`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Session bill preview returns `previewToken`, `shortRemainderToman`, `allowWalletShortBalanceDebt`, money fields | `OperatorBillService.cs` preview payload |
| Session + buffet-only confirm accept `PreviewToken` + `SettleShortRemainderAsDebt`; stale → `409` `stale_preview` + extras | `ConfirmRequest`; `StalePreviewException`; buffet confirm |
| Buffet-only confirm route | `POST /api/operator/buffet-only/{openSaleId}/confirm` |
| Panel confirm body today | `{ payments }` only — no token/flag; no `409` path; no confirm busy-lock |
| Short-remainder UI | Absent in `renderPaymentLines` |
| `U9` risk | `renderPaymentLines` → preview → render; buffet helper drops preview/short-remainder fields |
| F20 API | `GET`/`PUT /api/operator/settings/rounding` merged; no panel form |
| Discount-cap API | `GET`/`PUT /api/operator/members/settings/discount-cap` (**T1 A**) |
| O10 gaps | plain `int` body; GET lacks `EnsureManager()`; PUT range only (not strict JSON) |
| `#managerPanel` | No F20 / discount-cap buttons yet |
| `cp-layer` | checkbox + radios + money exist; **T2 A** → zero edits |

---

## Settled PO decisions (do **not** re-ask)

| ID | Decision | Effect |
| --- | --- | --- |
| **Q1** | `previewToken` + `409` warn+recompute (no auto-confirm) for **both** session and buffet-only | S51-13 both targets |
| **Q3** | Single combined Lane 2 PR | One implement PR later |
| Brief fence | Zero Lane 1 / Billing / migration / CI / `package*.json` | Allow-list below |
| **T2 A** | Zero `cp-layer.js` | F20 via checkbox + radios + money in `app.js` / `index.html` only |

---

## Clarifications

### Stage 1 (brief) — Q1, Q3

| ID | Answer | Source |
| --- | --- | --- |
| Q1 | Both session + buffet-only | Brief / owner |
| Q3 | Single combined Lane 2 PR | Brief / owner (`t1758s6900`) |

### Stage 2 locked answers — **2026-12-20 01:24 Tehran**, message id **`ask-f22wwj`**

#### BUSINESS

| ID | Answer | Ruling (verbatim intent) |
| --- | --- | --- |
| **B1 = A** | **C2 wins** | Whenever `shortRemainderToman > 0`, show the short-remainder group; when `allowWalletShortBalanceDebt === false`, keep «نسیه» disabled (`aria-disabled`), «پرداخت نقد» selected (`settleShortRemainderAsDebt = false`), and display `f11.help` under the group. |

#### PERSIAN UI COPY

| ID | Answer | Locked string(s) / ruling |
| --- | --- | --- |
| **Q2 / PC-1 = A** | Locked by Ui/Ux, **2026-12-20 01:16 Tehran** | See § Locked Persian — Discount-cap. Server `400` keeps catalog `invalid_cap`. |
| **PC-2 = B** | Cash = `پرداخت نقد`; debt = `نسیه`; group = `باقی‌مانده: {n} تومان` | Ui/Ux v2.8 F05 verbatim for cash + group; `f05.short.debt` for debt |
| **PC-3 = A** | Reuse catalog `stale_preview` | Exact: `تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.` — refresh displayed amounts; no invented sentence; no auto-confirm |

#### TECHNICAL (**بن**)

| ID | Answer | Ruling (verbatim intent) |
| --- | --- | --- |
| **T1 = A** | Existing members path | Panel + tests use `GET`/`PUT /api/operator/members/settings/discount-cap` (no route move) |
| **T2 = A** | Zero `cp-layer.js` | Build F20 in `app.js` / `index.html` using existing `checkbox` + `radios` + money fields only |
| **T3 = A** | PascalCase wire | Canonical `Up` / `Down` on the wire; UI labels `رو به بالا` / `رو به پایین` |
| **T4 = A** | Mount after birthday | Insert `رند کردن مبلغ` then `سقف مجموع تخفیف` immediately after `mgrBirthdayBtn` inside `#managerPanel`; leave dynamic `#pllIpLocksSection`, `#kioskPasswordsSection`, `#usersAdminSection` untouched |
| **T5 = A** | Extras then one preview | On `409`, show warning, apply money + `previewToken` from extras, then always issue one `POST …/bill/preview` with current `paymentDraft` to refresh short-remainder controls (no auto-confirm; U9: ≤1 preview POST per trigger) |

Open slots: **none**. No `[NEEDS CLARIFICATION]` remain.

---

## Scope allow-list (later implement)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/app.js` | S51-13 payment UI + S51-14 forms (**T2 A**) |
| `src/GameClub.Server/wwwroot/operator/index.html` | Buttons after `mgrBirthdayBtn` (**T4 A**) + minimal CSS |
| `src/GameClub.Server/Controllers/OperatorMemberControllers.cs` | `DiscountCapBody` → `JsonElement` (C8) |
| `src/GameClub.Server/Operator/OperatorMemberServices.cs` | GET `EnsureManager()`; strict parse (C8) |
| `tests/GameClub.Server.Tests/Scripts/s51-13-*.mjs`, `s51-14-*.mjs` + xUnit wrappers | Real-DOM jsdom (C9) |
| `tests/GameClub.Server.Tests/S51_14_DiscountCapTests.cs` | Server strict/role/enforcement (C9) |
| `tests/GameClub.Server.Tests/S51_13_14_PaymentAndSettingsE2eTests.cs` | Playwright; **new file** (C1/C9) |
| `specs/019-s51-13-14-financial-panel-settings/**` | Spec artifacts |

### Forbidden

- **ZERO** `cp-layer.js` (**T2 A**)
- `src/GameClub.Billing/**`
- `OperatorBillService.cs`, `MemberBillComposer.cs`, `OperatorBuffetServices.cs`, `CounterPaymentRecording.cs`, `OperatorControllers.cs`
- `OperatorRoundingSettingsController.cs`, `RoundingSettingsService.cs` (consume only)
- EF migrations, `.github/**`, `package*.json`
- Existing `#pllIpLocksSection` / `#kioskPasswordsSection` / `#usersAdminSection` logic
- `OperatorPanelE2eTests.cs`
- Invented Persian copy

### Hard rules for later implement

- **LOCK C1–C10** + Stage 2 locks are GO; open slots filled only.
- **Anti-SEC-U1**: `textContent` / `createTextNode` only.
- **Anti-U9**: render-from-preview never re-enters `refreshBillPreview` in a loop; ≤1 preview POST per draft mutation / per T5 trigger; 0 when draft empty.
- **No silent auto-confirm** on `409`.
- **R2a TDD / R2b DDD**: discount-cap parse/role in service; red→green; never skip/loosen.
- **Invented Persian = defect.**

---

## GO criteria (LOCK — VERBATIM)

Source: `/cursor/stores/bot/s51-13-14/criteria.md` sha256 `3e78a9a181e3f8f1d8d93c44692b18f2e792295db73eb73b061f91b378f6f0f1`

### C1 — Allowed & Forbidden Paths

- **Allowed:** `src/GameClub.Server/wwwroot/operator/{app.js,index.html}`, `src/GameClub.Server/Controllers/OperatorMemberControllers.cs`, `src/GameClub.Server/Operator/OperatorMemberServices.cs`, `tests/GameClub.Server.Tests/**`, `specs/<s51-13-14-dir>/**`.
- **Forbidden (0 edits):** `src/GameClub.Billing/**`, `src/GameClub.Server/Operator/OperatorBillService.cs`, `OperatorRoundingSettingsController.cs`, `RoundingSettingsService.cs`, EF migrations, `.github/**`, `package*.json`, existing `#pllIpLocksSection` / `#kioskPasswordsSection` / `#usersAdminSection` logic, and existing `OperatorPanelE2eTests.cs`.

*(Stage 2 **T2 A** reinforces zero `cp-layer.js` even though brief Stage 1 fence mentioned `wwwroot/operator/**`.)*

### C2 — Short-Wallet Remainder Choice (Cash vs Debt, Strictly Server-Flag Gated)

- When the latest bill preview reports `shortRemainderToman > 0` for a wallet draft line, display the F05 remainder choice group («نقد» vs «نسیه») directly under the wallet draft line, defaulting to **«نقد»** (`settleShortRemainderAsDebt = false`).
- **Strict server-flag gate (spec F05):** UI must **never** recompute debt floor, PC rules, or remainder thresholds locally. Enable/disable the «نسیه» option strictly from the server flag `allowWalletShortBalanceDebt`.
- When `allowWalletShortBalanceDebt === false`, «نسیه» is disabled (`disabled` / `aria-disabled="true"`), «نقد» stays selected (`settleShortRemainderAsDebt = false`), and the existing `f11.help` text («خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز.») is shown under the group.
- When `shortRemainderToman <= 0` or the wallet draft line is removed, hide the remainder choice group and reset `settleShortRemainderAsDebt = false`.

*(Amended by locks: **B1 A** — always show group when `shortRemainderToman > 0` even if debt flag false. **PC-2 B** — cash option label displayed as `پرداخت نقد`.)*

### C3 — `previewToken` Forwarding & `409` Settings-Changed Warning + Recompute

- Store the latest `previewToken` returned by `GET /bill` / `POST /bill/preview` (for both session bills and buffet-only bills if applicable) and forward `{ payments, previewToken, settleShortRemainderAsDebt }` on `POST /api/operator/sessions/{sessionId}/bill/confirm`.
- On `409 Conflict` (stale preview / rounding settings changed):
  - Do **not** silently auto-confirm.
  - Display a clear Persian inline warning that rounding/bill settings changed and the payable was recomputed.
  - Recompute/refresh the bill preview (updating `collectibleToman`, `roundingToman`, `previewToken`, and short-remainder controls) so the operator explicitly reviews the updated amount and clicks confirm again.
- Enforce busy-lock on confirm so double-clicking cannot fire duplicate `POST /bill/confirm`.

*(Settled **Q1** + **PC-3 A** + **T5 A**: buffet-only same contract; warning text = catalog `stale_preview`; apply extras then one preview POST.)*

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

*(Locks: **T2 A** checkbox+radios+money; **T3 A** wire `Up`/`Down`; **T4 A** button after `mgrBirthdayBtn`.)*

### C7 — Discount-Cap Form (Manager/Owner Only)

- Mounted as a `#managerPanel` button («سقف تخفیف» / locked Ui/Ux label) visible only to `Manager`/`Owner` (0 `GET /api/operator/settings/discount-cap` calls for `Operator`).
- Opens a `cpForm` prefilled from `GET /api/operator/settings/discount-cap` (`maxCombinedPercent`), validates integer `0..100` client-side, submits `PUT /api/operator/settings/discount-cap` with `typeof maxCombinedPercent === "number"`, busy-locked, closes with Toast Success on `204`, and surfaces server errors inline in Persian inside the sheet.

*(Locks: **Q2/PC-1 A** exact labels; **T1 A** real path `/api/operator/members/settings/discount-cap`; **T4 A** button after F20.)*

### C8 — `O10` Discount-Cap Server Validation & Enforcement (DDD + TDD)

- **Role gate:** Both `GET /api/operator/settings/discount-cap` and `PUT /api/operator/settings/discount-cap` enforce `EnsureManager()` in `OperatorMemberServices.cs` (domain/service layer, not controller) → `403 Forbidden` for `Operator`.
- **Strict JSON & bounds validation:** `DiscountCapBody` accepts `JsonElement MaxCombinedPercent` (and validates strict integer JSON via `OperatorMoneyValidation` / strict parser in `OperatorMemberServices.cs`):
  - Rejects non-integer strings (`"50"`), booleans, `null`, decimals (`50.5`), missing field, negative values (`< 0`), and values `> 100` (and any money bound `> MaxToman` if applicable) with `400 Bad Request` + Persian error message.
  - Accepts valid integers `0..100` inclusive, persists `settings.MaxCombinedDiscountPercent`, and writes audit entry `settings.discount_cap`.
- **Enforced on discount apply:** Integration test proves that updating the combined discount cap via `PUT /api/operator/settings/discount-cap` is immediately enforced when calculating a member bill with combined level + birthday discounts (via `MemberSettingsMapper` → `DiscountPolicy`).

*(HTTP assertions in tests use **T1 A** members path; criteria path text is shorthand.)*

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

1. **Given** preview `shortRemainderToman > 0` and `allowWalletShortBalanceDebt === true`, **When** the wallet draft line is shown, **Then** the remainder group appears under it with `پرداخت نقد` selected and `نسیه` enabled (**PC-2 B**).
2. **Given** `allowWalletShortBalanceDebt === false` and `shortRemainderToman > 0`, **When** the group is shown (**B1 A**), **Then** `نسیه` is disabled, `پرداخت نقد` stays selected, and `f11.help` is shown.
3. **Given** a stale `previewToken`, **When** confirm is clicked, **Then** `409` shows catalog `stale_preview` (**PC-3 A**), extras apply then one preview POST (**T5 A**), and **no** second confirm fires automatically; busy-lock prevents double POST.
4. **Given** draft mutations, **When** lines are added/removed or remainder radio toggled, **Then** ≤1 preview POST per mutation and render-from-preview causes 0 recursive preview POSTs.

---

### User Story 2 — Manager F20 rounding settings (Priority: P1)

Manager/Owner opens «رند کردن مبلغ», prefills six fields from `GET …/settings/rounding`, edits, and saves via `PUT` with numeric JSON types and direction `Up`/`Down`; Operator never sees the button and never GETs.

**Why this priority**: Exposes already-merged O13 settings; drives S51-13 remainder flag.

**Independent Test**: jsdom form submit/prefill/errors/role; Playwright manager save.

**Acceptance Scenarios**:

1. **Given** Manager, **When** F20 opens, **Then** all six fields match GET and use locked `set.round.*` copy; wire direction `Up`/`Down` (**T3 A**).
2. **Given** valid edits, **When** Save succeeds, **Then** toast `set.round.saved`, sheet closes, busy-lock held during PUT.
3. **Given** Operator, **When** manager panel refreshes, **Then** F20 button absent and 0 rounding GETs.

---

### User Story 3 — Discount-cap form + O10 server (Priority: P1)

Manager/Owner edits combined discount cap `0..100` via locked «سقف مجموع تخفیف» form; server rejects non-strict JSON and Operator GETs/PUTs with 403; new cap applies on member bill discounts.

**Why this priority**: Closes `O10` gap with locked Persian (**Q2/PC-1 A**).

**Independent Test**: `S51_14_DiscountCapTests` + jsdom form + Playwright.

**Acceptance Scenarios**:

1. **Given** Manager, **When** PUT sends integer `0` or `100` to `/api/operator/members/settings/discount-cap` (**T1 A**), **Then** `204`, audit `settings.discount_cap`, GET returns the value; toast `سقف مجموع تخفیف ذخیره شد.`
2. **Given** `"50"` / `50.5` / `-1` / `101` / `null`, **When** PUT, **Then** `400` + catalog `invalid_cap` and nothing stored.
3. **Given** Operator, **When** GET or PUT discount-cap, **Then** `403`.
4. **Given** cap lowered via PUT, **When** a member bill applies level+birthday discounts, **Then** combined discount respects the new cap.

---

### Edge Cases

- Wallet line removed or `shortRemainderToman <= 0` → hide group; reset `settleShortRemainderAsDebt = false`.
- Remainder radio change must not loop preview (C4); 0 preview POSTs preferred when only the flag flips (local state); never infinite.
- F20: `enabled === false` disables dependent fields per Ui/Ux F20 (rows 2–5 disabled, values retained); row 6 always active — implemented in `app.js` without `cp-layer.js` edits (**T2 A**).
- F20: `applyToWallet === false` disables `walletMinBillToman` while enabled.
- `walletMinBillToman === 0` allowed; `stepToman` must be positive.
- Confirm with empty payments / zero collectible keeps existing panel total rules; still forwards `previewToken` + `settleShortRemainderAsDebt` when a preview token is held.
- Buffet-only confirm uses `…/buffet-only/{id}/confirm` with the same token/flag/`409` contract (Q1).

---

## Locked Persian copy (verbatim — zero invention)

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
| Money empty | مبلغ را وارد کنید. |
| Money format | مبلغ درست نیست؛ فقط رقم بنویسید. |
| Money leading zero | مبلغ نباید با صفر شروع شود. |
| Money too long | مبلغ نباید بیشتر از ۱۵ رقم باشد. |
| Money positive (step) | مبلغ باید عدد صحیح مثبت باشد. |
| `invalid_rounding` field map | مبلغ باید عدد صحیح مثبت باشد. |
| Generic server | کار انجام نشد. دوباره تلاش کنید. |

### F05 short-remainder (**PC-2 B**, **B1 A**)

| Key | Exact string |
| --- | --- |
| Group label | باقی‌مانده: {n} تومان |
| Cash option | پرداخت نقد |
| Debt option | نسیه |
| `f11.help` (when debt disabled) | خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز. |

`{n}` formatted with Persian digits + thousands `٬` (Ui/Ux §0.2).

### Discount-cap (**Q2 / PC-1 A** — Ui/Ux 2026-12-20 01:16 Tehran)

| Key | Exact string |
| --- | --- |
| Trigger button | سقف مجموع تخفیف |
| Sheet title | سقف مجموع تخفیف |
| Field label | حداکثر درصد تخفیف |
| Field helper | سقف جمع تخفیف سطح و تولد؛ عددی از ۰ تا ۱۰۰. |
| Field suffix | ٪ |
| Empty | درصد را وارد کنید. |
| Format | عدد درست نیست؛ فقط رقم بنویسید. |
| Too long | عدد نباید بیشتر از ۱۵ رقم باشد. |
| Out of range | درصد باید بین ۰ و ۱۰۰ باشد. |
| Submit / cancel | ذخیره / انصراف |
| Success toast | سقف مجموع تخفیف ذخیره شد. |
| Server `400` `invalid_cap` | سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید. |

### `409` warning (**PC-3 A**)

| Key | Exact string |
| --- | --- |
| `stale_preview` | تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید. |

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Panel MUST implement C2–C5 payment-screen behaviour for session and buffet-only bills (Q1, B1 A, PC-2 B, PC-3 A, T5 A).
- **FR-002**: Panel MUST implement C6 F20 form with locked `set.round.*` copy, checkbox+radios+money (**T2 A**), wire `Up`/`Down` (**T3 A**), button after `mgrBirthdayBtn` (**T4 A**).
- **FR-003**: Panel MUST implement C7 discount-cap form with locked Q2 strings, path **T1 A**, button after F20 (**T4 A**).
- **FR-004**: Server MUST close O10 gaps per C8 on members discount-cap endpoints without touching Billing or bill services.
- **FR-005**: Tests MUST satisfy C9; mutant intents C10 locked by review before implement.
- **FR-006**: System MUST NOT invent Persian; only § Locked Persian + catalog reuse.

### Key Entities

- **Bill preview DTO**: `previewToken`, `shortRemainderToman`, `allowWalletShortBalanceDebt`, `collectibleToman`, `roundingToman`, `unroundedPayableToman`.
- **Confirm body**: `{ payments, previewToken, settleShortRemainderAsDebt }`.
- **Rounding settings DTO**: six F20 fields (API already).
- **Discount cap**: `maxCombinedPercent` integer `0..100`; audit `settings.discount_cap`.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: All C1–C10 behaviours have failing-then-passing behavioural tests (C9); 0 `Skip =`; 0 regex-as-proof.
- **SC-002**: Operator cannot open or fetch F20 / discount-cap settings (0 GETs); Manager can complete both forms with locked toasts.
- **SC-003**: Stale confirm never auto-succeeds; operator always re-reviews after `409` + T5 refresh.
- **SC-004**: Preview network counters prove anti-`U9` for draft add/delete and remainder radio.
- **SC-005**: Strict discount-cap JSON rejects `"50"` / `50.5` / out-of-range; `0`/`100` accept; enforcement visible on member bill discounts.
- **SC-006**: No regressions on PLL / kiosk passwords / users admin sections (MI-12).

---

## Assumptions

- Server rounding + previewToken contracts on this base remain the source of truth; this slice does not re-implement billing math.
- Buffet-only confirm route stays `…/buffet-only/{id}/confirm` while still carrying Q1 behaviour.
- Existing `cpToast` / `cpForm` busy / Back contracts from S51-04/07 are reused without editing `cp-layer.js`.
- Strict discount-cap parse reuses `OperatorStrictMoneyJson.ParseBirthdayPercent` (same `0..100` + `invalid_cap`) or an equivalent private wrapper calling the same rules — no new Persian.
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

## Out of scope / Not done this Stage 2

- `/speckit.implement`
- Any `src/**` or `tests/**` edits
- Push / PR
- Concrete mutant patches (await review lock)
- Lane 1 Billing work
