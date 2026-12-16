# Feature Specification: S51-02 operator Persian server errors

**Feature Branch**: `cursor/forms-s51-02` (git); SpecKit dir `specs/004-forms-s51-02-errors`

**Created**: 2026-12-16

**Status**: Specify + clarify written; **STOP** — awaiting صادق (BUSINESS) and بن (TECHNICAL) answers in `clarify-questions.md`. Do not plan/tasks/implement until coordinator writes `APPROVED: implement specs/004-forms-s51-02-errors`.

**Input**: KERNEL-SK v1 Checkpoint v3 full — Forms S51-02 Persian server errors + mapping (specify + clarify ONLY)

**Product / copy**: Ui/Ux §11 (`spec-mvp-inpage-forms`) **not present** under `docs/specs/` on this SHA. Copy sources for this slice are therefore **PR #51 reference strings** (head `38b211667cc59227fd29e9f20702d1fba8c5ab0a`), pending clarify where PR #51 itself disagrees with itself. Artifacts English; UI `message` text Persian. Invented UI text = defect.

**Base commit**: `00474351355f74093fb5a590d81fdbd1ece9543b` (`origin/main`, verified `git ls-remote`)

**Criteria source**: LOCK-1 by بن 2026-12-16 07:20 — review-notes `S51-02-ERRORS.md` sha256 `eafcac7c90ae1a71ce343b9c9a0a1b9a6f8a2d0562228b06fa9bfb45b0c09032`. Criteria below are **verbatim**. Do not add, rewrite, or weaken. Anything new → FOLLOW-UP list only.

**Related (read-only)**: PR #51 (in-panel forms) head `38b21166`; panel-lock PR #68 merge `2e838c9e` on main; panel already shows server `message` (`wwwroot/operator/app.js:127`, untouched).

---

## Goal

Operator-facing errors on `/api/operator/*` become Persian via a **code → text mapping applied only in `ApiExceptionMiddleware`** (plus a new swappable catalog type under `src/GameClub.Server/Services/`). No money-service file is touched. Mapping logic is unit-testable without an HTTP host (R2a TDD / R2b DDD for the later implement run). Middleware **only maps**; it does not invent billing/lease rules.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA vs `origin/main` | **PASS** — `git ls-remote origin refs/heads/main` = `00474351355f74093fb5a590d81fdbd1ece9543b`; branch `cursor/forms-s51-02` created from that SHA |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| ApiMiddleware on main | **PASS** — `src/GameClub.Server/Middleware/ApiMiddleware.cs` 105 lines: catches `ApiException` + three `DbUpdateException` filters; **no** `BillingException` catch, **no** catch-all, **no** `ILogger` |
| Ui/Ux §11 in `docs/specs/` | **MISSING** — use PR #51 strings as copy reference (see § Copy sources) |
| Goal already met? | **NO** — operator responses still emit English `ex.Message` for most codes; uncaught `BillingException` is not mapped |

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/Middleware/ApiMiddleware.cs` | Map exceptions → JSON; logging rules per C3 |
| `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` (**new**) | Persian catalog entrypoint for billing codes (PR #51 name/path); part of **one** swappable code→text resource |
| One swappable Persian catalog (code → text) | May live in the file above and/or a sibling catalog type in the same Services folder if clarify chooses a split layout — still **one** swappable resource conceptually |
| `tests/GameClub.Server.Tests/**` | New/updated tests for C1–C4; catalog/mapper unit tests without HTTP host |
| `specs/004-forms-s51-02-errors/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- Any **money-service** file: `OperatorBillService`, `CounterPaymentRecording`, `Operator/KioskPcPrepaidService`, `SessionTransfer`, `SessionGameSupport`, `OperatorPaymentErrors` call sites (and adding/editing `OperatorPaymentErrors.cs`)
- `OperatorAuthService` / `LoginAttemptTracker` and **login text** (stay as on main)
- `PackageRemoval*` (must stay 59/59)
- `wwwroot/operator/app.js` except the **three** displayed sentences named in § Scope rulings before plan (panel already displays `message` elsewhere)
- `src/GameClub.Billing/**`, lease/package math
- Operator setting **"show error code next to message"** — صادق approved at 11:10 Tehran, t1585s6272 («۱. بله، پیش‌فرض خاموش (پیشنهاد من)»), default OFF; بن ruling 12:44 Tehran (t1593s6305): **not built in S51-02** — next separate slice immediately after; do **not** widen this slice / allow-list for it
- Changing API contracts the kiosk relies on beyond what C4 explicitly locks

### Hard rules for later implement (must remain true in this spec)

- **R2a TDD / R2b DDD**: catalog/mapper behaviour is testable without spinning an HTTP host; middleware only maps. Red→green per behaviour; never delete/skip/loosen tests to get green.
- **MONEY**: never touch money/billing/lease code; `PackageRemoval*` stays 59/59.
- **Invented UI text = defect.** Final Persian strings come from locked copy sources after clarify answers (verbatim msg id + time into § Clarifications later).

---

## GO criteria (LOCK-1 — VERBATIM)

Source: S51-02-ERRORS.md (بن 2026-12-16 07:20), sha256 `eafcac7c90ae1a71ce343b9c9a0a1b9a6f8a2d0562228b06fa9bfb45b0c09032`

C1 Uncaught BillingException on /api/operator/* -> 400 {code, Persian message}; never ex.Message; one test per code; unknown code -> generic Persian fallback with code preserved.

C2 Every operator-visible ApiException code on sweep list -> Persian text, status code and `code` unchanged; each Contains assert killed by a mutant.

C3 Client abort (OperationCanceledException with RequestAborted) not logged at Error, not written as 500; real unhandled exception still logged 500 with generic Persian text (no stack/ex.Message leak).

C4 /api/operator/auth response shape byte-for-byte unchanged; `error` key KEPT in all error responses (backward compatible for kiosk/other clients); no problem+json introduced.

C5 Diff contains no money-service files (CI-checkable via file list in review).

C6 Exact-SHA CI green (all 5 jobs) + review GO + QA GO.

- Mutants: app code only, locked after plan, before implement (not this run).

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 |
| D2 | C2 |
| D3 | C3 |
| D4 | C4 + C5 |
| D5 | C6 |

---

## Behaviour notes (non-criteria; must not weaken C1–C6)

### Response JSON shape (C4)

On main today, `ApiExceptionMiddleware` writes:

```json
{"error":"<code>","code":"<code>","message":"<text>", ...extras}
```

(`ApiMiddleware.cs:69–83`, `WriteConflictAsync` at `ApiMiddleware.cs:99–104`.)

- **Keep** the `error` key on **all** error responses (do **not** adopt PR #51's operator-only `{code,message}` shape that dropped `error`).
- **`/api/operator/auth/*`**: response shape **byte-for-byte** unchanged vs main (login/lock bodies stay as today; login text out of scope).
- No `application/problem+json`.

### C1 — uncaught `BillingException`

- Today: no catch → falls through as unhandled (would become C3 500 after catch-all lands).
- Required: on `/api/operator/*`, map to **HTTP 400**, body includes `code` (= `BillingException.Code`) and Persian `message` from the catalog; **never** `BillingException.Message`.
- One test per `BillingErrors` code (see § Billing codes).
- Unknown billing code → generic Persian fallback; **code preserved**.

### C2 — sweep list (definition)

**Definition (this spec):** the sweep list is the set of distinct `ApiException` **code** string literals thrown from `src/GameClub.Server/**/*.cs` **excluding** `src/GameClub.Server/Kiosk/**`, on base SHA `00474351`, **minus** auth-login-only codes that must remain byte-for-byte on `/api/operator/auth/*`.

**Excluded from sweep list (auth byte-for-byte / login text out of scope):**

| Code | Evidence |
| --- | --- |
| `invalid_login` | `Operator/OperatorAuthService.cs:213` |
| `login_locked` | `Operator/OperatorAuthService.cs:220` (message from `PanelLoginLockPolicy.FormatLockMessage`) |

**Included:** every other code in the table below (110 codes). Status HTTP and `code` field stay unchanged; only `message` becomes Persian via middleware mapping. Throw sites (including money-service files) are **not** edited (C5).

**Remapping path rule:** middleware applies catalog mapping for operator-visible errors on `/api/operator/*` **except** `/api/operator/auth/*` (C4). Non-operator paths are out of this slice's acceptance claims unless clarify extends them (FOLLOW-UP default: do not claim).

#### Sweep list table (evidence on main)

| Code | Evidence on main `00474351` | Message language at throw sites |
| --- | --- | --- |
| `already_closed` | `Operator/OperatorShiftCloseService.cs:273` | EN |
| `already_paused` | `Services/DomainServices.cs:722` | EN |
| `auth` | `Controllers/KioskControllers.cs:280` | EN |
| `awaiting_payment` | `Services/DomainServices.cs:717` | MIXED |
| `before_checkpoint` | `Services/DomainServices.cs:1013` | EN |
| `below_minimum` | `Operator/OperatorPrepaidService.cs:123` | EN |
| `bill_open` | `Operator/OperatorBillService.cs:421` | EN |
| `billing_error` | `Operator/OperatorPrepaidService.cs:111` | EN (expr message) |
| `catalog_busy` | `Operator/OperatorBuffetServices.cs:220` | EN |
| `checkpoint_in_future` | `Services/DomainServices.cs:820` | EN (expr message) |
| `client_start_time` | `Services/DomainServices.cs:566` | EN (expr message) |
| `closed` | `Operator/OperatorBuffetServices.cs:318` | MIXED |
| `command_id_required` | `Operator/WalletCommandSupport.cs:26` | EN |
| `command_id_reused` | `Operator/WalletCommandSupport.cs:70` | EN |
| `command_required` | `Controllers/OperatorControllers.cs:240` | MIXED |
| `correction_exceeds_balance` | `Operator/OperatorMemberWalletGiftCorrection.cs:285` | EN (expr message) |
| `correction_window_closed` | `Operator/OperatorMemberWalletGiftCorrection.cs:240` | FA |
| `description_required` | `Operator/OperatorMemberWalletGiftCorrection.cs:209` | EN |
| `duplicate_membership_code` | `Operator/OperatorCustomerService.cs:113` | EN |
| `duplicate_mobile` | `Operator/OperatorCustomerService.cs:106` | EN |
| `duplicate_name` | `Services/GameTariffService.cs:202` | FA |
| `duplicate_option` | `Services/GameTariffService.cs:306` | FA |
| `duplicate_station` | `Services/DomainServices.cs:72` | EN (interpolated) |
| `empty_sale` | `Operator/OperatorBuffetServices.cs:402` | EN |
| `explanation_required` | `Operator/OperatorShiftCloseService.cs:316` | EN |
| `forbidden` | `Operator/IncomeMonthDayTable.cs:54` | MIXED |
| `future_end` | `Services/DomainServices.cs:1008` | EN |
| `game_disabled` | `Services/GameTariffService.cs:109` | EN (interpolated) |
| `game_required` | `Services/GameTariffService.cs:101` | FA |
| `game_tariff_not_found` | `Services/GameTariffService.cs:77` | EN (interpolated) |
| `gift_already_spent` | `Operator/OperatorMemberWalletGiftCorrection.cs:310` | EN |
| `gift_cap_exceeded` | `Operator/OperatorMemberWalletGiftCorrection.cs:46` | EN (interpolated) |
| `gift_not_allowed_with_debt` | `Operator/OperatorMemberWalletGiftCorrection.cs:66` | EN (expr message) |
| `in_use` | `Services/GameTariffService.cs:271` | FA |
| `inactive` | `Services/DomainServices.cs:102` | EN |
| `insufficient_stock` | `Operator/OperatorBuffetServices.cs:234` | EN |
| `invalid_amount` | `Operator/OperatorMemberServices.cs:132` | EN |
| `invalid_cap` | `Operator/OperatorMemberServices.cs:690` | EN |
| `invalid_catalog` | `Operator/OperatorBuffetServices.cs:169` | EN |
| `invalid_client_ip` | `Operator/PanelLoginLockAdminService.cs:39` | EN |
| `invalid_float` | `Operator/OperatorShiftCloseService.cs:132` | EN |
| `invalid_floor` | `Operator/OperatorMemberServices.cs:655` | EN |
| `invalid_gift` | `Operator/OperatorMemberServices.cs:496` | EN |
| `invalid_ip_lock_settings` | `Operator/PanelLoginIpLockSettingsService.cs:52` | EN (interpolated) |
| `invalid_level` | `Operator/OperatorMemberServices.cs:545` | EN |
| `invalid_method` | `Operator/OperatorMemberServices.cs:140` | EN |
| `invalid_mobile` | `Operator/OperatorCustomerService.cs:101` | EN |
| `invalid_mode` | `Controllers/ApiControllers.cs:97` | MIXED |
| `invalid_money` | `Operator/OperatorBuffetServices.cs:180` | EN |
| `invalid_month` | `Operator/IncomeMonthDayTable.cs:76` | FA |
| `invalid_name` | `Operator/OperatorCustomerService.cs:95` | MIXED |
| `invalid_opening` | `Operator/OperatorMemberServices.cs:501` | EN |
| `invalid_option` | `Services/GameTariffService.cs:295` | FA |
| `invalid_players` | `Services/DomainServices.cs:623` | EN |
| `invalid_rate` | `Services/GameRateTomanParser.cs:24` | MIXED |
| `invalid_rounding` | `Services/RateConfigService.cs:55` | EN |
| `invalid_session` | `Services/SessionTransfer.cs:102` | MIXED |
| `invalid_state` | `Operator/OperatorBillService.cs:416` | EN |
| `invalid_station` | `Services/DomainServices.cs:61` | EN |
| `invalid_user` | `Operator/OperatorAuthService.cs:294` | EN |
| `manual_settle` | `Services/DomainServices.cs:712` | EN |
| `no_bill` | `Operator/OperatorBillService.cs:466` | EN |
| `no_change` | `Operator/OperatorMemberWalletGiftCorrection.cs:274` | EN |
| `no_group` | `Services/DomainServices.cs:587` | EN |
| `no_open_shift` | `Operator/OperatorMemberServices.cs:231` | EN |
| `no_sale` | `Operator/OperatorBuffetServices.cs:334` | EN |
| `not_buffet_only` | `Operator/OperatorBuffetServices.cs:391` | EN |
| `not_console` | `Operator/OperatorBillService.cs:411` | MIXED |
| `not_found` | `Controllers/OperatorControllers.cs:169` | MIXED |
| `not_manual_settle` | `Services/DomainServices.cs:993` | EN |
| `not_paused` | `Services/DomainServices.cs:753` | EN |
| `not_pc` | `Services/DomainServices.cs:798` | MIXED |
| `not_pc_group` | `Controllers/OperatorPcRatesController.cs:44` | FA |
| `not_pending` | `Operator/OperatorBillService.cs:1428` | EN |
| `not_stocked` | `Operator/OperatorBuffetServices.cs:227` | EN |
| `not_transferable` | `Services/SessionTransfer.cs:267` | EN |
| `offline_pair_required` | `Controllers/OperatorPcRatesController.cs:73` | FA |
| `offline_rate_missing` | `Services/SessionInternetSupport.cs:116` | FA |
| `opening_exists` | `Operator/OperatorMemberServices.cs:519` | EN |
| `payment_invalid` | `Operator/OperatorBillService.cs:312` | EN (interpolated) |
| `pc_pause` | `Services/DomainServices.cs:707` | EN |
| `prepaid_exists` | `Operator/OperatorPrepaidService.cs:23` | EN |
| `reason_required` | `Operator/OperatorBillService.cs:1364` | EN |
| `revert_missing` | `Operator/OperatorBillService.cs:894` | EN |
| `sale_busy` | `Operator/OperatorBuffetServices.cs:735` | EN |
| `same_station` | `Services/SessionTransfer.cs:85` | EN |
| `self_unlock_forbidden` | `Operator/OperatorAuthService.cs:311` | EN |
| `session_busy` | `Operator/OperatorBillService.cs:926` | MIXED |
| `session_disposition_required` | `Operator/OperatorShiftCloseService.cs:252` | EN (expr message) |
| `session_elsewhere` | `Operator/OperatorCustomerService.cs:162` | EN |
| `shift_busy` | `Operator/OperatorShiftCloseService.cs:395` | EN |
| `shift_closed` | `Operator/OperatorMemberServices.cs:237` | EN |
| `shift_open` | `Operator/OperatorShiftCloseService.cs:139` | EN |
| `shifts_disabled` | `Operator/OperatorShiftCloseService.cs:127` | EN |
| `stale_bill` | `Operator/OperatorBillService.cs:945` | EN |
| `stale_version` | `Services/SessionTransfer.cs:77` | MIXED |
| `station_busy` | `Services/DomainServices.cs:120` | EN |
| `target_required` | `Controllers/OperatorControllers.cs:235` | EN |
| `target_unavailable` | `Services/DomainServices.cs:597` | EN |
| `tariff_not_found` | `Services/SessionTransfer.cs:331` | EN (expr message) |
| `test_mode` | `Services/DomainServices.cs:606` | EN |
| `transfer_type` | `Services/SessionTransfer.cs:106` | EN |
| `unauthorized` | `Operator/OperatorShiftCloseService.cs:144` | EN |
| `unknown_category` | `Operator/OperatorBuffetServices.cs:184` | EN |
| `unknown_console_option` | `Services/GameTariffService.cs:300` | FA |
| `unknown_group` | `Services/DomainServices.cs:67` | EN (interpolated) |
| `unknown_method` | `Operator/OperatorPaymentMethods.cs:20` | EN (interpolated) |
| `unknown_rate_line` | `Services/RateConfigService.cs:86` | EN (interpolated) |
| `version_required` | `Services/SessionInternetSupport.cs:49` | FA |
| `wallet_requires_member` | `Operator/OperatorBillService.cs:339` | EN |


**Also covered by C1 catalog (billing codes)** that can appear as `ApiException.Code` when money/session helpers wrap `BillingException` (wrap sites exist on main, e.g. `Services/SessionGameSupport.cs:157–159`, `Services/SessionTransfer.cs:173–175`, `Services/SessionInternetSupport.cs:145–147`, `Operator/OperatorPrepaidService.cs:109–111` with code `billing_error`). Those helpers are **not** edited (C5); uncaught `BillingException` and middleware mapping of known billing/`billing_error` codes supply Persian without call-site changes.

### C3 — abort vs unhandled

- `OperationCanceledException` when `RequestAborted` is cancelled: **not** logged at Error; **not** written as 500 (rethrow / let host complete abort).
- Real unhandled `Exception`: log at Error (with exception detail in logs only); respond **500** with **generic Persian** text; no stack / `ex.Message` in the body.
- Exact 500 JSON field values (`code` / `error` string) → clarify (TECHNICAL); must still keep `error` key (C4).

### Panel

- Panel already paints server `message` (`wwwroot/operator/app.js:127`). Only the three display sentences in § Scope rulings before plan may change; no other `app.js` edits.

---

## Billing codes (C1 — one test each)

From `src/GameClub.Billing/BillingErrors.cs` on main:

| Code | PR #51 catalog line (reference only) |
| --- | --- |
| `invalid_tariff` | `BillingExceptionUserMessages.cs` → «تعرفه نامعتبر است.» |
| `tariff_not_found` | «تعرفه پیدا نشد.» |
| `invalid_money` | «مبلغ باید عدد صحیح مثبت باشد.» |
| `invalid_time` | «زمان نامعتبر است.» |
| `invalid_date` | «تاریخ درست نیست.» |
| `invalid_session` | «جلسه نامعتبر است.» |
| `pc_pause` | «توقف کامپیوتر نامعتبر است.» |
| `invalid_account` | «حساب نامعتبر است.» |
| `invalid_payment` | «پرداخت نامعتبر است.» |
| `invalid_invoice` | «صورتحساب نامعتبر است.» |
| `invalid_policy` | «تنظیم نامعتبر است.» |
| `invalid_level` | «جدول سطح‌ها نامعتبر است.» |
| `invalid_topup` | «شارژ نامعتبر است.» |
| `not_eligible` | «امکان‌پذیر نیست.» |
| `outside_window` | «خارج از بازهٔ مجاز است.» |

Fallback (unknown code) in PR #51: «کار انجام نشد. دوباره تلاش کنید.» — **proposed** for C1 unknown + C3 generic; confirm in clarify (BUSINESS).

Source file on PR #51: `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` (full file at head `38b21166`).

---

## Copy sources (provisional — pending clarify)

Ui/Ux §11 is **not** in the repo. Per brief: use PR #51 strings.

| Kind | Proposed source (reference only; money call sites OUT) | Notes |
| --- | --- | --- |
| BillingException codes | PR #51 `Services/BillingExceptionUserMessages.cs` | Aligns with C1; table above |
| Generic / unknown / 500 | PR #51 fallback + `cp-layer.js` `CP_ERR.generic` («کار انجام نشد. دوباره تلاش کنید.») | Confirm BUSINESS |
| ApiException sweep codes | Prefer PR #51 **server** throw-site Persian where that branch already localized the code; else PR #51 `wwwroot/operator/cp-layer.js` `ERROR_MAP` (~L320+) | **Conflicts exist** (same code, different Persian) → clarify Q1 |
| Auth login messages | **Do not change** | C4 + out of scope |
| Dynamic payment amounts (`OperatorPaymentErrors.Localize`) | **Out** (money-service) | Static catalog entry for `payment_invalid` / related codes only; dynamic amount sentences are FOLLOW-UP |
| Codes already FA on main (e.g. game tariff) | Main throw-site Persian string is admissible copy if PR #51 agrees or is silent | Still need catalog entry + C2 assert |

**Wording choices that are product/UX decisions are listed in `clarify-questions.md` — this agent does not answer them.**

---

## Open items (not acceptance criteria)

1. Operator setting to show error `code` next to `message` — صادق approved (11:10 Tehran, t1585s6272), default OFF; **out of S51-02** per بن 12:44 Tehran (t1593s6305); next separate slice after S51-02; do not widen this allow-list until بن rules.
2. Ui/Ux §11 file not in tree — copy locked via PR #51 + clarify answers / approved table until the product doc is checked in.
3. `DbUpdateException` conflict messages currently English in `ApiMiddleware.WriteConflictAsync` (`station_busy`, `already_paused`, `closed`) — clarify Q5→A: map through catalog in this slice (not a new criterion).
4. Context-specific `forbidden` variants — clarify Q2→A: one fixed sentence «شما اجازهٔ این کار را ندارید.»; no Extras.scope.

---

## FOLLOW-UPS (anything beyond LOCK-1)

- Money-service localization / `OperatorPaymentErrors` dynamic Persian (amount in message) without breaking C5.
- Client-only `cpTranslateApiError` context scopes (if server keeps one string per code).
- Non-`/api/operator` surfaces (kiosk API English messages).
- Checking in / linking official Ui/Ux §11 as product source of truth.
- Operator setting: show `code` beside `message` (default OFF) — **next separate slice after S51-02** (بن t1593s6305); not this slice.

---

## Scope rulings before plan

Recorded from بن (relayed with plan brief). Do **not** change LOCK-1 C1–C6.

1. **Client unification** (صادق 11:15 Tehran, t1586u: one Persian message per code on server and panel). On main, `cp-layer.js` does not exist; `app.js` usually shows `j.message`. Three places replace the server text:
   - ~L129: status 409 and code `not_pending` sets «این مورد قبلاً انجام شده است.» → approved: «این مورد قبلاً انجام شده است. صفحه را تازه کنید.»
   - ~L3688: status 403 sets «فقط مدیر یا مالک می‌تواند این کار را انجام دهد.» → approved `forbidden`: «شما اجازهٔ این کار را ندارید.»
   - `pllShowForbidden` ~L3859: the same 403 sentence → same approved `forbidden` text.
   **Ruling:** in this slice, `app.js` may change **ONLY** those three displayed sentences, to the approved texts. No other `app.js` change. Leave `free_idle_forbidden` («فقط مدیر یا مالک می‌تواند این را عوض کند.») and client-only network/timeout messages unchanged. Plan-time scan found no other `app.js` site that replaces a server message for a code in the approved table (L1289 wallet prompt is client-side before call; L919 `not_pending` only refreshes; L3076 `stale_version` only refreshes). The earlier LOCK-1 “app.js untouched” sentence is superseded **only** for these three sentences by this ruling; do not edit the criteria file.
2. **Money-coded approved texts** stay out of S51-02 implementation: `payment_invalid`, `wallet_requires_member`, `invalid_amount`, `prepaid_exists`, `below_minimum`, `invalid_minutes` (approved for consistency only).
3. **Login text**, `OperatorAuthService`, `LoginAttemptTracker`, `PackageRemoval*`, and money-service files stay untouched.

---

## Clarifications

Recorded 2026-12-16 12:39 Tehran (بن relay). صادق said «بفرست» at 12:38 Tehran (t1592u).

### BUSINESS (صادق)

#### Q1. Copy source

He did not pick A, B or C as written. Sequence:
- 11:11 Tehran, t1585s6276: «۳. فهرست کدها را بفرست تا خودم یکی‌یکی انتخاب کنم»
- 11:15 Tehran, t1586u: «تمامش رو با @Ui/Ux مشورت کن و یکی بکن سمت سرور و کلاینت یه پیام خطای فارسی باید باشه»
- 11:22 Tehran, in the Ui/Ux chat, card t258s1100: «تأیید، ولی رقم‌ها فارسی باشن»

Result: one approved Persian text per code, shared by server and panel. Digits are Persian. The approved table is /workspace/briefs/s51-02/approved-copy.md (sha256 fa3030fd4aadbabb9e4f7e8e8ba6e1933f9ce12fdf944837dc67ed7543afef52). Codes marked "(money slice, later)" are approved for consistency only and are NOT implemented in S51-02: payment_invalid, wallet_requires_member, invalid_amount, prepaid_exists, below_minimum, invalid_minutes. Codes not in that table keep the text already agreed from PR #51; do not invent wording.

Approved table (lines 6–58 of approved-copy.md):

| code | approved text |
|---|---|
| payment_invalid (money slice, later) | مبلغ‌های پرداخت درست نیست. مبلغ‌ها و روش پرداخت را بررسی کنید. |
| wallet_requires_member (money slice, later) | برای پرداخت با کیف پول، اول عضو را انتخاب کنید. |
| reason_required | دلیل ابطال را وارد کنید. |
| forbidden | شما اجازهٔ این کار را ندارید. |
| invalid_gift | هدیه نمی‌تواند منفی باشد. |
| invalid_amount (money slice, later) | مبلغ باید بیشتر از صفر باشد. |
| invalid_amount_gift | هدیه نمی‌تواند منفی باشد. |
| opening_exists | ماندهٔ افتتاحیهٔ این عضو قبلاً ثبت شده است. |
| invalid_floor | مقدار واردشده برای سقف بدهی پذیرفته نشد. مقدار را بررسی کنید. |
| same_station | نمی‌توان جلسه را به همان ایستگاه منتقل کرد. |
| transfer_type | جلسهٔ کنسول و کامپیوتر به هم منتقل نمی‌شوند. |
| inactive | این ایستگاه غیرفعال است. |
| target_unavailable | این ایستگاه جلسهٔ جدید نمی‌پذیرد. |
| no_group | برای این ایستگاه گروهی تعیین نشده است. |
| station_busy | این ایستگاه الان نمی‌تواند جلسه بگیرد. |
| stale_version | جلسه جای دیگری تغییر کرده است. صفحه را تازه کنید و دوباره تلاش کنید. |
| session_busy | جلسه در حال به‌روزرسانی است. چند لحظه بعد دوباره تلاش کنید. |
| not_transferable | جلسه در این وضعیت قابل انتقال نیست. |
| awaiting_payment | برای این جلسه قبلاً صورتحساب باز شده است. |
| closed | این جلسه بسته شده است. |
| invalid_session | این جلسه برای این کار آماده نیست. صفحه را تازه کنید. |
| stale_bill | این مورد جای دیگری تغییر کرده است. صفحه را تازه کنید و دوباره تلاش کنید. |
| invalid_level | سطح یا جدول سطح‌ها درست نیست. نام‌ها، ساعت‌ها و درصدها را بررسی کنید. |
| invalid_date | تاریخ را درست وارد کنید. |
| invalid_policy | تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید. |
| invalid_window_days | تعداد روزهای بازه باید دست‌کم ۱ باشد. |
| description_required | توضیح را وارد کنید. |
| no_change | مقدار تازه با مقدار فعلی فرقی ندارد. |
| gift_cap_exceeded | هدیه از سقف مجاز اپراتور بیشتر است. |
| gift_not_allowed_with_debt | مشتری بدهی دارد و این شارژ بدهی را کامل صاف نمی‌کند. شارژ را بدون هدیه دوباره ثبت کنید. |
| invalid_money | مبلغ را درست وارد کنید. |
| invalid_opening | ماندهٔ افتتاحیه درست نیست. مبلغ، ساعت بازی و سطح را بررسی کنید. |
| invalid_method | روش شارژ را درست انتخاب کنید. |
| no_open_shift | شیفتی باز نیست. اول شیفت را باز کنید. |
| shift_closed | این شیفت بسته شده است. |
| not_found | این مورد پیدا نشد. صفحه را تازه کنید. |
| not_pending | این مورد قبلاً انجام شده است. صفحه را تازه کنید. |
| gift_already_spent | هدیهٔ این شارژ خرج شده است. |
| correction_window_closed | شیفت این شارژ بسته شده است. فقط مدیر می‌تواند اصلاحش کند. |
| correction_exceeds_balance | این اصلاح موجودی پرداختی مشتری را منفی می‌کند، چون مشتری قبلاً خرج کرده است. اصلاح انجام نشد؛ به مدیر خبر دهید. |
| prepaid_exists (money slice, later) | این جلسه از قبل رزرو دارد. |
| below_minimum (money slice, later) | این مبلغ از حداقل زمان بازی تعرفه کمتر است. |
| not_console | این کار برای این نوع ایستگاه مجاز نیست. |
| invalid_state | وضعیت این جلسه برای این کار مناسب نیست. صفحه را تازه کنید. |
| invalid_minutes (money slice, later) | دقیقه باید بیشتر از صفر باشد. |
| invalid_time | زمان را درست وارد کنید. |
| billing_error | کار انجام نشد. دوباره تلاش کنید. |
| invalid_cap | سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید. |
| invalid_float | تنخواه نمی‌تواند منفی باشد. |
| shift_open | یک شیفت از قبل باز است. |
| shifts_disabled | شیفت در تنظیمات خاموش است. |

Also record صادق's requirement from t1586u: server and panel show the same single Persian message per code. Which client files that touches is a technical scope ruling I will make before plan. app.js stays untouched until then.

#### Q2. forbidden

Not asked as its own card. The approved table gives forbidden one text for every case: «شما اجازهٔ این کار را ندارید.» I told صادق at 11:24 (t1590s6296) that this counts as the Q2 answer, and at 12:37 (t1591s6299) that I would send unless he objected. He replied «بفرست» at 12:38 (t1592u). Record: one fixed Persian sentence for all operator forbidden responses (option A), «شما اجازهٔ این کار را ندارید.» No Extras.scope and no call-site edits.

#### Q3. Generic fallback + HTTP 500 body text

11:24 Tehran, t1589s6292, option 1: «۱. همین جمله برای هر دو: «کار انجام نشد. دوباره تلاش کنید.» (پیشنهاد من)». Use exactly «کار انجام نشد. دوباره تلاش کنید.» for both the unknown-code fallback and the HTTP 500 message.

#### Operator setting

11:10 Tehran, t1585s6272, option 1: «۱. بله، پیش‌فرض خاموش (پیشنهاد من)». Add an operator setting that shows the error code next to the Persian message. Default OFF. Whether it is built inside this slice or a later one is not decided yet; record the decision, and do not widen the allow-list for it until I rule.

### TECHNICAL (بن, 07:24 Tehran)

- Q4: A. Always take the text from the catalog. Where a throw site is already Persian, seed the catalog entry from that text. Catalog texts for the codes in the approved table must be the approved texts.
- Q5: A. Map the three DbUpdateException conflicts (station_busy, already_paused, closed) through the catalog now.
- Q6: A. Use `internal_error`.
- Q7: A. One type/file with all entries, the single swappable resource.
- Assumptions accepted: sweep is all non-Kiosk ApiException codes except invalid_login/login_locked. Money wrap sites stay English at the source and are mapped in the middleware.

---


## Assumptions (specify-time; challenged in clarify where marked)

1. Sweep list = table above (110 codes); `invalid_login` / `login_locked` excluded.
2. One swappable catalog maps **both** billing codes and ApiException sweep codes (layout details → TECHNICAL clarify).
3. PR #51's removal of `error` for operator clients is **rejected** by C4; main shape wins.
4. No money-service edits; wrapped billing English `ex.Message` is fixed by middleware mapping, not by editing wrap sites.
