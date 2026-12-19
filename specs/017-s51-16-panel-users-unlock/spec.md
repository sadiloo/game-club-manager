# Feature Specification: S51-16 Operator panel «کاربران» (account unlock / Track P)

**Feature Branch**: `cursor/s51-16-panel-users-unlock` (git); SpecKit dir `specs/017-s51-16-panel-users-unlock`

**Created**: 2026-12-19

**Status**: Clarify locked (Q1–Q4 Stage 1; T1–T7 + PC-1–PC-6 Stage 2). **Plan + tasks + analyze written** — **HARD STOP** before `/speckit.implement`. Do **not** edit `src/**` or `tests/**` this stage. Do **not** `git push`. Do **not** open, close, or merge any PR. Implement waits for `APPROVED: implement specs/017-s51-16-panel-users-unlock` after review locks concrete mutants.

**Input**: S51-16 Stage 2 — Record clarify answers + `/speckit.plan` + `/speckit.tasks` + `/speckit.analyze` ONLY

**Product / copy**: Artifacts English except operator-visible Persian locked in § Locked Persian / Clarifications / Ui/Ux v2.8 §5.10 (`users.unlock`) / criteria C1–C5 / existing `wwwroot/operator/**` reuse (`در حال خواندن…`, `تلاش دوباره`, `cp.err.generic`, `cp.err.timeout`). **Invented Persian = defect.**

**Base commit**: `cc3548e4ce3abb3ef3d97740161a6006a66561d0` (`main`, verified at Stage 1)

**Criteria source**: LOCK `/cursor/stores/bot/s51-16/criteria.md` (sha256 `a28258076d8b325a2b20b679055226b8f1d5fe9f67c4117c81037589e73cff02`) — **C1..C5 + C10..C11**. **C6..C9 deferred** (Q1 A).

**Pinned Ui/Ux**: `/cursor/stores/bot/s51-16/spec-mvp-inpage-forms.md` **v2.8** (sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`) — §5.10 / §5.7.

**Scope source**: Brief + **Q1 = Option A** (Strict Track P).

**Related (read-only)**: `#pllIpLocksSection` / `pllFmtRemaining`; `#kioskPasswordsSection`; server users/unlock endpoints. Mutant needles locked after plan review, before implement.

---

## Goal

Add the Manager/Owner-only in-page section «کاربران» (`#usersAdminSection`) to the operator panel so managers can see account lock state (badge + remaining time from `lockedUntilUtc`) and unlock other users' locked accounts via `users.unlock` («باز کردن قفل»), calling existing `GET /api/operator/users` and `POST /api/operator/users/{id}/unlock` — **zero** C# / EF / CI / `package*.json` / `cp-layer.js` edits — proven by real-DOM jsdom selftests and real-Chromium Playwright E2E (`S51_16_UsersUnlockPanelE2eTests.cs`).

**Out of scope (Q1 A):** «حساب من», set-operator-PIN, `Kind=Password`, Create User UI, Track S PIN endpoints.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — Stage 1 on `cc3548e4ce3abb3ef3d97740161a6006a66561d0`; branch `cursor/s51-16-panel-users-unlock` |
| Feature dir | **PASS** — `specs/017-s51-16-panel-users-unlock` |
| Criteria / Ui/Ux hashes | **PASS** — as pinned above |
| Goal already met? | **NO** — no `#usersAdminSection`; login lacks `currentUserId` / `currentUsername`; no s51-16 jsdom/E2E |

### Observed `main` (`cc3548e4`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Login | `200` `{ id, username, role }` + HttpOnly cookie; `app.js` stores `currentRole` only today |
| `GET /api/operator/users` | `200` `[{ id, username, role, isLocked, lockedUntilUtc }]`; **no** server `RequireManager()` on list — panel must zero-GET for Operator |
| `POST /api/operator/users/{id}/unlock` | `204`; `RequireManager()`; `403 self_unlock_forbidden`; `404 not_found`; idempotent if not locked |
| Mount order today | `#pllIpLocksSection` → `#kioskPasswordsSection`; no users section |
| `pllFmtRemaining` | Latin `mm:ss` / `h:mm:ss`, clamp ≥0 |
| `api()` | `{ suppressError: true }` + `signal`; 204 → `null` |
| Timeout | `PENDING_ACTION_TIMEOUT_MS = 15000`; honour `window.__pendingActionTimeoutMs` |

---

## Settled PO decisions (do **not** re-ask)

| ID | Decision | Effect |
| --- | --- | --- |
| **Q1 = A** | Strict Track P | `app.js` + `index.html` + tests + specs only; **ZERO** `src/**/*.cs`, EF, `.github/**`, `package*.json`, **`cp-layer.js` (T5 A)** |
| **Q2** | After kiosk passwords | `#pllIpLocksSection` → `#kioskPasswordsSection` → `#usersAdminSection` |
| **Q3** | No Create User UI | List + lock remaining + unlock only |
| **Q4** | `pllFmtRemaining` style | Confirmed as **exact reuse** by **T3 A** (Latin digits) |

---

## Clarifications

### Stage 1 (brief) — Q1–Q4

| ID | Answer | Source |
| --- | --- | --- |
| Q1 | **A** — Strict Track P; defer PIN / «حساب من» | Brief / بن |
| Q2 | Mount `#usersAdminSection` immediately after `#kioskPasswordsSection` | Brief / بن |
| Q3 | Create User UI **out of scope** | Brief / بن |
| Q4 | Remaining-time format matches `pllFmtRemaining` | Brief / بن |

### Stage 2 locked answers — **2026-12-19 22:21 Tehran**, message id **`ask-rbsw2v`**

#### Technical (`T1..T7`) — locked by **بن**

| ID | Answer | Ruling (verbatim intent) |
| --- | --- | --- |
| **T1 = A** | Dynamic ensure/destroy in JS (PLL/kioskpw-like) + CSS in `index.html` |
| **T2 = A** | Silent / page-shows-change on `204` per Ui/Ux §5.7 — row updates to unlocked; **no** toast / **no** extra success sentence |
| **T3 = A** | Exact `pllFmtRemaining` reuse — Latin digits, matching `#pllIpLocksSection` |
| **T4 = A** | Both `GET` & `POST …/unlock` use `api(..., { suppressError: true, signal })` + `AbortController` @ `PENDING_ACTION_TIMEOUT_MS`, honouring `window.__pendingActionTimeoutMs` |
| **T5 = A** | Zero `cp-layer.js` edits — `app.js` + `index.html` only |
| **T6 = A** | New focused `tests/GameClub.Server.Tests/S51_16_UsersUnlockPanelE2eTests.cs` |
| **T7 = A** | Local 1s tick; at `<= 0` treat row as unlocked in UI **without** forced immediate `GET` |

#### Persian UI Copy (`PC-1..PC-6`) — locked by **Ui/Ux**

| ID | Locked string(s) |
| --- | --- |
| **PC-1** | Manual refresh button: `تازه‌سازی` |
| **PC-2** | Locked badge: `قفل‌شده` · Unlocked badge: `فعال` |
| **PC-3** | **N/A** (`T2 = A`) |
| **PC-4** | `403 self_unlock_forbidden` inline: `قفل حساب خودتان را نمی‌توانید باز کنید.` |
| **PC-5** | `offline`: `سرور در دسترس نیست. اتصال را بررسی کنید.` · `readFail`: `فهرست کاربران خوانده نشد.` · `roleForbidden`: `فقط مدیر یا مالک می‌تواند این کار را انجام دهد.` |
| **PC-6** | Title: `کاربران` · Helper body (`color/muted`, one line): `فهرست حساب‌های پنل و وضعیت قفل ورود آن‌ها.` |

Open slots: **none**. No `[NEEDS CLARIFICATION]` remain.

---

## Locked Persian copy (verbatim — zero invention)

| Key / use | Exact string | Source |
| --- | --- | --- |
| `users.title` | کاربران | PC-6 |
| `users.body` | فهرست حساب‌های پنل و وضعیت قفل ورود آن‌ها. | PC-6 |
| `users.refresh` | تازه‌سازی | PC-1 |
| `users.loading` | در حال خواندن… | criteria C3 / existing panel |
| `cp.retry` | تلاش دوباره | criteria C3 / existing panel |
| `users.badge.locked` | قفل‌شده | PC-2 |
| `users.badge.active` | فعال | PC-2 |
| `users.unlock` | باز کردن قفل | Ui/Ux v2.8 §5.10 |
| `users.role.Owner` | مالک | criteria C3 |
| `users.role.Manager` | مدیر | criteria C3 |
| `users.role.Operator` | اپراتور | criteria C3 |
| `users.err.offline` | سرور در دسترس نیست. اتصال را بررسی کنید. | PC-5 |
| `users.err.readFail` | فهرست کاربران خوانده نشد. | PC-5 |
| `users.err.role` | فقط مدیر یا مالک می‌تواند این کار را انجام دهد. | PC-5 |
| `users.err.selfUnlock` | قفل حساب خودتان را نمی‌توانید باز کنید. | PC-4 |
| `cp.err.generic` | کار انجام نشد. دوباره تلاش کنید. | existing `cp-layer.js` string (reuse; **no** file edit) |
| `cp.err.timeout` | زمان درخواست تمام شد؛ دوباره تلاش کنید. | existing `cp-layer.js` string (reuse; **no** file edit) |

---

## Scope allow-list (later implement)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/index.html` | Scoped `.users-*` CSS only |
| `src/GameClub.Server/wwwroot/operator/app.js` | Identity + users admin UI (**T1 A** / **T5 A**) |
| `tests/GameClub.Server.Tests/Scripts/s51-16-*.mjs` | jsdom selftests |
| `tests/GameClub.Server.Tests/S51_16_*JsTests.cs` | `NodeScriptRunner` wrappers |
| `tests/GameClub.Server.Tests/S51_16_UsersUnlockPanelE2eTests.cs` | Playwright (**T6 A**) |
| `specs/017-s51-16-panel-users-unlock/**` | Spec artifacts |

### Forbidden

- **ZERO** `cp-layer.js` (**T5 A**)
- **ZERO** `src/**/*.cs`, EF, `.github/**`, `package*.json`
- **ZERO** edits to `OperatorPanelE2eTests.cs` (**T6 A**)
- Regression to `#pllIpLocksSection` / `#kioskPasswordsSection`
- Create User UI; PIN flows; invented Persian

---

## Criteria (in scope) — C1..C5 + C10..C11

### C1 — Allowed & Forbidden Paths

As allow-list above. Zero regression on PLL / kioskpw.

### C2 — Role Visibility, Self Identity & Mount Lifecycle

- Login success: `currentUserId = user.id`, `currentUsername = user.username`, `currentRole = user.role` (memory only).
- `#usersAdminSection` only for Manager/Owner; placement **Q2**; lifecycle **T1 A**.
- Operator: destroy section; abort in-flight; **0** `GET /api/operator/users`.
- Duplicate initial GET guard (login + `refreshCafeSettingsUi`); preserve state on same-role re-refresh.

### C3 — Users List, Lock Status Badge & Remaining Time

- Loading: `در حال خواندن…`; refresh button: `تازه‌سازی` (**PC-1**); `suppressError: true` (**T4 A**).
- GET failures: offline / readFail + `تلاش دوباره`; `403` → `roleForbidden` (**PC-5**), **no** retry.
- Rows: `textContent` username; role `مالک`/`مدیر`/`اپراتور`; badges `قفل‌شده` / `فعال` (**PC-2**).
- Locked + future `lockedUntilUtc`: remaining via **exact** `pllFmtRemaining` (**T3 A** / **Q4**).
- `isLocked === false` OR `lockedUntilUtc` null/expired OR remaining ≤0 (**T7 A**): treat as unlocked in UI — badge `فعال`, no remaining, no unlock button; **no** forced GET at zero.
- Local **1s** tick (**T7 A**); never negative remaining.

### C4 — Account Unlock

- Button `باز کردن قفل` only if locked **and** `u.id !== currentUserId`.
- Per-row busy; `POST` with AbortController + `suppressError` (**T4 A**).
- `204`: update row to unlocked; **silent** (**T2 A** / §5.7) — no toast, no success sentence.
- Errors (never `#error`):
  - `403 self_unlock_forbidden` → **PC-4** string
  - `403` forbidden → roleForbidden teardown, no retry
  - `404`/`500`/`401` → `cp.err.generic` (or Persian server `message` if Persian); offline / timeout → PC-5 offline / `cp.err.timeout`; re-enable button
- Separate from IP unlock.

### C5 — 390px, Anti-XSS, Copy Hygiene

- 390px + 44px targets; `textContent` only for dynamic/server data; locked Persian table only; no kiosk copy mix-in.

### C10 — Verification

- `Scripts/s51-16-*.mjs` + `S51_16_*JsTests.cs` (0 regex-proof).
- Playwright **`S51_16_UsersUnlockPanelE2eTests.cs`** (**T6 A**): Manager/Owner unlock + reload; self-row / `self_unlock_forbidden`; Operator 0 section / 0 GET. **0 `Skip =`**.

### C11 — Mutant intents MI-01..MI-09

Concrete needles after plan review (see `plan.md` candidates). MI-10..MI-14 N/A.

### Deferred — C6..C9 (Q1 A)

---

## User scenarios & testing *(mandatory)*

### User Story 1 — Manager unlocks another account (Priority: P1)

Manager/Owner sees «کاربران» after «رمزهای کیوسک», locked non-self row with remaining + «باز کردن قفل», unlocks → silent unlocked row; `#error` empty.

**Acceptance**: mount after kioskpw; identity in memory; Operator 0 GET / no section.

### User Story 2 — Self-row & inline errors (Priority: P1)

Self-row no unlock; `self_unlock_forbidden` → PC-4; 403 role → PC-5 role, no retry; timeout/offline preserve table + re-enable.

### User Story 3 — Remaining time (Priority: P2)

`pllFmtRemaining` Latin; never negative; at ≤0 local unlock UI without forced GET (**T7 A**).

### User Story 4 — No PLL / kioskpw regression (Priority: P2)

DOM order PLL → kioskpw → users; Operator destroys all three manager-only sections without users GET.

### Edge Cases

- `isLocked` true but `lockedUntilUtc` null → treat unlocked (C3).
- Idempotent 204 if button somehow shown.
- Duplicate login GET prevented.
- XSS username/message → text only.
- English server message → never shown raw; use locked Persian / `cp.err.generic`.

---

## Requirements *(mandatory)*

- **FR-001**: Store `currentUserId` / `currentUsername` / `currentRole` in memory on login (C2).
- **FR-002**: Dynamic `#usersAdminSection` after `#kioskPasswordsSection` for Manager/Owner only (**Q2**, **T1 A**); Operator destroy + 0 GET.
- **FR-003**: GET with loading / PC-5 errors / retry; `suppressError` + AbortController (**T4 A**).
- **FR-004**: Safe-text rows; badges PC-2; remaining exact `pllFmtRemaining` (**T3 A**); 1s tick + ≤0 local unlock (**T7 A**).
- **FR-005**: Unlock `باز کردن قفل` non-self locked only; per-row busy; POST unlock (**T4 A**).
- **FR-006**: `204` silent row update (**T2 A**); errors per C4 / PC-4 / PC-5 / `cp.err.*`.
- **FR-007**: 390px + SEC-U1 + locked copy only (C5).
- **FR-008**: C10 jsdom + `S51_16_UsersUnlockPanelE2eTests.cs` (**T6 A**); MI-01..MI-09.
- **FR-009**: No Create User (**Q3**); no PIN (C6–C9); no `cp-layer.js` (**T5 A**); no C#/EF/CI/`package*.json` (**Q1 A**).

### Key Entities

- List row: `{ id, username, role, isLocked, lockedUntilUtc }`
- Client identity: `currentUserId`, `currentUsername`, `currentRole`
- Unlock: `POST /api/operator/users/{id}/unlock` → `204` | error `{ code, message }`

---

## Success criteria *(mandatory)*

- Unlock other locked account with «باز کردن قفل»; silent unlocked UI; no `#error`.
- Operator: no section, 0 GET.
- Self-row: no unlock; remaining never negative.
- Zero PLL / kioskpw regression; C10 green; allow-list-only diff.

---

## Assumptions

- Server contracts on `cc3548e4` unchanged; panel compensates for list lacking `RequireManager()`.
- API roles: `Owner` / `Manager` / `Operator`.
- Reuse existing `pllFmtRemaining` function (do not fork format).
- `cp.err.generic` / `cp.err.timeout` strings may be duplicated as constants in `app.js` (T5 A forbids editing `cp-layer.js`).
