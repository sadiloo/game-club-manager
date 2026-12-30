# Feature Specification: S51-17 Operator panel «رمزهای کیوسک» (kiosk-pw slice B)

**Feature Branch**: `cursor/s51-17-panel-kiosk-passwords` (git); SpecKit dir `specs/016-s51-17-panel-kiosk-passwords`

**Created**: 2026-12-19

**Status**: Clarify locked (Q1–Q7). **Plan + tasks written** — **HARD STOP** before `/speckit.implement`. Do **not** edit `src/**` or `tests/**`. Do **not** `git push`. Do **not** open, close, or merge any PR. Implement waits for `APPROVED: implement specs/016-s51-17-panel-kiosk-passwords` after review locks concrete mutants.

**Input**: S51-17 Stage 2 — Record clarify answers + `/speckit.plan` + `/speckit.tasks` + `/speckit.analyze` ONLY

**Product / copy**: Artifacts English except operator-visible Persian locked in LOCK-1 / Ui/Ux v2.2 §14 / existing `app.js`/`index.html` / server `message` strings already returned by `KioskCredentialService` / § Clarifications (Q1–Q7). **Invented Persian = defect.** **Zero `cp-layer.js` edits** (Q6 A).

**Base commit**: `ed3f35b9556c5864d1236842149de541b4ec9e1e` (`main`, verified `git rev-parse HEAD`)

**Criteria source**: LOCK-1 `/cursor/stores/bot/s51-17/criteria.md` (sha256 `9ddcbb2011e2d667457eb4bee1dae42d57278893cfe59ad0f11ae2ced424fd92`) — C1–C12 below are **verbatim**. Do not add, rewrite, or weaken. Open slots filled only by Q1–Q7 below.

**Pinned Ui/Ux**: `/cursor/stores/bot/s51-17/spec-mvp-panel-kiosk-passwords.md` **v2.2** (sha256 `7d63a1a44807315bbda9c6d6efaa4877e1f226b20c8b63fadff5ee83c81d1cb4`) — design, states, a11y, and Persian keys `kioskpw.*` / cited `cp.*`.

**Scope source**: Split / ruling — panel page only; server endpoints already match v2.2 (read-only ground truth; **zero** C# edits).

**Related (read-only)**: S51-04 `cp-layer` (`specs/010-s51-04-cp-layer`); panel login IP locks UI (`pllRefreshForRole` / `#pllIpLocksSection` in `app.js`); server `KioskCredentialsController` + `KioskCredentialService`; API tests `KioskCredentialsApiTests.cs`. **Mutant lock timing**: concrete app-code mutants drafted/locked in `/workspace/briefs/s51-17/mutants.md` **after** `/speckit.plan` and **before** `/speckit.implement` (none locked here).

---

## Goal

Add the Manager/Owner-only in-page section «رمزهای کیوسک» to the operator panel so managers can create or replace **kiosk manager** and **kiosk operator** passwords (two independent cards, no current-password field, no confirmation dialog), calling the existing `GET`/`PUT /api/operator/kiosk-credentials` APIs, with safe DOM rendering and secret hygiene — **zero** C# / EF / CI / `package*.json` edits — proven by real-DOM jsdom selftests and real-Chromium Playwright E2E.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `ed3f35b9556c5864d1236842149de541b4ec9e1e`; branch `cursor/s51-17-panel-kiosk-passwords` created from that SHA |
| Feature dir | **PASS** — NEW `specs/016-s51-17-panel-kiosk-passwords` (next after `015-s51-07-member-settings-forms` on this base) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run; feature artifacts live under repo `specs/` per existing convention) |
| Criteria LOCK-1 hash | **PASS** — sha256 `9ddcbb2011e2d667457eb4bee1dae42d57278893cfe59ad0f11ae2ced424fd92` |
| Ui/Ux v2.2 hash | **PASS** — sha256 `7d63a1a44807315bbda9c6d6efaa4877e1f226b20c8b63fadff5ee83c81d1cb4` |
| Remote branch empty | **PASS** — `git ls-remote origin refs/heads/cursor/s51-17-panel-kiosk-passwords` empty (no push this Stage 1 run) |
| Goal already met? | **NO** — no «رمزهای کیوسک» section/markup in `index.html`/`app.js`; zero jsdom/Playwright coverage for `kiosk-credentials` UI |

### Observed `main` (`ed3f35b9`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `GET/PUT /api/operator/kiosk-credentials` | `KioskInstallerControllers.cs:72–116` — Operator `403` `{ code: "forbidden", message: "فقط مدیر یا مالک مجاز است." }`; unauthenticated `401`; Manager/Owner GET `200` `{ managerSet, operatorSet, managerUpdatedAtUtc, operatorUpdatedAtUtc }`; PUT body `{ newPassword }` → `204` |
| Password format | `KioskCredentialService.ValidatePasswordFormat` `:100–116` — empty/`length < 6` → `400 invalid_password` «رمز باید دست‌کم ۶ نویسه باشد.»; non-ASCII letter/digit → «رمز فقط حرف لاتین و رقم می‌پذیرد.»; no trim |
| Cross-role same password | `:44–52` → `400 kiosk_passwords_must_differ` «رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند.» |
| Panel files | `wwwroot/operator/{index.html, app.js, cp-layer.js}` — styles in `index.html` (no separate `styles.css`) |
| `#managerPanel` | `index.html:240–278` — manager buttons + catalog/pc-rates; **no** «کاربران» nav tab; **no** kiosk-passwords section |
| Role gating pattern | `app.js:882–895`, `3307–3332` (`refreshCafeSettingsUi`); `pllRefreshForRole` `:4591–4600` mounts `#pllIpLocksSection` inside `#managerPanel` (`appendChild` at end of ensure) and destroys for non-Manager/Owner |
| `api()` | `app.js:209–245` — no special 401 redirect; attaches `err.status`/`err.code`; supports `{ suppressError: true }` (skips `showError` paint; still clears `#error` unless `background: true`) |
| Timeout constant | `PENDING_ACTION_TIMEOUT_MS = 15000` (`app.js:21`); AbortController pattern in `runPendingListAction` `:1082–1094` |
| `cp.err.generic` / timeout copy | `cp-layer.js:5–6` — «کار انجام نشد. دوباره تلاش کنید.» / «زمان درخواست تمام شد؛ دوباره تلاش کنید.»; `isPersianText` at `:21` |
| Existing UI tests | Zero jsdom/Playwright tests drive `kiosk-credentials` UI; `KioskCredentialsApiTests.cs` covers server only; `OperatorPanelE2eTests.cs` unaffected by adding a manager section |

---

## Scope allow-list (later implement; this run writes specs only)

**Strict Track P allow-list** — ONLY these paths may change in later implement:

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/index.html` | Scoped CSS only (Q3 A — section built in JS; no chip chrome per Q4 A) |
| `src/GameClub.Server/wwwroot/operator/app.js` | Dynamic ensure/destroy, GET/PUT, validation, states (Q1–Q5 A) |
| `tests/GameClub.Server.Tests/**` | jsdom `Scripts/s51-17-*.mjs` + `NodeScriptRunner` xUnit facts; **new** `S51_17_KioskPasswordsPanelE2eTests.cs` (Q7 A) |
| `specs/016-s51-17-panel-kiosk-passwords/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- **ZERO** edits to `src/GameClub.Server/wwwroot/operator/cp-layer.js` (**Q6 A**)
- **ZERO** edits to `src/**/*.cs` (including `KioskInstallerControllers.cs`, `KioskCredentialService.cs`, Billing, Kiosk client, Guard, Shell)
- EF migrations, `.github/**`, `package*.json`
- Edits to `OperatorPanelE2eTests.cs` (Q7 A — new E2E file only)
- Any kiosk/tray «رمز فعلی» UI or kiosk lock/panel-login-lock rules (`t657u`)
- Figma script work / manager chip row «کاربران»|«رمزهای کیوسک» (Q4 A)
- Invented Persian copy
- `/speckit.implement` until `APPROVED: implement specs/016-s51-17-panel-kiosk-passwords`

### Hard rules for later implement (must remain true in this spec)

- **LOCK-1 C1–C12** are the GO criteria; clarify answers fill open slots only (do not weaken C1–C12).
- **No «رمز فعلی»** on the panel (صادق / v2.2 §6.5 / §15).
- **Safe text (anti-SEC-U1 / C9)**: dynamic/server text via `textContent` / `document.createTextNode` only — **zero** untrusted/dynamic strings in `innerHTML`.
- **Reject-only validation (C4)**: never trim/strip/convert Persian digits; spaces and non `[A-Za-z0-9]` reject.
- **Secret hygiene (C7)**: passwords never in URL/query, `localStorage`, `sessionStorage`, `console.*`, global `#error`, or DOM error messages.
- **R2a TDD**: behaviour proven on real DOM / real Chromium; regex or source-text checks never count (C10).
- **Invented Persian = defect.**

---

## GO criteria (LOCK-1 — VERBATIM, with clarify amendments noted)

Source: `/cursor/stores/bot/s51-17/criteria.md` sha256 `9ddcbb2011e2d667457eb4bee1dae42d57278893cfe59ad0f11ae2ced424fd92`

**Clarify amendments** (do not weaken C1–C12; only fill open slots):

| Slot | Locked | Effect |
| --- | --- | --- |
| C1 mount point | **Q1 A** | `#kioskPasswordsSection` after `#pllIpLocksSection` (else last child of `#managerPanel`); destroy like PLL; GET only when mounted |
| C2/C6/C8 transport | **Q2 A** + **Q5 A** | `suppressError: true` + `AbortController` @ `PENDING_ACTION_TIMEOUT_MS` on GET/PUT; AbortError→timeout; TypeError→offlinePanel; HTTP→readFail/C8 |
| C1 DOM lifecycle | **Q3 A** | Dynamic JS ensure/destroy; CSS in `index.html` |
| C1 chrome | **Q4 A** | Section-only (§5.1); no chip row |
| Allow-list | **Q6 A** | Zero `cp-layer.js` |
| C10 E2E home | **Q7 A** | `S51_17_KioskPasswordsPanelE2eTests.cs` only |

### C1 — Role Visibility & `403` Mid-Session Fallback

- **Manager / Owner:** Sees the «رمزهای کیوسک» section inside the Manager area (placed right after «کاربران» / existing manager subsections per **Q1 A** — after `#pllIpLocksSection` when present), which automatically loads `GET /api/operator/kiosk-credentials`.
- **Operator:** Sees **nothing** (no «رمزهای کیوسک» section, no disabled placeholder, no "access denied" banner, and **0** `GET /api/operator/kiosk-credentials` calls on login/refresh).
- **Mid-session `403` (from `GET` or `PUT`):** Immediately removes cards & inputs, clears any typed passwords from DOM & memory, renders Danger inline error `"فقط مدیر یا مالک می‌تواند رمزهای کیوسک را بسازد یا عوض کند."` (`kioskpw.err.role`), and shows no retry/action button.

### C2 — Loading & `GET` Error States

- While `GET /api/operator/kiosk-credentials` is in flight: hides both cards and displays a loading state with spinner + `"در حال خواندن…"` (`kioskpw.loading`).
- On `GET` failure:
  - Network/offline/timeout → Danger inline error `"سرور در دسترس نیست. اتصال را بررسی کنید."` (`kioskpw.err.offlinePanel`) + full-width `"تلاش دوباره"` (`cp.retry`).
  - Other non-403 HTTP error (including `401`/`500`) → Danger inline error `"وضعیت رمزها خوانده نشد."` (`kioskpw.err.readFail`) + `"تلاش دوباره"`.
  - Cards remain hidden until `GET` succeeds; clicking `"تلاش دوباره"` returns to loading state and re-fetches `GET`.

### C3 — Two Independent Cards, Status Badges, Hidden Timestamps, & No Current-Password Field

- Renders two independent `role="group"` cards inside `<section aria-labelledby="…">`:
  1. **«رمز مدیر کیوسک»** (`role="manager"`)
  2. **«رمز اپراتور کیوسک»** (`role="operator"`)
- Supports all 4 combinations of `managerSet` / `operatorSet`:
  - `false` → Pause badge `"هنوز ساخته نشده"`, primary button `"ساختن رمز"`.
  - `true` → Free badge `"ساخته شده"`, primary button `"عوض کردن رمز"`.
- `managerUpdatedAtUtc` and `operatorUpdatedAtUtc` are **not displayed** in MVP.
- **No «رمز فعلی» (current password) field** exists on the panel (صادق: panel never asks current password), and **no confirmation dialog** appears before replacing an existing password.
- Primary button is always enabled when not busy; the two cards are independent (saving one card disables only that card's inputs/eyes/button, keeping the other card fully interactive).

### C4 — Client-Side Validation, Reject-Only Policy, & Advisory Hints

- Each card has two password inputs: **«رمز تازه»** and **«تکرار رمز تازه»** (empty, no placeholder, RTL labels, `dir="ltr"` inputs, 390px mobile-first layout).
- Validation on «رمز تازه» runs in strict order:
  1. Empty (`val === ""`) → `"رمز تازه را وارد کنید."` (`kioskpw.err.newEmpty`)
  2. Length `< 6` → `"رمز باید دست‌کم ۶ نویسه باشد."` (`kioskpw.err.tooShort`)
  3. Non-ASCII letter/digit (`!/^[A-Za-z0-9]+$/.test(val)`, including spaces, punctuation, Persian/Arabic digits or letters) → `"رمز فقط حرف لاتین و رقم می‌پذیرد."` (`kioskpw.err.charset`)
- **Reject-only, never sanitize:** Never strip/trim spaces or convert Persian digits to Latin.
- Validation on «تکرار رمز تازه»:
  1. Empty → `"رمز تازه را دوباره وارد کنید."` (`kioskpw.err.repeatEmpty`)
  2. Exact char-by-char mismatch → `"دو رمز یکی نیستند."` (`kioskpw.err.mismatch`), also shown immediately on `blur` of «تکرار رمز تازه» when both fields are non-empty and differ.
- Both fields may show errors simultaneously; focus moves to the first invalid field; **0 `PUT` requests** fire until all card errors are resolved.
- **Advisory (non-blocking) hints:**
  - Caps Lock warning (`ev.getModifierState?.("CapsLock")`) under focused password field.
  - Persian keyboard hint when Persian characters are typed (advisory only; actual submit still rejects via `kioskpw.err.charset`).
  - Cross-card equality warning: if both cards currently have identical non-empty typed «رمز تازه», show Warning inline hint `"رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند."` without blocking submit (server is authoritative).
- Typing in either field clears that field's validation error and that card's prior result/server-error message.

### C5 — Show/Hide Password Eye Toggle & Accessibility

- Each password field has a show/hide eye toggle button with touch target `>= 44×44px`, toggling `type="password"` ↔ `type="text"` and `aria-label` between `"نمایش رمز"` (`kioskpw.eye.show`) and `"پنهان کردن رمز"` (`kioskpw.eye.hide`).
- Badge icons have `aria-hidden="true"`; section uses `aria-labelledby`; each card uses `role="group"` + `aria-labelledby`; result/error messages use `role="status"` (success) or `role="alert"` (error).

### C6 — Busy State, Timeout, & Double-Submit Prevention

- During `PUT /api/operator/kiosk-credentials/{role}`:
  - Only that card's primary button shows spinner + `"در حال ذخیره…"` (`kioskpw.btn.saving`) with `aria-busy="true"` and disabled state; that card's inputs and eye toggles are disabled; second click cannot fire a duplicate `PUT`.
  - The other card stays enabled and editable.
- If request exceeds `PENDING_ACTION_TIMEOUT_MS` (15s) or aborts: exits busy state, keeps typed values, shows Danger error `"زمان درخواست تمام شد؛ دوباره تلاش کنید."` (**Q5 A**: `AbortError` → this timeout string; offline/`TypeError` → `kioskpw.err.offlinePanel` per §6.8/§6.10).

### C7 — Success (`204 No Content`) & Secret Hygiene

- Request payload is strictly `{ newPassword }` (repeat password is **never** sent).
- On `204`:
  - Both inputs on that card are cleared (`value = ""`), secret references cleared from JS state, and both eye toggles reset to hidden (`type="password"`).
  - Card badge becomes Free `"ساخته شده"` and primary button becomes `"عوض کردن رمز"`.
  - Card result line (`role="status"`, `aria-live="polite"`) displays `"ذخیره شد. با اتصال بعدی کیوسک اعمال می‌شود."` (`kioskpw.saved`); **no Toast**; focus stays on that card's button.
- **Secret Hygiene:** Typed passwords are **never** placed in URLs/query strings, `localStorage`, `sessionStorage`, `console.*`, global `#error`, or DOM error messages.

### C8 — Server Error Mapping (`PUT`)

- `400 kiosk_passwords_must_differ` → under «رمز تازه» (error state): server Persian `message`, fallback `"رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند."` (`kioskpw.err.mustDiffer`); inputs preserved; focus on «رمز تازه».
- Other `400` (format error) → under «رمز تازه»: server Persian `message` if Persian, else re-run client validator (`kioskpw.err.tooShort` / `.charset`), else `"کار انجام نشد. دوباره تلاش کنید."` (`cp.err.generic`); English fallback goes to `console` only (never containing the password!).
- `403` → full §C1 mid-session `403` fallback (remove cards, clear secrets, show `kioskpw.err.role`).
- Network/offline → card result Danger `"سرور در دسترس نیست. اتصال را بررسی کنید."` (`kioskpw.err.offlinePanel`); inputs preserved.
- `401` / `500` / other → card result Danger: server Persian `message` if Persian, else `"کار انجام نشد. دوباره تلاش کنید."` (`cp.err.generic`); inputs preserved; `#error` global banner stays empty (via `suppressError: true`).
- Card badge (`ساخته شده` / `هنوز ساخته نشده`) never changes on failed `PUT`.

### C9 — Safe DOM Rendering (Anti-XSS / `SEC-U1`)

- All dynamic/server text (status messages, server error messages, badges, labels) is rendered via `textContent` / `document.createTextNode` — **zero** untrusted or dynamic strings in `innerHTML`.

### C10 — Verification Requirements

- **jsdom unit/flow selftests** (`tests/GameClub.Server.Tests/Scripts/s51-17-*.mjs` wired via `NodeScriptRunner` xUnit fact): real-DOM coverage of `C1..C9` (role gating, GET loading/offline/readFail/retry, all 4 badge combos, validation order, blur mismatch, reject-only spaces/Persian digits, eye toggles, Caps Lock hint, cross-card warning, card independence, busy double-click, 204 clear/badge/no-toast, 400 `kiosk_passwords_must_differ`, 400 format fallback, 401/500, 403 secret wipe, secret hygiene spy on storage/console/URL, XSS `<img onerror>` in server message).
- **Real-Chromium Playwright E2E tests** (in `tests/GameClub.Server.Tests/`): end-to-end Manager/Owner create & replace both kiosk passwords (real `GET`/`PUT` against server, verifying `204`, badge transition, reload persistence, `400 kiosk_passwords_must_differ` in UI, Operator sees zero section & gets `403`).
- **Zero `Skip =`**, **zero regex/source-text proof tests**, zero regression to existing `s51-02..s51-07` selftests, clean `dotnet build` (0 warnings/0 errors).

---

## High-level mutant intents (lock after plan; not this run)

From criteria §5 (concrete mutants after `/speckit.plan`, before implement):

1. Role gating bypass (section/`GET` for Operator, or fail to wipe on mid-session `403`).
2. `GET` loading/error/retry bypass (cards while loading/failed; wrong `offlinePanel` vs `readFail`).
3. Validation order / reject-only bypass (trim, Persian→Latin, `<6`, skip blur mismatch, `PUT` with invalid fields).
4. Cross-card coupling (disable second card while first saves; block submit on advisory cross-card warning).
5. Payload & secret hygiene defects (send repeat; leave password after `204`; log password; fail to reset eye to `password`).
6. Server error routing defects (misplace `must_differ`; change badge on failed `PUT`; leak English 500; `innerHTML` for server messages).

---

## User scenarios & testing *(mandatory)*

### User Story 1 — Manager creates both kiosk passwords (Priority: P1)

A Manager (or Owner) opens the manager area, sees «رمزهای کیوسک», waits for status load, and creates passwords on both cards. Each successful save clears that card's fields, flips the badge to «ساخته شده», and shows the in-card saved line — no toast, no current-password prompt.

**Why this priority**: Core product value of the slice; without create, replace and error paths have no baseline.

**Independent Test**: jsdom + Playwright Manager login → section visible → GET → create manager → create operator → badges Free; Operator login → no section / 0 GET.

**Acceptance Scenarios**:

1. **Given** Manager with both `managerSet`/`operatorSet` false, **When** section mounts, **Then** loading then two Pause badges and «ساختن رمز» buttons; timestamps not shown.
2. **Given** valid matching passwords on manager card, **When** primary clicked, **Then** one `PUT …/manager` with `{ newPassword }` only → `204` → fields cleared, eye hidden, badge Free, button «عوض کردن رمز», `kioskpw.saved`, `#error` empty.
3. **Given** Operator role, **When** login/refresh, **Then** no section and 0 `GET /api/operator/kiosk-credentials`.

---

### User Story 2 — Replace password without confirmation (Priority: P1)

Manager replaces an already-set password without a confirm dialog and without entering the current password.

**Why this priority**: Locked panel rule (no «رمز فعلی»; no confirm) — distinct from tray.

**Independent Test**: Start from `*Set: true`; submit new valid password; assert no dialog and no current-password field in DOM.

**Acceptance Scenarios**:

1. **Given** `managerSet: true`, **When** card renders, **Then** Free badge, «عوض کردن رمز», only «رمز تازه» + «تکرار رمز تازه» (no «رمز فعلی»).
2. **Given** user clicks primary with valid inputs, **Then** no confirmation UI; PUT proceeds.

---

### User Story 3 — Validation, advisories, and independence (Priority: P2)

Client validation order, reject-only policy, blur mismatch, Caps Lock / Persian advisories, and cross-card warning behave per C4; saving one card does not disable the other.

**Why this priority**: Prevents bad PUTs and silent sanitization defects; card independence is explicit in v2.2 §6.

**Independent Test**: jsdom cases for empty/short/charset/repeat/mismatch/blur; spaces & Persian digits unchanged; busy on card A leaves card B editable; cross-card warning does not block PUT.

**Acceptance Scenarios**:

1. **Given** empty «رمز تازه», **When** primary clicked, **Then** `kioskpw.err.newEmpty`, focus first invalid, 0 PUT.
2. **Given** both cards have identical non-empty «رمز تازه», **When** either is focused/edited, **Then** Warning `kioskpw.err.mustDiffer` shows but does not by itself block submit.
3. **Given** card A is saving, **When** user edits card B, **Then** card B inputs/eyes/button remain enabled.

---

### User Story 4 — GET/PUT failures & mid-session 403 (Priority: P2)

Loading, offline/readFail/retry, PUT error routing, timeout/offline retention of typed secrets, and mid-session 403 wipe.

**Why this priority**: Security (403 wipe) and operator recovery paths.

**Independent Test**: Mock fetch statuses; assert copy keys, card visibility, secret clearing only on 403/204 paths specified.

**Acceptance Scenarios**:

1. **Given** GET network failure, **Then** `kioskpw.err.offlinePanel` + «تلاش دوباره»; cards hidden; retry → loading → GET again.
2. **Given** PUT `400 kiosk_passwords_must_differ`, **Then** error under «رمز تازه», inputs kept, badge unchanged.
3. **Given** PUT/GET `403`, **Then** cards removed, secrets cleared, `kioskpw.err.role`, no retry button.

---

### Edge Cases

- All four `managerSet`/`operatorSet` combinations render correct badge/button pairs.
- Simultaneous field errors on one card; first-invalid focus.
- `AbortError` / timeout vs offline copy per C6/C8, Ui/Ux §6.8/§6.10, and **Q5 A**.
- XSS payload in server `message` rendered as text only (C9).
- English 400/500 `message` → console only / `cp.err.generic` (never password).
- Desktop ≥768 content max-width 440 (Ui/Ux §4 visual) — cosmetic; behaviour unchanged.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Panel MUST expose Manager/Owner-only section «رمزهای کیوسک» that loads `GET /api/operator/kiosk-credentials` and never mounts or fetches for Operator (C1).
- **FR-002**: Section placement MUST follow **Q1 A** (after `#pllIpLocksSection` when present; else last child of `#managerPanel`) with **Q3 A** dynamic ensure/destroy and **Q4 A** section-only chrome (no chip row).
- **FR-003**: UI MUST implement C2–C8 state machine and copy keys from Ui/Ux v2.2 §14 (and cited `cp.*` / existing timeout string).
- **FR-004**: Panel MUST NOT include «رمز فعلی», MUST NOT show timestamps, MUST NOT show a replace-confirm dialog (C3).
- **FR-005**: Client validation MUST be reject-only with the C4 order; repeat password never leaves the client (C4/C7).
- **FR-006**: PUT payload MUST be exactly `{ newPassword }` for `manager` or `operator` roles (C7).
- **FR-007**: Mid-session `403` MUST wipe cards/secrets and show `kioskpw.err.role` (C1/C8) — not the raw server forbidden sentence alone as the section chrome.
- **FR-008**: Dynamic/server strings MUST use safe text APIs only (C9).
- **FR-009**: GET/PUT MUST use `api(..., { suppressError: true, signal })` with AbortController @ `PENDING_ACTION_TIMEOUT_MS` (**Q2 A**) and failure classification per **Q5 A**.
- **FR-010**: Verification MUST satisfy C10 (jsdom + Playwright in `S51_17_KioskPasswordsPanelE2eTests.cs` per **Q7 A**; no Skip; no regex-proof tests). Zero `cp-layer.js` edits (**Q6 A**).

### Key Entities

- **Kiosk credential status (read model)**: `managerSet`, `operatorSet` (booleans); timestamps present in JSON but unused in MVP UI.
- **Kiosk credential write**: path role `manager` | `operator`; body `{ newPassword: string }`; success empty `204`.
- **Panel card UI state** (client-only): badge mode, field values, eye visibility, busy, field errors, advisories, result line.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Manager/Owner can create and replace both role passwords end-to-end against the real API with badge persistence after reload (Playwright).
- **SC-002**: Operator never sees the section and never triggers GET on login/refresh (jsdom + Playwright).
- **SC-003**: All C1–C9 behaviours covered by real-DOM jsdom selftests listed in C10; build clean (0 warnings/0 errors).
- **SC-004**: Zero C# / EF / `.github` / `package*.json` diff in the implement PR; server behaviour unchanged from `ed3f35b9`.

---

## Locked Persian / shared strings (do not invent; do not alter)

From Ui/Ux v2.2 §14 and criteria citations (panel uses these; tray-only keys are listed as **out**):

| Key | Text |
| --- | --- |
| `kioskpw.title` | رمزهای کیوسک |
| `kioskpw.body` | کیوسک‌ها رمز تازه را با اتصال بعدی می‌گیرند. |
| `kioskpw.manager.title` | رمز مدیر کیوسک |
| `kioskpw.operator.title` | رمز اپراتور کیوسک |
| `kioskpw.status.set` | ساخته شده |
| `kioskpw.status.unset` | هنوز ساخته نشده |
| `kioskpw.manager.desc` | کیوسک‌ها در راه‌اندازی اول همین رمز را می‌پرسند. منوی مدیر کیوسک هم با همین رمز باز می‌شود. |
| `kioskpw.operator.desc` | منوی اپراتور کیوسک با این رمز باز می‌شود. |
| `kioskpw.field.new` | رمز تازه |
| `kioskpw.field.hint` | دست‌کم ۶ نویسه؛ فقط حرف لاتین و رقم. |
| `kioskpw.field.repeat` | تکرار رمز تازه |
| `kioskpw.btn.create` | ساختن رمز |
| `kioskpw.btn.change` | عوض کردن رمز |
| `kioskpw.btn.saving` | در حال ذخیره… |
| `kioskpw.loading` | در حال خواندن… |
| `cp.retry` | تلاش دوباره |
| `kioskpw.err.newEmpty` | رمز تازه را وارد کنید. |
| `kioskpw.err.repeatEmpty` | رمز تازه را دوباره وارد کنید. |
| `kioskpw.err.tooShort` | رمز باید دست‌کم ۶ نویسه باشد. |
| `kioskpw.err.charset` | رمز فقط حرف لاتین و رقم می‌پذیرد. |
| `kioskpw.err.mismatch` | دو رمز یکی نیستند. |
| `kioskpw.err.mustDiffer` | رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند. |
| `kioskpw.warn.caps` | کلید ⁨Caps Lock⁩ روشن است. |
| `kioskpw.err.persianLayout` | زبان صفحه‌کلید فارسی است. رمز فقط حرف لاتین و رقم می‌پذیرد. |
| `kioskpw.saved` | ذخیره شد. با اتصال بعدی کیوسک اعمال می‌شود. |
| `kioskpw.err.offlinePanel` | سرور در دسترس نیست. اتصال را بررسی کنید. |
| `cp.err.generic` | کار انجام نشد. دوباره تلاش کنید. |
| `kioskpw.err.role` | فقط مدیر یا مالک می‌تواند رمزهای کیوسک را بسازد یا عوض کند. |
| `kioskpw.eye.show` | نمایش رمز |
| `kioskpw.eye.hide` | پنهان کردن رمز |
| `cp.err.timeout` (existing `app.js` / `cp-layer.js`) | زمان درخواست تمام شد؛ دوباره تلاش کنید. |
| `kioskpw.err.readFail` | وضعیت رمزها خوانده نشد. |

**Tray-only (must NOT appear in panel UI):** `kioskpw.err.offline`, `kioskpw.err.generic`, `kioskpw.err.relogin`.

Server already returns matching format / must-differ Persian; panel maps per C8. Server forbidden sentence `"فقط مدیر یا مالک مجاز است."` remains API-level; mid-session section chrome uses `kioskpw.err.role` (C1).

---

## Clarifications

**Status**: **LOCKED** 2026-12-19 20:06 Tehran. Author: **بن**. Message id: **`ask-jbkrse`**. Answers recorded **verbatim** below. Agent must not alter wording. Roster remains in `clarify-questions.md`.

### Q1 = A (DOM anchor)

Mount `<section id="kioskPasswordsSection" aria-labelledby="kioskPasswordsTitle">` inside `#managerPanel` immediately after `#pllIpLocksSection` when present (else append as last child of `#managerPanel`); destroy/remove on non-Manager/Owner like `pllRefreshForRole`; auto-`GET` only when mounted for Manager/Owner.

### Q2 = A (`suppressError` + AbortController timeout)

Every `GET` and `PUT /api/operator/kiosk-credentials` uses `api(..., { suppressError: true, signal })` so global `#error` stays clean; both `PUT` and `GET` use `AbortController` aborted at `PENDING_ACTION_TIMEOUT_MS` (honouring `window.__pendingActionTimeoutMs` override).

### Q3 = A (mount strategy)

Dynamic ensure/destroy (PLL-like): build section in JS on Manager/Owner refresh, `remove()` on Operator / logout / mid-session `403`, CSS in `index.html`.

### Q4 = A (manager chrome)

Section-only (header + body per Ui/Ux v2.2 §5.1); no «کاربران» / «رمزهای کیوسک» chip row in this slice (avoids dead control before `S51-16`).

### Q5 = A (transport failure classification)

Mirror existing panel heuristics: `AbortError` → `cp.err.timeout` («زمان درخواست تمام شد؛ دوباره تلاش کنید.»); `TypeError` / network failure without `status` → `kioskpw.err.offlinePanel`; HTTP non-OK with `status` → `GET` `kioskpw.err.readFail` (except `403` → `kioskpw.err.role`), `PUT` per C8 table.

### Q6 = A (`cp-layer.js`)

Zero `cp-layer.js` edits — implement entirely in `app.js` + `index.html` (smallest Track P blast radius).

### Q7 = A (Playwright E2E home)

New focused Playwright E2E file `tests/GameClub.Server.Tests/S51_17_KioskPasswordsPanelE2eTests.cs` using existing `GameClubWebApplicationFactory` + Playwright patterns (do not expand `OperatorPanelE2eTests.cs`).

---

## Assumptions (non-criteria; superseded by clarify answers above)

- Server endpoints on `ed3f35b9` already match Ui/Ux v2.2 API contract; implement will not change them.
- Feature artifacts live under `specs/016-…` (repo convention), not under `.specify/specs/`.
- Figma frames / script `13b-kiosk-passwords.js` are design references only for this Track P slice (Q4 A: no live chip chrome).
- Existing `s51-02..s51-07` selftests remain green without modification beyond additive `s51-17` wiring.

---

## Settled (do not re-ask)

- Panel page only; no kiosk rule (`t657u`).
- **No «رمز فعلی»** on the panel (tray only).
- Zero C# / EF / `.github` / `package*.json` in implement.
- Zero `cp-layer.js` (Q6 A); new E2E file only (Q7 A).
- Timestamps hidden in MVP.
- No replace-confirmation dialog.
- Operator: no section at all (not a disabled placeholder).
- Invented Persian = defect; locked table above is the copy source.
- Mutants locked after plan, before implement.
