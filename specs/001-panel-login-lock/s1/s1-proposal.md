# S1 proposal — session row-lock clash (own product track)

## Verdict
**Not a panel-login-lock blocker.** Idle loops on main `0af6267` reproduce `ApiException: Session is being updated.` at a similar rate to head (main 2/200, head 1/200). Per بن R10/S1 ruling (2026-12-08), treat as a separate money/session product track.

## Evidence
| Tree | Condition | N | Fail | Message |
|------|-----------|---|------|---------|
| head (`cursor/panellock-ab`) | A idle | 200 | 1 | `Session is being updated.` |
| main `0af6267` | A idle | 200 | 2 | same (plus one incomplete log line) |
| head | B load | 100 | 18 | same class |
| main | B load | 100 | 20 | same class (unique last-status recount) |

Raw logs: `/tmp/pll-r7-s1/{head,main}-A/` (and `-B` when finished); copied into handoff `s1/`.

## Suspected cause (code reading; no product change in r7)
`KioskFixR2AcceptanceTests` enables `DeadPcBackgroundSweepEnabled` then calls `OnHeartbeatAsync` and `RunDueClosuresAsync` on the same session. Both take `FOR UPDATE NOWAIT` via `LockSessionRowForUpdateAsync`. Concurrent holders → `409 session_busy`.

## Proposed product track (Ask before coding)
1. Own topic (not panel-login-lock): reduce false `session_busy` between dead-PC sweep and heartbeat/manual-settle paths.
2. Options to evaluate (pick one with بن/صادق): serialize sweep vs heartbeat per session; use waiting lock with short timeout instead of NOWAIT for heartbeat; disable background sweep during this acceptance test only if classified TEST after Rule 1 proof that production never hits the clash under real load.
3. Keep asserts exact; do not widen timeouts or skip the test.

## Out of scope for panel-login-lock r7
No edits under `DomainServices` / session / billing in this round without an Ask first.
