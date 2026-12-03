# ServerRestartBillingParity `short_restart_preserves_console_and_pc_session_charges` — root cause (r2)

## 20× results (Release, unique `GAMECLUB_TEST_DATABASE` on port 55432)

| Tree | Pass | Fail |
|------|------|------|
| Base `8c188639` | 20 | 0 |
| Head (post git-am) | 20 | 0 |

Artifacts: `parity-20x-base.txt`, `parity-20x-head.txt` in handoff.

## Failure mode observed historically

Intermittent **HTTP 404** on `GET /api/operator/sessions/{sessionId}/bill` after the simulated host restart branch, with API body `not_found` / session not found (see `OperatorBillService.cs` throw at ~line 500).

## Timeline (restarted path)

1. First `GameClubWebApplicationFactory`: seed DB, start console + PC sessions, checkpoint, dispose factory.
2. Second factory with `PreserveDatabaseOnBootstrap = true`: same connection string, resume checkpoints, stop sessions, bill.
3. `FinishAndBillAsync` calls `GetFromJsonAsync` on `/api/operator/sessions/{id}/bill` — **404** when session row is missing.

## Root cause (Rule 1 — TEST infrastructure)

| Question | Answer |
|----------|--------|
| Endpoint | `GET /api/operator/sessions/{sessionId}/bill` (`OperatorControllers.cs` ~192) |
| Why 404 | `GetBillDetailAsync` → session not in DB (`OperatorBillService.cs` ~500) |
| Why missing session | First factory `Dispose` runs `GameClubPrefixedTestDatabase.Dispose`, which **drops** the dedicated DB when the factory created it via `EnsureInitialized()` (no stable `GAMECLUB_TEST_DATABASE` name). Second factory then connects to an empty or different database. |
| Head-only? | **No** — same code on base `8c188639`; with pinned env DB, base and head both **20/20 pass**. |
| App charges correct? | Yes — when the DB survives the first host, bills match (test assertion passes). |

**Classification:** **TEST** (harness / DB lifecycle when `GAMECLUB_TEST_DATABASE` is unset or concurrent suites clash), **not** an income-11a product defect. **No product fix** in this round (per brief: full-suite flake with explicit 55432 DB is environmental).

## Evidence files

- `tests/GameClub.Server.Tests/GameClubPrefixedTestDatabase.cs` lines 61–75 (DROP on dispose), 106–130 (stable name when env set).
- `tests/GameClub.Server.Tests/ServerRestartBillingParityTests.cs` lines 48–81 (two-factory restart).