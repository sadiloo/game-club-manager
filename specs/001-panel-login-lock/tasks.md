# Panel login lock — tasks (r3 fix round)

Base for r3 fix: `b29da5d`. Staging branch: `cursor/panel-login-lock-r2-staging`.

## r3 fix (2026-12-03 بن GO + review)

| ID | Status | Notes |
|----|--------|-------|
| D1/B1 | done | Per-key async gate + `ReservePinVerifySlot` before hash; ≤5 verifies per cycle |
| D2/B2 | done | `LockedUntilUtc = now + 15m` at 5th failure |
| D3/B3 | done | Gap-only rule; removed `StreakStartedAt` and streak-duration reset |
| D4 | done | Gap from `LastFailureAt`; HTTP + unit edge tests |
| T1 | done | 64 parallel wrong; burst 40+1 right → 429 |
| T2 | done | Spread streak lock until 5th + 15m |
| T3 | done | `retryAfterSeconds` ceil + open at `lockedUntilUtc` |
| B4 | done | `MaxTrackableUsernameLength = 64`; 64 tracked, 65 untracked |
| M1 | done | Known/unknown same 429 shape at 4:59 edge |
| m1 | done | Eviction tie-break ordinal |
| m2 | done | Removed GetState count rewrite |
| m3 | done | Eviction under `_evictionGate` |
| X7 | follow-up | SURVIVED without seam — smoke `register_failure_parallel_smoke_x7_not_killed`; not a behavioral kill (`follow-ups.md`) |
| R-1 | done | `e2e_ss4_fix_r1_stale_version_transfer` 20×: base **0/20** fail, head **0/20** fail (`r-1-e2e-ss4.log`); not reproduced on this gate |
| Q-a | done | `per-test-red-r3.md` |
| Q-b | done | Per-IP limit (`RemoteIpAddress` only; no XFF); same constants/window as username; bounded `_byClientIp`; loopback not tracked |

## Gate

- Server.Tests Release/Debug: **763/763** (+6 IP HTTP + 1 IP unit + X7 smoke rename; R==D)
- PackageRemoval: **59/59**
- Billing: **222/222**
- Kiosk.Core: **228/228**
- Topic: **71/71** (26 tracker + 44 HTTP; X7 smoke excluded from mutant kill count)

## r3b (2026-12-03 بن GO 08:06)

| ID | Status | Notes |
|----|--------|-------|
| Gate before login decision | done | `>64` → dummy hash + 401, no gate |
| Bounded `_keyGates` | done | evicted with entry when idle; never while held/active lock |
| concurrent verify exact | done | 64 parallel → exactly 1 hash after 4 failures |
| Burst ordering | done | `CountdownEvent(40)` then correct PIN |
| X7 smoke | done | Barrier 32×2 waves; not an X7 kill (r3f) |