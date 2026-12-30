# /speckit.analyze — RequireManager on GET /api/operator/users (`specs/026-operator-users-require-manager`)

**Date:** 2026-12-20  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `f15f1587a2072d4b728819bf2dea7a826f5f4d98fac56edfee9fffce033a62a1`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `9d061c887650a104982fde483c39692d10f612a8`  
**Verdict:** **PASS** — ready for review + implement gate only (no product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Locked criteria **AC-1..AC-9** and **M-01..M-06** map to FRs, verified `ListAsync` / `RequireManager` / route / middleware ground truth, and RED/GREEN/mutant tasks. Stage 3 fence confines edits to `OperatorUserService.ListAsync` inside `OperatorAuthService.cs` plus `tests/GameClub.Server.Tests/**`, with explicit zero overlap vs Lane 2 PR #116 (`GameClub.Kiosk.Core` / `specs/025-*`) and zero UI/migration/controller/factory edits. Symbols and line anchors verified against `9d061c88`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, business ambiguity left open, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | AC-6 non-DB service construction may need stubs; criteria allows HTTP/DB-only if unused DbContext is impractical | **Accepted** — plan prefers non-DB when cheap; forbids factory edits to force it; HTTP Operator→403 still required |
| A2 | LOW | New test class name not mandated beyond Server.Tests path | **Accepted** — tasks suggest `OperatorUsersListRequireManagerTests.cs`; implement may rename within fence |
| A3 | LOW | `DestinationCardService.ListAsync` remains unguarded | **Accepted** — criteria §2.3 informational / out of scope |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Operator → 403 `forbidden` | US1 + FR-001 | §1–§2 + M-01/02/04/05 | T1.1, P2.1, V1/V2/V4/V5 |
| AC-2 403 body leaks nothing | US1 + FR-002 | §2 + M-05 | T1.2, V5 |
| AC-3 Manager → 200 list + lock state | US2 + FR-003 | §3 | T1.4 |
| AC-4 Owner → 200 | US2 + FR-004 | §3 + M-03 | T1.5, V3 |
| AC-5 No cookie → 401 | US1 + FR-005 | §2 | T1.3 |
| AC-6 Guard in ListAsync before DB (DDD) | US3 + FR-006 | §1 + §5 | T1.6, P2.1–P2.2 |
| AC-7 Create/Unlock parity | US3 + FR-007 | §6 M-06 | T1.7, P2.4, V6 |
| AC-8 UI unchanged / 0 Operator GET | US3 + FR-008 | §8 | P2.5 |
| AC-9 cookie-survives-lock Manager fixture | US3 + FR-009 | §4 | P2.3 |
| M-01..M-06 behavioural killers | FR-011 / SC-002 | §6 table | V1–V6 |
| No UI / migrations / `.github` / Kiosk.Core | FR-010 | fence table | T003, P2.7, T3.2 |
| Zero PR #116 overlap | Preflight + FR-010 | §7 | T003, T3.2 |
| TDD red-first | FR-011 | phases | Phase 1 → Phase 2 |

## Ground-truth symbol verification (`9d061c88`)

| Symbol / claim | Verified |
|----------------|----------|
| `OperatorUserService` ctor `(db, audit, context, tracker, clock)` `:262–267` | Yes |
| `ListAsync` `:269–270` unguarded query | Yes |
| `ListWithLockState` `:272–287` + `OperatorUserListRow` `:345–350` | Yes |
| `CreateAsync` / `UnlockAsync` call `RequireManager()` | Yes |
| `RequireManager()` `:336–342` Manager+Owner / 403 `"forbidden"` | Yes |
| `ListUsers` `:554–566` → `ListWithLockState(await ListAsync)` | Yes |
| `ApiExceptionMiddleware` maps ApiException to JSON code/message | Yes |
| `BillingExceptionUserMessages` `["forbidden"]` Persian catalog entry | Yes |
| `OperatorMiddleware` 401 `"Operator login required."` `:57–58` | Yes |
| `existing_cookie_survives_a_lock` `:718–731` + `CreateUserAsync` role Operator `:2228–2234` | Yes |
| PR #116 paths = Kiosk.Core Runtime + Kiosk.Core.Tests + specs/025 | Yes — disjoint |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| No clarify-questions.md | Explicit | Explicit | N/A |
| No new operator / Persian UI copy | Product / UX | Summary | P2.5 |
| `[NEEDS CLARIFICATION]` remaining | **None** | **None** | **None** |

## Scope creep / fence check

| Risk | Status |
|------|--------|
| `wwwroot/**` / UI | **Forbidden** |
| Migrations / `.github/**` | **Forbidden** |
| `GameClub.Kiosk.Core/**` / PR #116 / `specs/025-*` | **Forbidden** |
| `OperatorControllers.ListUsers` role check | **Forbidden** — service owns guard |
| `GameClubWebApplicationFactory` edits | **Forbidden** |
| Changing Create/Unlock/`RequireManager` semantics (except keeping parity) | Out of scope |
| Guarding destination-cards list | Out of scope |
| EF migration | None |
| Implementing product code in Stage 1 | **None** — specs only |
| Opening a PR this stage | **Forbidden** (user Stage 1 stop) |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Call existing `RequireManager()` at top of `ListAsync` | Yes |
| Controller stays thin | Yes |
| AC-1..AC-9 via behavioural Server.Tests | Yes |
| M-01..M-06 behavioural killers; zero regex | Yes |
| AC-9 Manager fixture via optional `CreateUserAsync` role | Yes |
| AC-8 proved by existing jsdom; no UI edits | Yes |
| Spec number `026` vs Lane 2 `025` | Yes |
| Task checkbox items (excl. headers) | **28** (T000–T003, T1.1–T1.7, P2.1–P2.7, V1–V7, T3.1–T3.4) |

## Spec Kit stage gate

| Step | Status |
|------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open business questions**; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **STOPPED** — not started |

## Final verdict

**PASS.** Stage 1 artifacts are complete and internally consistent with locked criteria and verified `9d061c88` ground truth. Next step after human/review GO: `/speckit.implement` (RED Operator-list tests → GREEN `RequireManager()` in `ListAsync` + Manager fixture → kill M-01..M-06). No product `src/**` or `tests/**` edits in this Stage 1 commit. **Do not open a PR in Stage 1.**
