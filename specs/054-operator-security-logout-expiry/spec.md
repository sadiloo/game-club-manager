# Feature Specification: Operator security — logout and session expiry (Issue #9)

**Feature Branch**: `cursor/operator-security-logout-expiry` (git); SpecKit dir `specs/054-operator-security-logout-expiry`

**Created**: 2026-12-23

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Clarify **Q1–Q4 locked** (2026-12-23 05:47 Tehran, `ask-52jntg` via بن / `@Ui/Ux`). **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / migration code this push**. Only `develop` writes `APPROVED: implement specs/054-operator-security-logout-expiry`.

**Input**: GitHub Issue **#9** (`[PR5 review D4] Operator security: seeded creds, default HMAC, no expiry/logout`) — Lane A.

**Base commit (branch root)**: `b9936997f807d2758b4b6577957e952829f4564f` (`main`, Merge PR #144).

**Stage 0 criteria**: `/cursor/stores/bot/briefs/operator-security-logout-expiry/stage0-criteria.md` sha256 `a9db23ba290d267c05009b4b7b93f9fd66a0ebc248ac5db7da6f00478c178e13`. Product source for this lane: Stage 0 AC-1..AC-10 + locked Q1–Q4 + locked `@Ui/Ux` copy. `docs/specs/S3-operator-panel.md` in-scope item 1 (operator login) is the panel login contract this lane extends with expiry and logout; this feature dir does not restate billing rules.

**Classification (planned Stage 3)**: operator session security (token expiry, logout, UI). Behavioural tests. **Zero** EF migrations. TDD RED→GREEN. DDD (token create/parse/expiry/revocation in `OperatorAuthService`, thin `OperatorAuthController`). Locked Persian copy only. `PackageRemoval*` untouched.

**Parallel Lane A fence (MANDATORY — zero overlap with Lane B Issue #23)**:

- **OFF** `src/GameClub.Server/Controllers/ApiControllers.cs`
- **OFF** `src/GameClub.Server/Services/DomainServices.cs`
- **OFF** `POST /api/sessions/{id}/stop` and machine-key stop/sweep/audit paths
- **ZERO** migrations / `Data/Migrations/**`
- `PackageRemoval*` untouched
- Backend work follows TDD (RED test first, then GREEN code) and DDD (logic in domain/service, thin controllers)

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/054-operator-security-logout-expiry/**`

### Stage 3 allow-list (planned; **not implemented this Stage 1 push**)

See `plan.md`. Summary: `OperatorAuthService`, `OperatorMiddleware`, `OperatorAuthController` only inside `OperatorControllers.cs`, `ApiMiddleware` (logout must skip `X-Api-Key` the same way login does), `ServerApplication` DI, `openapi.json`, operator `index.html` / `app.js` / `cp-layer.js`, Server.Tests (new HTTP + jsdom; `OpenApiOperatorRoutesDriftTests` count/security/success-map updates).

### Strictly forbidden (Stage 3)

- `src/GameClub.Server/Controllers/ApiControllers.cs`
- `src/GameClub.Server/Services/DomainServices.cs`
- `POST /api/sessions/{id}/stop`
- `src/GameClub.Server/Data/Migrations/**` and any EF model/snapshot change
- `PackageRemoval*`, Kiosk, Guard, Shell, installer
- Invented Persian UI copy; source-regex proofs; new `Skip=`; weakened asserts
- Opening / closing / merging a PR in Stage 1

---

## Goal

On live `main` (`b9936997`), operator login issues a 2-part HMAC cookie with **no expiry**, there is **no logout endpoint**, and the panel has **no logout control** and **no session-expiry banner**. After Stage 3 (post-GO):

1. Login issues a signed token that carries `userId`, `exp`, and `jti`. Default lifetime is **12 hours fixed** from `IClock.UtcNow`, configurable via server config (default `12h`).
2. Protected `/api/operator/*` succeeds while `IClock.UtcNow < exp` and returns `401` when `IClock.UtcNow >= exp`.
3. Tampered, malformed, and legacy 2-part tokens without `exp` return `401`.
4. `POST /api/operator/auth/logout` clears the cookie, returns `204`, and immediately denylists the logged-out `jti` until `exp` so a replayed cookie returns `401`.
5. The operator UI has `#logoutBtn` (`خروج` / `aria-label="خروج از حساب"`) and the locked expiry banner `نشست شما منقضی شد. دوباره وارد شوید.`
6. Items (a), (b), and (d) stay as they are on `main` (regression tests only).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `b9936997f807d2758b4b6577957e952829f4564f` |
| Stage 0 sha256 | **PASS** — `a9db23ba290d267c05009b4b7b93f9fd66a0ebc248ac5db7da6f00478c178e13` |
| Feature dir | **PASS** — `specs/054-operator-security-logout-expiry` |
| Git branch | **PASS** — `cursor/operator-security-logout-expiry` |
| Goal already met on base? | **NO** — `CreateSessionToken` emits `{userId:N}.{HMAC}` with no `exp`; no logout route; no `#logoutBtn`; `api()` does not redirect on `401` |
| Clarify | **PASS** — **0 open**; Q1–Q4 locked 2026-12-23 05:47 Tehran (`ask-52jntg` via بن / `@Ui/Ux`) |
| Lane A fence vs #23 | **PASS** — planned Stage 3 allow-list has **0** overlap with `ApiControllers.cs` / `DomainServices.cs` / `POST /api/sessions/{id}/stop` / migrations |

### Observed `main` (`b9936997`) ground truth (read-only)

| Claim | Confirmed on `b9936997` |
| --- | --- |
| Token create | `OperatorAuthService.CreateSessionToken` (`OperatorAuthService.cs:232–237`) returns `{userId:N}.{HMACSHA256(secret, userId:N)}` — **no** `exp`, **no** `jti` |
| Token parse | `ParseSessionToken` (`:239–259`) requires **exactly 2** parts, HMAC-checks `parts[0]`, returns `Guid?`. **No** `IClock` |
| Login cookie | `OperatorAuthController.Login` (`OperatorControllers.cs:18–29`) sets `gameclub_operator` with `HttpOnly`, `SameSite=Lax`, `Path=/`. **No** `MaxAge`/`Expires`. Secret read inline: `OperatorSessionSecret ?? "dev-operator-secret"` |
| Logout route | **Absent**. `OperatorAuthController` has only `[HttpPost("login")]` |
| Session middleware | `OperatorSessionMiddleware` (`OperatorMiddleware.cs:12–32`) parses cookie, loads active user, sets `OperatorAuthenticated`. Secret fallback `"dev-operator-secret"`. **No** expiry, **no** denylist |
| Authz middleware | `OperatorAuthorizationMiddleware` (`:45–48`) exempts only `/api/operator/auth/login`. Other unauthenticated `/api/operator/*` → `401` plain text `Operator login required.` |
| API-key middleware | `ApiKeyMiddleware` (`ApiMiddleware.cs:21–29`) exempts `/api/operator/auth/login`. Unauthenticated non-login `/api/operator/*` without `X-Api-Key` → `401` `Unauthorized` |
| Clock | `IClock.UtcNow` exists (`Time/IClock.cs`). Factory replaces `IClock` with `TestMutableClock` |
| Lifetime config | **No** `OperatorSessionLifetime` key. `appsettings.json` has no operator session keys |
| Production HMAC | `ServerApplication.cs:73–81` throws when `!IsDevelopment()` and secret is null/whitespace/`dev-operator-secret` |
| Seeded creds / prefill | `index.html:236–237` inputs have **no** `value=`. Default `1234`/`1111` seeding is Development / `gameclub_test_*` only (`ServerApplication.cs:34–51`) |
| Users list | `GET /api/operator/users` (`OperatorControllers.cs:540–553`) → `OperatorUserService.ListAsync` → `RequireManager()` |
| OpenAPI login | `openapi.json` documents `POST /api/operator/auth/login` with `security: []`. **No** logout path. Drift test live count **122**, documented **119** (3 package tombstones) |
| Drift security | `OpenApiOperatorRoutesDriftTests.AssertSecurity` requires every `/api/operator` op except login to use `OperatorSession` |
| UI login | `index.html:234–240`: `#login` / `<h1>ورود اپراتور</h1>` / `#username` / `#pin` / `#loginBtn` / `#loginError`. **No** expiry banner |
| UI app header | `index.html:241–242`: `#app.hidden` then bare `<h1>سالن</h1>`. **No** `#logoutBtn` |
| UI `api()` | `app.js:296–348` throws on `!res.ok`; **no** `401` redirect |
| UI login success | `app.js:999–1054` starts untracked `setInterval` (status 60s, grid poll) and a local `hub` with **no** stored handle |
| Other timers | prepaid `setInterval` at `app.js:2190`; `pllPollTimer` / `pllTickTimer`; `usersTickTimer` |
| cp-layer | `closeActive` is internal (`cp-layer.js:521`). Public `cpLayer` API has **no** `closeAll` |
| `.alert` CSS | `index.html:52` amber/yellow: `background: #fff3e0; border: 1px solid #e65100; color: #bf360c` |
| `#loginError` | no red colour rule; `#error` is `#b00020` |

---

## User scenarios

### US1 — Login issues an expiring signed session (P1)

Operator posts username + PIN. Server sets `gameclub_operator` whose token encodes `userId` and `exp = IClock.UtcNow + configured lifetime` (default 12h fixed). Authenticated `/api/operator/*` returns `200` while `IClock.UtcNow < exp`.

**Independent test**: login at a frozen clock; `GET /api/operator/grid` → `200`; decode cookie and assert `exp` is login UTC + 12h.

### US2 — Expired, tampered, and legacy tokens are rejected (P1)

When `IClock.UtcNow >= exp`, middleware rejects the cookie and protected routes return `401`. Changing `userId`, `exp`, `jti`, or signature, or presenting a legacy 2-part `{userId}.{sig}` token, returns `401`.

**Independent test**: advance `TestMutableClock` to `exp`; replay cookie → `401`. Present a hand-built 2-part token signed with the test secret → `401`.

### US3 — Logout clears the cookie and kills replay (P1)

`POST /api/operator/auth/logout` returns `204`, expires/deletes `gameclub_operator`, and denylists the token `jti` until `exp`. Replaying the logged-out cookie on `GET /api/operator/grid` returns `401` even before `exp`. Logout with no cookie / expired cookie / garbage cookie still returns `204`.

**Independent test**: login, copy `Set-Cookie`, logout, replay copied cookie → `401`. Call logout with a fresh client and no cookie → `204`.

### US4 — Already-resolved controls stay green (P2)

`GET /api/operator/users` is `403` for Operator and `200` for Manager/Owner. Production startup with default/missing `OperatorSessionSecret` throws. `index.html` has no prefilled username/PIN.

**Independent test**: existing `OperatorUsersListRequireManagerTests`, `ShellServerConfigurationTests.production_rejects_default_operator_session_secret`, and a behavioural HTML load that `#username` / `#pin` have empty values. Zero behaviour change.

### US5 — One-click logout in the panel (P1)

While logged in, `#logoutBtn` is visible in the `#app` header opposite `<h1>سالن</h1>`, label `خروج`, `aria-label="خروج از حساب"`, neutral (not Danger), min height `>= 40px` desktop and `>= 44px` below 768px. Click: no confirm dialog; `POST /api/operator/auth/logout`; stop pollers + SignalR; `cpLayer.closeAll()`; hide `#app`; show `#login`; clear `#pin`; focus `#username`; expiry banner stays **hidden**.

**Independent test**: jsdom loads real `index.html` + `app.js` + `cp-layer.js`; login mock; click `#logoutBtn`; assert DOM + fetch logout + no banner.

### US6 — `401` expiry returns the operator to login (P1)

While `#app` is visible, any `/api/operator/*` `401` (foreground or background poll) runs the same teardown as logout, shows the amber `role="alert"` banner with exact text `نشست شما منقضی شد. دوباره وارد شوید.`, clears `#pin`, focuses `#username`. Concurrent `401`s transition once. Banner is hidden on first load, hidden after manual logout, cleared on next login submit/success. Re-login starts one set of pollers/hub.

**Independent test**: jsdom login, then mock grid poll `401`; assert banner text, `#login` visible, `#app` hidden; second `401` does not duplicate the banner; re-login does not stack intervals.

---

## Functional requirements

- **FR-001 (AC-1, Q1)**: `POST /api/operator/auth/login` MUST set cookie `gameclub_operator` with `HttpOnly`, `SameSite=Lax`, `Path=/`. The signed token MUST encode `userId` and expiry `exp` computed as `IClock.UtcNow +` configured lifetime. Default lifetime MUST be **12 hours fixed**. Lifetime MUST be configurable via server config (default `12h`). Cookie `MaxAge`/`Expires` MUST match that same lifetime/`exp`.
- **FR-002 (AC-1)**: Authenticated `/api/operator/*` requests MUST succeed (`200` on routes that succeed today) while `IClock.UtcNow < exp` and the user is active.
- **FR-003 (AC-2)**: When `IClock.UtcNow >= exp`, `OperatorSessionMiddleware` MUST reject the token. Protected `/api/operator/*` MUST return `401` even if the HMAC is valid and the user is active.
- **FR-004 (AC-3, Q3)**: Tampering `userId`, `exp`, `jti`, or signature MUST return `401`. A legacy 2-part `{userId}.{sig}` token without `exp` MUST return `401` immediately.
- **FR-005 (AC-4, Q2)**: `POST /api/operator/auth/logout` MUST clear `gameclub_operator` (`Set-Cookie` expired/deleted) and return `204 No Content`. The call MUST be idempotent: missing, expired, or invalid cookie still returns `204`. After a successful logout of a still-valid token, replaying that cookie on any protected `/api/operator/*` MUST return `401` immediately, before `exp`. Revocation MUST be an in-memory `jti` denylist until `exp`. **Zero** DB migration.
- **FR-006 (AC-4)**: Logout MUST be reachable from the operator UI without `X-Api-Key` and without a currently valid session, matching login’s anonymous reachability. `OperatorAuthorizationMiddleware` and `ApiKeyMiddleware` MUST allow `/api/operator/auth/logout`.
- **FR-007 (AC-5)**: `POST /api/operator/auth/logout` MUST be documented in `src/GameClub.Server/openapi.json`. Drift guard MUST stay green: live operator route count becomes **123**, documented in-scope count **120**, logout primary success `204`, logout `security: []`, zero broken `$ref`s.
- **FR-008 (AC-6, Q4)**: Items (a), (b), and (d) MUST keep current `main` behaviour. Regression tests only. Optional centralization of secret resolution MUST NOT change Production fail-start or Development fallback behaviour.
- **FR-009 (AC-7, locked UI)**: `#logoutBtn` MUST live in the `#app` header row opposite `<h1>سالن</h1>` (`display: flex; justify-content: space-between; align-items: center`; RTL: title right, button left). Visible only while logged in (inside `#app`). Exact label `خروج`. Exact `aria-label="خروج از حساب"`. Neutral Secondary/Ghost styling, **not** red Danger. Min touch height `>= 40px` desktop, `>= 44px` at `@media (max-width: 767px)`. One click, **no** confirmation dialog. MUST call server logout, clear client session state, stop all polling timers and SignalR hub, force-close open `cp-layer` dialogs/sheets, hide `#app`, show `#login`, clear `#pin`, focus `#username`, and MUST **NOT** show the session-expiry banner.
- **FR-010 (AC-8, locked UI)**: When `#app` is visible and any `/api/operator/*` call returns `401`, the UI MUST transition to `#login`: stop pollers + SignalR, close `cp-layer`, hide `#app`, show `#login`, show warning banner (`role="alert"`, amber/yellow `.alert`, distinct from `#loginError`) with exact text `نشست شما منقضی شد. دوباره وارد شوید.`, clear `#pin`, focus `#username`. Concurrent `401`s MUST transition once. Login `401` (`invalid_login`) MUST stay on `#loginError` and MUST NOT show the expiry banner. `403` MUST NOT trigger the expiry transition.
- **FR-011 (AC-9)**: Expiry banner MUST be hidden on initial page load and after manual `#logoutBtn`. MUST clear/hide on next login submit or login success. Re-login after manual logout or `401` MUST start fresh pollers/SignalR with **no** duplicate intervals from the prior session.
- **FR-012 (AC-10)**: Token creation, parsing, expiry, secret resolution, and `jti` revocation MUST live in `OperatorAuthService` (plus a singleton in-memory denylist owned by that service layer). `OperatorAuthController` MUST stay thin. Tests MUST be behavioural (HTTP + jsdom). Zero source-text/regex killers. Zero `Skip=`. Release `-warnaserror` 0W/0E.
- **FR-013**: Lane A fence MUST hold: **zero** edits to `ApiControllers.cs`, `DomainServices.cs`, `POST /api/sessions/{id}/stop`, and migrations.
- **FR-014**: Persian UI copy MUST be exactly the locked strings. Zero invented Persian.

### Worked examples

Clock frozen at `2026-12-23T08:00:00Z`. Default lifetime 12h. Test secret `test-operator-secret`.

1. **Valid session**: login at 08:00:00Z → `exp = 2026-12-23T20:00:00Z`. At `19:59:59Z`, `GET /api/operator/grid` → `200`.
2. **Exact expiry**: at `20:00:00Z` (`IClock.UtcNow >= exp`), same cookie → `GET /api/operator/grid` → `401`.
3. **Configured lifetime**: host setting `OperatorSessionLifetime=01:00:00` (1 hour). Login at 08:00:00Z → `exp = 09:00:00Z`. At `08:59:59Z` grid `200`; at `09:00:00Z` grid `401`.
4. **Logout replay**: login at 08:00:00Z, logout at 10:00:00Z → `204` + cookie cleared. Replay saved cookie at 10:00:01Z → `GET /api/operator/grid` → `401` (denylist), even though `exp` is still 20:00:00Z.
5. **Idempotent logout**: `POST /api/operator/auth/logout` with no cookie → `204`. Second logout → `204`.
6. **Legacy token**: cookie value `{userId:N}.{HMAC}` with a valid HMAC and active user → `401` (Q3=A).
7. **Tamper**: take a valid 4-part token, flip one hex nibble of the signature → `401`.
8. **Users regression**: Operator `GET /api/operator/users` → `403` `forbidden`. Manager → `200`.
9. **Manual logout UI**: logged-in panel, click `#logoutBtn` → `#login` visible, `#app` hidden, banner hidden, `#pin` empty, `#username` focused.
10. **Expiry UI**: logged-in panel, poll `GET /api/operator/grid` returns `401` → banner text exactly `نشست شما منقضی شد. دوباره وارد شوید.`, `#login` visible.

---

## Edge cases

- `IClock.UtcNow == exp` is expired (AC-2: `>=`).
- Lifetime is **fixed** from login. Later requests MUST NOT slide `exp`.
- Missing config → 12h. Present unparsable or `<= 0` lifetime → startup failure (same fail-loud style as Production secret).
- Inactive user with unexpired token: existing middleware already refuses to authenticate; keep that.
- Logout of an already-denylisted `jti` still `204`.
- Denylist is process memory (Q2=B). Process restart drops the denylist; unexpired cookies then depend on HMAC + `exp` only. Accepted by the lock (no DB).
- Two logins for the same user mint two `jti`s. Logout of cookie A MUST NOT revoke cookie B.
- `POST /api/operator/auth/login` `401` is a failed login, not session expiry.
- Prepaid module-level interval (`app.js:2190`) already runs once at load. Login MUST NOT add a second copy. Session teardown MUST stop **login-started** intervals and hub; prepaid may keep its single load-time interval, and a `401` from it while logged in MUST trigger AC-8.
- Manager-only `pll*` and `users*` timers MUST stop on logout/expiry so re-login does not stack them.
- `#logoutBtn` is inside `#app`, so it is hidden whenever `#app` has `.hidden`.
- OpenAPI drift currently special-cases only login as anonymous. Logout MUST join that anonymous set (`security: []`) because AC-4 requires unauthenticated `204`.
- `ApiMiddleware.cs` is required for FR-006 even though Stage 0’s expected list omitted it. It is not a Lane B file.

---

## Out of scope

- Lane B Issue #23 / `ApiControllers.cs` / `DomainServices.cs` / `POST /api/sessions/{id}/stop`
- EF migrations and DB-backed revocation (Q2=B is in-memory)
- Changing seeded-cred, Production HMAC fail-start, or users-list authorization behaviour (Q4)
- Sliding expiry
- Kiosk / Guard / Shell / installer / `PackageRemoval*`
- Invented Persian copy
- Stage 1 implementation or PR

---

## Clarifications

**LOCKED** 2026-12-23 05:47 Tehran, `ask-52jntg` via بن / `@Ui/Ux`. **0 open questions.**

- **Q1:** Token lifetime is **12 hours fixed** and configurable via server config (default `12h`).
- **Q2:** **Option B** — clear cookie + in-memory `jti` denylist until `exp` (no DB migration; immediate server-side replay invalidation).
- **Q3:** **Option A** — immediately reject legacy 2-part tokens without `exp` with `401`.
- **Q4:** Items (a), (b), and (d) are already solved on `main` → regression tests only, zero behavior change.
- **Locked `@Ui/Ux` Persian Copy & UI:** Exact strings and styling from `stage0-criteria.md` (`#logoutBtn` with label `خروج` and `aria-label="خروج از حساب"` in `#app` header, and amber/yellow `role="alert"` banner with exact text `نشست شما منقضی شد. دوباره وارد شوید.` beneath `<h1>ورود اپراتور</h1>`). Zero invented Persian copy.

---

## Success criteria

- **SC-001**: Login cookie token carries `userId` + `exp`; default `exp` is login UTC + 12h; grid `200` while `now < exp`.
- **SC-002**: At `now >= exp`, protected operator routes return `401`.
- **SC-003**: Tampered / malformed / legacy 2-part tokens return `401`.
- **SC-004**: Logout returns `204`, clears cookie, and replay of the logged-out cookie returns `401` before `exp`.
- **SC-005**: OpenAPI + drift guard include logout and stay green.
- **SC-006**: Users-list 403/200, Production secret fail-start, and empty login prefill remain true.
- **SC-007**: `#logoutBtn` 1-click logout matches locked copy and teardown, banner hidden.
- **SC-008**: Authenticated `/api/operator/*` `401` shows the locked banner and returns to `#login` once.
- **SC-009**: Banner lifecycle and re-login leave a single poller/hub set.
- **SC-010**: DDD + TDD + behavioural mutant kill; fence holds; Release `-warnaserror` 0W/0E.
