# Implementation Plan: Security — RequireManager() on GET /api/operator/users

**Branch**: `cursor/operator-users-require-manager` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/026-operator-users-require-manager/spec.md` (AC-1..AC-9, M-01..M-06; **0 open business questions**).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until Stage 1 review + explicit implement approval.

**Base**: `main` `9d061c887650a104982fde483c39692d10f612a8`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

**Criteria**: `/cursor/stores/bot/operator-users-require-manager/criteria.md` sha256 `f15f1587a2072d4b728819bf2dea7a826f5f4d98fac56edfee9fffce033a62a1`.

## Summary

Add one call — existing `RequireManager()` — at the start of `OperatorUserService.ListAsync` in `OperatorAuthService.cs`, before the `OperatorUsers` query. Prove AC-1..AC-9 and kill M-01..M-06 via behavioural tests under `tests/GameClub.Server.Tests/**` only (new targeted HTTP/DB + service tests; adjust `PanelLoginLockTests.existing_cookie_survives_a_lock` fixture to Manager). Zero UI / migration / `.github` / Kiosk.Core / controller / factory edits. Zero overlap with Lane 2 PR #116.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 |
| Primary types | Evolve `OperatorUserService.ListAsync` only; reuse existing `RequireManager()` |
| Storage | Existing `OperatorUsers` (no migration) |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory` / `CreateOperatorClientAsync`; optional non-DB service construction for AC-6 |
| Target | Linux / ubuntu net10 CI proves Server tests (DB-backed HTTP) |
| Constraints | Strict file fence; TDD RED→GREEN; zero regex proofs; CRLF=0; no new Skip; zero PR #116 overlap |
| Scale | One guard call + targeted tests + one fixture role tweak |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business/UX | **0 open** | No product-policy forks; no new copy; no UI |
| Guard placement | Service `ListAsync` before query (DDD) | Controller unchanged |
| Fixture | AC-9 → Manager-role user | Optional `role` on `CreateUserAsync`; default stays Operator |
| Lane 2 | PR #116 = Kiosk.Core kick latch | Forbidden path overlap |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| Strict fence (`ListAsync` + Server.Tests only) | PASS |
| TDD RED→GREEN; no weakened asserts | PASS — tasks require RED first |
| Behavioural proofs; zero regex | PASS |
| Zero overlap with PR #116 | PASS |
| Push Stage 1 specs only; **no PR** this stage | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/026-operator-users-require-manager/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Operator/OperatorAuthService.cs
└── OperatorUserService.ListAsync ONLY
    └── call RequireManager() before db.OperatorUsers query

tests/GameClub.Server.Tests/
├── OperatorUsersListRequireManagerTests.cs   # NEW — AC-1..AC-6 HTTP/DB (+ service) killers
└── PanelLoginLockTests.cs                   # ADJUST — CreateUserAsync optional role; existing_cookie_survives_a_lock uses Manager
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `src/GameClub.Server/Operator/OperatorAuthService.cs` (`OperatorUserService.ListAsync` only) | `wwwroot/**` / UI |
| New/targeted files under `tests/GameClub.Server.Tests/**` | Migrations; `.github/**` |
| `specs/026-operator-users-require-manager/**` | `GameClub.Kiosk.Core/**` (PR #116) |
| | `OperatorControllers.cs` role checks; factory edits |
| | Any other `src/**` |

**Structure decision**: Normative one-line change:

```csharp
public async Task<IReadOnlyList<OperatorUserEntity>> ListAsync(CancellationToken ct)
{
    RequireManager();
    return await db.OperatorUsers.AsNoTracking().OrderBy(u => u.Username).ToListAsync(ct);
}
```

Do **not** move the guard into the controller. Do **not** change `RequireManager` to allow Operator. Do **not** return an empty list for Operator instead of throwing.

---

## Detailed design (verified against `9d061c88`)

### 1. Service guard (AC-1..AC-6 / M-01..M-05)

**Current** (`OperatorAuthService.cs:269–270`):

```csharp
public async Task<IReadOnlyList<OperatorUserEntity>> ListAsync(CancellationToken ct)
    => await db.OperatorUsers.AsNoTracking().OrderBy(u => u.Username).ToListAsync(ct);
```

**Target**: call `RequireManager()` first (expression-bodied → block body as above).

Preserve unchanged:
- `ListWithLockState` projection and `OperatorUserListRow` shape
- `CreateAsync` / `UnlockAsync` existing `RequireManager()` calls
- `RequireManager()` body (`Manager` + `Owner` only)
- Controller `ListUsers` `:554–566`

### 2. HTTP error / auth shapes (AC-1, AC-2, AC-5)

| Case | Expected |
| --- | --- |
| Operator cookie | 403 JSON `{ code: "forbidden", message: <BillingExceptionUserMessages "forbidden"> }` via `ApiExceptionMiddleware` |
| No cookie | 401 plain text `"Operator login required."` via `OperatorMiddleware` before controller |
| Body leak check | Assert raw response text does not contain seeded usernames; not a JSON array of users |

### 3. Manager / Owner success (AC-3, AC-4 / M-03)

Reuse existing seeded logins:
- Manager: `CreateOperatorClientAsync("manager", "1234")`
- Owner: `CreateOperatorClientAsync("owner", "5678")`
- Operator: `CreateOperatorClientAsync()` (default)

Seed distinctive usernames via existing create-user path; optionally lock one user (existing `LockUserAsync` / fail-login helpers in PanelLoginLockTests patterns) and assert `isLocked` / `lockedUntilUtc` on Manager list.

### 4. Fixture adjustment (AC-9)

**Current** (`PanelLoginLockTests.cs:2228–2234`):

```csharp
private async Task<string> CreateUserAsync(HttpClient manager, string? username = null)
{
    username ??= $"pll-{Guid.NewGuid():N}"[..16];
    var res = await manager.PostAsJsonAsync("/api/operator/users", new { username, pin = GoodPin, role = "Operator" });
    ...
}
```

**Target**: add optional `string role = "Operator"` (or equivalent) so `existing_cookie_survives_a_lock` can pass `"Manager"` while all other callers keep the default. Do **not** weaken `EnsureSuccessStatusCode()` on the GET.

### 5. Service-level AC-6 (DDD / non-DB when feasible)

If `OperatorUserService` can be constructed with a settable `OperatorContext` and an unused/in-memory `AppDbContext` (plus stubs for `AuditService` / `LoginAttemptTracker` / `IClock`), add a non-DB unit test that:
- Sets `Role = Operator`
- Calls `ListAsync`
- Asserts `ApiException` with status 403 and code `"forbidden"`
- Optionally proves no query by using a DbContext that would throw if queried

If construction is impractical without factory edits, AC-6 is still covered by HTTP Operator→403 plus the requirement that the throw originates from the service path (controller stays thin; no controller role check added). Prefer non-DB when cheap; **do not** edit the factory to force it.

### 6. Mutant map (locked; behavioural killers only)

| ID | Mutation | Named killer |
| --- | --- | --- |
| M-01 | Remove the new `RequireManager()` call in `ListAsync` | AC-1 HTTP 403 (also AC-6 service) |
| M-02 | Weaken `RequireManager` to also allow `Operator` | AC-1 and AC-7 |
| M-03 | Guard rejects `Owner` (`is not UserRole.Manager`) | AC-4 Owner 200 |
| M-04 | Wrong status/code in ListAsync path (e.g. 401 or `"not_found"`) | AC-1 exact 403 + `forbidden` |
| M-05 | Guard after query / swallowed (return empty list for Operator) | AC-1 (must be 403, not 200 `[]`) + AC-2 |
| M-06 | Remove `RequireManager()` from CreateAsync or UnlockAsync | AC-7 existing tests |

Rules: one mutant at a time; compile; RED on named test; restore; kill only recorded PIDs; no `pkill -f` / `-P`. Non-DB kills run locally (net10); DB/HTTP killers gate on ubuntu net10 CI with `gameclub_test_` DB name. No regex/source-text proofs.

### 7. Lane 2 / PR #116 isolation

PR #116 (`cursor/s51-k3-kick-latch`, `specs/025-s51-k3-kick-latch`) edits only:
- `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs`
- `tests/GameClub.Kiosk.Core.Tests/KioskHeartbeatPendingKickLatchTests.cs`
- its specs dir

This lane MUST NOT touch those paths. Spec number **026** avoids collision with **025**.

### 8. UI / AC-8

No Stage 3 UI work. Existing `tests/GameClub.Server.Tests/Scripts/s51-16-users-selftest.mjs` M-01 (Operator → no section, 0 GET) remains the AC-8 proof — run via existing `S51_16_UsersJsTests` / full suite; do not invent new jsdom unless that suite regresses for unrelated reasons.

---

## Implementation phases (Stage 3 preview)

1. **RED**: Author HTTP/DB (+ service) tests for AC-1..AC-6 under Server.Tests; adjust AC-9 fixture so it would still pass after green (or write RED then fix fixture with green). Expect AC-1 red on base.
2. **GREEN**: `RequireManager()` at top of `ListAsync` only; AC-9 Manager fixture; all new + adjusted tests green; existing Create/Unlock / jsdom stay green.
3. **Mutants**: Kill M-01..M-06 one-by-one; restore clean tree after each.
4. **Verify**: `scripts/agent/build.sh` Server; targeted Server.Tests; full `scripts/agent/test.sh all` once; fence + CRLF checks.

## Complexity tracking

None — single existing-guard call + targeted tests + one optional fixture parameter.
