# /speckit.clarify — 017-s51-16-panel-users-unlock

**Feature dir**: `specs/017-s51-16-panel-users-unlock`  
**Spec**: `spec.md` — Stage 1 draft. **Do not answer these questions in `spec.md`.**  
**Round**: Stage 1 clarify roster (agent must **not** pick an option).

LOCK criteria **C1..C5 + C10..C11** and brief **Q1..Q4** are frozen. These questions only choose details those sources leave open. Nothing here adds or weakens a criterion.

**Sources**: criteria gaps after Q1–Q4; Ui/Ux v2.8 §5.10 / §5.7; inspection of `main` `cc3548e4` (`index.html`, `app.js`, `cp-layer.js`, `OperatorControllers.cs`, `OperatorUserService`, `BillingExceptionUserMessages`).

**Settled (do not re-ask)** — see `spec.md` § Settled:

- **Q1 A** — Strict Track P (`C1..C5` + `C10..C11`); defer PIN / «حساب من» / `Kind=Password`
- **Q2** — `#usersAdminSection` immediately after `#kioskPasswordsSection`
- **Q3** — Create User UI out of scope
- **Q4** — remaining-time **format** matches `pllFmtRemaining` style

---

## BUSINESS

None.

---

## TECHNICAL

### T1. DOM lifecycle: static HTML vs dynamic ensure/destroy

**Tag**: TECHNICAL

**Context**: C2 requires Manager/Owner-only `#usersAdminSection` and Operator teardown with 0 GET. PLL and kiosk-passwords both build sections in JS (`pllEnsureUi` / `kioskpwEnsureUi`) and destroy for non-Manager/Owner. `#managerPanel` has no users markup today. Either approach can satisfy C2 if teardown is correct.

**Options**

- **A)** **Dynamic ensure/destroy** (PLL/kioskpw-like): create `#usersAdminSection` in JS on Manager/Owner refresh; `remove()` on Operator / logout-equivalent; CSS classes in `index.html`.
- **B)** **Static markup** in `index.html` inside `#managerPanel` (host after a static `#kioskPasswordsSection` is not available — kioskpw is dynamic today), hidden/removed/emptied for Operator.
- **C)** Hybrid: static empty `<section id="usersAdminSection">` host placed after a documented sibling, JS fills/destroys children only.

**Impact**: Affects jsdom fixtures, insertion relative to dynamically created `#kioskPasswordsSection` (Q2), and how thoroughly Operator “sees nothing” is enforced.

---

### T2. Success feedback after unlock `204` (inline flash vs toast vs silent)

**Tag**: TECHNICAL

**Context**: Criteria C4 says show a concise Persian inline confirmation **or** toast after `204`. Ui/Ux v2.8 §5.7 default: if the page itself shows the change, **no** toast. IP-locks UI uses an in-row flash («باز شد» / «قفل این دستگاه باز شد.») without toast. Exact users success sentence is also open under PERSIAN UI COPY.

**Options**

- **A)** **Silent / page-shows-change**: on `204`, refresh/update the row to unlocked (badge + no button); **no** toast and **no** extra success sentence (align §5.7).
- **B)** **PLL-style inline flash** on that row (temporary «باز شد»-class feedback), then settle to unlocked badge; **no** `cpToast`.
- **C)** **`cpToast` Success** with a locked Persian sentence (requires that sentence under PERSIAN UI COPY) in addition to updating the row.

**Impact**: Chooses whether unlock needs toast infrastructure / new Persian success copy, and how screen readers announce success.

---

### T3. Remaining-time digit script vs exact `pllFmtRemaining` output

**Tag**: TECHNICAL

**Context**: Settled **Q4** locks the **format style** to `pllFmtRemaining` (`mm:ss` / `h:mm:ss`, clamp ≥0). Criteria C3 also says remaining time is “formatted in Persian digits”. Today's `pllFmtRemaining` (`app.js:4362–4370`) returns **Latin** digits. Panel elsewhere sometimes maps digits with `۰۱۲۳۴۵۶۷۸۹`.

**Options**

- **A)** **Exact reuse**: call `pllFmtRemaining` (or identical logic) and display its Latin-digit string as IP-locks does today.
- **B)** Same `pllFmtRemaining` structure, then map ASCII digits → Persian digits for display only.
- **C)** بن names another exact display rule that still matches Q4’s minute/second style and never goes negative.

**Impact**: Visual consistency with `#pllIpLocksSection` vs criteria’s “Persian digits” wording; test assertions for remaining-time text.

---

### T4. `api()` `suppressError` + AbortController timeout wiring

**Tag**: TECHNICAL

**Context**: C3/C4 require in-section errors (`#error` clean) and unlock timeout handling. Today's `api()` supports `{ suppressError: true }` and forwards `signal`. Kioskpw wraps GET/PUT with `AbortController` @ `PENDING_ACTION_TIMEOUT_MS` (15000).

**Options**

- **A)** Every users `GET`/`POST …/unlock` uses `api(..., { suppressError: true, signal })` with AbortController aborted at `PENDING_ACTION_TIMEOUT_MS` (honour `window.__pendingActionTimeoutMs` if present); `AbortError` → timeout copy; `TypeError`/failed fetch without `status` → offline copy; HTTP → status/code table in C4.
- **B)** Same `suppressError: true`, but **no** AbortController timeout wrapper (browser/network only).
- **C)** بن specifies an exact helper (e.g. reuse a named wrapper) including whether GET also times out.

**Impact**: Hung unlock leaving a row stuck busy; whether timeout Persian path is reachable in tests.

---

### T5. May `cp-layer.js` change in this slice?

**Tag**: TECHNICAL

**Context**: C1 allow-list includes `wwwroot/operator/**`, so `cp-layer.js` is path-legal. Option A defers `Kind=Password`. Existing `FALLBACK_ERR` / `TIMEOUT_MSG` / `cpToast` already exist. Unlock UI can mirror PLL with plain DOM in `app.js`.

**Options**

- **A)** **Zero `cp-layer.js` edits**: implement entirely in `app.js` + `index.html`; reuse existing exported/`cpToast`/`normalize` behaviour only if already callable without changing the file.
- **B)** Minimal read-only reuse / tiny export tweak with **no** new field kinds and **no** history/Back behaviour change.
- **C)** بن authorises a **named** minimal `cp-layer.js` diff (exact symbols); agent must not invent Password kinds.

**Impact**: Blast radius vs sharing toast/error helpers; keeps Track P smallest if A.

---

### T6. Playwright E2E home for C10

**Tag**: TECHNICAL

**Context**: C10 requires real-Chromium Playwright for Manager unlock + Operator zero-GET/self-row. Existing homes: large `OperatorPanelE2eTests.cs`, focused files like `PanelLoginLockUiE2eTests.cs` / `S51_17_KioskPasswordsPanelE2eTests.cs`. Criteria forbids weakening existing tests; C1 forbids editing `OperatorPanelE2eTests.cs` in the forbidden sense used by sibling slices (prefer new file).

**Options**

- **A)** New focused file `tests/GameClub.Server.Tests/S51_16_UsersUnlockPanelE2eTests.cs` (or similarly named); do not expand unrelated cases inside `OperatorPanelE2eTests.cs`.
- **B)** Add S51-16 facts into `PanelLoginLockUiE2eTests.cs` beside IP-lock UI flows.
- **C)** بن names the exact test class file(s) and whether Owner is a separate fact or parameterised with Manager.

**Impact**: Reviewability and bisect cost; behaviour under C10 identical if coverage is complete.

---

### T7. Countdown tick / expiry behaviour when remaining hits 0

**Tag**: TECHNICAL

**Context**: C3 forbids negative remaining and says when countdown reaches 0, “clear the timer or refresh cleanly.” PLL ticks remaining from fetched `lockedUntilUtc` and has expiry UI paths. Users section needs an explicit rule before plan.

**Options**

- **A)** Local 1s (or existing PLL interval) tick updating remaining via `pllFmtRemaining`; at ≤0, treat row as unlocked in UI (clear remaining + hide unlock) **without** an immediate forced GET (next manual refresh/GET reconciles).
- **B)** At ≤0, automatically re-`GET /api/operator/users` once (deduped) to reconcile server lock state.
- **C)** بن specifies exact interval + whether unlock button disappears at local expiry before server confirms.

**Impact**: Extra GET traffic; risk of brief UI/server mismatch; mutant MI-03 assertions.

---

## PERSIAN UI COPY

### PC-1. Manual refresh button label

**Tag**: PERSIAN UI COPY

**Context**: Criteria C3 cites refresh button `بروزرسانی`. Existing `#pllIpLocksSection` refresh uses `تازه‌سازی` (`app.js`). Ui/Ux v2.8 does not define a users refresh key. Inventing a third synonym is forbidden.

**Options**

- **A)** Use **`بروزرسانی`** exactly as written in criteria C3.
- **B)** Reuse existing panel **`تازه‌سازی`** (same as PLL) for consistency.
- **C)** بن supplies one exact string from an authoritative source; agent must not invent.

**Impact**: Visible chrome on «کاربران»; test string assertions.

---

### PC-2. Lock / unlocked status badge labels

**Tag**: PERSIAN UI COPY

**Context**: C3 requires locked vs active/unlocked badges but does not lock Persian words. Ui/Ux v2.8 §5.10 only locks `users.unlock` «باز کردن قفل». PLL uses «باز شد» as a post-unlock flash, not as a standing unlocked badge.

**Options**

- **A)** Locked badge **`قفل`** / unlocked badge **`آزاد`** (short status chips).
- **B)** Locked **`قفل‌شده`** / unlocked **`فعال`** (or «باز»).
- **C)** بن supplies exact locked + unlocked badge strings (or rules that badges are icon-only with `aria-label` text Ben names); agent must not invent.

**Impact**: Every row’s visible status; a11y names; cannot ship without a locked source.

---

### PC-3. Unlock success confirmation sentence (only if T2 ≠ A)

**Tag**: PERSIAN UI COPY

**Context**: If T2 chooses inline flash or toast, C4 needs a concise Persian success string. v2.8 has no `users.unlock.success` key. PLL success copy («قفل این دستگاه باز شد.» / «باز شد») is IP-specific and must not be mixed in if inappropriate.

**Options**

- **A)** Reuse PLL short flash **`باز شد`** on the account row only (no IP wording).
- **B)** Ben-approved sentence such as a dedicated account-unlock success line (Ben pastes exact text).
- **C)** N/A — only valid if **T2 = A** (no extra success sentence).

**Impact**: Required if T2 is B or C; otherwise group stays unused.

---

### PC-4. `403 self_unlock_forbidden` inline sentence

**Tag**: PERSIAN UI COPY

**Context**: C4 requires clear Persian inline error, never raw English. Server English `"Cannot unlock your own account."` is remapped by `BillingExceptionUserMessages` to **`کار انجام نشد. دوباره تلاش کنید.`** (same as `cp.err.generic`). Criteria asks for a “clear” self-unlock message; remapped generic may be too vague.

**Options**

- **A)** Display the **remapped server / `cp.err.generic`** string as-is («کار انجام نشد. دوباره تلاش کنید.»).
- **B)** Ben supplies a dedicated self-unlock Persian sentence (exact text) used only for `code === "self_unlock_forbidden"`.
- **C)** If API `message` is already Persian after middleware, show that `message` via `textContent`; if not Persian, fall back to A.

**Impact**: Whether operators understand why unlock failed on self; must not invent Option B text in implement.

---

### PC-5. Users-section GET failure / role-forbidden sentences

**Tag**: PERSIAN UI COPY

**Context**: C3 requires inline Persian errors + `تلاش دوباره` (except 403). Exact users-list sentences are not in v2.8. Existing panel strings: offline «سرور در دسترس نیست. اتصال را بررسی کنید.»; PLL read-fail «فهرست قفل‌ها خوانده نشد.»; kioskpw role «فقط مدیر یا مالک می‌تواند رمزهای کیوسک را بسازد یا عوض کند.»; PLL forbidden «شما اجازهٔ این کار را ندارید.»; shared `cp.err.forbidden.manager` «فقط مدیر یا مالک می‌تواند این کار را انجام دهد.»

**Options**

- **A)** Reuse existing generics: offline = PLL/kioskpw offline string; non-403 HTTP = a users-adapted read-fail **only if Ben pastes it**, else reuse nearest existing non-IP-specific fail string Ben names; 403 = `cp.err.forbidden.manager` or PLL «شما اجازهٔ این کار را ندارید.» (Ben picks which existing string).
- **B)** Ben pastes an exact triple: offline / readFail / roleForbidden for «کاربران» only.
- **C)** Mirror kioskpw classification with **existing** kioskpw/PLL strings only (no new coins): offline + «تلاش دوباره»; readFail Ben must still name one existing sentence that is not IP/kiosk-password-specific, or confirm reuse of `cp.err.generic`.

**Impact**: Prevents inventing «فهرست کاربران خوانده نشد.»-class copy without authority; keeps C3 implementable.

---

### PC-6. Section title (and optional body) for «کاربران»

**Tag**: PERSIAN UI COPY

**Context**: Criteria and brief name the section «کاربران». v2.8 does not define a `users.title` key. Sibling sections use titles «قفل‌های IP» and «رمزهای کیوسک» with optional body text. Unclear whether a one-line description is required.

**Options**

- **A)** Title **`کاربران`** only; **no** descriptive body.
- **B)** Title **`کاربران`** plus a Ben-pasted one-line body (exact text).
- **C)** Ben supplies a different exact title string from an authoritative source.

**Impact**: Header chrome; empty body keeps copy surface minimal.

---

## Roster map

| Source | This file |
| --- | --- |
| Extra: static vs dynamic mount | **T1** TECHNICAL |
| Criteria C4 success “inline or toast” vs Ui/Ux §5.7 | **T2** TECHNICAL (+ **PC-3**) |
| C3 “Persian digits” vs `pllFmtRemaining` Latin | **T3** TECHNICAL |
| suppressError + timeout | **T4** TECHNICAL |
| `cp-layer.js` touch | **T5** TECHNICAL |
| C10 Playwright file home | **T6** TECHNICAL |
| Countdown expiry at 0 | **T7** TECHNICAL |
| Refresh label criteria vs PLL | **PC-1** PERSIAN UI COPY |
| Lock/unlocked badge words | **PC-2** PERSIAN UI COPY |
| Unlock success sentence | **PC-3** PERSIAN UI COPY |
| `self_unlock_forbidden` clarity | **PC-4** PERSIAN UI COPY |
| GET error / role copy | **PC-5** PERSIAN UI COPY |
| Section title/body | **PC-6** PERSIAN UI COPY |
| BUSINESS | **None** |
| Settled brief Q1–Q4 | **Not re-asked** |
