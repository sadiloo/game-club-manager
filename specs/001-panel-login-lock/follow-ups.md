# Panel login lock — follow-ups

## Mutants (production correctness)

| ID | Intent | Test | Status |
|----|--------|------|--------|
| M9 / M9b | Skip lock throw on right PIN during lock | `right_pin_during_lock_returns_429_and_no_cookie` | **M9b** (compile-safe skip of `AlreadyLocked` branch only) should RED; raw M9 → `BUILD_FAIL` |
| M10 | Force `MayVerify` without `ReservePinVerifySlot` | `locked_attempt_verifies_no_hash` | **Survives** like **X6** — parallel/burst tests assert lock via fifth failure, not slot cap alone (`injectors/X6.diff`) |
| M13 | Skip `user.login_locked` audit append | `login_locked_audit_has_user_id_no_actor_no_pin` | **M13** compile-safe (comment append only) should RED; raw regex → `BUILD_FAIL` |
| **X7** | Remove `lock (entry)` in `RegisterFailure` | SMOKE only (exact asserts; weak kill only) | **بن 16:54:** smoke test `register_failure_parallel_smoke_x7_not_killed` is **not counted as an X7 kill** (mutant may still SURVIVE). Asserts stay exact (count==5, 1×NewlyLocked, 0×Counted, 1×IgnoredWhileLocked). See `X7-BLOCKER.md`. |
| **OWNIPNOCHECK** | Skip `EnsureClientIpNotLockedOrThrow` for any non-null IP | `client_ip_lock_rejects_wrong_and_correct_pin_with_retry_after` | Documented survivor pre-r3g; r3g test REDs this mutant. |

## Production / cap (optional)

- **`LoginAsync` captures `now` before waiting on the per-key gate** — clock skew vs failure window.
- **Eviction vs waiter race near `MaxEntries`** — new key waits while eviction holds `_evictionGate`.
- **Soft `MaxEntries` bound for gates** — entry cap and gate cap share eviction but are checked separately (`G1` survivor proof in handoff `mutants.md`).
