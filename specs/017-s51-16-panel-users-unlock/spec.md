# Feature Specification: S51-16 Operator panel «کاربران» (account unlock / Track P)

**Feature Branch**: `cursor/s51-16-panel-users-unlock` (git); SpecKit dir `specs/017-s51-16-panel-users-unlock`

**Created**: 2026-12-19

**Status**: Draft after `/speckit.specify` + `/speckit.clarify` — **HARD STOP** before `/speckit.plan`. Do **not** edit `src/**` or `tests/**`. Do **not** `git push`. Do **not** open, close, or merge any PR. Open questions live only in `clarify-questions.md` (agent must **not** answer them).

**Input**: S51-16 Stage 1 — `/speckit.specify` + `/speckit.clarify` ONLY (STOP before `plan`)

**Product / copy**: Artifacts English except operator-visible Persian locked in criteria C1–C5 / Ui/Ux v2.8 §5.10 (`users.unlock`) / existing `wwwroot/operator/**` / remapped server `message` strings. **Invented Persian = defect.** Open Persian gaps → `clarify-questions.md` § PERSIAN UI COPY.

**Base commit**: `cc3548e4ce3abb3ef3d97740161a6006a66561d0` (`main`, verified `git rev-parse HEAD`)

**Criteria source**: LOCK `/cursor/stores/bot/s51-16/criteria.md` (sha256 `a28258076d8b325a2b20b679055226b8f1d5fe9f67c4117c81037589e73cff02`) — **C1..C5 + C10..C11** below are **verbatim intents**. Do not add, rewrite, or weaken. **C6..C9 deferred** (Option A).

**Pinned Ui/Ux**: `/cursor/stores/bot/s51-16/spec-mvp-inpage-forms.md` **v2.8** (sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`) — §5.10 account lock + key `users.unlock` «باز کردن قفل».

**Scope source**: Brief + criteria **Q1 = Option A** (Strict Track P).

**Related (read-only)**: `#pllIpLocksSection` / `pllRefreshForRole` / `pllFmtRemaining`; `#kioskPasswordsSection` / `kioskpwRefreshForRole` (PR #107); server `OperatorPanelController` users/unlock; `OperatorUserService`; `PanelLoginLockTests` (API only). Concrete mutants after `/speckit.plan`, before implement.

---

## Goal

Add the Manager/Owner-only in-page section «کاربران» (`#usersAdminSection`) to the operator panel so managers can see account lock state (badge + remaining time from `lockedUntilUtc`) and unlock other users' locked accounts via `users.unlock` («باز کردن قفل»), calling existing `GET /api/operator/users` and `POST /api/operator/users/{id}/unlock` — **zero** C# / EF / CI / `package*.json` edits — proven by real-DOM jsdom selftests and real-Chromium Playwright E2E.

**Out of this Stage / implement slice (Option A):** «حساب من» change-own-PIN, set-operator-PIN, `cp-layer` `Kind=Password`, Create User form (`POST /api/operator/users` UI), and any Track S server PIN endpoints (do not exist on `main`).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `cc3548e4ce3abb3ef3d97740161a6006a66561d0`; branch `cursor/s51-16-panel-users-unlock` created from that SHA |
| Feature dir | **PASS** — NEW `specs/017-s51-16-panel-users-unlock` (next after `016-s51-17-panel-kiosk-passwords`) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` committed; feature artifacts under repo `specs/`) |
| Criteria hash | **PASS** — sha256 `a28258076d8b325a2b20b679055226b8f1d5fe9f67c4117c81037589e73cff02` |
| Ui/Ux v2.8 hash | **PASS** — sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b` |
| Goal already met? | **NO** — no `#usersAdminSection` / users-list UI in `index.html`/`app.js`; login stores `currentRole` only (not `currentUserId` / `currentUsername`); zero jsdom/Playwright coverage for users unlock UI |

### Observed `main` (`cc3548e4`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Login | `OperatorControllers.cs` `POST /api/operator/auth/login` → `200` `{ id, username, role }` + HttpOnly cookie; `app.js:882` sets `currentRole = user.role` only |
| `GET /api/operator/users` | `OperatorControllers.cs:539–551` → `200` array of `{ id, username, role, isLocked, lockedUntilUtc }`; `OperatorUserService.ListAsync` has **no** `RequireManager()` (any authenticated operator can GET); panel must still gate mount + issue **0** GET for Operator |
| `POST /api/operator/users/{id}/unlock` | `:553–558` → `204`; `UnlockAsync` `RequireManager()`; `403 self_unlock_forbidden` English message remapped by `BillingExceptionUserMessages` to «کار انجام نشد. دوباره تلاش کنید.»; `404 not_found`; idempotent clear if not locked |
| `POST /api/operator/users` | Create exists (`201`) — **UI out of scope** (settled Q3) |
| Change-own-PIN / set-operator-PIN | **No** HTTP endpoints on `main` (CLI `--set-pin` only) — deferred |
| `#managerPanel` order today | Dynamic: `#pllIpLocksSection` then `#kioskPasswordsSection` (`kioskpwInsertSection` after PLL); **no** users section |
| Role refresh hooks | Login (`app.js:895–896`) + `refreshCafeSettingsUi` (`:3330–3335`) call `pllRefreshForRole` / `kioskpwRefreshForRole` |
| `pllFmtRemaining(sec)` | `app.js:4362–4370` — clamp ≥0; `h:mm:ss` if hours else `mm:ss` (Latin digits) |
| `api()` | `:209–245` — `{ suppressError: true }` skips `#error` paint; attaches `err.status`/`err.code`; 204 → `null` |
| Timeout | `PENDING_ACTION_TIMEOUT_MS = 15000`; AbortController patterns in pending/kioskpw |
| `cp.err.generic` / timeout | `cp-layer.js:5–6` — «کار انجام نشد. دوباره تلاش کنید.» / «زمان درخواست تمام شد؛ دوباره تلاش کنید.» |
| Ui/Ux v2.8 users copy | Only locked key `users.unlock` = «باز کردن قفل» (§5.10); success toast rule §5.7: if page shows change, **no** toast by default |
| Existing UI tests | `PanelLoginLockTests` cover unlock API; no panel users-section jsdom/E2E |

---

## Settled PO decisions (do **not** re-ask)

| ID | Decision | Effect |
| --- | --- | --- |
| **Q1 = A** | Strict Track P | Allow-list: `wwwroot/operator/**` + `tests/GameClub.Server.Tests/**` + `specs/017-…/**` only. **ZERO** `src/**/*.cs`, EF, `.github/**`, `package*.json`. Scope = **C1..C5 + C10..C11**. Defer «حساب من» / set-PIN / `Kind=Password` (C6–C9). |
| **Q2** | Mount after kiosk passwords | `#usersAdminSection` inside `#managerPanel` **immediately after** `#kioskPasswordsSection` (order: `#pllIpLocksSection` → `#kioskPasswordsSection` → `#usersAdminSection`). |
| **Q3** | Create User out of scope | No «ساخت کاربر» / `POST /api/operator/users` form in this slice. |
| **Q4** | Remaining-time format | Match existing `pllFmtRemaining` Persian minute/second remaining-time **format style** (same helper semantics as IP-locks UI). |

---

## Scope allow-list (later implement; this run writes specs only)

**Strict Track P allow-list** — ONLY these paths may change in later implement:

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/index.html` | Scoped CSS as needed |
| `src/GameClub.Server/wwwroot/operator/app.js` | Login identity vars; ensure/destroy; GET/POST unlock; states |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | Path allow-listed by C1; **whether any edit is needed is open** → `clarify-questions.md` |
| `tests/GameClub.Server.Tests/**` | `Scripts/s51-16-*.mjs` + xUnit wrappers + new Playwright E2E file (exact name open) |
| `specs/017-s51-16-panel-users-unlock/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- **ZERO** `src/**/*.cs` (including adding `RequireManager()` on `ListAsync` — panel enforces Operator zero-GET)
- EF migrations, `.github/**`, `package*.json`
- Edits that regress `#pllIpLocksSection` or `#kioskPasswordsSection` behaviour
- Edits to existing `OperatorPanelE2eTests.cs` (prefer new E2E file — exact home open in clarify)
- Create User UI; «حساب من»; set-operator-PIN; `Kind=Password`
- Kiosk lock / kiosk-password rules mixed into this section
- Invented Persian copy
- `/speckit.plan` / `/speckit.tasks` / `/speckit.implement` until coordinator unlocks them

---

## Criteria (in scope) — C1..C5 + C10..C11

### C1 — Allowed & Forbidden Paths

As allow-list / out-of-scope tables above. Existing IP-lock UI and kiosk-passwords UI remain intact with **zero regression**.

### C2 — Role Visibility, Self Identity & Mount Lifecycle

- On `POST /api/operator/auth/login` success, store `currentUserId = user.id` and `currentUsername = user.username` alongside `currentRole = user.role` (**in memory only**, never `localStorage` / `sessionStorage`).
- «کاربران» section (`#usersAdminSection`) mounts inside `#managerPanel` **only** when `currentRole === "Manager" || currentRole === "Owner"`, placement per **Q2** (immediately after `#kioskPasswordsSection`).
- When `currentRole === "Operator"` (login or role downgrade): section not mounted / immediately removed; in-flight requests aborted/ignored; **zero** `GET /api/operator/users`.
- Guard against duplicate initial `GET /api/operator/users` during login (`refreshCafeSettingsUi()` + login hook); preserve section state on same-role re-refresh (same pattern intent as `kioskpwRefreshForRole` / `pllRefreshForRole`).

### C3 — Users List, Lock Status Badge & Remaining Time (`GET /api/operator/users`)

- Initial mount: Persian loading indicator (`در حال خواندن…`) and a manual refresh button (label string: see PERSIAN UI COPY open questions — criteria cites `بروزرسانی`) without painting global `#error` (`suppressError: true`).
- On `GET` failure (offline/`TypeError`/`AbortError` vs `401`/`403`/`500`): inline Persian error inside `#usersAdminSection` with `تلاش دوباره` retry (except `403`, which shows role error **with no retry button**). Exact failure sentences: open if not already locked in existing panel strings — see `clarify-questions.md`.
- For each `{ id, username, role, isLocked, lockedUntilUtc }`:
  - Render `username` and localized role (`مالک` / `مدیر` / `اپراتور`) via `textContent` only.
  - `isLocked === false` (or `lockedUntilUtc` null/expired): active/unlocked badge; **no** unlock button; **no** remaining time.
  - `isLocked === true` and `lockedUntilUtc` in the future: locked badge + remaining lock time derived from `Date.parse(lockedUntilUtc) - now`, format per **Q4** (`pllFmtRemaining` style).
  - **No stale negative countdowns:** clamp at `0`; never render negative numbers; at `0`, clear timer or refresh cleanly.

### C4 — Account Unlock (`POST /api/operator/users/{id}/unlock`)

- Unlock button label: Ui/Ux v2.8 key `users.unlock` = **«باز کردن قفل»**.
- Button **only** when `isLocked === true` **and** `u.id !== currentUserId` (never on self row; §5.10).
- Click → **per-row busy lock** (disable that row's unlock button; no duplicate POST; other rows stay interactive); `AbortController` timeout; `suppressError: true`.
- On `204`: clear locked state / refresh list so row shows unlocked and button disappears; concise Persian inline confirmation **or** toast per success rules — **open** (criteria vs Ui/Ux §5.7) → clarify.
- On error (never paint global `#error`):
  - `403 self_unlock_forbidden`: clear Persian inline (never raw English `"Cannot unlock your own account."`). Exact sentence open if remapped generic is insufficient → clarify.
  - `403` (forbidden): tear down / role-forbidden inline; **no** retry.
  - `404` / `500` / `401` / offline / timeout: Persian inline (`cp.err.generic` / offline / `cp.err.timeout`); preserve table; re-enable button.
- Strictly separate from IP unlock (`#pllIpLocksSection` / `iplock.unlock` may unlock own IP; `#usersAdminSection` / `users.unlock` forbids self-unlock).

### C5 — Responsive 390px Phone-First Layout, Anti-XSS & Copy Hygiene

- Clean at `390px` (no horizontal overflow; 44px touch targets) and desktop.
- **Anti-XSS (`SEC-U1`):** username, errors, role names via `textContent` / `createTextNode` only — **zero** unescaped data in `innerHTML` / `outerHTML` / `insertAdjacentHTML`.
- All user-visible copy Persian from Ui/Ux v2.8, criteria, existing `wwwroot/operator/**`, or existing remapped server messages; **zero** kiosk lock/password copy mixed in.

### C10 — Real-DOM JS Selftests & Real-Chromium Playwright E2E

- `tests/GameClub.Server.Tests/Scripts/s51-16-*.mjs` + xUnit `S51_16_*JsTests.cs` (jsdom; **0** regex/source-text proof).
- Playwright E2E (`S51_16_*PanelE2eTests.cs` naming open): **0 `Skip =`**, **0 fake-green**, covering:
  1. Manager/Owner sees «کاربران», locked user + remaining time, unlock via «باز کردن قفل», reload confirms unlocked.
  2. Self-row never exposes unlock; `403 self_unlock_forbidden` handled cleanly; Operator sees no section and fires **0** `GET /api/operator/users`.
  3. Option B PIN scenarios — **N/A** under Q1 A.

### C11 — High-Level Mutant Intents (concrete needles after `plan`)

- `MI-01` … `MI-09` as in criteria (role leak; missing/duplicate GET; remaining-time math; self unlock button; per-row busy; 204 state; error mapping/`#error`; XSS; PLL/kioskpw regression).
- `MI-10..MI-14` — **N/A** (Option B only).

### Explicitly deferred (Q1 A) — do not implement

- **C6..C9** «حساب من», set-operator-PIN, `Kind=Password`.

---

## User scenarios & testing *(mandatory)*

### User Story 1 — Manager views locked users and unlocks another account (Priority: P1)

A Manager (or Owner) opens the manager area, sees «کاربران» after «رمزهای کیوسک», waits for the users list, sees a locked non-self row with remaining time and «باز کردن قفل», unlocks it, and the row becomes unlocked without painting `#error`.

**Why this priority**: Core Track P value of S51-16 Option A.

**Independent Test**: jsdom + Playwright Manager login → section after `#kioskPasswordsSection` → GET → unlock → 204 UI update; Operator → no section / 0 GET.

**Acceptance Scenarios**:

1. **Given** Manager login, **When** panel loads, **Then** `#usersAdminSection` mounts after `#kioskPasswordsSection`, loading then list; `currentUserId`/`currentUsername` set in memory only.
2. **Given** locked user `id ≠ currentUserId`, **When** «باز کردن قفل» clicked, **Then** one `POST …/unlock` → `204` → row unlocked, button gone, `#error` empty.
3. **Given** Operator role, **When** login/refresh, **Then** no `#usersAdminSection` and 0 `GET /api/operator/users`.

---

### User Story 2 — Self-row never unlocks; errors stay inline (Priority: P1)

Self row never shows unlock; forced or accidental `self_unlock_forbidden` stays inline Persian; 403 role tears down without retry; transport errors keep table and re-enable the button.

**Why this priority**: §5.10 / server contract and SEC against `#error` leak.

**Independent Test**: jsdom self-row assertion; mock 403/404/500/offline/timeout.

**Acceptance Scenarios**:

1. **Given** Manager whose own account is locked, **When** list renders, **Then** self row has no «باز کردن قفل».
2. **Given** unlock returns `403 self_unlock_forbidden`, **Then** inline Persian (not English; not `#error`).
3. **Given** unlock timeout/offline, **Then** inline timeout/offline copy; row interactive again.

---

### User Story 3 — Remaining time clamp & refresh (Priority: P2)

Remaining time uses **Q4** `pllFmtRemaining` style, never goes negative, and at zero clears/refreshes cleanly.

**Why this priority**: Criteria C3 anti-stale countdown.

**Independent Test**: jsdom with fixed `now` / `lockedUntilUtc` past and near-zero.

**Acceptance Scenarios**:

1. **Given** `lockedUntilUtc` 90s ahead, **Then** remaining displays in `pllFmtRemaining` style (not negative).
2. **Given** remaining reaches 0, **Then** no `-1`; timer cleared or list refreshed.

---

### User Story 4 — No regression to IP locks / kiosk passwords (Priority: P2)

Mounting users section does not break `#pllIpLocksSection` or `#kioskPasswordsSection` (DOM order, role teardown, unlock semantics).

**Why this priority**: C1 / MI-09.

**Independent Test**: existing PLL / kioskpw jsdom or E2E still green; users insertAfter kioskpw only.

**Acceptance Scenarios**:

1. **Given** Manager, **When** all three sections mount, **Then** DOM order PLL → kioskpw → users.
2. **Given** Operator, **When** refresh, **Then** all three manager-only sections absent / destroyed with 0 forbidden GETs.

---

### Edge Cases

- `lockedUntilUtc` null while `isLocked` true (treat as unlocked / no remaining / no unlock — exact handling may need clarify if observed).
- Idempotent unlock when server returns 204 for already-unlocked (button should not have been shown).
- Duplicate login GET prevented when both login hook and `refreshCafeSettingsUi` run.
- XSS payload in `username` or server `message` → text only.
- English server messages → remapped Persian / `cp.err.generic` / console hygiene; never raw English in UI.
- 390px layout; ≥44px unlock target.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: On login success, panel MUST store `currentUserId` and `currentUsername` in memory with `currentRole` (C2).
- **FR-002**: `#usersAdminSection` MUST mount only for Manager/Owner, immediately after `#kioskPasswordsSection` (**Q2**), and MUST NOT exist / MUST NOT GET for Operator (C2).
- **FR-003**: Panel MUST load `GET /api/operator/users` with loading/error/retry states and `suppressError: true` (C3); exact offline/readFail/role sentences per locked copy sources or clarify answers.
- **FR-004**: Rows MUST render username + role labels via safe text APIs; locked rows show badge + remaining time per **Q4**; unlocked rows show no unlock control (C3/C5).
- **FR-005**: Unlock control MUST use label «باز کردن قفل» (`users.unlock`), only on locked non-self rows, with per-row busy and `POST /api/operator/users/{id}/unlock` (C4).
- **FR-006**: `204` MUST refresh row to unlocked; errors MUST map per C4 without painting `#error`.
- **FR-007**: Layout MUST be 390px-first with anti-XSS and zero kiosk-rule mix-in (C5).
- **FR-008**: Verification MUST satisfy C10 (jsdom + Playwright); mutants MI-01..MI-09 (C11). Exact E2E file name / mount strategy / success feedback / optional `cp-layer.js` touch left open in `clarify-questions.md`.
- **FR-009**: Implement MUST NOT include Create User UI (**Q3**), PIN flows (C6–C9), or any `src/**/*.cs` / EF / CI / `package*.json` (**Q1 A**).

### Key Entities

- **Operator user list row**: `{ id, username, role, isLocked, lockedUntilUtc }` from GET.
- **Session identity (client memory)**: `currentUserId`, `currentUsername`, `currentRole`.
- **Unlock action**: `POST /api/operator/users/{id}/unlock` → `204` or error `{ code, message }`.

---

## Success criteria *(mandatory)*

- Manager/Owner can unlock another locked account from «کاربران» with «باز کردن قفل» and see unlocked state without `#error`.
- Operator never sees the section and never triggers `GET /api/operator/users`.
- Self-row never offers unlock; remaining time never negative; XSS-safe rendering.
- Zero regression on PLL and kiosk-passwords sections.
- C10 tests green (0 Skip); allow-list-only diff under Q1 A.

---

## Assumptions

- Server unlock/list contracts on `cc3548e4` remain as inspected; panel compensates for missing `RequireManager()` on GET by never calling it as Operator.
- Role strings from API are `Owner` / `Manager` / `Operator` (enum `.ToString()`).
- Existing strings `در حال خواندن…`, `تلاش دوباره`, `cp.err.generic`, `cp.err.timeout`, and offline «سرور در دسترس نیست. اتصال را بررسی کنید.» (used by PLL/kioskpw) remain available reuse candidates where clarify does not require a users-specific sentence.
- Open ambiguities are recorded in `clarify-questions.md` and must be answered by بن/صادق before `/speckit.plan` locks them into this `spec.md`.

---

## Clarifications

**Settled (this Stage 1 brief):** Q1 A, Q2 (after `#kioskPasswordsSection`), Q3 (no Create User), Q4 (`pllFmtRemaining` style).

**Open:** see `clarify-questions.md` — agent must not pick options.
