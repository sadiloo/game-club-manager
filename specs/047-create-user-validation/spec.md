# Feature Specification: CreateUser role / duplicate validation (Issue #10)

**Feature Branch**: `cursor/create-user-validation` (git); SpecKit dir `specs/047-create-user-validation`

**Created**: 2026-12-22

**Status**: Stage 3 — implement under Stage 2 **PLAN GO WITH ADJUSTMENTS (`ADJ-1..ADJ-4`)**. Single push; **NO PR** (`develop` opens PR).

**Input**: Locked Stage 1 Criteria (`/cursor/stores/bot/briefs/create-user-validation/criteria.md`, sha256 `07b6255fb2ebd18725ea122fbe3cac7c2b572bc7fdcdc49ec6be6c5e412fcd80`) — Issue **#10** Lane 2; **FULL gate** (`src/GameClub.Server/**` server C#). Criteria **AC-1..AC-17** and pre-plan mutant intents **MI-1..MI-15** are binding. Closes PR #5 review D5: CreateUser with bogus role or duplicate username → **500**; expected **400/409**.

**Base commit (Stage 2 branch root)**: `2b41baa5a90ec79f8cbc28d370d638f980d4a275` (`main`, Merge PR #137). Criteria audit was written against older `330f5b5d`; symbol line anchors below were **re-verified on this base**.

**Classification**: **FULL gate**. Behavioural `AC-*` + reachable `MI-*` killed with zero survivors. TDD (RED on base first). DDD (logic in `OperatorUserService`, not controller). Release `-warnaserror` 0W/0E. Exact-SHA `ci.yml` green. Zero source-regex / source-text proofs. Zero invented Persian copy — only `@Ui/Ux`-approved strings below.

**Parallel Lane 1 fence**: Issue **#25** / operator UI (`wwwroot/operator/app.js` and related). This lane MUST NOT touch `wwwroot/**`, DB migrations, `AppDbContext` model changes, or `Middleware/**`. Zero overlap with `specs/046-operator-hide-void-button/**` product files.

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/047-create-user-validation/**`

### Stage 3 allow-list (planned; document here / plan / tasks)

- `src/GameClub.Server/Controllers/OperatorControllers.cs` — `CreateUser` / `CreateUserRequest` only (thin delegation; remove `Enum.Parse`)
- `src/GameClub.Server/Operator/OperatorAuthService.cs` — `OperatorUserService.CreateAsync` only (signature + validation + duplicate handling)
- `src/GameClub.Server/Services/PostgresErrors.cs` — new `IsOperatorUsernameUniqueViolation` helper for `IX_operator_users_Username`
- `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` — add `invalid_role` + `duplicate_username` with locked Persian copy only
- Optionally reuse existing `DatabaseSeed.TryParseRoleName` (same assembly; already rejects numeric names) — no new Operator helper file required under **OC-1**
- New tests: `tests/GameClub.Server.Tests/CreateUserValidationTests.cs` (HTTP + Postgres, including concurrent race) and `CreateUserValidationUnitTests.cs` (DB-free) — **OC-8**
- `specs/047-create-user-validation/**`

### Strictly forbidden

- `src/GameClub.Server/wwwroot/**` (Lane 1 / Issue #25)
- `src/GameClub.Server/Data/Migrations/**`, `AppDbContext.cs` model changes, `Middleware/**`
- `.github/**`, `.cursor/**`, `scripts/**`, Kiosk/Shell/installer
- `specs/046-operator-hide-void-button/**` product paths; VoidRoleVisibility* tests
- Invented Persian copy; source-regex proofs; new `Skip=`; sleeps/retries; weakened asserts
- Weakening `RequireManager` or changing Manager/Owner target-role rules (**OC-6**)

---

## Goal

Make `POST /api/operator/users` reject invalid roles with **400** `invalid_role` and duplicate usernames with **409** `duplicate_username` (never **500**), while preserving auth precedence (`RequireManager` before role parse), case-insensitive named roles with surrounding whitespace, case-sensitive username uniqueness (no migration), and Manager/Owner target-role rules unchanged. Move role parsing and duplicate handling into `OperatorUserService` (DDD). Prove **AC-1..AC-17** and kill reachable **MI-1..MI-15** with behavioural HTTP+Postgres and DB-free unit tests (TDD RED→GREEN).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `2b41baa5a90ec79f8cbc28d370d638f980d4a275` |
| Criteria hash | **PASS** — sha256 `07b6255fb2ebd18725ea122fbe3cac7c2b572bc7fdcdc49ec6be6c5e412fcd80` |
| Feature dir | **PASS** — `specs/047-create-user-validation` (**OC-9**) |
| Git branch | **PASS** — `cursor/create-user-validation` |
| Goal already met on base? | **NO** — controller still `Enum.Parse`; no duplicate handling; numeric/comma roles accepted or 500 |
| Lane 1 Issue #25 / wwwroot overlap | **PASS** — Stage 3 allow-list has **0** `wwwroot/**` paths |
| Business / UI clarify | **PASS** — **0** open (`OC-1..OC-9` + `@Ui/Ux` Persian copy locked) |
| Spec Kit installed | **PASS** — `.specify/` present |
| Feature pointer (local) | **PASS** — `.specify/feature.json` → `specs/047-create-user-validation` (gitignored) |

### Observed `main` (`2b41baa5`) ground truth (read-only)

| Claim | Confirmed on `2b41baa5` |
| --- | --- |
| Request DTO | `OperatorControllers.cs:614` — `CreateUserRequest(string Username, string Pin, string Role)` |
| Action | `:617–622` — `Enum.Parse<UserRole>(body.Role, true)` at `:619`, then `users.CreateAsync(..., role, ct)` → **201** `{ id, username, role }` |
| Service | `OperatorAuthService.cs` `OperatorUserService` `:262–346`; `CreateAsync(string username, string pin, UserRole role, ct)` `:292–306` |
| Auth order today | Controller parses **before** `RequireManager()` (`:294`) → Operator + bogus role → **500**, not **403** |
| Username / PIN | Whitespace → `400` `invalid_user`; store `username.Trim()`; no case folding |
| Duplicate | No pre-check; no `DbUpdateException` catch → unique violation → generic **500** |
| Save site | `audit.AppendAsync` (`DomainServices.cs:26–30`) calls `SaveChangesAsync` — unique violation throws at `:303`, not the final `:304` |
| Enum | `Entities.cs:15–20` `UserRole { Owner=0, Manager=1, Operator=2 }`; stored as text (`AppDbContext.cs:293`) |
| Unique index | `operator_users` unique on `Username` → EF name `IX_operator_users_Username` (snapshot `AppDbContextModelSnapshot.cs:1058–1061`); case-sensitive |
| Catalog | `BillingExceptionUserMessages` has `invalid_user` / `forbidden` / `duplicate_mobile`; **no** `invalid_role` / `duplicate_username` yet |
| Precedent | `DatabaseSeed.TryParseRoleName` (`DomainServices.cs:1211–1230`) — names only, rejects numeric; `OperatorCustomerService.CreateCoreAsync` pre-check + `PostgresErrors.IsCustomerMobileUniqueViolation` catch around `audit.AppendAsync` |
| Existing tests | `OperatorUsersListRequireManagerTests.adj2_operator_post_create_user_returns_403…`; `OperatorUsersListRequireManagerUnitTests` (Host=invalid.invalid); `PanelLoginLockTests` creates users via POST — no invalid-role / duplicate coverage |

---

## Clarifications

### Locked `@Ui/Ux`-approved Persian copy — verbatim

Locked for Stage 2 / Stage 3 (zero invented Persian):

| Code | HTTP | Persian `message` (catalog entry in `BillingExceptionUserMessages`) |
| --- | --- | --- |
| `invalid_role` | **400** | `نقش کاربر درست نیست. یکی از نقش‌های مالک، مدیر یا اپراتور را انتخاب کنید.` |
| `duplicate_username` | **409** | `این نام کاربری قبلاً ثبت شده است. نام کاربری دیگری انتخاب کنید.` |

Operator `/api/operator/*` (non-auth) responses continue to substitute `message` via `BillingExceptionUserMessages.ForCode(code)`. English strings inside `ApiException` constructors remain internal; clients see the catalog Persian.

### Locked open choices (`OC-1..OC-9`) — verbatim

- **OC-1:** Pass raw role string into `OperatorUserService.CreateAsync`; enforce `RequireManager` FIRST, then parse role (DDD + auth-before-validation).
- **OC-2:** Accept ONLY named values `Owner` / `Manager` / `Operator` (case-insensitive); reject numeric (`"0"`, `"1"`, `"2"`, `"999"`, `"-1"`, `"+1"`, `"02"`), comma-lists (`"Owner,Manager"`), empty/whitespace/null, and undefined values.
- **OC-3:** Return `400 invalid_role` and `409 duplicate_username` with exact `@Ui/Ux`-approved Persian messages in `BillingExceptionUserMessages.cs` (zero invented Persian copy):
  - `invalid_role` (`400`): `نقش کاربر درست نیست. یکی از نقش‌های مالک، مدیر یا اپراتور را انتخاب کنید.`
  - `duplicate_username` (`409`): `این نام کاربری قبلاً ثبت شده است. نام کاربری دیگری انتخاب کنید.`
- **OC-4:** Keep accepting surrounding spaces on role (`" Owner "`).
- **OC-5:** Keep case-sensitive `IX_operator_users_Username`, zero DB migrations.
- **OC-6:** Keep current Manager/Owner target-role rules unchanged.
- **OC-7:** Pre-check + catch Postgres `23505` on `IX_operator_users_Username` wrapping `audit.AppendAsync` (matching `OperatorCustomerService`).
- **OC-8:** New `CreateUserValidationTests.cs` (HTTP + Postgres, including concurrent duplicate race) + `CreateUserValidationUnitTests.cs` (DB-free).
- **OC-9:** Specs under `specs/047-create-user-validation/**`.

### `/speckit.clarify` — 2026-12-22

**0 open clarify questions.**

Rationale: `OC-1..OC-9` and `@Ui/Ux` Persian copy are pre-locked in the Stage 2 brief and recorded verbatim above. Criteria **AC-1..AC-17**, mutant intents **MI-1..MI-15**, file fence, behavioural-proof bar, DDD/TDD, and zero invented Persian are fully specified. No new business / product / Persian UI / pricing ambiguity surfaced during specify. No `[NEEDS CLARIFICATION]` markers remain. No `clarify-questions.md` produced.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.** Do **not** write `APPROVED: implement 047-create-user-validation`.

### Stage 2 binding adjustments (`ADJ-1..ADJ-4`) — 2026-12-22

From `/cursor/stores/bot/briefs/create-user-validation/stage2/REPORT.md` (sha256 `e412319c96ea8d19a3128bf77fbaae1858661856ded163892d406904af76c02b`). Locked by بن with `APPROVED: implement 047-create-user-validation`.

- **ADJ-1:** Deterministic HTTP+Postgres `23505` race: uncommitted insert on second connection → HTTP create passes pre-check & blocks on `IX_operator_users_Username` → poll `pg_stat_activity` until Lock wait (no fixed sleep) → commit holder → assert `409 duplicate_username`, exact Persian `message`, 1 row, no failed `operator.user_create` audit.
- **ADJ-2:** Record **MI-11** as **equivalent** (untrimmed pre-check still yields 409 via catch).
- **ADJ-3:** Assert exact Persian `message` on ≥1 `400 invalid_role` and ≥1 `409 duplicate_username` (including ADJ-1).
- **ADJ-4:** Assert stored username trim (`"  trim-<id>  "` → response, DB, and users list all trimmed).

Locked concrete mutants **M1..M24**: all must-kill rows **KILLED**; **M9** and **MI-11** recorded **equivalent**. Zero source-regex proofs.

---

## Gaps addressed

| ID | Defect (criteria / Issue #10) | Spec response |
| --- | --- | --- |
| **D5 role** | `Enum.Parse` → `ArgumentException` / null → **500** for bogus/empty role | **AC-1**, **AC-2** — service parse → **400** `invalid_role` |
| **D5 numeric** | Numeric / signed / padded roles silently **201** | **AC-3**, **OC-2** |
| **D5 comma** | Comma-lists parsed as flags → **201** | **AC-4**, **OC-2** |
| **D5 duplicate** | Unique index → unhandled → **500** | **AC-6..AC-8**, **OC-7** |
| **Auth order** | Operator + invalid role → **500** instead of **403** | **AC-11**, **OC-1**, **MI-12** |
| **DDD** | Controller owns `Enum.Parse` | **AC-12**, **OC-1** |
| **Copy** | New codes need catalog Persian | **OC-3** locked `@Ui/Ux` strings |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Invalid role → 400 `invalid_role` (Priority: P1)

As a Manager or Owner, `POST /api/operator/users` with an invalid `role` (bogus name, missing/null/empty/whitespace, numeric/signed/padded, comma-list, or undefined) MUST return **400** with `code` = `invalid_role` in the standard `{error, code, message}` shape, where `message` is the locked Persian catalog string. Never **500**. No new `operator_users` row and no `operator.user_create` audit row.

**Why this priority**: Core Issue #10 D5 — stop 500s and silent acceptance of non-named roles.

**Independent Test**: HTTP + Postgres (`CreateUserValidationTests`, **OC-8**) as Manager; DB-free unit tests for parse matrix (`CreateUserValidationUnitTests`).

**Acceptance Scenarios**:

1. **Given** Manager/Owner session, **When** `role` = `"bogus"`, **Then** **400** `invalid_role`, no row (**AC-1**, **MI-1**).
2. **Given** Manager/Owner, **When** `role` omitted / `null` / `""` / `"   "`, **Then** **400** `invalid_role`, no row (**AC-2**).
3. **Given** Manager/Owner, **When** `role` ∈ `{ "0","1","2","+1"," 1 ","02","3","-1","999" }`, **Then** **400** `invalid_role`, never **201**, no row (**AC-3**, **MI-2**, **MI-3**).
4. **Given** Manager/Owner, **When** `role` = `"Owner,Manager"` or `"Operator,Owner"`, **Then** **400** `invalid_role`, no row (**AC-4**, **MI-4**).
5. **Given** success path, **When** `role` = `"Owner"` / `"Manager"` / `"Operator"` / case variants / `" Operator "`, **Then** **201** with canonical `role` string and matching stored row (**AC-5**, **OC-4**, **MI-5**, **MI-6**, **MI-15**).

---

### User Story 2 — Duplicate username → 409 `duplicate_username` (Priority: P1)

As a Manager or Owner, creating a username that already exists (including after trim, and under concurrent race on `IX_operator_users_Username`) MUST return **409** with `code` = `duplicate_username` and locked Persian message. Never **500**. Exactly one `operator_users` row for that username; no extra audit row for losers.

**Why this priority**: Second half of Issue #10 — unique index must not surface as 500.

**Independent Test**: HTTP + Postgres including concurrent N≥2 creates of the same new username (deterministic status multiset; no sleeps/retries) (**AC-8**, **OC-7**).

**Acceptance Scenarios**:

1. **Given** existing username, **When** create same username again, **Then** **409** `duplicate_username`; one row (**AC-6**, **MI-7**, **MI-8**).
2. **Given** existing `"ali"`, **When** create `"  ali  "`, **Then** **409** (trimmed store) (**AC-7**, **MI-11**, **MI-14**).
3. **Given** N≥2 simultaneous creates of a new username, **When** all complete, **Then** exactly one **201** and the rest **409**; never **500**; one row (**AC-8**, **MI-10**).
4. **Given** existing `"ali"`, **When** create `"Ali"`, **Then** **201** (case-sensitive uniqueness unchanged) (**AC-9**, **OC-5**).

---

### User Story 3 — Auth precedence, DDD, fence, non-regression (Priority: P1)

As a maintainer, `RequireManager` MUST run before role parse (**OC-1**). Anonymous → **401** plain text `"Operator login required."`. Operator → **403** `forbidden` even when role is invalid or username would duplicate; no row. Empty/whitespace username or pin (valid role) → **400** `invalid_user` unchanged. Controller becomes thin delegation (no `Enum.Parse`). Target-role rules unchanged (**OC-6**). Existing server tests stay green. File fence holds. Exact-SHA CI green. Zero invented Persian; zero source-regex proofs.

**Why this priority**: Locks security order, architecture, and FULL-gate quality bar.

**Independent Test**: HTTP Operator+bogus / Operator+duplicate; DB-free unit tests that Operator throws 403 before parse/DB; existing `OperatorUsersListRequireManager*` + `PanelLoginLockTests` unmodified expectations.

**Acceptance Scenarios**:

1. **Given** no cookie, **When** POST users, **Then** **401** `"Operator login required."` (**AC-11**).
2. **Given** Operator cookie + invalid role or duplicate username, **When** POST, **Then** **403** `forbidden`, no row (**AC-11**, **MI-12**, **MI-13**).
3. **Given** valid role + empty username/pin, **When** POST as Manager, **Then** **400** `invalid_user`; stored usernames trimmed (**AC-10**).
4. **Given** Stage 3 head, **When** inspecting `CreateUser`, **Then** no controller `Enum.Parse`; service owns parse + duplicates (**AC-12**).
5. **Given** new tests committed/run before fix, **When** run on base, **Then** AC-1..AC-4, AC-6..AC-8, and invalid-role arm of AC-11 RED; RED evidence recorded (**AC-13**).
6. **Given** green Stage 3, **When** full server suite + Release `-warnaserror`, **Then** 0 fails / 0 warnings; GET users / unlock unchanged (**AC-14**, **AC-15**); fence (**AC-16**); exact-SHA CI (**AC-17**).

---

### Edge Cases

- JSON-number `role` (e.g. `"role": 1`) keeps framework default **400** `ProblemDetails` — **out of scope** (criteria §1a); do not change `InvalidModelStateResponseFactory`.
- Role parse MUST use name-only matching (e.g. `Enum.GetNames` / existing `DatabaseSeed.TryParseRoleName`) — **not** bare `Enum.TryParse` (accepts `"0"`/`"1"`/`"2"`).
- Surrounding whitespace on role remains accepted after trim (**OC-4**); username trim unchanged.
- `23505` catch MUST wrap `audit.AppendAsync` (where SaveChanges actually fails), not only the trailing `SaveChangesAsync` (**MI-10**).
- Constraint-name check required (`IX_operator_users_Username`) — do not map every `DbUpdateException` to duplicate (**MI-9**).
- Concurrent race test asserts status multiset only; no sleeps, no retries, no `[Flaky]`.
- Persian messages MUST match locked strings byte-for-byte in the catalog; tests assert `code` (+ status); client `message` comes from catalog for operator routes.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST reject non-named / empty / null / whitespace roles with **400** `invalid_role` and locked Persian catalog text (**AC-1**, **AC-2**, **OC-2**, **OC-3**).
- **FR-002**: System MUST reject numeric, signed, zero-padded, out-of-range, and comma-list role strings with **400** `invalid_role` (**AC-3**, **AC-4**).
- **FR-003**: System MUST accept case-insensitive named roles `Owner`/`Manager`/`Operator` including surrounding whitespace, returning **201** with canonical role names (**AC-5**, **OC-4**).
- **FR-004**: System MUST reject duplicate usernames (exact and post-trim) with **409** `duplicate_username` and locked Persian catalog text (**AC-6**, **AC-7**, **OC-3**, **OC-7**).
- **FR-005**: System MUST map concurrent unique-index races (`23505` on `IX_operator_users_Username`) to **409** `duplicate_username`, never **500** (**AC-8**, **OC-7**).
- **FR-006**: Username uniqueness MUST remain case-sensitive; no migration (**AC-9**, **OC-5**).
- **FR-007**: Empty/whitespace username or pin MUST remain **400** `invalid_user`; stored username trimmed (**AC-10**).
- **FR-008**: `RequireManager` MUST run before role parse; Operator always **403** `forbidden` for create (even with bad role / duplicate); anonymous **401** unchanged (**AC-11**, **OC-1**, **OC-6**).
- **FR-009**: Role parse + duplicate handling MUST live in `OperatorUserService` (or a helper it calls); controller MUST NOT keep `Enum.Parse` (**AC-12**, **OC-1**).
- **FR-010**: Tests MUST be RED on base before GREEN; assert status + `code` + row counts; zero source-regex proofs; zero invented Persian (**AC-13**, **AC-15**, **OC-3**, **OC-8**).
- **FR-011**: Existing server tests MUST stay green; GET users / unlock unchanged; Release `-warnaserror` clean (**AC-14**).
- **FR-012**: Diff MUST stay inside Stage 3 allow-list; zero `wwwroot/**` / migrations / `AppDbContext` / `Middleware/**` (**AC-16**).
- **FR-013**: Exact-SHA `ci.yml` green on PR HEAD (**AC-17**).

### Key Entities

- **OperatorUser** (`operator_users`): `Id`, `Username` (unique, case-sensitive), `Role` (`UserRole` as string), `PinHash`.
- **Audit** `operator.user_create`: staged with user insert; SaveChanges inside `audit.AppendAsync`.
- **Error codes**: `invalid_role` (400), `duplicate_username` (409), existing `invalid_user` / `forbidden`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On Stage 3 head, every AC-1..AC-17 scenario passes via behavioural tests (HTTP and/or DB-free as specified).
- **SC-002**: Every reachable MI-1..MI-15 is killed by a named behavioural test; unreachable/equivalent MIs recorded in analyze with rationale.
- **SC-003**: No CreateUser path returns **500** for invalid role or duplicate username (including concurrent race).
- **SC-004**: Catalog Persian for `invalid_role` / `duplicate_username` matches locked `@Ui/Ux` strings exactly.
- **SC-005**: `git diff --name-only <base>...HEAD` ⊆ Stage 3 allow-list + `specs/047-create-user-validation/**`; CRLF=0; trailing LF.
- **SC-006**: Exact-SHA CI all jobs green; Release build 0W/0E.

## Assumptions

- Base for Stage 2/3 work is `2b41baa5` (user-pinned), not the older criteria audit SHA.
- Reusing `DatabaseSeed.TryParseRoleName` (or an equivalent name-only match) satisfies **OC-2** without a new parser class (**OC-1** does not require OC-1 option B).
- English `ApiException` messages remain developer-facing; operator clients see catalog Persian via middleware (unchanged mechanism).
- JSON-number role binding stays framework-default; not part of this fix.
- No UI for CreateUser exists today; this lane adds **0** wwwroot changes.
