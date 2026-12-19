# Implementation Plan: S51-16 Operator panel «کاربران» (users unlock / Track P)

**Branch**: `cursor/s51-16-panel-users-unlock` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/017-s51-16-panel-users-unlock/spec.md` (C1–C5 + C10–C11; Q1–Q4; T1–T7 + PC-1–PC-6 locked).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until `APPROVED: implement specs/017-s51-16-panel-users-unlock`. **Review** locks concrete app-code mutants from the candidate list below before Stage 3.

**Base**: `main` `cc3548e4ce3abb3ef3d97740161a6006a66561d0`; Stage 1 commit `72a51594d9d046c93abbb56500a9ccd7c0d2f901`.

**Clarify answers**: recorded verbatim in `spec.md` § Clarifications — Stage 1 Q1–Q4 (brief); Stage 2 **T1–T7** (**بن**) + **PC-1–PC-6** (**Ui/Ux**), **2026-12-19 22:21 Tehran**, message id **`ask-rbsw2v`**.

## Summary

Add Manager/Owner-only `#usersAdminSection` («کاربران») immediately after `#kioskPasswordsSection`: list users from `GET /api/operator/users`, show lock badges + remaining time via exact `pllFmtRemaining`, unlock non-self locked rows with `POST /api/operator/users/{id}/unlock` («باز کردن قفل»), silent `204` UI update (§5.7 / T2 A), per-row busy + AbortController timeouts (T4 A), 1s countdown with local unlock at ≤0 without forced GET (T7 A). Dynamic JS ensure/destroy (T1 A); **zero** `cp-layer.js` (T5 A). Prove with jsdom `s51-16-*.mjs` + Playwright `S51_16_UsersUnlockPanelE2eTests.cs` (T6 A). **Zero** C# / EF / CI / `package*.json`.

## Technical context

| Item | Value |
| --- | --- |
| Language | Browser JS (`wwwroot/operator`) + C# **tests only** |
| Runtime | ASP.NET static files; jsdom ^24 (existing) |
| Layout | Mobile-first 390; ≥44px unlock targets; desktop stretch within `#managerPanel` |
| Storage | N/A (no EF); identity memory-only |
| Testing | `Scripts/s51-16-*.mjs` via `NodeScriptRunner`; Playwright in **new** `S51_16_UsersUnlockPanelE2eTests.cs` |
| Dependencies | No new npm/NuGet; no `package*.json` edits |
| CSS home | Scoped `.users-*` in `index.html` only — **no** `cp-layer.js` / no new CSS file |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A | Strict Track P; defer PIN | Allow-list below; no C6–C9 |
| Q2 | After `#kioskPasswordsSection` | `usersInsertSection` insertAfter kioskpw (else after PLL, else append) |
| Q3 | No Create User | No create form / POST users |
| Q4 + T3 A | Exact `pllFmtRemaining` | Call existing helper; Latin digits |
| T1 A | Dynamic ensure/destroy | No static users markup in HTML body |
| T2 A | Silent 204 | Update row only; no toast / no success sentence |
| T4 A | suppressError + AbortController GET+POST | `usersApi` / `usersWithTimeout` |
| T5 A | Zero `cp-layer.js` | Duplicate timeout/generic string constants in `app.js` if needed |
| T6 A | New E2E file | Do not touch `OperatorPanelE2eTests.cs` |
| T7 A | 1s tick; ≤0 local unlock | `usersTickTimer`; no auto-GET at zero |
| PC-1..PC-6 | Locked Persian table in `spec.md` | `USERS_COPY` constants |

## Locked Persian copy

Identical to `spec.md` § Locked Persian — **zero invention** in product or tests.

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec C1–C5 + C10–C11 + Q1–Q4 + T/PC locks | PASS |
| No invented Persian | PASS — locked table |
| Track P scope | PASS — T5 A zero `cp-layer.js` |
| Ui/Ux §5.10 unlock + §5.7 silent success | PASS — T2 A |
| Safe text SEC-U1 | PASS — textContent only |
| TDD C10 | PASS — jsdom + Playwright; no Skip; no regex-proof |
| Server read-only | PASS — zero `src/**/*.cs` |
| PLL / kioskpw coexistence | PASS — insertAfter; destroy independent |

---

## Exact file allow-list (later implement)

### Product (ONLY these — Stage 3)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/app.js` | Login identity; all `users*` logic |
| `src/GameClub.Server/wwwroot/operator/index.html` | Scoped `.users-*` CSS only |

### Tests (Stage 3)

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/Scripts/s51-16-*.mjs` (new) | Real-DOM jsdom |
| `tests/GameClub.Server.Tests/S51_16_*JsTests.cs` (new) | `NodeScriptRunner` wrappers |
| `tests/GameClub.Server.Tests/S51_16_UsersUnlockPanelE2eTests.cs` (new) | Playwright C10 (T6 A) |

### Spec dir

| Path | This stage |
| --- | --- |
| `specs/017-s51-16-panel-users-unlock/**` | clarify record + plan + tasks + analyze |

### Forbidden (zero edits)

- `src/GameClub.Server/wwwroot/operator/cp-layer.js` (**T5 A**)
- Any `src/**/*.cs`, Billing, EF migrations, Kiosk/Guard/Shell product code
- `.github/**`, `package.json` / `package-lock.json`
- `OperatorPanelE2eTests.cs` (**T6 A**)
- Invented Persian; Create User; PIN / «حساب من»; kiosk-password copy

---

## Architecture — exact `app.js` boundaries

Prefix all new symbols with `users` / `USERS_` (beside PLL ~`:4298+` and kioskpw ~`:5060+`). Wire hooks beside existing `pllRefreshForRole` / `kioskpwRefreshForRole` at login (`~:895–896`) and `refreshCafeSettingsUi` (`~:3330–3335`).

### Login identity (C2)

| Symbol | Role |
| --- | --- |
| `currentUserId` | `string\|null` — set from `user.id` on login success (Guid string); clear on destroy/logout if such path exists |
| `currentUsername` | `string\|null` — set from `user.username`; memory only |
| `currentRole` | existing — unchanged semantics |

**Never** write identity to `localStorage` / `sessionStorage`.

### Module state

| Symbol | Role |
| --- | --- |
| `usersRoot` | Current `#usersAdminSection` or `null` |
| `usersListRows` | `Map<id, rowView>` last successful GET rows (normalized) |
| `usersFetchGen` | Monotonic generation to ignore stale GET responses |
| `usersGetAbort` | AbortController for in-flight GET (or null) |
| `usersUnlockInFlight` | `Set<id>` / `Map<id, AbortController>` — per-row busy |
| `usersTickTimer` | `setInterval` 1000ms handle or `null` |
| `usersMountedOnce` | boolean — duplicate GET guard (kioskpw pattern) |
| `usersSectionError` / hosts | References to loading / error / list containers |

### Constants / copy

| Symbol | Role |
| --- | --- |
| `USERS_COPY` | Exact locked Persian table from `spec.md` |
| `usersTimeoutMs()` | `window.__pendingActionTimeoutMs ?? PENDING_ACTION_TIMEOUT_MS` |

Duplicate string constants for `cp.err.generic` / `cp.err.timeout` inside `USERS_COPY` (do **not** edit `cp-layer.js`).

### Lifecycle (T1 A / Q2 / C2)

| Function | Responsibility |
| --- | --- |
| `usersIsMgrRole(role)` | `role === "Manager" \|\| role === "Owner"` |
| `usersRefreshForRole(role)` | Non-mgr → `usersDestroyUi()`; mgr → `usersEnsureUi()`; auto-GET **only** on fresh mount (`!usersMountedOnce` / section absent before ensure) — same-role re-refresh preserves list (no duplicate GET) |
| `usersInsertSection(section)` | Prefer insert **immediately after** `#kioskPasswordsSection` if parent is `#managerPanel`; else after `#pllIpLocksSection`; else `mgr.appendChild` |
| `usersEnsureUi()` | If missing: create `<section id="usersAdminSection" class="users-section" dir="rtl" aria-labelledby="usersAdminTitle">` with title `#usersAdminTitle` = `کاربران`, helper `#usersAdminBody` muted = PC-6 body, refresh `#usersRefreshBtn` = `تازه‌سازی`, loading `#usersLoading`, error `#usersSectionError`, list host `#usersListHost`; call `usersInsertSection` |
| `usersDestroyUi()` | Abort GET + all unlock controllers; `clearInterval(usersTickTimer)`; `remove()` section; null roots; clear `usersListRows`; `usersMountedOnce = false` |
| `usersShowForbidden()` | Tear down list/loading; render Danger `#usersSectionError` with `USERS_COPY.role` (**PC-5**); **no** retry button; abort in-flight unlocks |

Call `usersRefreshForRole(currentRole)` from login + `refreshCafeSettingsUi` **after** `kioskpwRefreshForRole` so `#kioskPasswordsSection` exists when inserting (Q2).

### Timer lifecycle (T7 A)

| Function | Responsibility |
| --- | --- |
| `usersStartTick()` | If no timer: `usersTickTimer = setInterval(usersTickCountdowns, 1000)`; `unref` if available |
| `usersStopTick()` | `clearInterval`; null handle |
| `usersRemainingSec(row, nowMs)` | `Math.max(0, Math.floor((Date.parse(row.lockedUntilUtc) - nowMs) / 1000))` when locked + future until; else `0` |
| `usersTickCountdowns()` | Skip if `document.hidden`; for each locked row update `[data-users-remaining="{id}"]` via `pllFmtRemaining(usersRemainingSec(...))`; if rem ≤0 and not yet `_expiredUi`: set `_expiredUi`, flip row to unlocked UI (badge `فعال`, clear remaining text, remove unlock button) **without** GET |
| Destroy / Operator / logout | Always `usersStopTick` inside `usersDestroyUi` |

On successful GET, set each row `_fetchedAt` / clear `_expiredUi` as appropriate; call `usersStartTick` when any locked future row exists; stop tick if none.

### Transport (T4 A)

| Function | Responsibility |
| --- | --- |
| `usersWithTimeout(run)` | AbortController + `setTimeout` abort at `usersTimeoutMs()`; `run(signal)`; clear timer |
| `usersApi(path, options)` | `api(path, { ...options, suppressError: true, signal })` |
| `usersClassifyGetError(err)` | `AbortError` → `{ kind:"timeout", message: USERS_COPY.timeout }` (same text as `cp.err.timeout`); `TypeError` / no `status` → `{ kind:"offline", message: USERS_COPY.offline }`; `status===403` → `{ kind:"forbidden" }`; else `{ kind:"readFail", message: USERS_COPY.readFail }` |
| `usersClassifyUnlockError(err)` | `code==="self_unlock_forbidden"` → `{ kind:"selfUnlock", message: USERS_COPY.selfUnlock }` (**PC-4**); `status===403` → forbidden; `AbortError` → timeout; offline → offline; else Persian `err.message` if Persian else `USERS_COPY.generic` |
| `usersLoadList({ initial, manual })` | Show loading on empty initial; disable refresh while busy unlocks as needed; GET `/api/operator/users` via timeout+api; gen-guard; on success normalize+render+tick; on forbidden → `usersShowForbidden`; on offline/timeout/readFail with empty list → inline error + `تلاش دوباره`; with stale list → keep table + inline banner optional (prefer empty-list path for MVP matching C3); never paint `#error` |
| `usersUnlock(userId)` | If `usersUnlockInFlight.has(id)` return; if id === `currentUserId` return; set busy on that row only; POST `/api/operator/users/{id}/unlock` body empty/null; on `204`/`null`: set row unlocked in `usersListRows` + re-render that row (**T2 A** silent); on error: row inline `[data-users-row-error="{id}"]` with classified message; re-enable button; `#error` stays empty |

### Render / a11y (C3 / C5 / SEC-U1)

| Function | Responsibility |
| --- | --- |
| `usersRoleLabel(role)` | Map `Owner`→`مالک`, `Manager`→`مدیر`, `Operator`→`اپراتور`; unknown → empty or role string via textContent only (no invent) |
| `usersIsLockedUi(row, now)` | `row.isLocked === true` && `lockedUntilUtc` parseable && `usersRemainingSec > 0` && !`_expiredUi` |
| `usersRenderList()` | Empty host; for each row create row element `data-users-id`; username / role / badge (`قفل‌شده`\|`فعال`) / remaining cell / actions; unlock button only if `usersIsLockedUi` && `id !== currentUserId`; label `باز کردن قفل`; `min` touch 44×44; **all** via `textContent` / `createTextNode` / `replaceChildren` — **never** `innerHTML` for API data |
| `usersText(el, s)` | Safe text helper |
| `usersSetRowBusy(id, busy)` | Disable that row’s unlock button + `aria-busy`; other rows untouched |

### Integration points (surgical)

| Site | Change |
| --- | --- |
| Login success (`~:882+`) | After `currentRole = user.role`, set `currentUserId = user.id`, `currentUsername = user.username`; after `kioskpwRefreshForRole`, call `usersRefreshForRole(currentRole)` |
| `refreshCafeSettingsUi` | After kioskpw refresh: `usersRefreshForRole(isMgr ? currentRole : "Operator")` |
| Optional logout / session clear | If any path clears manager UI, call `usersDestroyUi` and clear identity vars |

Do **not** alter `api()`, `pllFmtRemaining`, PLL, or kioskpw internals except coexistence of insert order.

---

## Exact DOM contract

### Section skeleton (created in JS)

```text
<section id="usersAdminSection" class="users-section" dir="rtl" aria-labelledby="usersAdminTitle">
  <div class="users-section-header">
    <h3 id="usersAdminTitle">کاربران</h3>
    <button type="button" id="usersRefreshBtn">تازه‌سازی</button>
  </div>
  <p id="usersAdminBody" class="users-body muted">فهرست حساب‌های پنل و وضعیت قفل ورود آن‌ها.</p>
  <div id="usersLoading" class="users-loading hidden" aria-live="polite">… در حال خواندن…</div>
  <div id="usersSectionError" class="users-section-error hidden" role="alert"></div>
  <div id="usersListHost" class="users-list-host"></div>
</section>
```

### Per-row data attributes

| Attribute | Purpose |
| --- | --- |
| `data-users-id="{guid}"` | Row root |
| `data-users-remaining="{guid}"` | Remaining time cell (updated by tick) |
| `data-users-unlock="{guid}"` | Unlock button |
| `data-users-badge="{guid}"` | Status badge |
| `data-users-row-error="{guid}"` | Per-row inline error host |

### CSS classes (`index.html` only)

| Class | Purpose |
| --- | --- |
| `.users-section` | Section padding/gap; RTL |
| `.users-section-header` | Title + refresh row |
| `.users-body.muted` | Helper one-liner |
| `.users-loading` / `.users-spinner` | Loading state |
| `.users-section-error` / `.users-inline-error` / `.users-danger` | Danger inline |
| `.users-list-host` / `.users-row` | List layout; wrap at 390; no horizontal overflow |
| `.users-badge` / `.users-badge-locked` / `.users-badge-active` | Badge tones |
| `.users-unlock-btn` | ≥44×44 touch; disabled busy |
| `.users-remaining` | monospace-ish remaining |

No `content:` Persian in CSS.

---

## API contracts (read-only server)

### `GET /api/operator/users`

- **Auth**: session cookie (any authenticated role today — panel still zero-calls for Operator).
- **200**: JSON array:
  ```json
  [{ "id": "<guid>", "username": "<string>", "role": "Owner|Manager|Operator", "isLocked": true|false, "lockedUntilUtc": "<ISO-8601>|null" }]
  ```
- **Errors**: treat `401`/`500` as readFail; `403` as roleForbidden (UI); transport as offline/timeout.

### `POST /api/operator/users/{id}/unlock`

- **Auth**: Manager/Owner (`RequireManager`).
- **Body**: none (null body / empty POST as existing tests).
- **204**: success (idempotent if not locked).
- **403** `self_unlock_forbidden`: UI shows **PC-4** (do not show remapped generic alone).
- **403** `forbidden`: roleForbidden teardown.
- **404** `not_found`: row error `cp.err.generic` (or Persian message if Persian).
- **401** / **500**: generic; preserve table; re-enable.

---

## Test plan (C10)

Regex / source-text greps **never** count. Zero `Skip =`. Prior selftests stay green.

### jsdom — `Scripts/s51-16-users-selftest.mjs` (+ optional splits) + `S51_16_UsersJsTests.cs`

| Assert | Maps |
| --- | --- |
| Login sets `currentUserId` / `currentUsername` memory-only | C2 |
| Manager: section after `#kioskPasswordsSection` (else fallback); one GET | C2, Q2, T1 A |
| Operator: no section, 0 GET; destroy clears timer | C2, T7 A |
| Same-role re-refresh: no duplicate GET | C2 |
| Loading + `در حال خواندن…`; refresh label `تازه‌سازی` | C3, PC-1 |
| GET offline → offline + retry; readFail + retry; 403 → role, no retry | C3, PC-5, T4 A |
| Badges `قفل‌شده`/`فعال`; roles localized; remaining via `pllFmtRemaining` Latin | C3, PC-2, T3 A |
| Unlock button only locked non-self; label `باز کردن قفل` | C4, §5.10 |
| Per-row busy; double-click → 1 POST; other rows free | C4 |
| 204 → unlocked UI silent (no toast / no success sentence); `#error` empty | C4, T2 A |
| `self_unlock_forbidden` → PC-4 inline; not English; not `#error` | C4, PC-4 |
| Timeout / offline unlock → timeout/offline; re-enable | C4, T4 A |
| Tick: remaining updates; at ≤0 local unlock without GET | C3, T7 A |
| Never negative remaining | C3 |
| XSS username/message → textContent only | C5 |
| `suppressError`: `#error` empty on handled failures | T4 A |
| PLL + kioskpw sections still present / order preserved when all mounted | MI-09 |

### Playwright — `S51_16_UsersUnlockPanelE2eTests.cs` (T6 A)

| Assert | Maps |
| --- | --- |
| Manager (Owner optional param) sees «کاربران», locked user + remaining, unlock → reload unlocked | C10 / US1 |
| Self-row no unlock; forced self unlock shows PC-4 if exercised | C10 / US2 |
| Operator: no `#usersAdminSection`; network spy 0 GET `/api/operator/users` | C10 / US1 |

### Fast Node behavioural self-test note

Primary behavioural proof is the jsdom harness above (same pattern as s51-17). No separate non-DOM Node unit file required unless harness needs a tiny pure helper test for `usersRemainingSec` clamp — prefer asserting through DOM tick.

---

## Candidate app-code mutants (for **review** to lock before implement)

Mutants target **wwwroot** only (`app.js` / `index.html` behaviour). Review selects/locks the concrete set; Stage 3 kills the locked set.

| ID | Intent | Suggested kill |
| --- | --- | --- |
| M-ROLE-OPERATOR-GET | Mount or GET for Operator | C2 Operator 0 GET |
| M-DUP-GET | Duplicate GET on login+refreshCafe | C2 guard |
| M-ANCHOR-WRONG | Not after `#kioskPasswordsSection` | Q2 |
| M-ID-STORAGE | Persist id/username in storage | C2 memory-only |
| M-SELF-UNLOCK-BTN | Show unlock on `currentUserId` | C4 / §5.10 |
| M-BUSY-ALL | Disable all rows while one unlocks | C4 per-row |
| M-NO-TIMEOUT | No AbortController | T4 A |
| M-SUPPRESS-OFF | Missing `suppressError` | T4 A / `#error` |
| M-204-TOAST | Toast or success sentence on 204 | T2 A |
| M-204-STALE | Leave locked badge/button after 204 | C4 |
| M-NEG-REMAIN | Render negative remaining | C3 |
| M-ZERO-GET | Forced GET at rem≤0 | T7 A |
| M-FMT-FA-DIGITS | Persian-digit remaining instead of `pllFmtRemaining` | T3 A |
| M-SELF-COPY | Show English or generic instead of PC-4 | PC-4 |
| M-GET-COPY-SWAP | offline vs readFail swapped | PC-5 |
| M-INNERHTML | `innerHTML` for username/message | C5 / SEC-U1 |
| M-CP-LAYER-TOUCH | Edit `cp-layer.js` | T5 A |
| M-CS-TOUCH | Edit `src/**/*.cs` | Q1 A |
| M-PLL-REGRESS | Break PLL / kioskpw mount or unlock | MI-09 |
| M-TICK-LEAK | Leave `usersTickTimer` after Operator destroy | T7 A / C2 |

**Explicit note:** Stage 3 does not start until (1) review locks mutants, (2) develop writes `APPROVED: implement specs/017-s51-16-panel-users-unlock`.

---

## Project structure (this feature)

```text
specs/017-s51-16-panel-users-unlock/
├── spec.md
├── clarify-questions.md
├── plan.md                 # this file
├── tasks.md
└── analyze.md

# Later implement (not this commit):
src/GameClub.Server/wwwroot/operator/{app.js,index.html}   # NOT cp-layer.js
tests/GameClub.Server.Tests/Scripts/s51-16-*.mjs
tests/GameClub.Server.Tests/S51_16_*JsTests.cs
tests/GameClub.Server.Tests/S51_16_UsersUnlockPanelE2eTests.cs
```

## Complexity tracking

None — constitution OK. Surface is list + unlock + tick; isolated behind `users*` prefix; reuses `pllFmtRemaining` / `api()`.

## Stop

**HARD STOP.** Do not implement. Do not push. Do not open a PR. Await review mutant lock + `APPROVED: implement specs/017-s51-16-panel-users-unlock`.
