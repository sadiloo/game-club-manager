# S1 investigation — `KioskFixR2AcceptanceTests.f1_awaiting_payment_with_reason_resolves_via_manual_settle_action`

## Observation (QA r3)
- Full Release suite on `9b4239a`: 1/919 failed with `ApiException: Session is being updated.` (`session_busy` / `FOR UPDATE NOWAIT`).
- Stack: `SessionService.LockSessionRowForUpdateAsync` at `DomainServices.cs:1065-1076`, invoked from `OnHeartbeatAsync` in the test (`KioskFixR2AcceptanceTests.cs:172-173`).
- 8/8 isolated reruns green; CI ubuntu net10 green on the same SHA; box load average ~13.3.

## Method (r7)
- Local Postgres `localhost:55432`, unique `gameclub_test_pll_s1_*` per run, dropped after.
- Serial under `flock /tmp/gate-heavy.lock`, Release, `dotnet test --no-build`.
- Side poller of `pg_stat_activity` / `pg_locks` per run (diagnostic only; not committed product code).
- Trees: **head** = this branch tip; **main** = worktree at `0af6267`.

## Counts (filled from `/tmp/pll-r7-s1/*/FINAL.txt`)

| Condition | Tree | N | Pass | Fail | Distinct messages |
|-----------|------|---|------|------|-------------------|
| A idle | head | 200 | 199 | 1 | `ApiException : Session is being updated.` (run 99) |
| A idle | main `0af6267` | 200 | 198 | 2 | `ApiException : Session is being updated.` (run 66); one other incomplete Error Message (run 33) |
| B load (`nproc` busy loops) | head | 100 | 82 | 18 | `Session is being updated.` |
| B load | main `0af6267` | 100 | 80 | 20 | same class (unique last-status recount; FINAL.txt was inflated by resume double-count) |
| Full suite Release (C) | head | 1 | (pending handoff) | (pending) | |
| Full suite Debug (C) | head | 1 | (pending handoff) | (pending) | |

### Load A classification (idle)
Main reproduces at a **similar or higher** rate (2/200 vs head 1/200). Per بن ruling for R10/S1 this is **not a panel-lock blocker**. Track as its own product/money-session issue with `s1-proposal.md`.

## Code-reading root-cause hypothesis
1. The test sets `factory.DeadPcBackgroundSweepEnabled = true` (`KioskFixR2AcceptanceTests.cs:157`).
2. `GameClubWebApplicationFactory` documents that when true, the hosted dead-PC sweep timer runs (`GameClubWebApplicationFactory.cs:43-47`).
3. The test then calls `KioskCheckpointCoordinator.OnHeartbeatAsync` (`:172-173`) and later `IDeadPcMonitor.RunDueClosuresAsync` (`:175`) on the **same** session row.
4. Both paths take `LockSessionRowForUpdateAsync` (`DomainServices.cs:1065-1076`, `FOR UPDATE NOWAIT`). If the background sweep holds the row lock while heartbeat runs (or the reverse), Postgres raises lock_not_available → `409 session_busy`.
5. Panel-login-lock delta does not touch session/kiosk/money code; any clash is environmental/concurrency with the enabled sweep.

## Rule 1 classification (pending loop evidence)
- If main reproduces at a similar rate → **not a panel-lock blocker**; record as its own product track (money/session path, high priority) with both counts; deliver `s1-proposal.md`.
- If head-only → **product blocker for this topic** (still no in-scope fix without Ask first for DomainServices/SessionService).
- Zero failures in N runs is **not** proof of a test defect.

## Raw logs
Handoff copies: `s1/head-A/`, `s1/main-A/`, `s1/head-B/`, `s1/main-B/` (FINAL.txt, failures.txt, progress.txt, sample fail logs).
