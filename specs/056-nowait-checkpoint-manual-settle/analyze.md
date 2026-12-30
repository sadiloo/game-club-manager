# /speckit.analyze — Bounded lock wait for manual-settle vs checkpoint (`specs/056-nowait-checkpoint-manual-settle`)

**Date:** 2026-12-23  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; Q1=A; Q2=A; Q3=A (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`)  
**Base:** `88662ae7b785551765e19daf2f9061de4387915c`  
**Stage 0 sha256:** `878095de5cc64087dd53c68ec949c595b754bb5bfe8bee05e31ea2ac07aecf9b`  
**Verdict:** **PASS** — Stage 1 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match Issue **#20**, Stage 0 AC-1..AC-10, MI-1..MI-7, and locked Q1=A / Q2=A / Q3=A. Live `88662ae7` still uses `FOR UPDATE NOWAIT` for every `SessionService` write, so Ordering A still strands `ManualSettle`. Stage 3 will add a bounded `SET LOCAL lock_timeout` wait on `ResolveManualSettleAsync` only, keep other writers on NOWAIT, and prove the change with a deterministic two-connection PostgreSQL barrier plus real concurrent races.

Q2=A’s parenthetical caller list omitted live `ResumeAsync` and `RecordAcceptedCheckpointsAsync`. That is recorded as a live-code note, not an open question: Q2=A still limits the wait to `ResolveManualSettleAsync` ONLY.

Stage 1 fence is **`specs/056-nowait-checkpoint-manual-settle/**` only**. Planned Stage 3 allow-list is `DomainServices.cs` (lock helper / settle / options), `ServerApplication.cs` DI, the new test class, and this spec dir. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Q2 parenthetical omitted `ResumeAsync` and `RecordAcceptedCheckpointsAsync` | **Accepted** — live callers stay NOWAIT under Q2=A ONLY; FR-012 / T024 |
| A2 | LOW | Stage 0 Stage 3 fence listed only `DomainServices.cs` + new tests | **Accepted** — Q3=A requires options/DI; brief lists `ServerApplication.cs`; controllers stay forbidden |
| A3 | LOW | Brief HTTP fence mentioned `409 manual_settle`; settle’s own miss code is `not_manual_settle` | **Accepted** — FR-009 preserves both live codes; checkpoint keeps `manual_settle` |
| A4 | LOW | Case 3 real `Task.WhenAll` is less deterministic than the barrier | **Accepted** — barrier is the RED proof (AC-9); WhenAll asserts the ledger invariant |
| A5 | LOW | `SHOW lock_timeout` after HTTP cannot name the exact pooled backend | **Accepted** — plan samples pool connections and asserts default `0` (MI-4) |
| A6 | LOW | Options type file vs colocated class | **Accepted** — plan allows either inside the named server allow-list |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Ordering A both routes | FR-001 FR-007 FR-008 US1 SC-001 | Case 1 | T011 T012 T022 T023 |
| AC-2 Ordering B | FR-010 FR-011 US3 SC-003 | Case 3 | T014 |
| AC-3 single bill / invoice | FR-010 SC-003 SC-004 | Case 3 + H7 + confirm | T014 T015 |
| AC-4 H7 + S3 confirm | FR-010 US3 SC-004 | H7 / S3 | T015 |
| AC-5 bounded `session_busy` | FR-004 FR-005 US2 SC-002 | Case 2 250ms | T013 T023 |
| AC-6 `SET LOCAL` no pool leak | FR-002 FR-006 SC-002 | `SHOW lock_timeout` | T013 T023 |
| AC-7 HTTP contract | FR-008 FR-009 SC-006 | Controllers untouched | T011 T012 T030 |
| AC-8 unrelated NOWAIT | FR-012 FR-013 US4 SC-005 | Case 4 + existing tests | T017 T024 T026 T031 |
| AC-9 DDD + RED barrier | FR-014 FR-015 | TDD order | T010–T019 then T020–T026 |
| AC-10 hygiene | FR-016 SC-007 | Fence | T004 T019 T036 |
| MI-1 revert NOWAIT | FR-015 | Case 1 RED | T011 T018 |
| MI-2 unbounded wait | FR-005 | Case 2 deadline | T013 |
| MI-3 raw 55P03 → 500 | FR-005 | Case 2 `409 session_busy` | T013 |
| MI-4 session-level SET | FR-006 | `SHOW lock_timeout` | T013 |
| MI-5 drop FOR UPDATE | FR-017 | H7 / Case 3 | T014 T015 |
| MI-6 one route only | FR-007 | Both HTTP routes | T011 T012 |
| MI-7 stale pre-lock read | FR-017 | Backwards checkpoint + H7 | T015 T016 T025 |
| Q1=A | Clarifications FR-002 | §2 lock helper | T023 |
| Q2=A | Clarifications FR-003 FR-012 | `TimeSpan? lockWaitTimeout` | T022 T024 |
| Q3=A | Clarifications FR-004 | 2000ms / 250ms override | T020 T021 T013 |

## Ground-truth symbol verification (`88662ae7`)

| Symbol / claim | Verified |
|----------------|----------|
| `LockSessionRowForUpdateAsync` uses `FOR UPDATE NOWAIT` (`DomainServices.cs:1166–1178`) | Yes |
| `ResolveManualSettleAsync` uses the shared helper (`:1087–1136`) | Yes |
| Machine settle route (`ApiControllers.cs:127–138`) | Yes |
| Operator settle route (`OperatorControllers.cs:334–340`) | Yes |
| Checkpoint routes (`ApiControllers.cs:146–151`; `RecordCheckpointAsync` `:894–952`) | Yes |
| `RecordAcceptedCheckpointsAsync` (`:954–995`) | Yes |
| Helper callers include `ResumeAsync` (`:834`) | Yes |
| `SessionGameSupport.cs:62` / `SessionInternetSupport.cs:70` NOWAIT | Yes |
| `DeadPcMonitor` NOWAIT (`DomainServices.cs:1264`) | Yes |
| `StopFromMachineKeyAsync` (`:859–862`) | Yes |
| `PostgresErrors.IsLockNotAvailable` (`PostgresErrors.cs:78–87`) | Yes |
| Error JSON `{ error, code, message }` (`ApiMiddleware.cs:176–190`) | Yes |
| S3-13 default settle **80,000** | Yes |
| Stage 0 hash match | Yes |
| `[Collection("server")]` disables parallelization | Yes |
| Factory exposes `ConnectionString` | Yes |

## Fence confirmation (Stage 3 planned)

Allow-list: `DomainServices.cs` (settle/lock/options only), `ServerApplication.cs` DI, new `ManualSettleCheckpointConcurrencyTests.cs`, this spec dir.

Forbidden: controllers, `SessionGameSupport.cs`, `SessionInternetSupport.cs`, `SessionTransfer.cs`, Operator services, `openapi.json`, `wwwroot/**`, migrations, `PackageRemoval*`, `StopFromMachineKeyAsync`, `DeadPcMonitor` NOWAIT.

## Stage pipeline

| Phase | Result |
| --- | --- |
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open**; Q1=A Q2=A Q3=A verbatim; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |

**STOP before implement.** Next human action: Stage 2 review. Only `develop` writes `APPROVED: implement specs/056-nowait-checkpoint-manual-settle`.
