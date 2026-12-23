# Tasks: Bounded lock wait for manual-settle vs checkpoint (Issue #20)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/nowait-checkpoint-manual-settle`  
**Status**: Stage 3 implemented after `APPROVED: implement 056-nowait-checkpoint-manual-settle`. Stage 2 `ADJ-1`..`ADJ-4` applied.  
**Rule**: TDD RED→GREEN. DDD in `SessionService`. Q1=A / Q2=A / Q3=A. Zero regex/source-text proofs. Zero `Skip=`. Zero flaky sleep-as-synchronization. Controllers untouched.

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`, `factory.Clock`, `factory.ConnectionString`, raw `NpgsqlConnection`, `pg_locks` / `pg_stat_activity` barrier.

**Files (Stage 3 allow-list)**:

- `src/GameClub.Server/Services/DomainServices.cs`
- `src/GameClub.Server/ServerApplication.cs`
- `tests/GameClub.Server.Tests/ManualSettleCheckpointConcurrencyTests.cs` (NEW)
- `specs/056-nowait-checkpoint-manual-settle/**`

---

## Phase 0 — Gate (before any product or test edit)

- [x] T000 Confirm explicit `APPROVED: implement specs/056-nowait-checkpoint-manual-settle` before writing Stage 3 code
- [x] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [x] T002 [P] Confirm **0 open clarify questions** and Q1=A / Q2=A / Q3=A still hold
- [x] T003 [P] Confirm base ancestry; if PR #145 has merged, rebase onto latest `main` before Stage 3 product edits
- [x] T004 [P] Confirm fence never includes controllers, `SessionGameSupport.cs`, `SessionInternetSupport.cs`, `StopFromMachineKeyAsync`, `openapi.json`, `wwwroot/**`, migrations, `PackageRemoval*`

**Checkpoint**: Implement unlocked. No product code until T000.

---

## Phase 1 — RED tests first

> Write these tests FIRST. Case 1 MUST FAIL on pre-fix `FOR UPDATE NOWAIT` with `409 session_busy`.

- [x] T010 Create `ManualSettleCheckpointConcurrencyTests` with `[Collection("server")]`, reset/seed helpers, and the two-connection `FOR UPDATE` barrier (`tests/GameClub.Server.Tests/ManualSettleCheckpointConcurrencyTests.cs`)
- [x] T011 [P] [US1] Case 1 machine route: barrier release before timeout → `POST /api/sessions/{id}/manual-settle` `200`, collectible `80000`, `AwaitingPayment`, one `PendingBill`, `ManualSettleReason == null` (AC-1, MI-1, MI-6)
- [x] T012 [P] [US1] Case 1 operator route: same barrier → `POST /api/operator/sessions/{sessionId}/manual-settle` `200` and the same DB invariants (AC-1, MI-6)
- [x] T013 [US2] Case 2: 250ms test override; hold past timeout → `409 session_busy`, still `ManualSettle`, zero bills, `SHOW lock_timeout` default `0` (AC-5, AC-6, MI-2, MI-3, MI-4). **ADJ-2:** same-connection `SHOW lock_timeout` after commit and timeout rollback.
- [x] T014 [US3] Case 3 Ordering A and B: real concurrent checkpoint + settle; never stuck `ManualSettle`; exactly one `PendingBill` (AC-2, AC-3, MI-5)
- [x] T015 [US3] H7 concurrent settle-only: one `200`, one `409 not_manual_settle`; then confirm → one invoice (AC-3, AC-4, MI-5, MI-7)
- [x] T016 [US3] Backwards checkpoint commits `Open → ManualSettle` while settle waits; after release settle clears `ManualSettleReason` (MI-7). **ADJ-4:** Connection 1 uncommitted `UPDATE` to `ManualSettle` while Connection 2 waits.
- [x] T017 [US4] Case 4: held row + `POST /checkpoints` → `409 session_busy` without waiting the settle timeout (AC-8, FR-012)
- [x] T018 Run T011 on base (or with wait path absent) and record RED `409 session_busy` (AC-9)
- [x] T019 Ban `Skip=`, source-regex proofs, and naked `Task.Delay` synchronizers in the new class (AC-10)

**Checkpoint**: New tests exist. Case 1 is RED on NOWAIT. No product GREEN yet.

---

## Phase 2 — GREEN product change

- [x] T020 Add lock-timeout options with default `2000ms` and reject/replace `<= 0` (`DomainServices.cs`) (FR-004, Q3=A). **ADJ-3:** normalize `<= 0` to `2000ms` and clamp in the lock helper; DB-free unit test.
- [x] T021 Register options/DI in `ServerApplication.cs` (FR-004)
- [x] T022 Inject options into `SessionService`; `ResolveManualSettleAsync` passes the timeout into `ExecuteWithSessionWriteLockAsync` (FR-001, FR-003, FR-014)
- [x] T023 Implement wait path: `SET LOCAL lock_timeout` + `FOR UPDATE`; `null` timeout keeps `FOR UPDATE NOWAIT`; keep `55P03` → `409 session_busy` (`DomainServices.cs`) (FR-002, FR-005, FR-006, Q1=A). **ADJ-1:** `SELECT set_config('lock_timeout', {0}, true)`.
- [x] T024 Leave `PauseAsync`, `ResumeAsync`, `StopAsync`, `RecordCheckpointAsync`, `RecordAcceptedCheckpointsAsync`, `ChangePlayerCountAsync` on the default NOWAIT call (FR-012, Q2=A)
- [x] T025 Keep session load after the lock and keep `ManualSettleReason = null` after bill create (FR-017, MI-7)
- [x] T026 Do not edit controllers, `SessionGameSupport.cs`, `SessionInternetSupport.cs`, `DeadPcMonitor` NOWAIT, or `StopFromMachineKeyAsync` (FR-007, FR-013, FR-018)

**Checkpoint**: Case 1–4 and H7 tests GREEN on the wait path.

---

## Phase 3 — Contract, mutants, full run

- [x] T030 [P] Re-run existing settle HTTP tests: `PoClarificationIntegrationTests` manual-settle facts and `S3OperatorPanelAcceptanceTests.s3_scenario_13_manual_settle_queue_options` (AC-7, FR-008, FR-009)
- [x] T031 [P] Re-run `Ss14GameCommandConcurrencyTests`, `PcInternetBrief103CompletionTests`, `Ds13CheckpointRaceIntegrationTests` (AC-8)
- [x] T032 Stage 3 mutant demos `M1`..`M8`: temporary local edits, prove the mapped behavioural tests RED, revert fully; do not commit mutant diffs
- [x] T033 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj`
- [x] T034 Targeted: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~ManualSettleCheckpointConcurrencyTests"`
- [x] T035 Full run once: `scripts/agent/test.sh all`
- [x] T036 Confirm committed diff stays inside the Stage 3 allow-list; LF-only; zero `Skip=`

**Checkpoint**: Stage 3 done only after T000 and T035 PASS. Stage 1 stops here with tasks unchecked.

---

## Dependencies

- Phase 0 blocks all Stage 3 work
- Phase 1 (RED) blocks Phase 2 (GREEN)
- T011/T012 are the primary RED proof for MI-1 / MI-6
- T013 kills MI-2 / MI-3 / MI-4
- T014/T015 kill MI-5
- T016 kills MI-7
- Phase 3 follows GREEN

## AC / MI mapping

| ID | Tasks |
| --- | --- |
| AC-1 | T011 T012 T022 T023 |
| AC-2 | T014 |
| AC-3 | T014 T015 |
| AC-4 | T015 |
| AC-5 | T013 T023 |
| AC-6 | T013 T023 |
| AC-7 | T011 T012 T030 |
| AC-8 | T017 T024 T026 T031 |
| AC-9 | T010–T019 then T020–T026 |
| AC-10 | T004 T019 T036 |
| MI-1 | T011 T018 |
| MI-2 | T013 |
| MI-3 | T013 |
| MI-4 | T013 |
| MI-5 | T014 T015 |
| MI-6 | T011 T012 |
| MI-7 | T015 T016 T025 |
