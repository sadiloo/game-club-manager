# Tasks: Operator security — logout and session expiry (Issue #9)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/operator-security-logout-expiry`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first** on base `b9936997`, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. **`ApiControllers.cs` / `DomainServices.cs` / `POST /api/sessions/{id}/stop` / migrations 100% untouched.** Zero regex/source-text proofs. Locked Persian only. Zero `Skip=`. `PackageRemoval*` untouched.

Locked: **Q1** 12h fixed configurable default `12h`; **Q2** Option B; **Q3** Option A; **Q4** regression only; locked `@Ui/Ux` copy.

**Frozen UI strings**: `#logoutBtn` label `خروج`, `aria-label="خروج از حساب"`; banner `نشست شما منقضی شد. دوباره وارد شوید.`

**Token format (normative)**: `{userId:N}.{expUnix}.{jti:N}.{HMAC}`. Config key `OperatorSessionLifetime`, default 12 hours.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/054-operator-security-logout-expiry` before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and Q1–Q4 locks still hold
- [ ] T003 [P] Confirm base SHA `b9936997f807d2758b4b6577957e952829f4564f` ancestry; `CreateSessionToken` still 2-part; no logout route; no `#logoutBtn`
- [ ] T004 [P] Confirm fence never includes `ApiControllers.cs`, `DomainServices.cs`, `POST /api/sessions/{id}/stop`, `Data/Migrations/**`, `PackageRemoval*`

**Checkpoint**: Implement unlocked. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`, `factory.Clock` (`TestMutableClock`). Operator client = `CreateOperatorClientAsync()`. jsdom loads real `index.html` + `app.js` + `cp-layer.js`. Never regex source.

**Files**:

- `tests/GameClub.Server.Tests/OperatorSecurityLogoutExpiryTests.cs` (NEW)
- `tests/GameClub.Server.Tests/OperatorSecurityLogoutExpiryUiTests.cs` (NEW)
- `tests/GameClub.Server.Tests/Scripts/operator-security-logout-expiry-selftest.mjs` (NEW)
- `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs` (count/security/success updates land with GREEN OpenAPI; RED first by asserting logout path exists)

### US1 — Expiring login

- [ ] T1.1 [US1] Login `Set-Cookie` `gameclub_operator` is HttpOnly, SameSite=Lax, Path=/, token has 4 parts, `exp` = clock+12h (**MI-1**, **MI-2**, **MI-21**, **MI-22**) — **RED on base**
- [ ] T1.2 [P] [US1] `GET /api/operator/grid` → `200` while `now < exp` (**MI-7**) — may already pass on base; keep as invariant
- [ ] T1.3 [P] [US1] Host `OperatorSessionLifetime=01:00:00`: at +1h grid `401` (**MI-3**) — **RED on base**
- [ ] T1.4 [P] [US1] Request at T+1h does not slide `exp`; original `exp` still governs (**MI-4**)

### US2 — Reject expired / tampered / legacy

- [ ] T1.5 [US2] Clock set to `exp` → grid `401` (**MI-5**, **MI-6**) — **RED on base**
- [ ] T1.6 [P] [US2] Tampered signature / `exp` / `jti` / `userId` → `401` (**MI-8**..**MI-11**, **MI-13**)
- [ ] T1.7 [P] [US2] Legacy 2-part token with valid HMAC → `401` (**MI-12**) — **RED on base** (today this authenticates)
- [ ] T1.8 [P] [US2] Inactive user + unexpired cookie → `401` (**MI-48**)

### US3 — Logout + replay

- [ ] T1.9 [US3] `POST /api/operator/auth/logout` → `204` and cookie cleared (**MI-14**, **MI-15**) — **RED on base**
- [ ] T1.10 [P] [US3] Logout with no cookie → `204` (**MI-16**, **MI-20**) — **RED on base**
- [ ] T1.11 [P] [US3] Replay logged-out cookie on grid before `exp` → `401` (**MI-17**, **MI-19**) — **RED on base**
- [ ] T1.12 [P] [US3] Second login cookie still works after the first session logs out (**MI-18**)

### US4 — Already-resolved regressions

- [ ] T1.13 [US4] Operator `GET /api/operator/users` → `403`; Manager → `200` (**MI-26**)
- [ ] T1.14 [P] [US4] Production default `OperatorSessionSecret` still throws (**MI-27**)
- [ ] T1.15 [P] [US4] `#username` / `#pin` values empty (**MI-28**)

### US5 / US6 — UI

- [ ] T1.16 [US5] After login, `#logoutBtn` visible, text `خروج`, `aria-label="خروج از حساب"`, not Danger, min-height ≥ 40px (**MI-29**, **MI-30**) — **RED on base**
- [ ] T1.17 [P] [US5] Click `#logoutBtn`: no confirm; POST logout; `#login` shown; banner hidden; `#pin` cleared; `#username` focused; pollers/hub stopped; cp-layer closed (**MI-31**, **MI-32**, **MI-42**..**MI-44**) — **RED on base**
- [ ] T1.18 [US6] Grid `401` while logged in: banner exact text; `#login` shown; `#app` hidden (**MI-33**..**MI-35**) — **RED on base**
- [ ] T1.19 [P] [US6] Banner hidden on load, after manual logout, and after login submit/success (**MI-36**, **MI-37**)
- [ ] T1.20 [P] [US6] Two concurrent `401`s → one transition (**MI-38**)
- [ ] T1.21 [P] [US6] Wrong PIN stays on `#loginError`; banner hidden (**MI-39**)
- [ ] T1.22 [P] [US6] Operator `403` does not expiry-redirect (**MI-40**)
- [ ] T1.23 [P] [US6] Re-login does not stack intervals (**MI-41**)

### OpenAPI

- [ ] T1.24 [US3] Drift/OpenAPI: logout documented, `204`, `security: []`, live 123 / documented 120 (**MI-23**..**MI-25**) — **RED on base**

**Checkpoint**: T1.1 / T1.5 / T1.9 / T1.16 / T1.18 fail for the right reasons on base. No Skip. No product green yet.

---

## Phase 2 — GREEN product (allow-list only)

- [ ] P2.1 `OperatorAuthService`: 4-part create/parse, `IClock` expiry, lifetime default 12h, secret helper; instance methods replace clock-free statics
- [ ] P2.2 Add singleton `OperatorSessionRevocationStore`; register in `ServerApplication`; validate `OperatorSessionLifetime` at startup
- [ ] P2.3 `OperatorSessionMiddleware`: inject clock + store; reject expired/legacy/revoked; authz middleware allows logout
- [ ] P2.4 `ApiKeyMiddleware`: exempt `/api/operator/auth/logout`
- [ ] P2.5 Thin `OperatorAuthController`: login sets cookie MaxAge/Expires; add `[HttpPost("logout")]` → `204`
- [ ] P2.6 `openapi.json` logout + drift test counts/security/success map
- [ ] P2.7 `index.html` header `#logoutBtn` + banner + CSS; `cp-layer.js` `closeAll()`; `app.js` tracked teardown, logout, `401` redirect, banner lifecycle
- [ ] P2.8 Do **not** edit `ApiControllers.cs`, `DomainServices.cs`, stop route, migrations, `PackageRemoval*`
- [ ] P2.9 All T1.* green; existing login / users / secret / panel tests still green
- [ ] P2.10 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "OperatorSecurityLogoutExpiry|OpenApiOperatorRoutesDrift"` green
- [ ] P2.11 Diff fence: only allow-list + specs; Lane B paths absent; CRLF=0; trailing LF

**Checkpoint**: SC-001..SC-009 green through HTTP/jsdom; forbidden paths untouched.

---

## Phase 3 — Mutants (MI-1..MI-48)

Apply one mutant at a time on app/product code; confirm named RED behavioural test; restore; confirm GREEN. Zero regex/source-text killers.

- [ ] V1 **MI-1** 2-part token → RED T1.1
- [ ] V2 **MI-2** default `exp` not +12h → RED T1.1
- [ ] V3 **MI-3** config lifetime ignored → RED T1.3
- [ ] V4 **MI-4** sliding expiry → RED T1.4
- [ ] V5 **MI-5** `now == exp` accepted → RED T1.5
- [ ] V6 **MI-6** wall clock instead of `IClock` → RED T1.5
- [ ] V7 **MI-7** unexpired token rejected → RED T1.2
- [ ] V8 **MI-8** tampered sig accepted → RED T1.6
- [ ] V9 **MI-9** tampered exp accepted → RED T1.6
- [ ] V10 **MI-10** tampered jti accepted → RED T1.6
- [ ] V11 **MI-11** tampered userId accepted → RED T1.6
- [ ] V12 **MI-12** legacy 2-part accepted → RED T1.7
- [ ] V13 **MI-13** HMAC omits exp/jti → RED T1.6
- [ ] V14 **MI-14** logout missing / not 204 → RED T1.9
- [ ] V15 **MI-15** logout leaves cookie → RED T1.9
- [ ] V16 **MI-16** cookie-less logout not 204 → RED T1.10
- [ ] V17 **MI-17** replay after logout succeeds → RED T1.11
- [ ] V18 **MI-18** logout revokes all user sessions → RED T1.12
- [ ] V19 **MI-19** denylist unused → RED T1.11
- [ ] V20 **MI-20** logout requires API key/session → RED T1.10
- [ ] V21 **MI-21** cookie flags dropped → RED T1.1
- [ ] V22 **MI-22** cookie MaxAge/Expires omitted → RED T1.1
- [ ] V23 **MI-23** OpenAPI missing logout → RED T1.24
- [ ] V24 **MI-24** drift counts stale → RED T1.24
- [ ] V25 **MI-25** logout not anonymous in OpenAPI → RED T1.24
- [ ] V26 **MI-26** users list open to Operator → RED T1.13
- [ ] V27 **MI-27** Production default secret accepted → RED T1.14
- [ ] V28 **MI-28** prefilled login inputs → RED T1.15
- [ ] V29 **MI-29** logout button copy/aria wrong → RED T1.16
- [ ] V30 **MI-30** Danger styling → RED T1.16
- [ ] V31 **MI-31** confirm dialog on logout → RED T1.17
- [ ] V32 **MI-32** manual logout shows banner → RED T1.17
- [ ] V33 **MI-33** 401 stays in `#app` → RED T1.18
- [ ] V34 **MI-34** expiry painted on `#loginError` → RED T1.18
- [ ] V35 **MI-35** banner text changed → RED T1.18
- [ ] V36 **MI-36** banner visible on load → RED T1.19
- [ ] V37 **MI-37** banner survives login → RED T1.19
- [ ] V38 **MI-38** duplicate 401 transitions → RED T1.20
- [ ] V39 **MI-39** login 401 treated as expiry → RED T1.21
- [ ] V40 **MI-40** 403 treated as expiry → RED T1.22
- [ ] V41 **MI-41** stacked intervals → RED T1.23
- [ ] V42 **MI-42** hub not stopped → RED T1.17
- [ ] V43 **MI-43** cp-layer left open → RED T1.17
- [ ] V44 **MI-44** pin/focus teardown missing → RED T1.17
- [ ] V45 **MI-45** expiry not enforced in middleware/service → RED T1.5
- [ ] V46 **MI-46** migration added → RED fence T004 / P2.11 (replay still proven by T1.11 without schema)
- [ ] V47 **MI-47** Lane B file edited → RED fence P2.11
- [ ] V48 **MI-48** inactive user authenticates → RED T1.8
- [ ] V49 Record kill evidence; full `scripts/agent/test.sh all` (net10.0) once at end; Release `-warnaserror` 0W/0E

**Checkpoint**: 48/48 reachable mutants killed behaviourally; zero survivors.

---

## Phase 4 — Polish

- [ ] T3.1 [P] Confirm `OperatorAuthController` stays thin; token/expiry/revocation live in `OperatorAuthService` + denylist store
- [ ] T3.2 [P] Confirm `ApiControllers.cs`, `DomainServices.cs`, migrations git diff empty
- [ ] T3.3 [P] Confirm locked Persian only; no new `Skip=`; CRLF=0; trailing LF
- [ ] T3.4 Do **not** write `APPROVED: implement` from this Stage 1 push
- [ ] T3.5 Stop before PR until parent GO

---

## Dependencies & execution order

- Phase 0 blocks product work.
- Phase 1 RED before Phase 2 GREEN.
- P2.1–P2.2 before middleware/controller wiring.
- OpenAPI/drift with the new route.
- UI after logout route exists (jsdom can mock fetch earlier).
- Phase 3 mutants only after green.

## Implementation strategy

1. Gate → RED expiry, logout, legacy-token, and UI tests.
2. GREEN token service, denylist, middleware exemptions, thin logout, OpenAPI, UI.
3. Kill MI-1..MI-48; full test run; wait for implement/PR GO.
