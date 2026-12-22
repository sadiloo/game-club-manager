# Implementation Plan: CreateUser role / duplicate validation (Issue #10)

**Branch**: `cursor/create-user-validation` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/047-create-user-validation/spec.md` (**AC-1..AC-17**; **MI-1..MI-15**; **0 open clarify questions**; locked **OC-1..OC-9** + `@Ui/Ux` Persian copy). Locked criteria sha256 `07b6255fb2ebd18725ea122fbe3cac7c2b572bc7fdcdc49ec6be6c5e412fcd80`.

**Stage 2 only this push.** Do **not** `/speckit.implement`. Do **not** write `APPROVED: implement 047-create-user-validation`. **NO PR**.

**Base**: `main` `2b41baa5a90ec79f8cbc28d370d638f980d4a275`.

**Clarify**: **0 open clarify questions**. **OC-1..OC-9** + `@Ui/Ux` copy locked verbatim (spec § Clarifications). No `clarify-questions.md`.

## Summary

**FULL gate** for Issue #10 (PR #5 review D5). On base `2b41baa5`, `CreateUser` calls `Enum.Parse<UserRole>(body.Role, true)` in the controller before `OperatorUserService.RequireManager()`, so bogus/empty roles **500**, numeric/comma roles can **201**, and duplicate usernames hit unhandled `23505` → **500**. Auth order is wrong for Operators with bad roles (**500** instead of **403**).

Stage 3 (after explicit implement approval) will:

1. Change `CreateUser` to pass `body.Role` (raw string) into `OperatorUserService.CreateAsync` — thin delegation; **remove** controller `Enum.Parse` (**OC-1**, **AC-12**).
2. Change `CreateAsync` to `(username, pin, string? roleText, ct)`: call `RequireManager()` **first**, then name-only role parse (**OC-2**, **OC-4**), then existing username/pin checks, then duplicate pre-check + insert with `23505` catch around `audit.AppendAsync` (**OC-7**).
3. Reuse `DatabaseSeed.TryParseRoleName` (already name-only / rejects numeric) **or** equivalent `Enum.GetNames` match inside the service — no separate parser class required.
4. Add `PostgresErrors.IsOperatorUsernameUniqueViolation` for constraint `IX_operator_users_Username`.
5. Add catalog entries `invalid_role` / `duplicate_username` with **exact** locked Persian (**OC-3**).
6. Add `CreateUserValidationTests.cs` + `CreateUserValidationUnitTests.cs` (**OC-8**); RED on base first (**AC-13**).
7. Kill reachable MI-* behaviourally; record any equivalent/unreachable with rationale.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 |
| Primary types | `OperatorUserService.CreateAsync`, thin `CreateUser`, `PostgresErrors`, `BillingExceptionUserMessages` |
| Storage | Existing `operator_users` + `IX_operator_users_Username` — **no migration** (**OC-5**) |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory` / `[Collection("server")]`; DB-free unit tests with `Host=invalid.invalid` pattern |
| Target | Linux `ubuntu` net10 CI proves Server tests (HTTP + Postgres) |
| Gate profile | **FULL** — behavioural AC-1..AC-17 + reachable MI kill; TDD; exact-SHA CI |
| Constraints | Stage 2 = specs only; Stage 3 = allow-list only; zero Lane 1 wwwroot; zero invented Persian; zero regex proofs |
| Scale | Signature change + parse/duplicate logic + 2 catalog lines + 1 PostgresErrors helper + 2 new test files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **OC-1** | Raw role string → service; `RequireManager` then parse | Controller thin; signature uses `string? roleText` |
| **OC-2** | Named `Owner`/`Manager`/`Operator` only; reject numeric/comma/empty/undefined | Use `TryParseRoleName` or `Enum.GetNames` match — never bare `Enum.TryParse` alone |
| **OC-3** | `invalid_role` / `duplicate_username` + locked Persian | Exact catalog strings; zero invented copy |
| **OC-4** | Accept `" Owner "` | Trim then name-match |
| **OC-5** | Case-sensitive username index; 0 migrations | No `AppDbContext` / migration edits; AC-9 keeps `"Ali"` ≠ `"ali"` |
| **OC-6** | Target-role rules unchanged | Manager may still create Owner; no new permission matrix |
| **OC-7** | Pre-check + `23505` catch around `audit.AppendAsync` | Mirror `OperatorCustomerService`; new PostgresErrors helper |
| **OC-8** | Two new test files | HTTP+Postgres (race) + DB-free unit |
| **OC-9** | `specs/047-create-user-validation/**` | This folder |
| `@Ui/Ux` Persian | Verbatim strings in spec | Catalog only those two messages |
| Clarify count | **0 open** | Implement AC text as locked |
| Lane 1 | Issue #25 / wwwroot | Never touch `wwwroot/**` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/047-*/**` only | PASS |
| Planned Stage 3 fence = brief allow-list; zero wwwroot / migrations / AppDbContext / Middleware | PASS |
| FULL gate: AC-1..AC-17 + reachable MI-* with behavioural killers | PASS |
| TDD RED→GREEN (invalid-role / duplicate RED on base first) | PASS — tasks require RED first |
| DDD: logic in service, not controller | PASS |
| Zero regex/source-text proofs; zero invented Persian | PASS |
| Stage 2 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/047-create-user-validation/
├── spec.md         # Feature spec + clarify (0 open Qs; OC-1..OC-9 + @Ui/Ux verbatim)
├── plan.md         # This file
├── tasks.md        # Ordered TDD tasks + MI kill matrix
└── analyze.md      # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Controllers/OperatorControllers.cs
└── CreateUser / CreateUserRequest only — pass body.Role; remove Enum.Parse

src/GameClub.Server/Operator/OperatorAuthService.cs
└── OperatorUserService.CreateAsync only — RequireManager → parse → validate → pre-check → insert/catch

src/GameClub.Server/Services/PostgresErrors.cs
└── IsOperatorUsernameUniqueViolation(DbUpdateException) → IX_operator_users_Username

src/GameClub.Server/Services/BillingExceptionUserMessages.cs
└── ["invalid_role"] + ["duplicate_username"] locked Persian only

tests/GameClub.Server.Tests/
├── CreateUserValidationTests.cs       # NEW — HTTP + Postgres; [Collection("server")]; concurrent race
└── CreateUserValidationUnitTests.cs   # NEW — DB-free role parse + auth-before-parse
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `OperatorControllers.cs` (CreateUser path only) | `wwwroot/**` (Lane 1 Issue #25) |
| `OperatorAuthService.cs` (`OperatorUserService.CreateAsync` only) | `Data/Migrations/**`, `AppDbContext.cs` model, `Middleware/**` |
| `PostgresErrors.cs` (new helper) | `.github/**`, `.cursor/**`, `scripts/**` |
| `BillingExceptionUserMessages.cs` (two locked entries) | VoidRoleVisibility* / `specs/046-*/**` product paths |
| New `CreateUserValidation*.cs` under Server.Tests | Editing existing tests' expectations (prefer new files) |
| `specs/047-create-user-validation/**` | Invented Persian; source-regex proofs; new `Skip=`; sleeps/retries |

**Structure decision** (normative sketch — Stage 3 implements):

```csharp
// Controller — thin
public async Task<IActionResult> CreateUser(CreateUserRequest body, CancellationToken ct)
{
    var user = await users.CreateAsync(body.Username, body.Pin, body.Role, ct);
    return Created($"/api/operator/users/{user.Id}", new { user.Id, user.Username, role = user.Role.ToString() });
}

// Service — order matters
public async Task<OperatorUserEntity> CreateAsync(string username, string pin, string? roleText, CancellationToken ct)
{
    RequireManager(); // OC-1 / AC-11 — BEFORE parse
    if (!DatabaseSeed.TryParseRoleName(roleText, out var role)) // OC-2 / OC-4
        throw new ApiException(400, "invalid_role", /* English internal */);
    // existing invalid_user check + Trim
    // OC-7 pre-check on trimmed username → 409 duplicate_username
    // Add entity; try { await audit.AppendAsync(...) } catch when IsOperatorUsernameUniqueViolation → 409
}
```

Persian catalog (exact):

```csharp
["invalid_role"] = "نقش کاربر درست نیست. یکی از نقش‌های مالک، مدیر یا اپراتور را انتخاب کنید.",
["duplicate_username"] = "این نام کاربری قبلاً ثبت شده است. نام کاربری دیگری انتخاب کنید.",
```

---

## Concrete mutant intents (Stage 2 reachability)

| MI | Concrete mutant | Reachable? | Killer |
| --- | --- | --- | --- |
| **MI-1** | Remove invalid-role rejection / restore `Enum.Parse` failures | Yes | AC-1 / AC-2 HTTP → not 400 `invalid_role` |
| **MI-2** | `Enum.TryParse` alone (accepts `"0"`/`"1"`/`"2"`/`"999"`) | Yes | AC-3 |
| **MI-3** | Drop `Enum.IsDefined` / defined-name check asymmetry | Yes (via name-only vs numeric) | AC-3 |
| **MI-4** | Allow comma-lists (no exact-name match) | Yes | AC-4 |
| **MI-5** | Case-sensitive role match OR reject surrounding whitespace | Yes | AC-5 |
| **MI-6** | Map valid name to wrong `UserRole` | Yes | AC-5 response/DB role |
| **MI-7** | Drop pre-check **and** 23505 catch | Yes | AC-6 → 500 |
| **MI-8** | Wrong status/code (400 or wrong code) for duplicate | Yes | AC-6 asserts 409 + `duplicate_username` |
| **MI-9** | Catch all `DbUpdateException` / drop constraint-name check | Yes (helper) | Unit/helper test: wrong constraint → false; do not map unrelated failures to duplicate |
| **MI-10** | Catch only around trailing `SaveChangesAsync` (`:304`), not `audit.AppendAsync` | Yes | AC-6 / AC-8 still 500 |
| **MI-11** | Pre-check compares untrimmed username | Yes | AC-7 (trimmed duplicate → 409 via pre-check path) |
| **MI-12** | Parse role before `RequireManager` | Yes | Operator + bogus → 400 instead of 403 (AC-11) |
| **MI-13** | Remove/weaken `RequireManager` | Yes | Operator create succeeds / not 403 |
| **MI-14** | Drop `username.Trim()` on store | Yes | AC-7 / AC-10 |
| **MI-15** | Wrong success status/shape (200; numeric role) | Yes | AC-5 |

**MI-9 note**: Full HTTP induction of a *non-username* unique violation during CreateUser is impractical without migrations. Kill via `PostgresErrors.IsOperatorUsernameUniqueViolation` behavioural unit asserts (SqlState 23505 + wrong `ConstraintName` → false; exact `IX_operator_users_Username` → true). Record HTTP non-username path as **equivalent / not HTTP-induced**.

---

## Phased approach (Stage 3)

### Phase A — RED (mandatory first)

1. Add `CreateUserValidationUnitTests` covering parse matrix + Operator throws 403 before DB (invalid role arm).
2. Add `CreateUserValidationTests` HTTP cases for AC-1..AC-11 surfaces including concurrent race.
3. Run on base `2b41baa5` — expect RED for AC-1..AC-4, AC-6..AC-8, and Operator+invalid-role AC-11. Record log path / filter output (**AC-13**).

### Phase B — GREEN (allow-list only)

1. Catalog + PostgresErrors helper.
2. Service signature + RequireManager-first + parse + pre-check + catch.
3. Controller thin pass-through.
4. All new tests green; existing `OperatorUsersListRequireManager*` + `PanelLoginLockTests` green unmodified.
5. Release build `-warnaserror` clean; diff fence; CRLF=0.

### Phase C — Mutants + CI

1. Apply each reachable MI one at a time → named RED → restore → GREEN.
2. Record MI-9 helper kill + equivalence note.
3. Full `scripts/agent/test.sh all` (net10.0); exact-SHA CI on PR when opened (later stage — **not** this push).

## Risks

| Risk | Mitigation |
| --- | --- |
| Callers of `CreateAsync(UserRole)` inside tests/helpers | Grep Stage 3; update only within fence (new tests + any in-fence compile breaks) |
| Concurrent race flakiness | Assert status multiset only; no sleeps; real unique index |
| Accidentally editing wwwroot / Middleware | Fence checklist in tasks Phase 0 |
| Invented Persian drift | Paste locked strings only; analyze SC-004 |
| Reusing `TryParseRoleName` feels "seed-scoped" | Acceptable under OC-1/OC-2; alternative = duplicate GetNames loop in service — either OK, prefer reuse |

## Complexity tracking

No constitution violations. No extra projects. No repository pattern. Optional reuse of existing internal helper avoids a new file.
