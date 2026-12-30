# Implementation Plan: Bounded lock wait for manual-settle vs checkpoint (Issue #20)

**Branch**: `cursor/nowait-checkpoint-manual-settle` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/056-nowait-checkpoint-manual-settle/spec.md` (locked **Q1=A Q2=A Q3=A**; **0 open clarify questions**). Issue **#20** Lane A.

**Stage 1**: `specify` + `clarify` + `plan` + `tasks` + `analyze` only. **STOP before implement.** **NO PR**. **NO product / test code this push.**

**Base**: `main` `88662ae7b785551765e19daf2f9061de4387915c`.

**Request Summary**: Make `ResolveManualSettleAsync` wait boundedly for the `sessions` row lock so a concurrent checkpoint cannot leave `ManualSettle`.

## Summary

On base `88662ae7`, every `SessionService` write takes `FOR UPDATE NOWAIT`. When a checkpoint transaction holds the row, concurrent manual-settle fails immediately with `409 session_busy` and the session stays `ManualSettle` (Issue #20 Ordering A). Ordering B, H7, and S3 confirm already avoid double bills.

Stage 3 (after explicit implement approval) will:

1. Write RED PostgreSQL tests first in new `ManualSettleCheckpointConcurrencyTests.cs`. Case 1 MUST fail on base with `409 session_busy`.
2. Add options with production default **2000ms**, DI registration, and test override (plan default **250ms**).
3. Extend `ExecuteWithSessionWriteLockAsync` with `TimeSpan? lockWaitTimeout`. `null` keeps `FOR UPDATE NOWAIT`. `ResolveManualSettleAsync` alone passes the options timeout.
4. On the wait path (**ADJ-1**): `SELECT set_config('lock_timeout', {0}, true)` with `{timeoutMs}ms`, then `SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE`. Keep the existing `55P03` → `409 session_busy` catch. **ADJ-3:** normalize `LockWaitTimeoutMs <= 0` to `2000ms`.
5. Leave controllers, OpenAPI, UI, migrations, `SessionGameSupport.cs`, `SessionInternetSupport.cs`, `StopFromMachineKeyAsync`, and `DeadPcMonitor` NOWAIT untouched.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 |
| Primary types | `SessionService`, `ExecuteWithSessionWriteLockAsync`, `LockSessionRowForUpdateAsync`, new lock-timeout options |
| Storage | PostgreSQL `sessions` row lock; **zero** migrations |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory`; raw `NpgsqlConnection`; `[Collection("server")]` |
| Target | Linux ubuntu net10 CI proves Server tests |
| Constraints | Stage 1 = specs only; Stage 3 allow-list only; TDD; DDD; zero regex proofs; Q1–Q3 locked |
| Scale | One helper signature change; one options registration; one new test class |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **Q1=A** | `SET LOCAL lock_timeout` + `FOR UPDATE` | No retry loop; no session-level `SET`; keep `55P03` → `session_busy` |
| **Q2=A** | Wait on `ResolveManualSettleAsync` ONLY | `TimeSpan? lockWaitTimeout`; other helper callers omit it / pass `null` |
| **Q3=A** | Default 2000ms; tests override | Options/DI; Case 2 uses **250ms** |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1 = `specs/056-*/**` only | PASS |
| Planned Stage 3 fence respects Lane A | PASS — controllers / OpenAPI / UI / migrations forbidden |
| TDD RED→GREEN | PASS — tasks require RED first |
| DDD: lock logic in `SessionService`, thin controllers | PASS |
| Zero regex/source-text proofs; zero invented Persian | PASS |
| Zero migrations | PASS |
| Stage 1 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

The repository constitution file is an unfilled template. This plan follows the Stage 1 brief, KERNEL-SK, and `AGENTS.md` except where the brief overrides PR handling.

---

## Project structure

### Documentation (this feature)

```text
specs/056-nowait-checkpoint-manual-settle/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md
```

### Source Code (planned Stage 3)

```text
src/GameClub.Server/Services/DomainServices.cs
src/GameClub.Server/ServerApplication.cs
tests/GameClub.Server.Tests/ManualSettleCheckpointConcurrencyTests.cs
```

**Structure Decision**: Keep lock SQL in `SessionService`. Put the options type next to `SessionService` in `DomainServices.cs` unless a one-type file is required for DI clarity; either way the type is allow-listed only as part of the named server files. Controllers stay untouched.

---

## Design

### 1. Options / DI (Q3=A)

Add a small options type, for example `ManualSettleLockOptions`:

- `LockWaitTimeoutMs` default **2000**
- Reject or replace values `<= 0` with the default so a mis-set `0` cannot become unbounded wait (AC-5 / MI-2)

Register in `ServerApplication.cs` with `AddOptions<…>()` / `Configure`. Inject `IOptions<…>` into `SessionService`. Do **not** require an `appsettings.json` edit; the default is the production value.

Tests that need Case 2 override the timeout to **250ms** through `WithWebHostBuilder` / `ConfigureTestServices`. Other tests keep 2000ms.

Timeout SQL MUST use an invariant integer millisecond literal derived from options, never from HTTP input.

### 2. Lock helper (Q1=A, Q2=A)

Current:

```csharp
SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE NOWAIT
```

Planned `LockSessionRowForUpdateAsync(sessionId, lockWaitTimeout, ct)`:

- `lockWaitTimeout` is `null` → keep the exact `NOWAIT` statement.
- `lockWaitTimeout` has a value →  
  1. `SET LOCAL lock_timeout = '<n>ms'` inside the already-open transaction  
  2. `SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE`  
- Catch `PostgresErrors.IsLockNotAvailable` and throw the existing `ApiException(409, "session_busy", "Session is being updated.")`.

`ExecuteWithSessionWriteLockAsync` gains `TimeSpan? lockWaitTimeout = null` and forwards it. Existing callers stay source-compatible and keep NOWAIT. `ResolveManualSettleAsync` passes `TimeSpan.FromMilliseconds(options.LockWaitTimeoutMs)`.

Keep session load **after** the lock (`DomainServices.cs:1191–1196`). Keep `ManualSettleReason = null` after bill create (`:1131`).

Do **not** use `SET lock_timeout` (session-level). Do **not** use unbounded `FOR UPDATE` with `lock_timeout = 0`.

### 3. Controllers / HTTP

No controller edits. Machine `200` body stays `{ unroundedPayableToman, roundingToman, collectibleToman }`. Operator `200` body stays `GetBillDetailAsync`. Errors stay `{ error, code, message }`.

### 4. Deterministic two-connection barrier (no flaky sleeps)

Harness for Cases 1, 2, and 4:

1. Seed a Normal PC `ManualSettle` session (start 14:00, checkpoint 15:00, backwards reject 14:30) unless a case needs `Open`.
2. Connection 1 (`NpgsqlConnection` on `factory.ConnectionString`): `BEGIN`; `SELECT "Id" FROM sessions WHERE "Id" = @id FOR UPDATE`; signal barrier 1.
3. Start the HTTP call under test on Connection 2 / the test host.
4. Poll `pg_locks` / `pg_stat_activity` until the waiter is observed blocked on that `sessions` row, with a bounded poll deadline. Polling until the lock wait is visible is required. A naked `Task.Delay` used as the only synchronizer is forbidden.
5. Then release or keep holding Connection 1 according to the case.

**Case 1** (lock released before timeout): release Connection 1 after the waiter is visible. Expect settle `200`, `AwaitingPayment`, `ManualSettleReason == null`, one `PendingBill`, collectible **80,000** on the machine route. Repeat on the operator route. On base `88662ae7` this case MUST RED with `409 session_busy`.

**Case 2** (hold longer than timeout): use a host with **250ms** override. Keep Connection 1 holding after the waiter is visible until the HTTP call returns. Expect `409`, `code == "session_busy"`, status `ManualSettle`, zero `PendingBill`. Then run `SHOW lock_timeout` on connections taken from the same database/pool and assert default `0`, never `250ms`. Bound the HTTP wait with a deadline greater than 250ms and far below 2000ms so a missing timeout cannot hang the suite.

**Case 3** (real concurrent checkpoint + settle):

- Ordering A (deterministic stand-in plus real HTTP): seed `ManualSettle`; Connection 1 holds the row (checkpoint-equivalent lock); start settle; wait until blocked; release; settle succeeds. Separately, `Task.WhenAll` a late `POST /checkpoints` and settle on a `ManualSettle` session.
- Ordering B: `Task.WhenAll` settle and a late checkpoint; also a barrier where Connection 1 holds the row and checkpoint HTTP returns `409 session_busy` immediately (NOWAIT), then settle after release succeeds.
- After both complete: status is not `ManualSettle`; exactly one `PendingBill`; `LastCheckpointUtc` is unchanged by the failed late checkpoint.

**Case 4**: Connection 1 holds the row; `POST /checkpoints` returns `409 session_busy` without waiting ~2000ms. Re-run `Ss14GameCommandConcurrencyTests`, `PcInternetBrief103CompletionTests`, and `Ds13CheckpointRaceIntegrationTests`.

**H7 / S3**: two concurrent settle calls; one `200`; the other `409 not_manual_settle`; then operator confirm; exactly one invoice.

**MI-7**: concurrent backwards checkpoint that commits `Open → ManualSettle` while settle waits on the barrier; after release, settle reads `ManualSettle` and clears `ManualSettleReason`.

### 5. TDD order

1. Add the new test class. Run Case 1 on base. Record RED (`409 session_busy`).
2. Implement options + helper wait path.
3. Re-run targeted tests GREEN.
4. Run `scripts/agent/test.sh all` once at the end.
5. Optional Stage 3 mutant demos MI-1..MI-7: temporary local edits, prove RED, revert. Mutant diffs MUST NOT be committed.

### 6. Stage 3 rebase note

PR #145 edits `StopFromMachineKeyAsync` in the same file. Stage 3 MUST rebase onto `main` after PR #145 merges and MUST NOT edit that method.

---

## Complexity Tracking

No constitution violations. The options object exists because Q3=A requires a test override. A retry loop was rejected by Q1=A.
