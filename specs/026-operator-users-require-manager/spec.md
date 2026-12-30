# Feature Specification: Security — RequireManager() on GET /api/operator/users

**Feature Branch**: `cursor/operator-users-require-manager` (git); SpecKit dir `specs/026-operator-users-require-manager`

**Created**: 2026-12-20

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Push of Stage 1 artifacts only; **no PR**.

**Input**: Locked Criteria (`/cursor/stores/bot/operator-users-require-manager/criteria.md`, sha256 `f15f1587a2072d4b728819bf2dea7a826f5f4d98fac56edfee9fffce033a62a1`) — **AC-1..AC-9**, **M-01..M-06** verbatim. Closes the sole remaining unguarded user-directory gap: `OperatorUserService.ListAsync` has no `RequireManager()` while Create/Unlock already do.

**Base commit**: `9d061c887650a104982fde483c39692d10f612a8` (`main`)

**Scope fence (Stage 3)**:
- **Allow**: `src/GameClub.Server/Operator/OperatorAuthService.cs` — **`OperatorUserService.ListAsync` only** (call existing `RequireManager()` before the DB query). New/targeted tests under `tests/GameClub.Server.Tests/**` (including adjusting `PanelLoginLockTests.existing_cookie_survives_a_lock` so its fixture user is `Manager`). This `specs/026-*/**`.
- **Forbidden**: **0 UI** (`wwwroot/**`), **0 migrations**, **0 `.github`**, **0 `GameClub.Kiosk.Core/**`**, **0 factory edits**, **0 overlap with Lane 2 (PR #116 / `specs/025-s51-k3-kick-latch`)**, controller edits, any other `src/**` file. CRLF=0; no new `Skip=`.

**Product / UX**: No new operator-facing copy, panels, or screens. Existing Persian `forbidden` catalog string via `BillingExceptionUserMessages.ForCode("forbidden")` unchanged. UI already zero-GETs for Operator (`usersRefreshForRole` / jsdom M-01).

---

## Goal

Make `GET /api/operator/users` Manager/Owner-only by calling the existing private `RequireManager()` at the start of `OperatorUserService.ListAsync`, before any `OperatorUsers` query. Operator cookies MUST receive HTTP **403** with JSON `code == "forbidden"` and MUST NOT leak usernames, roles, lock state, or ids. Manager and Owner keep the existing 200 list shape. Controller stays thin (DDD). Prove AC-1..AC-9 and kill M-01..M-06 with real behavioural tests (TDD RED→GREEN).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `9d061c887650a104982fde483c39692d10f612a8` |
| Criteria hash | **PASS** — sha256 `f15f1587a2072d4b728819bf2dea7a826f5f4d98fac56edfee9fffce033a62a1` |
| Feature dir | **PASS** — `specs/026-operator-users-require-manager` (explicit `026`; Lane 2 owns `025`) |
| Git branch | **PASS** — `cursor/operator-users-require-manager` |
| Goal already met on base? | **NO** — see ground truth |
| Fence vs PR #116 | **PASS** — PR #116 is Kiosk.Core pending-kick latch only; zero shared paths |

### Observed `main` (`9d061c88`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Target site | `Operator/OperatorAuthService.cs` — `OperatorUserService` ctor `:262–267`; **`ListAsync` `:269–270`** = unguarded `db.OperatorUsers.AsNoTracking().OrderBy(u => u.Username).ToListAsync(ct)` |
| Projection | `ListWithLockState` `:272–287` → `OperatorUserListRow(Id, Username, Role, IsLocked, LockedUntilUtc)` `:345–350` (pure; no role check) |
| Already guarded | `CreateAsync` `:289` / `UnlockAsync` `:305` both call `RequireManager()` first |
| Guard impl | `private void RequireManager()` `:336–342` — allows `Manager` and `Owner`; else `ApiException(403, "forbidden", "Manager role required.")` |
| Route | `OperatorPanelController` `[Route("api/operator")]` (`Controllers/OperatorControllers.cs:33`); `[HttpGet("users")] ListUsers` `:554–566` → `users.ListWithLockState(await users.ListAsync(ct))` → JSON `[{ id, username, role, isLocked, lockedUntilUtc }]` |
| 403 shape | `ApiExceptionMiddleware` (`Middleware/ApiMiddleware.cs:66–69`) → status 403, JSON `code = "forbidden"`, message from `BillingExceptionUserMessages.ForCode("forbidden")` (operator-API catalog) |
| Unauthenticated | `OperatorMiddleware.cs:57–58` → **401**, plain text `"Operator login required."` before controller |
| UI callers | `wwwroot/operator/app.js` — Operator never GETs (`usersRefreshForRole` early-returns); **no UI change** |
| Existing Operator GET test | `PanelLoginLockTests.existing_cookie_survives_a_lock` `:718–731` creates via `CreateUserAsync` (role `"Operator"` `:2228–2234`), then `GET /api/operator/users` + `EnsureSuccessStatusCode()` — **will turn 403**; adjust fixture to `Manager` (intent = cookie survives lock, not Operator-may-list) |
| Sibling gaps | Create/Unlock + other manager admin endpoints already guarded; `GET destination-cards` unguarded by design (not user/security data) — **out of scope** |

---

## Clarifications

### `/speckit.clarify` — 2026-12-20

**0 open business questions.**

Rationale (locked criteria § header + §1–§6): AC-1..AC-9, the sole target site (`ListAsync`), existing `RequireManager()` reuse, error/401 shapes, UI non-change, the one fixture adjustment, mutant table M-01..M-06, and the file fence are already decided. No product-policy forks. No new Persian UI copy. No `[NEEDS CLARIFICATION]` markers remain.

No `clarify-questions.md` produced.

Technical design choices locked by criteria (not business Qs):
- Call existing `RequireManager()` at the top of `ListAsync` (before any DB query); do not invent a new guard helper or weaken `RequireManager` itself.
- Controller `ListUsers` stays thin — no role check in the controller.
- Adjust `existing_cookie_survives_a_lock` by creating its test user as `Manager` (e.g. optional `role` param on `CreateUserAsync`, default unchanged); keep `EnsureSuccessStatusCode()`.
- Kill M-01..M-06 with behavioural HTTP/DB and (where feasible) non-DB service tests — zero regex/source-text proofs.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-list** | `GET /api/operator/users` returns every account's id/username/role/lock state to any authenticated Operator | **AC-1..AC-9** — `RequireManager()` in `ListAsync` before query; prove via real HTTP + service-level throw |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Operator cannot list users (Priority: P1)

As an Operator with a valid cookie, `GET /api/operator/users` MUST return **403** with JSON `code == "forbidden"`. The response body MUST NOT be a user array and MUST NOT contain any seeded user's `username` / `role` / `isLocked` / `id`. Unauthenticated callers still get **401** plain text from middleware (unchanged).

**Why this priority**: Closes the security gap that exposes the full operator-user directory to Operators.

**Independent Test**: Real HTTP against `GameClubWebApplicationFactory` with `CreateOperatorClientAsync()` (default Operator), seeded users with distinctive usernames; assert status, JSON `code`, and raw-body absence of seeded usernames. No-cookie client asserts 401. DB name must carry `gameclub_test_` guard.

**Acceptance Scenarios**:

1. **Given** an Operator cookie and seeded users, **When** `GET /api/operator/users`, **Then** status **403** and JSON `code == "forbidden"` (**AC-1**, **M-01**, **M-02**, **M-04**, **M-05**).
2. **Given** the same 403 response, **When** inspecting the raw body, **Then** it is not a JSON array of users and contains none of the seeded usernames / roles / lock fields / ids (**AC-2**, **M-05**).
3. **Given** no cookie, **When** `GET /api/operator/users`, **Then** **401** with plain text `"Operator login required."` (**AC-5**).

---

### User Story 2 — Manager and Owner still list users (Priority: P1)

As a Manager or Owner, `GET /api/operator/users` MUST continue to return **200** with the existing JSON array shape `[{ id, username, role, isLocked, lockedUntilUtc }]`, including correct lock state for a locked user.

**Why this priority**: Manager-only UI and existing manager tests must keep working; Owner parity matches `RequireManager`.

**Independent Test**: Real HTTP with `"manager","1234"` and `"owner","5678"` clients; seed + optionally lock a user; assert 200 array fields and lock state (**AC-3**, **AC-4**, **M-03**).

**Acceptance Scenarios**:

1. **Given** a Manager cookie and seeded users (one locked), **When** `GET /api/operator/users`, **Then** **200** array containing those users with `id, username, role, isLocked, lockedUntilUtc` and correct lock state (**AC-3**).
2. **Given** an Owner cookie, **When** `GET /api/operator/users`, **Then** **200** with the same list shape (**AC-4**, **M-03**).

---

### User Story 3 — Guard in the service (DDD) + parity + fixture (Priority: P1)

As a maintainer, the guard MUST live in `OperatorUserService.ListAsync` (throw `ApiException` 403 `"forbidden"` when `OperatorContext.Role == Operator` **before any DB query**). Controller stays thin. `CreateAsync` / `UnlockAsync` keep Operator → 403. UI still makes 0 Operator GETs. `existing_cookie_survives_a_lock` keeps its cookie-survives-lock intent with a Manager-role fixture user.

**Why this priority**: Locks architecture (DDD), prevents Create/Unlock regression, and keeps the one affected existing test green without weakening intent.

**Independent Test**: Non-DB (or unused-DbContext) service test for AC-6 if constructible; existing Create/Unlock Operator-403 tests stay green unmodified (**AC-7**); existing jsdom s51-16 M-01 stays green (**AC-8**); adjusted PanelLoginLock fixture (**AC-9**).

**Acceptance Scenarios**:

1. **Given** `OperatorContext.Role == Operator`, **When** `ListAsync` is invoked on the service, **Then** it throws `ApiException` 403 `"forbidden"` before querying `OperatorUsers` (**AC-6**, **M-01**, **M-05**).
2. **Given** Operator cookie, **When** `POST /api/operator/users` or `POST …/unlock`, **Then** still **403** `"forbidden"`; Manager/Owner still allowed — existing tests unmodified (**AC-7**, **M-06**).
3. **Given** Operator panel role in jsdom, **When** users section refresh runs, **Then** 0 GET to `/api/operator/users` (existing M-01); Manager still loads (**AC-8**).
4. **Given** `existing_cookie_survives_a_lock` with a Manager-created user, **When** cookie is issued then the account is locked then `GET /users`, **Then** `EnsureSuccessStatusCode()` still holds (**AC-9**).

---

### Edge Cases

- Operator 403 must not return empty `[]` (that would be M-05 swallow) — must be 403, not 200.
- Wrong status/code (401 or `"not_found"`) from ListAsync path is a fail (**M-04**).
- Weakening `RequireManager` to allow Operator breaks AC-1 and AC-7 (**M-02**).
- Rejecting Owner breaks AC-4 (**M-03**).
- Removing Create/Unlock `RequireManager` is a parity regression (**M-06**) — killed by existing tests.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: Authenticated Operator `GET /api/operator/users` MUST return HTTP **403** with JSON `code == "forbidden"`.
- **FR-002 (AC-2)**: That 403 body MUST NOT be a user JSON array and MUST NOT leak any user's `username`, `role`, `isLocked`, or `id` (assert seeded usernames absent from raw body).
- **FR-003 (AC-3)**: Manager `GET /api/operator/users` MUST return **200** JSON array with existing shape `id, username, role, isLocked, lockedUntilUtc`, including correct lock state for a locked user.
- **FR-004 (AC-4)**: Owner `GET /api/operator/users` MUST return **200** with the same list shape.
- **FR-005 (AC-5)**: No cookie → **401** plain text `"Operator login required."` (middleware), unchanged.
- **FR-006 (AC-6 / DDD)**: `OperatorUserService.ListAsync` MUST call existing `RequireManager()` (or equivalent throw) when role is Operator **before** any `OperatorUsers` DB query. Controller `ListUsers` MUST stay thin (no new role check).
- **FR-007 (AC-7)**: `POST /api/operator/users` and `POST /users/{id}/unlock` keep Operator → 403 `"forbidden"`, Manager/Owner allowed; existing tests stay green unmodified.
- **FR-008 (AC-8)**: UI unchanged — Operator panel 0 GET to `/api/operator/users` (existing jsdom M-01); Manager still loads the list. **Zero** `wwwroot/**` edits.
- **FR-009 (AC-9)**: `existing_cookie_survives_a_lock` keeps cookie-survives-lock intent with a **Manager**-role fixture user and stays green (`EnsureSuccessStatusCode()`).
- **FR-010 (fence)**: Stage 3 MUST ONLY edit `OperatorAuthService.cs` (`ListAsync` guard) + `tests/GameClub.Server.Tests/**`. Forbidden: UI, migrations, `.github`, `GameClub.Kiosk.Core/**`, factory, controller, Lane 2 / PR #116 paths.
- **FR-011 (TDD / mutants)**: Failing behavioural tests first (AC-1 red on base), then green. Kill **M-01..M-06** with behavioural proofs only — **zero** regex/source-text. DB/HTTP tests use `gameclub_test_` isolation. Release `-warnaserror` 0W/0E.

### Key Entities

- **OperatorUserService**: scoped service; sole Stage 3 app edit site (`ListAsync`).
- **RequireManager()**: existing private guard allowing `Manager` + `Owner`.
- **OperatorContext.Role**: request role used by the guard.
- **OperatorUserListRow**: list projection DTO (shape unchanged).
- **ApiException / ApiExceptionMiddleware**: 403 JSON `forbidden` mapping.
- **OperatorMiddleware**: 401 gate for unauthenticated operator API.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: AC-1..AC-9 proven by real behavioural tests under `tests/GameClub.Server.Tests/**` (HTTP/DB for AC-1..AC-5, AC-7, AC-9; service-level for AC-6 where feasible; existing jsdom for AC-8).
- **SC-002**: M-01..M-06 each compile, applied one at a time, produce a named RED behavioural test, then restored (`git status --short` clean). 6/6 killed. No regex/source-text killers.
- **SC-003**: Release `-warnaserror` 0W/0E for GameClub.Server(+.Tests); full `scripts/agent/test.sh all` (net10.0) green once at end of Stage 3.
- **SC-004**: Diff fence: only allow-list paths + this specs dir; CRLF=0; no new `Skip=`.
- **SC-005**: Exact-SHA CI 5/5 green on the reviewed Stage 3 SHA — Stage 3 gate, not Stage 1.

---

## Assumptions

- Existing `RequireManager()` semantics (Manager + Owner) are correct and MUST NOT be rewritten except if a mutant-proof requires observing the same throw path.
- Default `CreateOperatorClientAsync()` yields an Operator cookie; `"manager","1234"` / `"owner","5678"` remain the seeded manager/owner logins.
- Optional `role` on `CreateUserAsync` (default `"Operator"`) is an acceptable minimal fixture change for AC-9; other CreateUserAsync callers stay Operator by default.
- Spec number `026` is correct because open PR #116 owns `specs/025-s51-k3-kick-latch/`.
- Destination-cards list remaining unguarded is intentional and out of scope.

---

## Out of scope

- Any `wwwroot/**` / UI / Persian copy changes
- Migrations, `.github/**`, `GameClub.Kiosk.Core/**` (PR #116)
- Editing `OperatorControllers.ListUsers` to add a controller-side role check
- Changing Create/Unlock/`RequireManager` behaviour beyond keeping parity
- Guarding `DestinationCardService.ListAsync`
- `/speckit.implement` in Stage 1
- Opening a PR in Stage 1
