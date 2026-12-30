# Tasks: Security — RequireManager() on GET /api/operator/users

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/operator-users-require-manager`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first**, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. Zero regex/source-text proofs. Zero UI / migrations / `.github` / `GameClub.Kiosk.Core/**` / factory / controller / PR #116 overlap. Stage 1 push of specs only; **no PR** until later GO.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/026-operator-users-require-manager` (and any review notes on M-01..M-06)
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental product edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `f15f1587a2072d4b728819bf2dea7a826f5f4d98fac56edfee9fffce033a62a1` unchanged
- [ ] T003 [P] Confirm fence: `git diff --name-only` will never include `wwwroot/**`, migrations, `.github/**`, `GameClub.Kiosk.Core/**`, `OperatorControllers.cs`, factory, or PR #116 paths

---

## Phase 1 — RED tests (no product green yet)

**Harness**: Existing `GameClubWebApplicationFactory`. Operator = `CreateOperatorClientAsync()`; Manager = `("manager","1234")`; Owner = `("owner","5678")`. Real `GET /api/operator/users`. Seed distinctive usernames. Expect RED until Phase 2 (especially AC-1).

**File**: `tests/GameClub.Server.Tests/OperatorUsersListRequireManagerTests.cs` (name may vary; must stay under Server.Tests).

### US1 — Operator deny + no leak + unauthenticated

- [ ] T1.1 [US1] AC-1: Operator cookie → `GET /api/operator/users` = **403**, JSON `code == "forbidden"` (kills M-01, M-02, M-04, M-05)
- [ ] T1.2 [P] [US1] AC-2: same 403 raw body is not a user array; seeded usernames / role / lock / id fields absent (kills M-05 swallow)
- [ ] T1.3 [P] [US1] AC-5: no cookie → **401** plain text `"Operator login required."`

### US2 — Manager / Owner allow

- [ ] T1.4 [US2] AC-3: Manager → **200** array with `id, username, role, isLocked, lockedUntilUtc`; locked user shows correct lock state
- [ ] T1.5 [P] [US2] AC-4: Owner → **200** same list shape (kills M-03)

### US3 — DDD service throw + parity baseline

- [ ] T1.6 [US3] AC-6: `OperatorUserService.ListAsync` with `OperatorContext.Role == Operator` throws `ApiException` 403 `"forbidden"` before DB query (non-DB preferred; HTTP covers if construction blocked without factory edits)
- [ ] T1.7 [P] [US3] AC-7 baseline: confirm existing Operator Create/Unlock → 403 tests still present and will stay unmodified (run them; do not edit)

**Checkpoint**: Phase 1 tests exist; AC-1 fails for the right reason on base (RED — Operator currently gets 200). No Skip. No product green yet.

---

## Phase 2 — GREEN product (allow-list only)

- [ ] P2.1 In `OperatorUserService.ListAsync`, call `RequireManager()` **before** `db.OperatorUsers…ToListAsync` (`OperatorAuthService.cs` only)
- [ ] P2.2 Do **not** edit controller, `RequireManager` body, Create/Unlock, or `ListWithLockState` shape
- [ ] P2.3 AC-9: add optional `role` param to `PanelLoginLockTests.CreateUserAsync` (default `"Operator"`); `existing_cookie_survives_a_lock` creates user as `"Manager"`; keep `EnsureSuccessStatusCode()` on GET
- [ ] P2.4 All T1.1–T1.6 green; T1.7 / existing Create-Unlock Operator-403 still green unmodified
- [ ] P2.5 AC-8: existing jsdom s51-16 M-01 still green (Operator 0 GET); no `wwwroot/**` edits
- [ ] P2.6 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "<new+adjusted>"` green
- [ ] P2.7 Diff fence check: only allow-list + specs

**Checkpoint**: AC-1..AC-9 green through real host; UI/factory/controller untouched.

---

## Phase 3 — Mutants (M-01..M-06)

- [ ] V1 Apply M-01 → RED on T1.1 (and T1.6 if present) → restore → GREEN
- [ ] V2 Apply M-02 → RED on T1.1 and/or AC-7 → restore → GREEN
- [ ] V3 Apply M-03 → RED on T1.5 → restore → GREEN
- [ ] V4 Apply M-04 → RED on T1.1 (exact 403 + `forbidden`) → restore → GREEN
- [ ] V5 Apply M-05 → RED on T1.1 (not 200 `[]`) / T1.2 → restore → GREEN
- [ ] V6 Apply M-06 → RED on existing AC-7 Create/Unlock Operator-403 → restore → GREEN
- [ ] V7 Record kill evidence; `git status --short` clean after each restore; full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0 on touched files

**Checkpoint**: 6/6 mutants killed behaviourally; no regex proofs.

---

## Phase 4 — Polish

- [ ] T3.1 [P] Confirm `ListAsync` still calls `RequireManager()` before any query; controller has no new role check
- [ ] T3.2 [P] Confirm zero overlap with PR #116 / `GameClub.Kiosk.Core/**` / `specs/025-*`
- [ ] T3.3 [P] Confirm no new `Skip=`; CRLF=0; DestinationCard list still out of scope
- [ ] T3.4 Stop before PR until parent GO; exact-SHA CI 5/5 is Stage 3 merge gate (SC-005)

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN).
- P2.1 before P2.4; P2.3 (AC-9 fixture) with or immediately after P2.1 so Manager GET in that test stays green.
- Phase 3 mutants only after green + review comfort with locked M-01..M-06.
- T1.2–T1.3 / T1.5 / T1.7 marked [P] where independent.

## Implementation strategy

1. Gate → RED Operator-list deny tests (AC-1 red on base).
2. GREEN `RequireManager()` in `ListAsync` + Manager fixture for AC-9.
3. Kill M-01..M-06; full test run; wait for PR GO.
