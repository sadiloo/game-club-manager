# Implementation Plan: Operator security — logout and session expiry (Issue #9)

**Branch**: `cursor/operator-security-logout-expiry` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/054-operator-security-logout-expiry/spec.md` (locked **Q1–Q4** + locked `@Ui/Ux` copy; **0 open clarify questions**). Issue **#9** Lane A.

**Stage 1**: `plan` + `tasks` + `analyze` only. **STOP before implement.** **NO PR**. **NO product / test / migration code this push.**

**Base**: `main` `b9936997f807d2758b4b6577957e952829f4564f`.

## Summary

On base `b9936997`, `OperatorAuthService.CreateSessionToken` emits `{userId:N}.{HMAC}` with no expiry. `ParseSessionToken` accepts only that 2-part form and never consults `IClock`. `OperatorAuthController` has login only. The panel has no logout control; `api()` does not return to `#login` on `401`; login starts untracked intervals and a SignalR hub.

Stage 3 (after explicit implement approval) will:

1. Issue `{userId:N}.{expUnix}.{jti:N}.{HMAC}` tokens. `exp = IClock.UtcNow + lifetime`. Default lifetime **12 hours fixed**. Config key `OperatorSessionLifetime` (TimeSpan, default `12:00:00`, matching locked default `12h`).
2. Reject when `IClock.UtcNow >= exp`, when HMAC fails, when the token is not 4-part, and when `jti` is denylisted.
3. Keep an in-memory singleton `jti` denylist until `exp` (Q2=B). No migration.
4. Add thin `POST /api/operator/auth/logout` → `204`, clear cookie, denylist `jti` when the cookie still parses.
5. Exempt logout from operator-auth and API-key middleware (same reachability as login) so UI logout always succeeds.
6. Add locked `#logoutBtn` and expiry banner; track and tear down login-started pollers/hub; expose `cpLayer.closeAll()`.
7. Document logout in OpenAPI and update the drift guard counts/security/success map.
8. Prove with behavioural HTTP + jsdom tests (TDD RED→GREEN) and kill the mutant catalog below. Leave (a)(b)(d) behaviour unchanged.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0; operator UI HTML/CSS/JS |
| Primary types | `OperatorAuthService`, new `OperatorSessionRevocationStore`, `OperatorSessionMiddleware`, thin `OperatorAuthController` |
| Storage | In-memory `jti` denylist only. **Zero** migrations |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory` + `TestMutableClock`; jsdom selftest + xUnit wrapper |
| Target | Linux ubuntu net10 CI proves Server tests; Windows CI runs net48 as well |
| Constraints | Stage 1 = specs only; Stage 3 allow-list only; Lane B files untouched; TDD; DDD; zero regex proofs; locked Persian only |
| Scale | Token format change; one new route; one UI header + banner; ~8 product files + tests |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **Q1** | 12 hours **fixed**, configurable, default `12h` | `exp` frozen at login; no sliding; `OperatorSessionLifetime` default 12h |
| **Q2** | Option B — cookie clear + in-memory `jti` denylist until `exp` | Token carries `jti`; singleton store; zero migration; replay after logout → `401` |
| **Q3** | Option A — reject legacy 2-part tokens with `401` | Parser requires 4 parts; 2-part → unauthenticated → `401` |
| **Q4** | (a)(b)(d) already solved; regression only | No seeding / users-authz / Production secret behaviour change |
| **UI lock** | Exact `#logoutBtn` + banner copy/styling | Zero invented Persian |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1 = `specs/054-*/**` only | PASS |
| Planned Stage 3 fence respects Lane A vs #23 | PASS — `ApiControllers.cs` / `DomainServices.cs` / stop / migrations forbidden |
| TDD RED→GREEN | PASS — tasks require RED first |
| DDD: token/expiry/revocation in service, thin controller | PASS |
| Zero regex/source-text proofs; locked Persian only | PASS |
| Zero migrations | PASS |
| Stage 1 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/054-operator-security-logout-expiry/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Operator/OperatorAuthService.cs
├── CreateSessionToken(userId, secret, clock, lifetime) → 4-part token
├── ParseSessionToken(...) → userId + exp + jti or reject
├── ResolveSecret(config) helper
└── lifetime reader (default 12h)

src/GameClub.Server/Operator/OperatorSessionRevocationStore.cs   # NEW singleton denylist

src/GameClub.Server/Middleware/OperatorMiddleware.cs
├── Inject IClock + revocation store
├── Reject expired / revoked / legacy tokens
└── OperatorAuthorizationMiddleware allows /api/operator/auth/logout

src/GameClub.Server/Middleware/ApiMiddleware.cs
└── ApiKeyMiddleware exempts /api/operator/auth/logout (same as login)

src/GameClub.Server/Controllers/OperatorControllers.cs
└── OperatorAuthController only: login uses clock+TTL+cookie expiry; add [HttpPost("logout")]

src/GameClub.Server/ServerApplication.cs
└── Register OperatorSessionRevocationStore singleton; optional lifetime validation at startup

src/GameClub.Server/openapi.json
└── POST /api/operator/auth/logout, 204, security: []

src/GameClub.Server/wwwroot/operator/index.html
└── #app header flex + #logoutBtn; expiry banner under <h1>ورود اپراتور</h1>; CSS

src/GameClub.Server/wwwroot/operator/app.js
└── tracked timers/hub; 1-click logout; 401 expiry redirect; banner lifecycle

src/GameClub.Server/wwwroot/operator/cp-layer.js
└── public closeAll()

tests/GameClub.Server.Tests/
├── OperatorSecurityLogoutExpiryTests.cs          # NEW HTTP
├── OperatorSecurityLogoutExpiryUiTests.cs        # NEW jsdom wrapper
├── Scripts/operator-security-logout-expiry-selftest.mjs
└── OpenApiOperatorRoutesDriftTests.cs            # counts 123/120; logout anonymous; success 204
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| Paths in the allow-list above | `src/GameClub.Server/Controllers/ApiControllers.cs` |
| `specs/054-operator-security-logout-expiry/**` | `src/GameClub.Server/Services/DomainServices.cs` |
| | `POST /api/sessions/{id}/stop` |
| | `src/GameClub.Server/Data/Migrations/**` |
| | `AppDbContext` / snapshot / designer |
| | `PackageRemoval*` |
| | Kiosk / Guard / Shell / installer |
| | `.github/**`, `.cursor/**`, `scripts/**` |

**Why `ApiMiddleware.cs` is on the allow-list**: on base, unauthenticated `/api/operator/*` other than login requires `X-Api-Key`. The operator UI posts logout with cookies only. AC-4 requires logout to succeed without a valid cookie. Without the exemption, UI logout after expiry (or a double-click) would get `401 Unauthorized` from the API-key gate. Stage 0’s expected list omitted this file; live middleware makes it necessary. It is not a Lane B file.

---

## Detailed design (verified against `b9936997`)

### 1. Token wire format (AC-1, Q2, Q3)

```text
{userId:N}.{expUnixSeconds}.{jti:N}.{HMAC-SHA256-hex}
```

- `userId:N` — 32 hex chars, existing convention
- `expUnixSeconds` — UTC Unix seconds of `IClock.UtcNow + lifetime`, invariant decimal
- `jti:N` — new `Guid` per login, 32 hex chars
- HMAC-SHA256 over UTF8 `{userId:N}.{expUnixSeconds}.{jti:N}` with the operator secret; hex signature (existing `Convert.ToHexString` style)
- Compare signatures with `CryptographicOperations.FixedTimeEquals`

Parser:

- 2 parts → reject (Q3=A)
- not 4 parts → reject
- bad hex / bad Guid / bad exp → reject
- HMAC mismatch → reject
- `IClock.UtcNow >= exp` → reject (AC-2)
- `jti` denylisted and denylist entry still `> now` → reject (Q2=B)

`CreateSessionToken` / `ParseSessionToken` stop being clock-free static helpers. Prefer instance methods on `OperatorAuthService` so `IClock` and lifetime stay in the service. Call sites today: login controller + session middleware only.

### 2. Lifetime config (Q1)

- Key: `OperatorSessionLifetime`
- Default when missing/whitespace: 12 hours (`12:00:00`)
- Binding: `TimeSpan` (ASP.NET config). Locked default wording is `12h`; runtime default is 12 hours
- `<= 0` or unparsable when the key is present → throw at startup (`InvalidOperationException`), same fail-loud style as Production secret
- Expiry is **fixed** from login. Middleware MUST NOT rewrite `exp`

Worked default: login `2026-12-23T08:00:00Z` → `expUnix` = Unix seconds of `2026-12-23T20:00:00Z`.

### 3. Cookie (AC-1, AC-4)

Login `CookieOptions`:

- `HttpOnly = true`, `SameSite = Lax`, `Path = /` (unchanged)
- `MaxAge` = configured lifetime
- `Expires` = token `exp`

Logout: `Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" })` **or** append expired cookie with the same Path. Either form must make the browser drop `gameclub_operator`. Do **not** add `Secure` (panel is LAN HTTP today).

### 4. Revocation store (Q2=B)

New singleton `OperatorSessionRevocationStore`:

- `void Revoke(string jti, DateTimeOffset exp)`
- `bool IsRevoked(string jti, DateTimeOffset now)`
- Concurrent dictionary `jti → exp`
- On read/write, drop entries with `exp <= now`

Logout path: if the presented cookie parses far enough to yield `jti` + `exp` (HMAC valid, even if already expired), revoke that `jti`. If the cookie is missing or unparsable, skip revoke and still `204`.

Replay: middleware parse succeeds cryptographically but `IsRevoked` → treat as unauthenticated → protected route `401`.

Two devices: logout of `jti-A` leaves `jti-B` valid.

Process restart clears the dictionary (accepted by in-memory lock).

### 5. Secret resolution (Q4, optional cleanup)

`OperatorAuthService.ResolveSecret(IConfiguration)` returns `config["OperatorSessionSecret"]` and, in Development only, may fall back to `dev-operator-secret` to preserve today’s Development behaviour. Production fail-start in `ServerApplication` stays. Controller and middleware call the helper so the duplicated `?? "dev-operator-secret"` can go away **without** changing Production behaviour.

Do **not** edit `DomainServices.cs` seeding.

### 6. Middleware

`OperatorSessionMiddleware.InvokeAsync` gains `IClock` and `OperatorSessionRevocationStore`. After a successful parse, if revoked or expired, do **not** set `OperatorAuthenticated`.

`OperatorAuthorizationMiddleware`: also pass through `/api/operator/auth/logout`.

`ApiKeyMiddleware`: also exempt `/api/operator/auth/logout`.

Keep the existing `401` plain-text `Operator login required.` body for protected routes. UI keys off status `401`, not body shape.

### 7. Thin controller (DDD)

`OperatorAuthController`:

- Login: `auth.LoginAsync` → `auth.IssueSessionCookie(Response, user.Id)` (or equivalent) → existing `200` body `{ Id, Username, role }`
- Logout: `auth.Logout(Request, Response)` → `204`

No HMAC, clock, or denylist logic in the controller.

### 8. OpenAPI + drift (AC-5)

Add path `/api/operator/auth/logout` POST:

- `security: []`
- response `204` No Content
- English description only

Update `OpenApiOperatorRoutesDriftTests`:

- live count `122` → `123`
- documented in-scope `119` → `120`
- `AssertSecurity` treats logout like login (`security: []`)
- `BuildPrimarySuccessMap` sets logout `204` (default map is `200`)

Non-operator path hash stays. Tombstone list stays 3.

### 9. UI (AC-7..AC-9, locked copy)

`index.html`:

- Wrap `#app` title row: container with `display:flex; justify-content:space-between; align-items:center` holding `<h1>سالن</h1>` and `<button id="logoutBtn" type="button" aria-label="خروج از حساب">خروج</button>`
- Ghost/secondary CSS, **not** `#c62828` / `.cp-btn-danger`. `min-height: 40px`; `@media (max-width: 767px) { min-height: 44px; }`
- Under `<h1>ورود اپراتور</h1>`: `<p id="sessionExpiryBanner" class="alert hidden" role="alert">نشست شما منقضی شد. دوباره وارد شوید.</p>`
- Banner uses existing `.alert` amber/yellow. `#loginError` stays the login-failure line

`cp-layer.js`:

- Export `closeAll()` that force-closes the active layer (`force: true`) and clears the queue so logout/expiry cannot leave a sheet open

`app.js`:

- Track login-started interval ids and the hub connection on module-level variables
- `stopOperatorSessionActivity()`: `clearInterval` tracked ids; `pllStopTimers` / `usersStopTick` when present; `hub.stop()`; `cpLayer.closeAll()`
- `#logoutBtn` click: `POST /api/operator/auth/logout` (ignore network failure after attempting), teardown, hide `#app`, show `#login`, hide banner, clear `#pin`, focus `#username`. **No** `cpConfirm`
- `api()`: if `res.status === 401` and path is not `/api/operator/auth/login` and `#app` is visible, run expiry transition once (re-entrancy flag). Show banner. Do **not** paint `#loginError` for that expiry path
- Login submit: hide banner at start; on success hide banner; start a fresh tracked poller/hub set after stopping any leftover session activity
- Initial load: banner has `.hidden`

Prepaid load-time interval stays single. A `401` from it while logged in still hits `api()` and AC-8.

### 10. Tests (TDD)

**HTTP** `OperatorSecurityLogoutExpiryTests.cs`, `[Collection("server")]`:

- Login + grid `200` before expiry; decode cookie 4 parts; `exp` ≈ now+12h
- Advance clock to `exp` → grid `401`
- Override lifetime `01:00:00` on a dedicated host if needed; otherwise default 12h + clock advance is enough for AC-1/AC-2
- Tamper signature / `exp` / `jti` / `userId` → `401`
- Legacy 2-part token minted with the test secret → `401`
- Logout `204` + `Set-Cookie` clears; replay → `401` before `exp`
- Logout with no cookie → `204`
- Operator users `403`; manager users `200` (regression; existing tests may already cover — keep a dedicated assert in the new file or rely on existing files **without editing them** unless a compile break appears)
- Production default secret still throws (`ShellServerConfigurationTests` already)

Cookie decode in tests is allowed: read `Set-Cookie`, split token, assert part count and `exp`. That is behavioural protocol, not source regex.

**jsdom** loads real `index.html` + `app.js` + `cp-layer.js` (same pattern as `station-tile-awaiting-bill-selftest.mjs`):

- Initial: `#logoutBtn` not visible (`#app.hidden`); banner hidden
- After login mock: `#logoutBtn` visible, text `خروج`, `aria-label="خروج از حساب"`
- Click logout: fetch includes `POST /api/operator/auth/logout`; `#login` shown; banner hidden; `#pin` empty
- Mock grid `401`: banner text exact; `#login` shown
- Second `401`: still one banner
- Re-login: poller count does not grow (spy `setInterval`/`clearInterval`)
- Open a `cpLayer` dialog, then logout/401: dialog closed
- Computed min-height if jsdom supports it; otherwise assert the CSS rules exist **via getComputedStyle after applying the stylesheet**, not by regexing `index.html`

No `Skip=`. No source regex killers.

RED on base: login cookie is 2-part; logout route 404/401; clock advance still `200`; `#logoutBtn` missing; `401` leaves `#app` visible.

### 11. Mutant intents (reachable; kill behaviourally)

| ID | Intent | Killer |
| --- | --- | --- |
| **MI-1** | Token still 2-part / no `exp` | HTTP login cookie part count + `exp` |
| **MI-2** | `exp` not `now+12h` default | HTTP `exp` vs frozen clock + 12h |
| **MI-3** | Lifetime config ignored | Host with `OperatorSessionLifetime=01:00:00`; clock +1h → `401` |
| **MI-4** | Sliding expiry on each request | Request at T+1h; `exp` unchanged; still expires at original `exp` |
| **MI-5** | `now == exp` still accepted | Clock set to `exp` → `401` |
| **MI-6** | Expiry uses `DateTime.UtcNow` not `IClock` | Advance `TestMutableClock` only → `401` |
| **MI-7** | Valid unexpired token rejected | Grid `200` at T+1h with default 12h |
| **MI-8** | Tampered signature accepted | Flipped sig → `401` |
| **MI-9** | Tampered `exp` accepted | Future `exp` without re-HMAC → `401` |
| **MI-10** | Tampered `jti` accepted | Changed `jti` → `401` |
| **MI-11** | Tampered `userId` accepted | Other user id → `401` |
| **MI-12** | Legacy 2-part accepted | Hand-built 2-part → `401` |
| **MI-13** | HMAC does not cover `exp`/`jti` | Change `exp` keep old sig → `401` |
| **MI-14** | Logout route missing / not `204` | POST logout → `204` |
| **MI-15** | Logout does not clear cookie | `Set-Cookie` deletion/expiry |
| **MI-16** | Logout not idempotent without cookie | No-cookie logout → `204` |
| **MI-17** | Logout does not denylist | Replay logged-out cookie before `exp` → `401` |
| **MI-18** | Logout revokes every session for the user | Second login cookie still `200` after first logout |
| **MI-19** | Denylist never consulted | Same as MI-17 |
| **MI-20** | Logout requires API key / valid session | Cookie-less UI-style POST logout → `204` |
| **MI-21** | Cookie missing HttpOnly / SameSite / Path | Login `Set-Cookie` flags |
| **MI-22** | Cookie MaxAge/Expires omitted | Login `Set-Cookie` Max-Age or Expires present |
| **MI-23** | OpenAPI missing logout | Drift + path present |
| **MI-24** | Drift counts not updated | Drift test live 123 / documented 120 |
| **MI-25** | Logout documented as OperatorSession-only | Drift security `[]` |
| **MI-26** | Operator users list opened to Operator | GET users as Operator → `403` |
| **MI-27** | Production accepts default HMAC | Existing Production fail-start test |
| **MI-28** | Login inputs prefilled | jsdom `#username`/`#pin` empty values |
| **MI-29** | `#logoutBtn` missing or wrong label/`aria-label` | jsdom visible text + aria |
| **MI-30** | Logout uses Danger red styling | computed style / class not danger |
| **MI-31** | Logout asks for confirm | click once completes logout; no dialog |
| **MI-32** | Manual logout shows expiry banner | banner hidden after `#logoutBtn` |
| **MI-33** | `401` does not return to `#login` | jsdom poll `401` |
| **MI-34** | `401` uses `#loginError` instead of banner | banner visible; `#loginError` not used for expiry copy |
| **MI-35** | Banner text invented / altered | exact `نشست شما منقضی شد. دوباره وارد شوید.` |
| **MI-36** | Banner shown on first load | initial hidden |
| **MI-37** | Banner survives login submit/success | hidden after login |
| **MI-38** | Concurrent `401`s duplicate transition | one banner, `#login` once |
| **MI-39** | Login `401` treated as expiry | wrong PIN keeps `#loginError`, banner hidden |
| **MI-40** | `403` treated as expiry | manager-only call as Operator stays in `#app` |
| **MI-41** | Re-login stacks intervals | `setInterval` spy count after second login |
| **MI-42** | Hub not stopped | hub `stop` called on logout/`401` |
| **MI-43** | `cp-layer` left open | dialog gone after logout/`401` |
| **MI-44** | `#pin` not cleared / `#username` not focused | jsdom after logout and after `401` |
| **MI-45** | Controller owns HMAC/expiry | DDD review + HTTP still green if logic moved wrongly **and** tests fail when middleware skips service parse — kill by expired token `401` even if controller login still sets a cookie |
| **MI-46** | Migration / denylist table added | fence: `Data/Migrations` diff empty; replay still `401` without schema change |
| **MI-47** | `ApiControllers.cs` or `DomainServices.cs` edited | fence: those paths absent from diff |
| **MI-48** | Inactive user with unexpired token authenticates | deactivate user, replay cookie → `401` (existing middleware invariant) |

Zero survivors on app/product code. Zero source-regex killers.

---

## Complexity tracking

| Item | Why needed |
| --- | --- |
| 4-part token + `jti` | Q2=B denylist needs a stable id distinct from `userId` |
| Singleton denylist | Immediate replay invalidation, zero migration |
| `ApiMiddleware` logout exemption | AC-4 + cookie-only UI fetch |
| Drift test count/security/success updates | AC-5; live route added |
| `cpLayer.closeAll` | AC-7/AC-8 force-close; `closeActive` is private today |
| Tracked timers | AC-9 leak on re-login is live on base |

No new projects. No EF. No Lane B files.

---

## Implementation phases (Stage 3 — after GO)

| Phase | Goal | Verify |
| --- | --- | --- |
| A | RED behavioural HTTP + jsdom tests on base | Targeted filters fail for missing expiry/logout/UI |
| B | GREEN token/middleware/logout/OpenAPI/UI | Same filters green; Lane B files untouched |
| C | Kill MI-1..MI-48 behaviourally | Each mutant RED then restored |
| D | Full `scripts/agent/test.sh all` once; Release `-warnaserror` | Green, 0W/0E |

---

## Out of scope (plan)

- Editing `ApiControllers.cs` / `DomainServices.cs` / stop / migrations
- DB revocation; sliding expiry; accepting legacy tokens
- Changing (a)(b)(d) behaviour
- Implementing without `APPROVED: implement specs/054-operator-security-logout-expiry`
- Opening a PR in Stage 1
