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

## r7 additions (review F-1..F-5, QA O2/O4, box-gate notes; not fixed in this round)

| ID | Where | Why not fixed now |
|----|-------|-------------------|
| F-1 | `OperatorAuthService.cs:43` | `now` is read before both gate waits; clock can skew vs failure window. Technical follow-up; out of r7 product scope. |
| F-2 | `PanelLoginIpLockSettingsService.cs:14-18` | Every GET/list/unlock re-applies the DB row to in-memory policy; a GET racing a PUT can re-apply old thresholds. **UI polling AUTHORIZED** (بن 2026-12-08): client-side GET of `client-ips` on open / refresh / 30s / remaining→0 is allowed; no server push. Race note remains a technical follow-up, not a STOP. |
| S1 | `KioskFixR2AcceptanceTests.f1_awaiting_payment…` / `SessionService.LockSessionRowForUpdateAsync` | Row-lock clash `Session is being updated.` reproduces on **main `0af6267`** (idle A: main 2/200, head 1/200). **Not a panel-lock blocker.** Own product track (money/session), high priority — see `s1/s1-proposal.md`. |
| F-3 | `DomainServices.cs:1344` | Seed swallows `42P01` (table missing) silently; hides unapplied migration. Outside allowed paths for r7. |
| F-4 | mutants M49b, M50, M50b | Gate reclaim near-equivalents; optional assert that gate count returns to 0 after N successful distinct-name logins. |
| F-5 | X7 smoke; per-IP gate; IPv6 /64 | X7 is smoke only (بن); per-IP gate serialises one IP behind shared NAT; IPv6 /64 rotation sidesteps per-IP limits — document only. |
| QA O2 | PUT `ip-settings` | Accepts numeric strings (`"5"`); ASP.NET Core default number handling, not a defect; rejecting for one endpoint would diverge from every other endpoint. |
| QA O4 | `GameClubPrefixedTestDatabase.cs:103` | Fallback connection string uses port 55432; only when `GAMECLUB_TEST_DATABASE` is unset. Informational. |
| Box note 1 | `LoginAttemptTracker.cs:149,151,653,655`; `OperatorAuthService.cs:34` | Internal `*ForTests` members in production assemblies — non-blocking; recorded for a later hygiene pass. |
| Box note 3 | AC-5 grep note | Box-gate AC-5 grep note — non-blocking context. |
| Box note 2 | rename | Closed by R6 (CARVE-3). |
| CI installer | WebView2 pin | `windows-2022 installer` red on main `0af6267` too; not this topic. |
| 429 body | `lockedUntilUtc` | QA parked: field does not name the lock type; no change. |
