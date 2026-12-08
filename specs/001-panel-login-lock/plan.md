# Panel login lock — plan (r3e)

Base: `64022c5`. Staging: `cursor/panel-login-lock-r2-staging`.

## r3e scope

1. Remove `FailureIncrementSyncForTests`; keep `lock (entry)` in `RegisterFailure`.
2. X7 mutant excluded from kill batch; smoke `register_failure_parallel_smoke_x7_not_killed` with exact asserts (`X7-BLOCKER.md`, `follow-ups.md`).
3. `injectors/X7.diff` in handoff (reference; excluded from `run_mutants.py` kill batch).
4. **Per-IP limit (Q-b):** alongside per-username, keyed by `HttpContext.Connection.RemoteIpAddress` only; constants mirror username (`WrongLimit`, `LockMinutes`, `FailureWindow`, `MaxEntries`); bounded `_byClientIp` with eviction; logic in `LoginAttemptTracker` + `OperatorAuthService`; controller passes IP only.

## Tests (TDD)

| ID | Test |
|----|------|
| a | `distinct_usernames_from_one_client_ip_trip_ip_limit_with_audit` |
| b | `client_ip_lock_does_not_block_other_client_ip` |
| c | `client_ip_success_does_not_reset_other_client_ip_failures` |
| d | `per_username_lock_still_works_when_client_ip_under_its_limit` |
| e | `client_ip_map_bounded_at_max_entries` (unit) |
| hdr | `login_uses_connection_remote_ip_not_x_forwarded_for_header` |

## Mutants (IP)

- IP1: skip client-IP lock check
- IP2: key IP tracker by username
- IP3: success on one IP clears all IP entries
- IP4: unbounded client-IP map

## r3f (2026-12-03 بن 16:54)

- X7 smoke exact asserts restored (r3h); not a kill in batch.
- `run_mutants.py` batch excludes X7; all other mutants must RED.

## r6b (2026-12-08 AB relaunch)

- Merge `origin/main` (`0af6267`) with keep-both resolution in `GameClubWebApplicationFactory.cs` (R3/R10).
- Remove unknown-username `user.login_locked` audit else-branch in `OperatorAuthService` (R1).
- Add post-eviction capacity check in `LoginAttemptTracker.RegisterClientIpFailure` (R2).
- Enforce atomic order of operations in `PanelLoginIpLockSettingsService.UpdateAsync` (stage audit + save in one transaction before `policyState.Apply`) and `PanelLoginLockAdminService.UnlockClientIpAsync` (write audit before `tracker.ClearClientIp`) (R5).
- Remove public test seams `PanelLoginClientIpPolicyState.ResetForTests()` and parameterless `LoginAttemptTracker()` ctor (R6).
- Allow Manager and Owner to unlock their own current client IP per BQ1 / Clarification 9 (R7).
- Implement unified 429 Persian message with rounded-up Persian-digit minutes and max remaining time when both locks apply in `PanelLoginLockPolicy` / `OperatorAuthService` per BQ2 / Clarification 10 (R8).
- Ship role matrix 16/16, mutant killers (K2, E2, E3, M11a, E5, D4, R1–R6), eviction, held-gate, validation, and bootstrap restart tests (R4); ensure trailing newlines (R11) and TDD RED-before-code commits (R12).
