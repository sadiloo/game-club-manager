# Feature Specification: Bounded lock wait for manual-settle vs checkpoint (`056-nowait-checkpoint-manual-settle`)

**Feature Branch**: `cursor/nowait-checkpoint-manual-settle` (git); SpecKit dir `specs/056-nowait-checkpoint-manual-settle`

**Created**: 2026-12-23

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Clarify **Q1=A**, **Q2=A**, **Q3=A** locked (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`). **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test code this push**. Only `develop` writes `APPROVED: implement specs/056-nowait-checkpoint-manual-settle`.

**Input**: GitHub Issue **#20** (`[PR5 QA 5] NOWAIT one-shot: concurrent checkpoint + manual-settle leaves ManualSettle`) — Lane A.

**Base commit (branch root)**: `88662ae7b785551765e19daf2f9061de4387915c` (`main`, Merge PR #147).

**Stage 0 criteria**: `/cursor/stores/bot/briefs/nowait-checkpoint-manual-settle/stage0/REPORT.md` sha256 `878095de5cc64087dd53c68ec949c595b754bb5bfe8bee05e31ea2ac07aecf9b`. Product sources: Issue #20 expected behaviour; `docs/specs/S3-operator-panel.md` in-scope item 7 and scenario 13 (manual-settle queue); Stage 0 AC-1..AC-10. `docs/CONTEXT.md` is unfilled; README Domain through Still open has no extra lock-wait rule.

**Classification (planned Stage 3)**: server concurrency fix. TDD RED→GREEN. DDD: lock/timeout logic in `SessionService` (`DomainServices.cs`) plus minimal options/DI. Thin controllers. Zero EF migrations. Zero OpenAPI / UI / Persian copy changes.

**Standing model authorization:** صادق (`t2184u`, 2026-12-23) authorized running remaining issues on plain Auto.

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/056-nowait-checkpoint-manual-settle/**`

### Stage 3 allow-list (planned; **not implemented this Stage 1 push**)

- `specs/056-nowait-checkpoint-manual-settle/**`
- `src/GameClub.Server/Services/DomainServices.cs` — `SessionService` constructor (options injection only), `ResolveManualSettleAsync`, `ExecuteWithSessionWriteLockAsync`, `LockSessionRowForUpdateAsync`, and a colocated options type if needed. **Do not edit** `StopFromMachineKeyAsync` or `DeadPcMonitor` `FOR UPDATE NOWAIT`.
- `src/GameClub.Server/ServerApplication.cs` — options/DI registration only
- `tests/GameClub.Server.Tests/ManualSettleCheckpointConcurrencyTests.cs` (NEW)

### Strictly forbidden (Stage 3 committed diff)

- `src/GameClub.Server/Controllers/**` (`ApiControllers.cs`, `OperatorControllers.cs`)
- `src/GameClub.Server/Services/SessionGameSupport.cs`, `SessionInternetSupport.cs`, `SessionTransfer.cs`
- `src/GameClub.Server/Operator/**` (`OperatorBillService.cs`, `OperatorBuffetServices.cs`, …)
- `src/GameClub.Server/openapi.json`, `src/GameClub.Server/wwwroot/**`
- EF migrations / `Data/Migrations/**`
- `PackageRemoval*`
- `StopFromMachineKeyAsync` (PR #145 disjoint method)
- Existing tests listed in AC-8 (`Ss14GameCommandConcurrencyTests`, `PcInternetBrief103CompletionTests`, `Ds13CheckpointRaceIntegrationTests`) except that they MUST stay green
- Opening / closing / merging a PR in Stage 1
- Implementation in Stage 1

Temporary uncommitted local fault injection for RED demos is allowed in Stage 3 only, and MUST be fully reverted before the Stage 3 commit.

---

## Goal

On live `main` (`88662ae7`), `SessionService.LockSessionRowForUpdateAsync` always runs `SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE NOWAIT` (`DomainServices.cs:1166–1178`). PostgreSQL raises `55P03` immediately when another transaction holds the row. `ResolveManualSettleAsync` (`:1087–1136`) uses that helper through `ExecuteWithSessionWriteLockAsync` (`:1180–1206`). Both `POST /api/sessions/{id}/manual-settle` (`ApiControllers.cs:127–138`) and `POST /api/operator/sessions/{sessionId}/manual-settle` (`OperatorControllers.cs:334–340`) call `ResolveManualSettleAsync`.

Issue #20 race, confirmed on this SHA:

1. **Ordering A.** A checkpoint path (`RecordCheckpointAsync` `:894–952` or `RecordAcceptedCheckpointsAsync` `:954–995`) takes the row lock first. That happens both when a backwards checkpoint writes `Open → ManualSettle` and when a late checkpoint on an already-`ManualSettle` session holds the lock then throws `409 manual_settle`. Concurrent `ResolveManualSettleAsync` hits `NOWAIT`, gets `409 session_busy`, and the session stays `ManualSettle` until an operator retries. No double bill; recoverable; still wrong.
2. **Ordering B.** Manual-settle holds the lock, creates one `PendingBill` (`AwaitingPayment`, `ManualSettleReason == null`), and commits. A concurrent checkpoint then fails `409 session_busy` or, after commit, `409 closed`. Session is clean.

After Stage 3 (post-GO), `ResolveManualSettleAsync` waits boundedly for the `sessions` row lock. A brief checkpoint lock no longer strands `ManualSettle`. Genuine contention still returns `409 session_busy`. Other `ExecuteWithSessionWriteLockAsync` callers and unrelated `NOWAIT` sites stay one-shot `NOWAIT`.

Worked money example (S3-13 / `PoClarificationIntegrationTests.manual_settle_default_bills_to_last_checkpoint_and_is_audited`): Normal PC started 14:00, last accepted checkpoint 15:00, rejected report → `ManualSettle`; settle with default end bills **80,000** collectible.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `88662ae7b785551765e19daf2f9061de4387915c` (`origin/main` after fetch) |
| Stage 0 sha256 | **PASS** — `878095de5cc64087dd53c68ec949c595b754bb5bfe8bee05e31ea2ac07aecf9b` |
| Feature dir | **PASS** — `specs/056-nowait-checkpoint-manual-settle` |
| Git branch | **PASS** — `cursor/nowait-checkpoint-manual-settle` |
| Spec Kit | **PASS** — `.specify/` present; POSIX scripts; constitution is an unfilled template |
| Feature pointer | **PASS** — no `.specify/feature.json` on this checkout; Stage 1 writes only the named feature dir |
| Goal already met on base? | **NO** — `LockSessionRowForUpdateAsync` is still `FOR UPDATE NOWAIT` for every `SessionService` write |
| Clarify | **PASS** — **0 open**; Q1=A, Q2=A, Q3=A locked |
| Lane A fence | **PASS** — Stage 1 writes specs only |

### Observed `main` (`88662ae7`) ground truth (read-only)

| Claim | Confirmed on `88662ae7` |
| --- | --- |
| Shared lock SQL | `FOR UPDATE NOWAIT` in `LockSessionRowForUpdateAsync` (`DomainServices.cs:1170–1172`) |
| `55P03` map | `PostgresErrors.IsLockNotAvailable` → `ApiException(409, "session_busy", "Session is being updated.")` (`:1174–1176`, `PostgresErrors.cs:78–87`) |
| Helper callers | `PauseAsync` `:798`, `ResumeAsync` `:834`, `StopAsync` `:868`, `RecordCheckpointAsync` `:895`, `RecordAcceptedCheckpointsAsync` `:955`, `ChangePlayerCountAsync` `:998`, `ResolveManualSettleAsync` `:1089` |
| Session load after lock | `ExecuteWithSessionWriteLockAsync` loads the session **after** the row lock (`:1189–1196`) |
| Machine settle 200 body | `{ unroundedPayableToman, roundingToman, collectibleToman }` (`ApiControllers.cs:131–136`) |
| Operator settle 200 body | `bills.GetBillDetailAsync(sessionId)` (`OperatorControllers.cs:338–339`) |
| Error envelope | `{ error, code, message }` (`ApiMiddleware.cs:176–190`) |
| Unrelated NOWAIT | `SessionGameSupport.cs:62`, `SessionInternetSupport.cs:70`, plus `SessionTransfer`, `OperatorBillService`, `OperatorBuffetServices`, `DeadPcMonitor` (`DomainServices.cs:1264`) |
| Options pattern | `Configure<DeadPcSweepOptions>` / `Configure<KioskOptions>` in `ServerApplication.cs:160–161`; `SessionService` is `AddScoped` (`:169`) |
| Test host DB | `GameClubWebApplicationFactory.ConnectionString`; `[Collection("server")]` disables parallelization |
| Existing settle HTTP | `PoClarificationIntegrationTests`, `S3OperatorPanelAcceptanceTests.s3_scenario_13_manual_settle_queue_options` |
| Existing NOWAIT asserts | `Ss14GameCommandConcurrencyTests.cs:68`, `PcInternetBrief103CompletionTests.cs:251` |
| PR #145 overlap | Same file `DomainServices.cs`; Issue #20 methods ~220 lines from `StopFromMachineKeyAsync` (`:859–862`) |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Brief checkpoint lock no longer strands ManualSettle (Priority: P1)

An operator (or machine-key client) resolves a `ManualSettle` PC session while a checkpoint transaction still holds the `sessions` row. Manual-settle waits until that lock is released, then creates exactly one pending bill and leaves `AwaitingPayment`.

**Why this priority**: This is Issue #20. Today the operator must retry.

**Independent Test**: Deterministic two-connection PostgreSQL lock barrier (Case 1) on both HTTP routes.

**Acceptance Scenarios**:

1. **Given** a Normal PC session in `ManualSettle` after start 14:00, accepted checkpoint 15:00, rejected backwards report, and Connection 1 holding `SELECT "Id" FROM sessions WHERE "Id" = @id FOR UPDATE`, **When** Connection 1 releases the lock before `lock_timeout` and `POST /api/sessions/{id}/manual-settle` runs, **Then** the response is `200` with the existing money envelope, status is `AwaitingPayment`, `ManualSettleReason` is null, and exactly one `PendingBill` exists (S3-13 option (a): collectible **80,000**).
2. **Given** the same barrier, **When** `POST /api/operator/sessions/{sessionId}/manual-settle` runs, **Then** the response is `200` with the existing bill-detail envelope and the same DB invariants.

---

### User Story 2 — Genuine contention still returns 409 session_busy (Priority: P1)

If another connection holds the row longer than the bounded wait, manual-settle fails cleanly. The session stays `ManualSettle`. No pending bill is created. The pooled connection is not left with a sticky `lock_timeout`.

**Why this priority**: Unbounded `FOR UPDATE` would hang workers. The HTTP contract already uses `session_busy`.

**Independent Test**: Case 2 barrier with a short test timeout (example **250ms**).

**Acceptance Scenarios**:

1. **Given** Connection 1 holds the row lock past the test `lock_timeout`, **When** either manual-settle route runs, **Then** HTTP `409`, `code == "session_busy"`, status stays `ManualSettle`, zero `PendingBill` rows, and a subsequent `SHOW lock_timeout` on pooled connections returns the server default (`0`), not the test override.

---

### User Story 3 — Concurrent checkpoint and settle never double-bill or stick (Priority: P1)

Real concurrent checkpoint + manual-settle, both orderings, plus concurrent settle-only (H7) and later confirm (S3), keep a single pending bill / invoice.

**Why this priority**: Ledger invariant. Issue #20 states there is no double bill today; the fix MUST keep that.

**Independent Test**: Case 3 real concurrent HTTP race, both orderings; H7; confirm.

**Acceptance Scenarios**:

1. **Given** a `ManualSettle` session, **When** `RecordCheckpointAsync` and `ResolveManualSettleAsync` run concurrently (both orderings), **Then** the session is never left in `ManualSettle` after both complete, exactly one `PendingBill` exists, and zero duplicate bills exist.
2. **Given** two concurrent `ResolveManualSettleAsync` calls on the same `ManualSettle` session, **When** both finish, **Then** exactly one returns `200` and the other returns `409 not_manual_settle` after waiting for the first commit; subsequent `POST /api/operator/sessions/{sessionId}/bill/confirm` produces exactly one invoice.

---

### User Story 4 — Other session writes keep fast NOWAIT (Priority: P2)

Checkpoint, pause, resume, stop, player-count, game, and internet paths keep one-shot `NOWAIT` and still return `409 session_busy` when the row is locked.

**Why this priority**: Q2=A. Changing those paths would alter unrelated concurrency tests.

**Independent Test**: Case 4 lock barrier against `POST /api/sessions/{id}/checkpoints` plus existing SS-14 / PC-internet concurrency tests.

**Acceptance Scenarios**:

1. **Given** Connection 1 holds the `sessions` row, **When** `POST /api/sessions/{id}/checkpoints` runs, **Then** it returns `409 session_busy` without waiting for the manual-settle timeout.
2. **Given** the same lock, **When** existing `Ss14GameCommandConcurrencyTests` and `PcInternetBrief103CompletionTests` run, **Then** they stay green and `SessionGameSupport.cs` / `SessionInternetSupport.cs` are unedited.

---

### Edge Cases

- Late checkpoint on an already-`ManualSettle` session still takes the write lock, then throws `409 manual_settle`. Concurrent settle MUST wait, then succeed.
- Backwards checkpoint committing `Open → ManualSettle` while settle is in flight: settle waits, then sees `ManualSettle` and resolves.
- Settle that starts while the session is still `Open` still returns `409 not_manual_settle`. This lane does not invent a wait-until-ManualSettle retry.
- `SET LOCAL lock_timeout` MUST reset at transaction end. Session-level `SET lock_timeout` is forbidden (MI-4).
- `lock_timeout` expiry raises PostgreSQL `55P03`, the same SQLSTATE as `NOWAIT`. Mapping MUST stay `409 session_busy` (MI-3).
- Session row MUST still be read **after** the lock (MI-7).
- `Closed` sessions still return `409 closed` from `ExecuteWithSessionWriteLockAsync`.
- Invalid `endAt` still returns `400 future_end` / `400 before_checkpoint`. Missing session still returns `404 not_found`.
- Execution strategy MUST keep converting `55P03` to `ApiException` inside the lock helper so a timeout is not retried as a transient fault.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `ResolveManualSettleAsync` MUST wait boundedly for the `sessions."Id"` row lock instead of failing one-shot on `55P03` (AC-1, Q1=A, Q2=A).
- **FR-002**: The wait MUST use transaction-scoped `SET LOCAL lock_timeout` plus `SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE` (no `NOWAIT`) on the manual-settle path only (Q1=A).
- **FR-003**: `ExecuteWithSessionWriteLockAsync` MUST accept `TimeSpan? lockWaitTimeout`. `null` MUST keep today's `FOR UPDATE NOWAIT`. Only `ResolveManualSettleAsync` MUST pass a non-null timeout (Q2=A).
- **FR-004**: Production default timeout MUST be **2000ms**. Tests MUST be able to override it through options/DI (example **200ms–500ms**, plan uses **250ms**) (Q3=A).
- **FR-005**: When the bounded wait expires, PostgreSQL `55P03` MUST map to HTTP `409` and code `session_busy`. The session MUST stay `ManualSettle`. Zero `PendingBill` rows MUST be created (AC-5, MI-3).
- **FR-006**: `SET LOCAL` MUST be used. Session-level `SET lock_timeout` MUST NOT be used. After the transaction ends, pooled connections MUST NOT keep the override (`SHOW lock_timeout` returns default `0`) (AC-6, MI-4).
- **FR-007**: Both `POST /api/sessions/{id}/manual-settle` and `POST /api/operator/sessions/{sessionId}/manual-settle` MUST receive the bounded wait, because both call `ResolveManualSettleAsync` (AC-7, MI-6). Controllers MUST stay thin.
- **FR-008**: Successful settle MUST keep existing 200 envelopes: machine route `{ unroundedPayableToman, roundingToman, collectibleToman }`; operator route bill-detail body. Status MUST become `AwaitingPayment` with `ManualSettleReason == null` and exactly one `PendingBill` (AC-1, AC-7).
- **FR-009**: Existing error contracts MUST stay: `400 future_end`, `400 before_checkpoint`, `404 not_found`, `409 not_manual_settle`, `409 closed`, `409 session_busy`. Checkpoint on `ManualSettle` MUST stay `409 manual_settle`. Zero `openapi.json` edits (AC-7).
- **FR-010**: Concurrent checkpoint + settle (both orderings), concurrent settle-only (H7), and subsequent confirm (S3) MUST never create more than one `PendingBill`, more than one `Invoice`, or duplicate `session.manual_settle_resolve` ledger effects (AC-2, AC-3, AC-4).
- **FR-011**: After a successful concurrent settle, the session MUST NOT linger in `ManualSettle` (AC-1, AC-2, Issue #20).
- **FR-012**: `PauseAsync`, `ResumeAsync`, `StopAsync`, `RecordCheckpointAsync`, `RecordAcceptedCheckpointsAsync`, and `ChangePlayerCountAsync` MUST keep `FOR UPDATE NOWAIT` (Q2=A). `ResumeAsync` and `RecordAcceptedCheckpointsAsync` are live helper callers even though the Q2 parenthetical omitted their names; Q2=A still limits the wait to `ResolveManualSettleAsync` ONLY.
- **FR-013**: `SessionGameSupport.cs`, `SessionInternetSupport.cs`, `SessionTransfer.cs`, `OperatorBuffetServices.cs`, `OperatorBillService.cs`, and `DeadPcMonitor` MUST remain untouched. Existing `Ss14GameCommandConcurrencyTests`, `PcInternetBrief103CompletionTests`, and `Ds13CheckpointRaceIntegrationTests` MUST stay green (AC-8).
- **FR-014**: Lock, timeout, and `55P03` mapping MUST live in `SessionService`. Controllers MUST only call `ResolveManualSettleAsync` (AC-9).
- **FR-015**: Stage 3 MUST add behavioural PostgreSQL tests in `ManualSettleCheckpointConcurrencyTests.cs` covering AC-1..AC-10 and MI-1..MI-7. Tests MUST be RED on base `88662ae7` for the Case 1 barrier (today `409 session_busy`). Zero source-regex killers. Zero `Skip=`. Zero flaky sleep-as-synchronization; the barrier MUST observe `pg_stat_activity` / `pg_locks` (or an equivalent bounded latch) before releasing Connection 1 (AC-9, AC-10).
- **FR-016**: Stage 3 MUST make zero migrations, zero `wwwroot/**` edits, zero Persian copy edits, LF-only line endings (AC-10).
- **FR-017**: `ExecuteWithSessionWriteLockAsync` MUST keep loading the session after the row lock. `ResolveManualSettleAsync` MUST keep clearing `ManualSettleReason` only after that locked read (MI-5, MI-7).
- **FR-018**: Stage 3 MUST NOT edit `StopFromMachineKeyAsync`. Stage 3 SHOULD rebase onto `main` after PR #145 merges, because both touch disjoint methods of `DomainServices.cs`.

### Key Entities

- **PlaySession**: `Status` (`Open` / `ManualSettle` / `AwaitingPayment` / `Closed`), `ManualSettleReason`, `LastCheckpointUtc`.
- **PendingBill**: one row per settled session; `AwaitingPayment`.
- **Invoice**: created only on later confirm; at most one per session in these races.
- **Checkpoint**: accepted PC timestamps; a backwards report sets `ManualSettle` / `rejected_checkpoint`.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Case 1 barrier: both manual-settle routes return `200`, one `PendingBill`, `AwaitingPayment`, `ManualSettleReason == null` (AC-1, MI-1, MI-6).
- **SC-002**: Case 2 barrier: both routes return `409 session_busy` within a bounded deadline; session stays `ManualSettle`; zero bills; `SHOW lock_timeout` is default `0` (AC-5, AC-6, MI-2, MI-3, MI-4).
- **SC-003**: Case 3 concurrent checkpoint + settle, both orderings: never stuck `ManualSettle`; exactly one `PendingBill` (AC-2, AC-3, MI-5).
- **SC-004**: H7 + confirm: one `200`, one `409 not_manual_settle`, one invoice (AC-3, AC-4, MI-5, MI-7).
- **SC-005**: Case 4: checkpoint / game / internet NOWAIT behaviour unchanged; AC-8 tests green (AC-8, FR-012).
- **SC-006**: Existing settle validation (`400` / `404` / `409 not_manual_settle` / `409 closed`) and 200 envelopes unchanged (AC-7).
- **SC-007**: Stage 3 fence holds: no controller, OpenAPI, UI, migration, `PackageRemoval*`, `SessionGameSupport`, `SessionInternetSupport`, or `StopFromMachineKeyAsync` edits (AC-10).

---

## Clarifications

### `/speckit.clarify` — 2026-12-23 (resolved)

**Standing model authorization:** صادق (`t2184u`, 2026-12-23) authorized running remaining issues on plain Auto.

**`Q1 = A` (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`):** Transaction-scoped `SET LOCAL lock_timeout` + `SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE` (PostgreSQL `55P03` mapped to `409 session_busy`; zero pool leak).

**`Q2 = A` (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`):** Bounded wait applied to `ResolveManualSettleAsync` ONLY (via `TimeSpan? lockWaitTimeout` on `ExecuteWithSessionWriteLockAsync`), keeping all other `ExecuteWithSessionWriteLockAsync` callers (`RecordCheckpointAsync`, `PauseAsync`, `StopAsync`, `ChangePlayerCountAsync`) and unrelated `NOWAIT` call sites (`SessionGameSupport.cs`, `SessionInternetSupport.cs`) on fast `NOWAIT` untouched.

**`Q3 = A` (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`):** Default `2000ms` (`2s`) in production, overridable via options/DI in tests (e.g., `200ms–500ms`) for fast deterministic timeout verification.

No remaining `[NEEDS CLARIFICATION]` markers. No open BUSINESS / TECHNICAL / PERSIAN UI COPY questions. See `clarify-questions.md`.

---

## Assumptions

1. PostgreSQL `lock_timeout` expiry and `NOWAIT` both raise SQLSTATE `55P03` (`lock_not_available`), which `PostgresErrors.IsLockNotAvailable` already detects.
2. `SET LOCAL` lasts until the current transaction ends and does not survive commit/rollback on a pooled Npgsql connection.
3. Tests can open a second Npgsql connection with `GameClubWebApplicationFactory.ConnectionString` without editing the factory, and can override options with `WithWebHostBuilder`.
4. `2000ms` is long enough for a normal checkpoint transaction and short enough to bound a stuck locker.
5. S3-13 money figures (Normal PC 14:00–15:00 → **80,000**) remain the settle worked example.
6. PR #145 may still be unmerged during Stage 1; Stage 3 rebases after that merge.

---

## Stage 0 acceptance criteria (copied for mapping)

- **AC-1** Ordering A: settle waits, then resolves to `AwaitingPayment`, `ManualSettleReason == null`, exactly one `PendingBill`, on both HTTP routes.
- **AC-2** Ordering B: settle completes `200`; checkpoint fails `409` (`closed` or `session_busy`) without corrupting bill, status, or `LastCheckpointUtc`.
- **AC-3** Never more than one `PendingBill`, one `Invoice`, or duplicate resolve ledger rows under checkpoint+settle, H7, and S3 confirm.
- **AC-4** Concurrent settle-only: one `200`, second `409 not_manual_settle` after wait; confirm yields one invoice.
- **AC-5** Bounded wait; genuine contention returns `409 session_busy`.
- **AC-6** Single-row lock; `SET LOCAL` does not leak to the pool.
- **AC-7** Exact existing HTTP contracts; zero OpenAPI changes.
- **AC-8** Unrelated NOWAIT paths and named existing tests untouched / green.
- **AC-9** Logic in `SessionService`; RED-first deterministic two-connection barrier.
- **AC-10** Zero migrations / UI / Persian / `Skip=` / source-regex killers; LF-only.

## Candidate mutants (Stage 0)

- **MI-1** Revert settle to `FOR UPDATE NOWAIT` → Case 1 fails `409 session_busy`.
- **MI-2** Remove `lock_timeout` / unbounded wait → Case 2 does not return `session_busy` within the deadline.
- **MI-3** Let raw `55P03` escape as `500` → Case 2 asserts `409` + `session_busy`.
- **MI-4** Session-level `SET lock_timeout` → `SHOW lock_timeout` after commit is not default `0`.
- **MI-5** Drop `FOR UPDATE` → H7 / Case 3 produce duplicate bills or two `200`s.
- **MI-6** Fix only one HTTP route → the other route fails Case 1.
- **MI-7** Read session before the lock or skip `ManualSettleReason = null` → concurrent backwards-checkpoint-then-settle and H7 fail.
