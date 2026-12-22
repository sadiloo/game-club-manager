# /speckit.analyze — CreateUser role / duplicate validation (`specs/047-create-user-validation`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `07b6255fb2ebd18725ea122fbe3cac7c2b572bc7fdcdc49ec6be6c5e412fcd80`  
**Clarify lock:** **0 open clarify questions**; **OC-1..OC-9** + `@Ui/Ux` Persian copy locked verbatim (spec § Clarifications)  
**Base:** `2b41baa5a90ec79f8cbc28d370d638f980d4a275`  
**Verdict:** **PASS** — Stage 2 Spec Kit complete; ready for review + implement gate only; **NO PR** this turn; do **not** write `APPROVED: implement 047-create-user-validation`

## Executive summary

Spec ↔ plan ↔ tasks are consistent with criteria **AC-1..AC-17**, pre-plan mutant intents **MI-1..MI-15**, locked **OC-1..OC-9**, and `@Ui/Ux`-approved Persian for `invalid_role` / `duplicate_username`. Classification (**FULL gate**) is respected: Stage 2 fence is **`specs/047-create-user-validation/**` only**; planned Stage 3 fence matches the brief allow-list (CreateUser controller path, `OperatorUserService.CreateAsync`, `PostgresErrors` helper, catalog entries, two new Server.Tests files, specs). **Zero** Lane 1 Issue #25 / `wwwroot/**` overlap. **Zero** migrations / `AppDbContext` / `Middleware/**`. **Zero** invented Persian. **Zero** source-regex AC proofs planned. Reachable MIs have named behavioural killers; **MI-9** HTTP non-username induction recorded as equivalent (helper unit kill required). Symbols and line anchors verified against `2b41baa5`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Criteria audit SHA was `330f5b5d`; Stage 2 base is `2b41baa5` (PR #137 merged) | **Accepted** — ground truth re-verified on `2b41baa5`; CreateUser/`CreateAsync` sites unchanged in substance |
| A2 | LOW | `DatabaseSeed.TryParseRoleName` reuse vs inline GetNames loop | **Accepted** — both satisfy OC-2; plan prefers reuse; no OC-1-B new parser class required |
| A3 | LOW | MI-9 full HTTP induction of non-username unique violation during create is impractical | **Accepted** — kill via PostgresErrors helper unit test; record HTTP path equivalent |
| A4 | LOW | Exact English `ApiException` constructor strings not locked | **Accepted** — operator clients see catalog Persian; codes + status locked |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix (AC-1..AC-17)

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Invalid role name → 400 | US1 + FR-001 | Phase A/B + MI-1 | T1.1, P2.3, V1 |
| AC-2 Missing/null/empty/whitespace role → 400 | US1 + FR-001 | Phase A/B | T1.2, P2.3 |
| AC-3 Numeric / out-of-range → 400 | US1 + FR-002 | OC-2 + MI-2/3 | T1.3, V2/V3 |
| AC-4 Comma-list → 400 | US1 + FR-002 | MI-4 | T1.4, V4 |
| AC-5 Valid roles → 201 canonical | US1 + FR-003 | OC-4 + MI-5/6/15 | T1.5, V5/V6/V15 |
| AC-6 Duplicate → 409 | US2 + FR-004 | OC-7 + MI-7/8 | T1.6, P2.4–P2.5, V7/V8 |
| AC-7 Duplicate after trim → 409 | US2 + FR-004 | MI-11/14 | T1.7, P2.4, V11/V14 |
| AC-8 Concurrent 23505 → 409 | US2 + FR-005 | OC-7 + MI-10 | T1.8, P2.5, V10 |
| AC-9 Case sensitivity unchanged | US2 + FR-006 | OC-5 | T1.9 |
| AC-10 invalid_user + Trim unchanged | US3 + FR-007 | P2.4 | T1.13, P2.4 |
| AC-11 Auth precedence | US3 + FR-008 | OC-1 + MI-12/13 | T1.10–T1.12, T1.14, V12/V13 |
| AC-12 DDD placement | US3 + FR-009 | Structure decision | P2.3, P2.6, T3.1 |
| AC-13 TDD RED first | US3 + FR-010 | Phase A | Phase 1 checkpoint |
| AC-14 No regression | US3 + FR-011 | Phase B | T1.17, P2.8–P2.9 |
| AC-15 Test quality | Edge + FR-010 | Constraints | Phase 1 harness notes; T3.4 |
| AC-16 File fence | FR-012 / SC-005 | Fence table | T001, T004, P2.10, T3.3, T3.6 |
| AC-17 Exact-SHA CI | FR-013 / SC-006 | Phase C | T3.5 |

## Mutant coverage matrix (MI-1..MI-15)

| MI | Reachable? | Killer task(s) | Notes |
|----|------------|----------------|-------|
| MI-1 | Yes | V1 ← T1.1/T1.2 | Drop invalid-role / restore Enum.Parse failures |
| MI-2 | Yes | V2 ← T1.3 | Bare Enum.TryParse accepts numeric |
| MI-3 | Yes | V3 ← T1.3 | Weaken defined-name check |
| MI-4 | Yes | V4 ← T1.4 | Allow comma-lists |
| MI-5 | Yes | V5 ← T1.5 | Case-sensitive / reject whitespace |
| MI-6 | Yes | V6 ← T1.5 | Wrong UserRole mapping |
| MI-7 | Yes | V7 ← T1.6 | Drop pre-check + catch → 500 |
| MI-8 | Yes | V8 ← T1.6 | Wrong status/code |
| MI-9 | Yes (helper) / HTTP equivalent | V9 ← T1.16 | Constraint-name check; HTTP non-username path not induced |
| MI-10 | Yes | V10 ← T1.6/T1.8 | Catch must wrap audit.AppendAsync |
| MI-11 | Yes | V11 ← T1.7 | Untrimmed pre-check |
| MI-12 | Yes | V12 ← T1.11/T1.14 | Parse before RequireManager |
| MI-13 | Yes | V13 ← T1.11/T1.12 | Weaken RequireManager |
| MI-14 | Yes | V14 ← T1.7/T1.13 | Drop Trim |
| MI-15 | Yes | V15 ← T1.5 | Wrong success shape/status |

**Zero source-regex killers planned.** All reachable MIs map to behavioural asserts (HTTP, DB row counts, or PostgresErrors helper behaviour).

## Ground-truth symbol verification (`2b41baa5`)

| Symbol / claim | Verified |
|----------------|----------|
| `CreateUserRequest` `:614`; `CreateUser` `:617–622`; `Enum.Parse` `:619` | Yes |
| `OperatorUserService` ctor `:262–267`; `CreateAsync(UserRole)` `:292–306` | Yes |
| `RequireManager()` `:339–345` — Manager+Owner / 403 `"forbidden"` | Yes |
| `audit.AppendAsync` SaveChanges at `DomainServices.cs:26–30` (violation site `:303`) | Yes |
| `UserRole` enum `Entities.cs:15–20` | Yes |
| `operator_users` unique Username + Role string conversion `AppDbContext.cs:288–294` | Yes |
| Snapshot index on Username `AppDbContextModelSnapshot.cs:1058–1061` → EF `IX_operator_users_Username` | Yes |
| `PostgresErrors.IsCustomerMobileUniqueViolation` precedent | Yes |
| `OperatorCustomerService` pre-check + catch around `audit.AppendAsync` | Yes |
| `BillingExceptionUserMessages` — no `invalid_role` / `duplicate_username` yet; has `invalid_user` / `forbidden` / `duplicate_mobile` | Yes |
| `DatabaseSeed.TryParseRoleName` `:1211–1230` name-only / rejects numeric | Yes |
| `OperatorUsersListRequireManagerTests.adj2_operator_post_create_user…` Operator POST → 403 | Yes |
| `OperatorUsersListRequireManagerUnitTests` Host=invalid.invalid pattern | Yes |
| Lane 1 wwwroot paths disjoint from Stage 3 allow-list | Yes |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| OC-1..OC-9 verbatim | Clarifications | Clarifications applied table | Phases 1–3 |
| `@Ui/Ux` Persian `invalid_role` / `duplicate_username` verbatim | Clarifications | Catalog paste block | T005, P2.1, T3.2 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Zero invented Persian | OC-3 + FR-010 | Constraints | T3.2 |
| `[NEEDS CLARIFICATION]` remaining | **None** | **None** | **None** |
| No `APPROVED: implement` | Status | STOP | T000 / T3.7 |

### Locked Persian (analyze re-check — must match catalog)

- `invalid_role`: `نقش کاربر درست نیست. یکی از نقش‌های مالک، مدیر یا اپراتور را انتخاب کنید.`
- `duplicate_username`: `این نام کاربری قبلاً ثبت شده است. نام کاربری دیگری انتخاب کنید.`

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| Stage 2 touches non-specs | **None** — specs only |
| `wwwroot/**` / Issue #25 | **Forbidden** |
| Migrations / `AppDbContext` model / `Middleware/**` | **Forbidden** |
| `.github/**` / `.cursor/**` / `scripts/**` | **Forbidden** |
| VoidRoleVisibility* / `specs/046-*` product | **Forbidden** |
| Invented Persian / source-regex proofs | **Forbidden** |
| New `Skip=` / sleeps / weaken existing tests | **Forbidden** |
| Target-role permission redesign (OC-6) | **Out of scope** |
| Opening a PR this stage | **Forbidden** |
| Implementing product code in Stage 2 | **None** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| RequireManager before role parse (OC-1) | Yes |
| Name-only roles; reject numeric/comma (OC-2) | Yes |
| Codes + locked Persian (OC-3) | Yes |
| Role whitespace accepted (OC-4) | Yes |
| Case-sensitive username; 0 migrations (OC-5) | Yes |
| Target-role rules unchanged (OC-6) | Yes |
| Pre-check + 23505 around AppendAsync (OC-7) | Yes |
| Two new test files (OC-8) | Yes |
| Specs under `047-create-user-validation` (OC-9) | Yes |
| AC-1..AC-17 mapped to tasks | Yes |
| MI-1..MI-15 reachable/equivalent + killers | Yes |
| FULL gate TDD RED-first | Yes |
| STOP before implement / NO PR | Yes |

## Pipeline status

| Phase | Status |
|-------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open**; OC-1..OC-9 + `@Ui/Ux` verbatim; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **NOT STARTED** — awaits explicit `APPROVED: implement 047-create-user-validation` |

## Verdict

**PASS.** Stage 2 artifacts for Issue #10 / `047-create-user-validation` are complete and consistent. Specs-only push to `cursor/create-user-validation`; **NO PR**. Do **not** write `APPROVED: implement 047-create-user-validation` in this Stage 2 push.
