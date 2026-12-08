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
| X7 | follow-up | smoke test present; exact asserts; not a kill count (`follow-ups.md`; mutant SURVIVES — weak kill only) |
| R-1 | done | `e2e_ss4_fix_r1_stale_version_transfer` 20×: base **0/20** fail, head **0/20** fail (`r-1-e2e-ss4.log`); not reproduced on this gate |
| Q-a | done | `per-test-red-r3.md` |
| Q-b | done | Per-IP limit (`RemoteIpAddress` only; no XFF); same constants/window as username; bounded `_byClientIp`; loopback not tracked |

## Gate

- Server.Tests Release/Debug: **764/764** (+OWNIP killer HTTP; R==D)
- PackageRemoval: **59/59**
- Billing: **222/222**
- Kiosk.Core: **228/228**
- Topic: **72/72** (26 tracker + 45 HTTP panel lock; X7 smoke not a kill)

## r3b (2026-12-03 بن GO 08:06)

| ID | Status | Notes |
|----|--------|-------|
| Gate before login decision | done | `>64` → dummy hash + 401, no gate |
| Bounded `_keyGates` | done | evicted with entry when idle; never while held/active lock |
| concurrent verify exact | done | 64 parallel → exactly 1 hash after 4 failures |
| Burst ordering | done | `CountdownEvent(40)` then correct PIN |
| X7 smoke | done | 32 waves × 2 threads; exact asserts; not counted as kill (بن 16:54) |

## r6b fix round (2026-12-08 AB relaunch)

| ID | Req | Status | Notes |
|----|-----|--------|-------|
| T-r6b-1 | R1 | done | RED test + remove unknown-username `user.login_locked` audit branch in `OperatorAuthService` |
| T-r6b-2 | R2 | done | RED tests + post-eviction capacity check in `LoginAttemptTracker.RegisterClientIpFailure` |
| T-r6b-3 | R3 | done | Resolve merge conflict in `GameClubWebApplicationFactory.cs` (see T-r6b-10) |
| T-r6b-4 | R4 | done | Ship role matrix 16/16, mutant killers (K2, E2, E3, M11a, E5, D4, R1–R6), eviction, held-gate, validation, restart tests |
| T-r6b-5 | R5 | done | RED failure-injection tests + atomic settings PUT (stage+save before memory apply) and unlock (audit before tracker clear) |
| T-r6b-6 | R6 | done | RED seam test + remove public `ResetForTests()` and parameterless `LoginAttemptTracker()` ctor |
| T-r6b-7 | R7 | done | RED self-IP unlock tests + remove `self_ip_unlock_forbidden` block (BQ1 / Clarification 9) |
| T-r6b-8 | R8 | done | RED literal Persian 429 tests + unified message, ceil minutes, Persian digits, max of both locks (BQ2 / Clarification 10) |
| T-r6b-9 | R9 | done | Spec Clarifications 8–10, FR-003 fix, FR-011..FR-014, plan.md & tasks.md additions only |
| T-r6b-10 | R10 | done | Normal merge commit of `origin/main` `0af6267` with keep-both factory resolution |
| T-r6b-11 | R11 | done | Final trailing newlines on all files touched vs `0af6267` |
| T-r6b-12 | R12 | done | Separate RED commit before every production change; `run_mutants_r6b.py`, `mutants.md`, `red-green-log.md` |

## r7 fix round (2026-12-08; base `9b4239a`; Phase A backend first; Phase B UI blocked)

| ID | Req | Status | RED commit | Notes |
|----|-----|--------|------------|-------|
| T-r7-1 | R1/G1 | BLOCKED | — | Panel UI; waits on Ui/Ux amendment + `ui-spec.md` sha256. Do not touch `wwwroot/**`. |
| T-r7-2 | R2/N1 | pending | (fill) | Capacity-full correct PIN → 200; CARVE-1 rename/assert; wrong PIN still 401 + IP counted |
| T-r7-3 | R3/N7 | pending | (fill) | Sliding IP window; 7 boundary tests RED then GREEN; username gap unchanged |
| T-r7-4 | R4/N2 | pending | (fill) | Distinct-names RF3 killer; CARVE-2 rename of `:919` test |
| T-r7-5 | R5/N6 | pending | (fill) | IP eviction ordinal tie-break (M28b) |
| T-r7-6 | R6/N3 | pending | (fill) | CARVE-3 rename `manager_cannot_unlock_own_client_ip_returns_403` |
| T-r7-7 | R7/N4 | pending | (fill) | Remove `MaxTrackableUsernameLength`; CARVE-4 |
| T-r7-8 | R8/N5 | pending | (fill) | Remove `RegisterClientIpSuccess`; surface test with R7 |
| T-r7-9 | R9/O3 | pending | (fill) | IPv4-mapped IPv6 → IPv4 in `NormalizeClientIp` |
| T-r7-10 | R10/S1 | pending | — | 200+100 loops head vs main; `s1/s1-investigation.md` |
| T-r7-11 | R11 | pending | — | Spec/plan/tasks/follow-ups additions only (this section) |
| T-r7-12 | R12 | pending | — | `run_mutants_r7.py` + RED/GREEN logs; update `mutants.md` / `red-green-log.md` |
| T-r7-13 | R13 | pending | — | Final newlines, `git diff --check`, gitleaks on new commits |
