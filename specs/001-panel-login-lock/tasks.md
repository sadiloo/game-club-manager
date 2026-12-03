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
| X7 | done | Unit parallel fifth-failure lock |
| R-1 | done | `e2e_ss4_fix_r1_stale_version_transfer` 20×: base **0/20** fail, head **0/20** fail (`r-1-e2e-ss4.log`); not reproduced on this gate |
| Q-a | done | `per-test-red-r3.md` |
| Q-b | n/a | No per-IP limiting |

## Gate

- Server.Tests Release/Debug: **752/752** (747 +5, R==D)
- PackageRemoval: **59/59**
- Billing: **222/222**
- Kiosk.Core: **228/228**
- Topic: **60/60** (24 tracker + 36 HTTP)