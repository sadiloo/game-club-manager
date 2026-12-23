# /speckit.analyze — Operator security — logout and session expiry (`specs/054-operator-security-logout-expiry`)

**Date:** 2026-12-23  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; Q1 12h fixed configurable default `12h`; Q2 Option B; Q3 Option A; Q4 regression only; locked `@Ui/Ux` copy (بن / `@Ui/Ux`, 2026-12-23 05:47 Tehran, `ask-52jntg`)  
**Base:** `b9936997f807d2758b4b6577957e952829f4564f`  
**Stage 0 sha256:** `a9db23ba290d267c05009b4b7b93f9fd66a0ebc248ac5db7da6f00478c178e13`  
**Verdict:** **PASS** — Stage 1 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match Issue **#9** Lane A, Stage 0 AC-1..AC-10, and locked Q1–Q4. Login will mint a 4-part token with `exp` and `jti`. Default lifetime is 12 hours fixed. Logout clears the cookie and denylists `jti` in memory until `exp`. Legacy 2-part tokens return `401`. UI uses only the locked `#logoutBtn` and banner strings. Items (a)(b)(d) are regression-only.

Live inspection confirmed Stage 0’s open item (c) and already-resolved (a)(b)(d). One allow-list addition versus Stage 0’s expected list: `ApiMiddleware.cs`, required so cookie-only logout without a valid session returns `204` instead of API-key `401`. That file is not Lane B.

Stage 1 fence is **`specs/054-operator-security-logout-expiry/**` only**. Planned Stage 3 allow-list has **zero** overlap with `ApiControllers.cs`, `DomainServices.cs`, `POST /api/sessions/{id}/stop`, and migrations. TDD RED→GREEN, DDD thin controller, and behavioural MI-1..MI-48 killers are present. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Stage 0 expected allow-list omitted `ApiMiddleware.cs` | **Accepted** — live `ApiKeyMiddleware` would 401 cookie-only logout without a valid session; plan adds the login-equivalent exemption |
| A2 | LOW | Drift test hard-codes live 122 / documented 119 and login-only anonymous security | **Accepted** — T1.24 / P2.6 update counts to 123 / 120 and treat logout as `security: []` |
| A3 | LOW | Prepaid `setInterval` is module-load, not login-scoped | **Accepted** — plan keeps the single load-time interval; login-started timers/hub are tracked; prepaid `401` still hits `api()` |
| A4 | LOW | In-memory denylist drops on process restart | **Accepted** — Q2=B lock; no DB |
| A5 | LOW | Config key name `OperatorSessionLifetime` is a plan freeze, not a Q1 token | **Accepted** — Q1 required “server config (default `12h`)”; key name is technical, not a product fork |
| A6 | LOW | Optional secret-helper cleanup | **Accepted** — Q4 allows it only with zero Production/Development behaviour change |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 expiring login cookie | FR-001 FR-002 US1 SC-001 | §1–3 token/cookie | T1.1 T1.2 P2.1 P2.5 |
| AC-2 expired → 401 | FR-003 US2 SC-002 | Parser `now >= exp` | T1.5 P2.3 |
| AC-3 tamper / legacy 401 | FR-004 Q3 US2 SC-003 | 4-part parser | T1.6 T1.7 |
| AC-4 logout + replay 401 | FR-005 FR-006 US3 SC-004 | Denylist + middleware exemptions | T1.9–T1.12 P2.2–P2.5 |
| AC-5 OpenAPI / drift | FR-007 SC-005 | §8 counts 123/120 | T1.24 P2.6 |
| AC-6 (a)(b)(d) regression | FR-008 Q4 US4 SC-006 | No behaviour change | T1.13–T1.15 |
| AC-7 `#logoutBtn` | FR-009 US5 SC-007 | §9 locked UI | T1.16 T1.17 P2.7 |
| AC-8 401 banner redirect | FR-010 US6 SC-008 | `api()` expiry path | T1.18–T1.22 |
| AC-9 banner + no timer leak | FR-011 SC-009 | Tracked intervals | T1.19 T1.23 |
| AC-10 DDD / TDD / mutants | FR-012 SC-010 | Phases A–D; MI-1..MI-48 | Phase 1→2→3 |
| Lane A fence | FR-013 | Forbidden table | T004 P2.8 P2.11 |
| Locked Persian | FR-014 UI lock | Exact strings | T1.16 T1.18 T3.3 |

## Mutant coverage matrix (MI-1..MI-48)

| MI | Reachable? | Killer task(s) |
|----|------------|----------------|
| MI-1 | Yes | V1 ← T1.1 |
| MI-2 | Yes | V2 ← T1.1 |
| MI-3 | Yes | V3 ← T1.3 |
| MI-4 | Yes | V4 ← T1.4 |
| MI-5 | Yes | V5 ← T1.5 |
| MI-6 | Yes | V6 ← T1.5 |
| MI-7 | Yes | V7 ← T1.2 |
| MI-8 | Yes | V8 ← T1.6 |
| MI-9 | Yes | V9 ← T1.6 |
| MI-10 | Yes | V10 ← T1.6 |
| MI-11 | Yes | V11 ← T1.6 |
| MI-12 | Yes | V12 ← T1.7 |
| MI-13 | Yes | V13 ← T1.6 |
| MI-14 | Yes | V14 ← T1.9 |
| MI-15 | Yes | V15 ← T1.9 |
| MI-16 | Yes | V16 ← T1.10 |
| MI-17 | Yes | V17 ← T1.11 |
| MI-18 | Yes | V18 ← T1.12 |
| MI-19 | Yes | V19 ← T1.11 |
| MI-20 | Yes | V20 ← T1.10 |
| MI-21 | Yes | V21 ← T1.1 |
| MI-22 | Yes | V22 ← T1.1 |
| MI-23 | Yes | V23 ← T1.24 |
| MI-24 | Yes | V24 ← T1.24 |
| MI-25 | Yes | V25 ← T1.24 |
| MI-26 | Yes | V26 ← T1.13 |
| MI-27 | Yes | V27 ← T1.14 |
| MI-28 | Yes | V28 ← T1.15 |
| MI-29 | Yes | V29 ← T1.16 |
| MI-30 | Yes | V30 ← T1.16 |
| MI-31 | Yes | V31 ← T1.17 |
| MI-32 | Yes | V32 ← T1.17 |
| MI-33 | Yes | V33 ← T1.18 |
| MI-34 | Yes | V34 ← T1.18 |
| MI-35 | Yes | V35 ← T1.18 |
| MI-36 | Yes | V36 ← T1.19 |
| MI-37 | Yes | V37 ← T1.19 |
| MI-38 | Yes | V38 ← T1.20 |
| MI-39 | Yes | V39 ← T1.21 |
| MI-40 | Yes | V40 ← T1.22 |
| MI-41 | Yes | V41 ← T1.23 |
| MI-42 | Yes | V42 ← T1.17 |
| MI-43 | Yes | V43 ← T1.17 |
| MI-44 | Yes | V44 ← T1.17 |
| MI-45 | Yes | V45 ← T1.5 |
| MI-46 | Yes | V46 ← T004 / P2.11 + T1.11 |
| MI-47 | Yes | V47 ← P2.11 |
| MI-48 | Yes | V48 ← T1.8 |

**Zero source-regex killers planned.**

## Ground-truth symbol verification (`b9936997`)

| Symbol / claim | Verified |
|----------------|----------|
| `CreateSessionToken` 2-part `{userId:N}.{HMAC}` (`OperatorAuthService.cs:232–237`) | Yes |
| `ParseSessionToken` requires `parts.Length == 2`, no clock (`:239–259`) | Yes |
| Login cookie HttpOnly / SameSite=Lax / Path=/; no MaxAge (`OperatorControllers.cs:24–27`) | Yes |
| No logout action on `OperatorAuthController` | Yes |
| `OperatorSessionMiddleware` secret fallback; no expiry (`OperatorMiddleware.cs:16–17`) | Yes |
| Authz middleware exempts only login (`:45–48`) | Yes |
| `ApiKeyMiddleware` exempts only login among operator auth (`ApiMiddleware.cs:23`) | Yes |
| Production secret fail-start (`ServerApplication.cs:73–81`) | Yes |
| `index.html` login inputs have no prefilled values (`:236–237`) | Yes |
| No `#logoutBtn`; no expiry banner (`index.html:234–242`) | Yes |
| `api()` has no 401 redirect (`app.js:296–348`) | Yes |
| Login starts untracked intervals + hub (`app.js:1031–1048`) | Yes |
| `closeActive` internal; no public `closeAll` (`cp-layer.js:521`, api export `:1692–1722`) | Yes |
| Drift live 122 / documented 119; login-only `security: []` | Yes |
| `GET /api/operator/users` → `RequireManager` | Yes |
| `.alert` is amber/yellow (`index.html:52`) | Yes |
| `IClock` + factory `TestMutableClock` | Yes |
| Planned Stage 3 paths disjoint from `ApiControllers.cs` / `DomainServices.cs` / stop / migrations | Yes |

## Fence confirmation (Stage 3 planned)

Allow-list does **not** include:

- `src/GameClub.Server/Controllers/ApiControllers.cs`
- `src/GameClub.Server/Services/DomainServices.cs`
- `POST /api/sessions/{id}/stop`
- `src/GameClub.Server/Data/Migrations/**`
- `PackageRemoval*`

Q2=B revocation is in-memory, so the migration fence holds.

## Stage 1 file list (this push)

- `specs/054-operator-security-logout-expiry/spec.md`
- `specs/054-operator-security-logout-expiry/clarify-questions.md`
- `specs/054-operator-security-logout-expiry/plan.md`
- `specs/054-operator-security-logout-expiry/tasks.md`
- `specs/054-operator-security-logout-expiry/analyze.md`

## Stop

**PASS.** Stage 1 complete. **STOP before implement.** Do not write `APPROVED: implement specs/054-operator-security-logout-expiry`. No PR.
