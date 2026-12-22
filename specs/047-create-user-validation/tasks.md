# Tasks: CreateUser role / duplicate validation (Issue #10)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/create-user-validation`  
**Status**: Stage 2 — tasks written; **STOP before implement**. **NO PR** this turn.  
**Rule**: **FULL gate**. TDD — **RED tests first** on base `2b41baa5`, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. Zero regex/source-text proofs. Zero invented Persian. Zero Lane 1 `wwwroot/**` / migrations / `AppDbContext` / `Middleware/**`.

Cover **AC-1..AC-17**; kill reachable **MI-1..MI-15** (MI-9 via helper + equivalence note).

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement 047-create-user-validation` (parent GO) before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list in `plan.md` / criteria §5; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** + **OC-1..OC-9** + `@Ui/Ux` Persian still hold; criteria sha256 `07b6255fb2ebd18725ea122fbe3cac7c2b572bc7fdcdc49ec6be6c5e412fcd80` unchanged
- [ ] T003 [P] Confirm base SHA `2b41baa5a90ec79f8cbc28d370d638f980d4a275` ancestry; ground-truth pins still match (`OperatorControllers.cs:619` Enum.Parse; `CreateAsync` `:292–306`; `RequireManager` `:339–345`; `audit.AppendAsync` SaveChanges; `IX_operator_users_Username`)
- [ ] T004 [P] Confirm fence never includes `wwwroot/**`, migrations, `AppDbContext` model, `Middleware/**`, `.github/**`, VoidRoleVisibility*, `specs/046-*` product paths
- [ ] T005 [P] Confirm locked Persian strings verbatim for catalog paste (spec § Clarifications)

**Checkpoint**: Implement unlocked; fence + OC locks confirmed. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`. Manager = `("manager","1234")`; Owner = `("owner","5678")`; Operator = `CreateOperatorClientAsync()`. Assert HTTP status + JSON `code` + DB row counts. Concurrent race: N≥2 parallel POSTs, assert status multiset, no sleeps/retries.

**Files** (**OC-8**):
- `tests/GameClub.Server.Tests/CreateUserValidationTests.cs` (NEW)
- `tests/GameClub.Server.Tests/CreateUserValidationUnitTests.cs` (NEW)

### US1 — Invalid role → 400 `invalid_role`

- [ ] T1.1 [US1] **AC-1**: Manager POST `role:"bogus"` → **400** `invalid_role`; 0 new user/audit rows (**MI-1**) — **must RED on base** (500 today)
- [ ] T1.2 [P] [US1] **AC-2**: Manager POST missing/`null`/`""`/`"   "` role → **400** `invalid_role`; no row — **RED on base**
- [ ] T1.3 [P] [US1] **AC-3**: Manager POST roles `"0"`,`"1"`,`"2"`,`"+1"`,`" 1 "`,`"02"`,`"3"`,`"-1"`,`"999"` → **400** `invalid_role`; never 201 (**MI-2**, **MI-3**) — **RED on base** (many currently 201)
- [ ] T1.4 [P] [US1] **AC-4**: Manager POST `"Owner,Manager"` / `"Operator,Owner"` → **400** `invalid_role` (**MI-4**) — **RED on base**
- [ ] T1.5 [US1] **AC-5**: Manager/Owner POST `"Owner"`/`"Manager"`/`"Operator"` + case variants + `" Operator "` → **201** `{id,username,role}` canonical; DB role matches (**MI-5**, **MI-6**, **MI-15**) — may already green on base for named roles; keep as regression

### US2 — Duplicate → 409 `duplicate_username`

- [ ] T1.6 [US2] **AC-6**: Create twice same username → second **409** `duplicate_username`; exactly one row; never 500 (**MI-7**, **MI-8**) — **RED on base**
- [ ] T1.7 [P] [US2] **AC-7**: Existing `"ali"`, create `"  ali  "` → **409** (**MI-11**, **MI-14**) — **RED on base**
- [ ] T1.8 [US2] **AC-8**: N≥2 concurrent creates of same new username → status multiset {one 201, rest 409}; one row; never 500 (**MI-10**) — **RED on base**
- [ ] T1.9 [P] [US2] **AC-9**: Existing `"ali"`, create `"Ali"` → **201** (**OC-5**)

### US3 — Auth / DDD / baselines (unit + HTTP)

- [ ] T1.10 [US3] **AC-11** anonymous: no cookie → **401** plain `"Operator login required."`
- [ ] T1.11 [US3] **AC-11** Operator + `role:"bogus"` → **403** `forbidden`; no row (**MI-12**) — **RED on base** (500 today)
- [ ] T1.12 [P] [US3] **AC-11** Operator + duplicate username → **403** `forbidden`; no extra row (**MI-13**)
- [ ] T1.13 [P] [US3] **AC-10**: Manager + empty username/pin + valid role → **400** `invalid_user`
- [ ] T1.14 [US3] **Unit** Operator `CreateAsync` with invalid role throws 403 before DB (Host=invalid.invalid pattern) (**AC-12** / **MI-12**)
- [ ] T1.15 [P] [US3] **Unit** parse matrix: named OK; numeric/comma/empty/null reject (**OC-2**, **OC-4**)
- [ ] T1.16 [P] [US3] **Unit** `PostgresErrors.IsOperatorUsernameUniqueViolation`: true only for 23505 + `IX_operator_users_Username` (**MI-9**)
- [ ] T1.17 [P] [US3] **AC-14 baseline**: confirm existing `OperatorUsersListRequireManagerTests` / UnitTests / `PanelLoginLockTests` still present; do not edit expectations

**Checkpoint**: Phase 1 tests exist; **AC-1..AC-4, AC-6..AC-8, Operator+invalid-role AC-11 fail for the right reasons on base**. No Skip. No product green yet. Record RED evidence (log path / filter).

---

## Phase 2 — GREEN product (allow-list only)

**Allow-list**: `OperatorControllers.cs` (CreateUser), `OperatorAuthService.cs` (`CreateAsync`), `PostgresErrors.cs`, `BillingExceptionUserMessages.cs`, plus Phase 1 test files.

- [ ] P2.1 Add `["invalid_role"]` and `["duplicate_username"]` to `BillingExceptionUserMessages` with **exact** locked Persian (**OC-3**, **SC-004**)
- [ ] P2.2 Add `PostgresErrors.IsOperatorUsernameUniqueViolation` matching `IX_operator_users_Username` (**OC-7**, **MI-9**)
- [ ] P2.3 Change `OperatorUserService.CreateAsync` to accept `string? roleText`; call `RequireManager()` **first**; parse via `TryParseRoleName` (or equivalent); throw `invalid_role` on failure (**OC-1**, **OC-2**, **OC-4**)
- [ ] P2.4 Keep `invalid_user` + `username.Trim()`; add duplicate pre-check on trimmed username → `409 duplicate_username` (**AC-7**, **AC-10**, **OC-7**)
- [ ] P2.5 Wrap `audit.AppendAsync` in `try/catch (DbUpdateException)` when `IsOperatorUsernameUniqueViolation` → same 409 (**MI-10**); leave final SaveChanges as today
- [ ] P2.6 Thin `CreateUser`: pass `body.Role`; **delete** `Enum.Parse` (**AC-12**)
- [ ] P2.7 Do **not** change target-role rules, `RequireManager` allow-list, GET users, unlock, wwwroot, migrations, AppDbContext, Middleware (**OC-6**, fence)
- [ ] P2.8 All T1.* green; T1.17 existing suites green unmodified
- [ ] P2.9 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "CreateUserValidation|OperatorUsersListRequireManager|PanelLoginLock"` green; Release `-warnaserror` 0W/0E
- [ ] P2.10 Diff fence: only Stage 3 allow-list + specs; CRLF=0; trailing LF; no new `Skip=`

**Checkpoint**: AC-1..AC-15 green through real HTTP/DB + units; Lane 1 files untouched.

---

## Phase 3 — Mutants (reachable MI-*)

Apply one at a time on Stage 3 head; named RED behavioural test; restore; `git status --short` clean.

- [ ] V1 **MI-1** Restore controller `Enum.Parse` / drop invalid-role throw → RED on T1.1/T1.2 → restore → GREEN
- [ ] V2 **MI-2** Use bare `Enum.TryParse` (accept numeric) → RED on T1.3 → restore → GREEN
- [ ] V3 **MI-3** Weaken defined-name check → RED on T1.3 → restore → GREEN
- [ ] V4 **MI-4** Allow comma-lists → RED on T1.4 → restore → GREEN
- [ ] V5 **MI-5** Case-sensitive role or reject whitespace → RED on T1.5 → restore → GREEN
- [ ] V6 **MI-6** Swap Manager/Operator mapping → RED on T1.5 → restore → GREEN
- [ ] V7 **MI-7** Drop pre-check and 23505 catch → RED on T1.6 (500) → restore → GREEN
- [ ] V8 **MI-8** Return 400 / wrong code for duplicate → RED on T1.6 → restore → GREEN
- [ ] V9 **MI-9** Drop constraint-name check → RED on T1.16 (helper) → restore → GREEN; record HTTP non-username induction as equivalent
- [ ] V10 **MI-10** Catch only trailing SaveChanges → RED on T1.6/T1.8 → restore → GREEN
- [ ] V11 **MI-11** Pre-check untrimmed username → RED on T1.7 → restore → GREEN
- [ ] V12 **MI-12** Parse before RequireManager → RED on T1.11/T1.14 → restore → GREEN
- [ ] V13 **MI-13** Weaken/remove RequireManager → RED on T1.11/T1.12 → restore → GREEN
- [ ] V14 **MI-14** Drop Trim on store → RED on T1.7/T1.13 → restore → GREEN
- [ ] V15 **MI-15** 200 or numeric role in response → RED on T1.5 → restore → GREEN
- [ ] V16 Record kill evidence for all reachable MIs; full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0

**Checkpoint**: All reachable MIs killed behaviourally; MI-9 equivalence noted; no regex proofs.

---

## Phase 4 — Polish / CI gate

- [ ] T3.1 [P] Confirm controller has no `Enum.Parse`; service order is RequireManager → parse → validate → pre-check → AppendAsync catch
- [ ] T3.2 [P] Confirm catalog Persian matches locked strings exactly; zero invented copy elsewhere
- [ ] T3.3 [P] Confirm zero Lane 1 wwwroot / migrations / AppDbContext / Middleware / workflows
- [ ] T3.4 [P] Confirm no new `Skip=`; CRLF=0; no source-regex AC proofs; concurrent test has no sleeps
- [ ] T3.5 **AC-17**: Exact-SHA `ci.yml` all jobs green on the Stage 3 PR HEAD (merge gate — later)
- [ ] T3.6 **AC-16**: Final `git diff --name-only 2b41baa5...HEAD` ⊆ Stage 3 allow-list + specs
- [ ] T3.7 Stop before merge until parent GO; do **not** write implement approval token yourself

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN); **AC-1 / AC-3 / AC-6 / Operator+bogus AC-11 red on base are mandatory**.
- P2.1–P2.6 before P2.8.
- Phase 3 mutants only after green.
- T1.2–T1.4 / T1.7 / T1.9 / T1.12–T1.13 / T1.15–T1.17 marked [P] where independent.

## Implementation strategy

1. Gate → RED invalid-role + duplicate + Operator-auth-order tests on base.
2. GREEN catalog + PostgresErrors + service (RequireManager-first) + thin controller.
3. Kill reachable MI-*; full test run; exact-SHA CI when PR opened; wait for PR GO.
