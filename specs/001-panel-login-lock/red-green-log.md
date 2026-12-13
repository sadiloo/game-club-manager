# Panel login lock — TDD RED-then-GREEN Log (r6b, AB relaunch)

Every production change in r6b was preceded by a separate RED commit (test-only), executed and recorded RED before implementing the fix in a following commit.

## T-r6b-1 (R1) — Unknown username lock writes no `user.login_*` audit row
- **RED commit**: `30986690225da83b286fac2eb75e429ef59206d8`
- **Test**: `PanelLoginLockTests.unknown_username_locked_writes_no_user_login_audit_row`
- **RED command**: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj -c Release --filter "FullyQualifiedName~unknown_username_locked_writes_no_user_login_audit_row"`
- **RED output**: `Failed! - Failed: 1, Passed: 0, Skipped: 0, Total: 1` — `Assert.Empty() Failure: Collection was not empty (Action = "user.login_locked", DetailsJson = "{\"username\":\"ghost-...\"}", Id = 1)`
- **Classification (Rule 1)**: PRODUCT defect (`OperatorAuthService.cs:162-172` else-branch violated FR-008).
- **FIX commit**: `5a2e2ad467e9255b538f065c622039495ce52237`
- **GREEN output**: `Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1`

## T-r6b-2 (R2) — Client-IP post-eviction capacity check
- **RED commit**: `aedcffbff48889b8accc1019c16f66476665bb67`
- **Tests**: `LoginAttemptTrackerTests.client_ip_cap_full_of_active_locks_returns_not_tracked_capacity_full_and_keeps_oldest_lock`, `LoginAttemptTrackerTests.client_ip_eviction_preserves_oldest_active_lock_and_evicts_oldest_non_locked_entry`
- **RED command**: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj -c Release --filter "FullyQualifiedName~client_ip_cap_full_of_active_locks_returns_not_tracked_capacity_full_and_keeps_oldest_lock|FullyQualifiedName~client_ip_eviction_preserves_oldest_active_lock_and_evicts_oldest_non_locked_entry"`
- **RED output**: `Failed! - Failed: 1, Passed: 1, Skipped: 0, Total: 2` — `Expected: NotTrackedCapacityFull, Actual: Counted`
- **Classification (Rule 1)**: PRODUCT defect (`LoginAttemptTracker.cs:335-338` omitted post-eviction capacity check).
- **FIX commit**: `080dad3e8bedde2613b07c8c241caa8c35fd5ecb`
- **GREEN output**: `Passed! - Failed: 0, Passed: 2, Skipped: 0, Total: 2`

## T-r6b-5 (R5) — Atomic settings PUT and unlock audit-before-clear
- **RED commit**: `493dc3d9d54eb72ba85a5d81a47670018308025c`
- **Tests**: `PanelLoginLockTests.ip_lock_settings_put_save_failure_leaves_db_policy_and_audit_unchanged`, `PanelLoginLockTests.ip_lock_settings_put_persists_settings_and_audit_in_one_save`, `PanelLoginLockTests.unlock_client_ip_audit_failure_leaves_lock_and_audit_unchanged`
- **RED command**: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj -c Release --filter "PanelLoginLock=R6bR5"`
- **RED output**: `Failed! - Failed: 3, Passed: 0, Skipped: 0, Total: 3`
  - `unlock_client_ip_audit_failure_leaves_lock_and_audit_unchanged`: `Expected: True, Actual: False` (tracker cleared before audit save)
  - `ip_lock_settings_put_persists_settings_and_audit_in_one_save`: `Expected: 1, Actual: 2` (two saves instead of one transaction)
  - `ip_lock_settings_put_save_failure_leaves_db_policy_and_audit_unchanged`: `Expected: 20/15/15, Actual: 7/30/45` (in-memory policy mutated before DB commit)
- **Classification (Rule 1)**: PRODUCT defect (ordering violations in `PanelLoginIpLockSettingsService.cs:34-45` and `PanelLoginLockAdminService.cs:48-71`).
- **FIX commit**: `39b27c27155c9a4e2c95243ecfdf5b3329648120`
- **GREEN output**: `Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3`

## T-r6b-7 (R7) — Self-IP unlock allowed for Manager and Owner (BQ1)
- **RED commit**: `289bf1371fd6a6511b6dfd8f71825bd3aeef7bcc`
- **Tests**: `PanelLoginLockTests.manager_can_unlock_own_client_ip_returns_204_clears_lock_and_audits`, `PanelLoginLockTests.owner_can_unlock_own_client_ip_returns_204_clears_lock_and_audits`, `PanelLoginLockTests.manager_cannot_unlock_own_client_ip_returns_403` (updated in place per BQ1 / Clarification 9 with Rule 1 proof: old test line `:1066-1068` asserted un-ruled `403 self_ip_unlock_forbidden`, whereas BQ1 t1301s5128 rules Manager/Owner MAY unlock own IP -> 204)
- **RED command**: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj -c Release --filter "PanelLoginLock=R6bR7"`
- **RED output**: `Failed! - Failed: 3, Passed: 0, Skipped: 0, Total: 3` — all 3 failed with `Expected: NoContent, Actual: Forbidden`
- **Classification (Rule 1)**: PRODUCT defect (`PanelLoginLockAdminService.cs:34-44` `self_ip_unlock_forbidden` violated BQ1 / Clarification 9).
- **FIX commit**: `bdf0dd1a382a482429aad6bbae9a15b7254af091`
- **GREEN output**: `Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3`

## T-r6b-8 (R8) — Unified 429 Persian message with rounded-up minutes and max of both locks (BQ2)
- **RED commit**: `3ae79a9507ea1091e19a48826b6c6ffe5200e7ea`
- **Tests**: `PanelLoginLockTests.account_lock_and_ip_lock_return_identical_persian_429_message_and_no_lock_type_or_count`, `PanelLoginLockTests.lock_429_message_rounds_up_remaining_minutes_with_persian_digits`, `PanelLoginLockTests.both_account_and_ip_locks_active_429_uses_larger_remaining_time`
- **RED command**: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj -c Release --filter "PanelLoginLock=R6bR8"`
- **RED output**: `Failed! - Failed: 3, Passed: 0, Skipped: 0, Total: 3` — all 3 failed with `Expected: "ورود موقتاً امکان‌پذیر نیست. لطفاً ...", Actual: "این حساب به‌خاطر ۵ رمز اشتباه، ۱۵ دقیقه ق..."`
- **Classification (Rule 1)**: PRODUCT defect (`PanelLoginLockPolicy.cs:22-23` and `OperatorAuthService.cs` violated BQ2 / Clarification 10).
- **FIX commit**: `48763486afc023d08d915f6bcb6b4b8954ca326c`
- **Intermediate run**: `Failed: 1, Passed: 2` — `Assert.DoesNotContain("۵", accountMsg!)` at `PanelLoginLockTests.cs:1333` matched `'۵'` inside `"۱۵"` (15 minutes). **Classification (Rule 1)**: TEST defect with proof (spec Clarification 10 requires `۱۵` for 15 minutes; app returned exact expected string `"ورود موقتاً امکان‌پذیر نیست. لطفاً ۱۵ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید."`; wrong test line `:1333` checked bare `"۵"` instead of `"رمز اشتباه"`). Fixed in `82405beec807f5ea7e50665de3fc21abdac8ae62`.
- **GREEN output**: `Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3`

## T-r6b-6 (R6) — Remove public test seams
- **RED commit**: `19cf33652d96c222d9333391a539ca7597f45cd9`
- **Test**: `LoginAttemptTrackerTests.no_public_test_seams_on_tracker_or_ip_policy`
- **RED command**: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj -c Release --filter "FullyQualifiedName~no_public_test_seams_on_tracker_or_ip_policy"`
- **RED output**: `Failed! - Failed: 1, Passed: 0, Skipped: 0, Total: 1` — `Assert.Null() Failure: Expected: null, Actual: Void ResetForTests()`
- **Classification (Rule 1)**: PRODUCT defect (`PanelLoginClientIpPolicy.cs:30` and `LoginAttemptTracker.cs:10` exposed public test seams).
- **FIX commit**: `56530d8e660b49354cce567b77b50c9f14446f31`
- **GREEN output**: `Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1`


## r7 fix round (Phase A; base `9b4239a`)

## T-r7-2 (R2/N1) — capacity-full correct PIN returns 200
- **RED commit**: `2a89fca692af7a7e0f0654430f09ef7d7a74d920`
- **Tests**: `capacity_full_active_locks_real_operator_good_pin_returns_200`, `capacity_full_active_locks_real_operator_wrong_pin_returns_401_and_counts_ip`, `capacity_full_correct_pin_from_locked_ip_returns_429`, `capacity_full_parallel_correct_and_wrong_pins_return_only_200_or_401_never_500`
- **RED command**: `scripts/agent/test.sh ... --filter PanelLoginLock=R7N1`
- **RED output**: `Failed: 3, Passed: 1` — Expected OK Actual Unauthorized; Expected TooManyRequests Actual Unauthorized. Markers `R7N1-MARKER` present.
- **Classification (Rule 1)**: PRODUCT (`OperatorAuthService.cs` NotTrackableCapacityFull dummy-hash path).
- **FIX commit**: `0458213`
- **GREEN output**: `Passed: 5` (incl. capacity_full_unknown_user_verifies_exactly_one_dummy_hash)

## T-r7-3 (R3/N7) — sliding IP window
- **RED commits**: `be941d8`, sharpened `be8302d`
- **Tests**: PanelLoginLock=R7N7 (11 tests)
- **RED output**: `Failed: 8, Passed: 3` on sharpened set (spaced 10/14, 15:00 age-out, age-out-one-by-one, live window, HTTP counterparts).
- **Classification**: PRODUCT (gap rule in `RegisterClientIpFailure`).
- **FIX commit**: `a635f84`
- **GREEN**: `Passed: 11`

## T-r7-4 / T-r7-5 (R4/R5) — RF3 + M28b (mutant-proven)
- **Commit**: `9168a24` (test-only; green by design on fixed tree)
- **Mutant RED/GREEN**: see `run_mutants_r7.py` RF3 / M28b logs

## T-r7-6 (R6/N3) — CARVE-3 rename
- **Commit**: `e10cfa1` (body unchanged)

## T-r7-7 / T-r7-8 (R7/R8)
- **RED**: `983fafb` surface test `Assert.Empty` failed on MaxTrackableUsernameLength
- **CARVE-4**: `22e6c19`
- **FIX**: `8b41dcb` remove members — surface GREEN

## T-r7-9 (R9/O3)
- **RED**: `9800fc5` Failed: 4
- **FIX**: `86f6024` Passed: 4

## T-r7-1 (R1/G1)
- **UNBLOCKED** by amendment 1 + F-2 polling ruling; ui-spec.md in tree; isCurrentClient RED `d93e1be` / fix pending service field

## Clarification 2 amended (بن 2026-12-08 per F1)
- **RED**: `08648b0` — `capacity_full_correct_pin_issues_session_and_does_not_track_username` Failed: 1 (against temporary capacity success → `ThrowInvalidLogin`). Assertion: `Clar2-amended F1: correct PIN at full cap must return 200, got 401`. Markers: `R7CLAR2F1-MARKER body-ran` / `status=401 set_cookie=False`. Log: `/tmp/pll-r7-evidence/clar2f1-red-detailed.log`.
- **GREEN**: existing F1 capacity path restored — Passed: 1 (200 + Set-Cookie + FailureCount 0 + RegisterFailure NotTrackedCapacityFull). Wrong-PIN-at-full-cap still Passed. Log: `/tmp/pll-r7-evidence/clar2f1-green-detailed.log`. Clarification 2 not marked superseded.

## T-r7-10 (R10/S1)
- Loops in progress; see `s1/s1-investigation.md` at handoff
