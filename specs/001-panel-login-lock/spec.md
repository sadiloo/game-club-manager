# Feature Specification: Panel login lock (server slice)

**Feature Branch**: `001-panel-login-lock` (implementation lands on `cursor/panel-login-lock-r2-staging`)

**Created**: 2026-12-03

**Status**: Approved — بن-approved; coordinator implement token issued

**Product requirements reference**: `docs/specs/panel-login-lock.md` (to be added with implementation). Normative brief: *panel-login-lock-brief.md* (KERNEL v4). MVP API tables: `step-mvp-b-installer-brief-final.md` §0.6; `step-mvp-c-remote-brief-final.md` §C.2.

**Input**: Manager-panel accounts lock for 15 minutes after 5 consecutive wrong PINs within a 5-minute failure window; managers and the owner can unlock early; list users exposes lock state.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Brute-force PIN protection (Priority: P1)

An operator (or anyone) guessing PINs on `POST /api/operator/auth/login` hits a hard stop after five consecutive wrong attempts that fall inside a rolling 5-minute window between failures.

**Why this priority**: ACL-08 and owner rulings N-2 / N-10; main currently allows unlimited 401s.

**Independent Test**: HTTP login tests with `TestMutableClock` and real user hashes — no panel UI.

**Acceptance Scenarios**:

1. **Given** four wrong PINs inside the window, **When** the correct PIN is submitted, **Then** login succeeds (200) and the failure count resets.
2. **Given** five wrong PINs inside the window, **When** the fifth wrong PIN is submitted, **Then** response is 429 `login_locked` with interim Persian `message`, `retryAfterSeconds`, and `lockedUntilUtc` (no `Retry-After` header).
3. **Given** an active lock, **When** the correct PIN is submitted, **Then** response is still 429 `login_locked` and no session cookie is set.
4. **Given** a lock set at time T, **When** clock reaches T+14:59, **Then** still locked; at T+15:00, **Then** login with correct PIN succeeds and count is cleared.

---

### User Story 2 — Key scope and separation (Priority: P1)

Lock state is keyed by the username string exactly as received (ordinal, case-sensitive, no trim). Kiosk setup lock is unrelated.

**Why this priority**: Prevents locking the real `manager` account via `MANAGER` attempts; aligns with `OperatorAuthService` lookup.

**Independent Test**: Tracker unit tests + login tests with variant usernames.

**Acceptance Scenarios**:

1. **Given** five failures for `MANAGER`, **When** logging in as `manager` with the correct PIN, **Then** login succeeds (real account not locked).
2. **Given** unknown or inactive usernames, **When** five wrong PINs inside the window, **Then** same 429 shape as for known users.
3. **Given** an existing session cookie, **When** the account becomes locked, **Then** the cookie remains valid for subsequent API calls.

---

### User Story 3 — Manager / owner unlock (Priority: P1)

A manager or owner clears a lock via `POST /api/operator/users/{id}/unlock` so the user can log in immediately.

**Why this priority**: N-10; completes ACL-08 “can unlock early”.

**Independent Test**: HTTP unlock + login tests; audit assertions.

**Acceptance Scenarios**:

1. **Given** a locked operator, **When** a manager unlocks and the operator logs in with the correct PIN, **Then** 200 immediately.
2. **Given** caller is operator or anonymous, **When** unlock is attempted, **Then** 403 or 401 and lock unchanged.
3. **Given** caller unlocks their own user id, **When** POST unlock, **Then** 403 `self_unlock_forbidden`.
4. **Given** target is not locked, **When** POST unlock, **Then** 204 with audit `user.unlock_noop`.
5. **Given** unlock cleared the lock, **When** five more wrong PINs inside a fresh window, **Then** account locks again.

---

### User Story 4 — Users list and audit (Priority: P2)

The panel API lists lock state and records lock transitions without leaking secrets.

**Acceptance Scenarios**:

1. **Given** a locked user, **When** `GET /api/operator/users`, **Then** entry includes `isLocked: true` and `lockedUntilUtc` (ISO-8601 UTC).
2. **Given** lock transition for an existing active user, **When** the fifth failure triggers lock, **Then** exactly one `user.login_locked` audit row (no actor, no PIN).
3. **Given** failed attempts or unknown names, **When** attempts continue, **Then** no per-attempt audit rows.

---

### Edge Cases

- Failure at exactly `lastFailureAt + 5:00` restarts count at 1 (does not lock on the prior four).
- Failure at `lastFailureAt + 4:59` continues the streak (fifth inside window locks).
- Three failures then one 15 minutes later does **not** lock.
- Failures during an active lock do not extend `lockedUntil` or refresh `lastFailureAt`.
- Tracker holds at most 10,000 names; evicts oldest non-locked entry; never evicts an active lock; if all entries are actively locked, new names are not tracked (no throw).
- Server restart clears all lock state **by design** (break-glass).
- After gap ≥ `FailureWindow`, the next failure counts as 1; four more inside the new window lock.

---

## Requirements *(mandatory)*

### Functional Requirements

Functional requirements map 1:1 to brief rules R1–R10.

- **FR-001 (R1)**: Singleton `LoginAttemptTracker` in `src/GameClub.Server/Operator/LoginAttemptTracker.cs` counts per key = username as received (`null` → empty string); dictionary uses `StringComparer.Ordinal`; constants `WrongLimit = 5`, `LockMinutes = 15`, `FailureWindow = 5 minutes`; gap rule: if `now - lastFailureAt >= FailureWindow`, count restarts at 1; max 10,000 entries with eviction rules in brief §8 item 14; thread-safe; `now` passed in; no kiosk types; no persistence.
- **FR-002 (R2)**: Fifth consecutive wrong PIN inside `FailureWindow` locks until `now + 15 minutes`; boundary rules for 5:00 vs 4:59 and 15-minute gap; no lock extension on failures while locked; reset on success, expiry, or admin unlock; unknown/inactive names counted like known.
- **FR-003 (R3)**: `LoginAsync` checks lock first; locked → 429 `login_locked`, message «ورود موقتاً امکان‌پذیر نیست. لطفاً {n} دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.» (identical for account lock and IP lock; `{n}` = remaining lock time rounded up to whole minutes, minimum 1, Persian digits `۰-۹`; if both locks apply, `{n}` uses the larger remaining time; reveals neither lock type nor failure count), extras `retryAfterSeconds` (int, ceil, min 1) and `lockedUntilUtc`; no hash verification; no cookie; fifth wrong attempt returns 429; below five failures → unchanged 401 `invalid_login` body vs base 8c188639.
- **FR-004 (R4)**: Successful login resets count; pre-lock cookies remain valid.
- **FR-005 (R5)**: After lock check passes, exactly one hash verification on every path; unknown/inactive users verify against static dummy hash at type init; identical 401 body for unknown, inactive, wrong PIN; tests use verification seam, not timing assertions.
- **FR-006 (R6)**: `POST /api/operator/users/{id}/unlock` — Manager/Owner only; Operator 403 `forbidden`; anonymous 401; unknown id 404 `not_found`; self-id 403 `self_unlock_forbidden`; clears lock → 204 `user.unlocked`; not locked → 204 `user.unlock_noop`.
- **FR-007 (R7)**: `GET /api/operator/users` unchanged `Id`, `Username`, `role`; add `isLocked` and `lockedUntilUtc` (ISO-8601 UTC or null).
- **FR-008 (R8)**: Audit `user.login_locked` once per lock transition for existing active users only (`ActorUserId` null; details `userId`, `username`, `lockedUntilUtc`); `user.unlocked` / `user.unlock_noop` with actor and target; no audit per failed attempt, unknown name, or expiry; no PIN/hash/secret in logs, audit, or responses.
- **FR-009 (R9)**: In-memory only; restart clears locks (documented in `docs/specs/panel-login-lock.md`); 429 `message` labelled interim in that doc (N3).
- **FR-010 (R10)**: No new Persian copy beyond the ruled 429 sentence (FR-003 / Clarification 10); other messages reuse existing patterns; `code` is the contract. **Addition (r7):** new Persian copy for the panel IP-lock UI is allowed ONLY from `specs/001-panel-login-lock/ui-spec.md` (FR-015); inventing strings outside that file is forbidden.
- **FR-011 (IP lock admin endpoints & roles)**: Expose four endpoints under `/api/operator/panel-login-lock/`: `GET /api/operator/panel-login-lock/client-ips` (200), `POST /api/operator/panel-login-lock/client-ips/unlock` (204), `GET /api/operator/panel-login-lock/ip-settings` (200), and `PUT /api/operator/panel-login-lock/ip-settings` (200). Accessible to **Manager** and **Owner** only (Clarification 8); Operator receives 403 `forbidden` with no side effects (lock, DB settings, in-memory policy, and audit unchanged); anonymous receives 401. Manager and Owner may unlock their own current client IP (Clarification 9). Invalid `clientIp` on unlock returns 400 `invalid_client_ip` with no audit row. Out-of-range settings on PUT return 400 `invalid_ip_lock_settings` with no DB, in-memory policy, or audit change.
- **FR-012 (IP lock settings bounds, singleton row & defaults)**: Persist branch-wide client-IP lock settings in a singleton row (`Id = 1`, `PanelLoginIpLockSettingsEntity`) with defaults `WrongLimit = 20`, `FailureWindowMinutes = 15`, `LockMinutes = 15` (sliding window — see Clarification 11). Inclusive validation bounds: `WrongLimit` in `1..500`, `FailureWindowMinutes` in `1..1440`, `LockMinutes` in `1..1440`. PUT validates first, persists the row and stages the audit entry in a single transaction, and applies the new thresholds to in-memory `PanelLoginClientIpPolicyState` only after commit.
- **FR-013 (Startup load of persisted IP settings)**: `PanelLoginIpLockSettingsBootstrap` (`IHostedService`) loads the persisted singleton row into `PanelLoginClientIpPolicyState` on server startup so configured thresholds apply across restarts.
- **FR-014 (IP lock admin & settings audit events)**: Record `panel_login_ip_lock.client_ip_unlocked` (when an active IP lock is cleared) and `panel_login_ip_lock.client_ip_unlock_noop` (when the target IP was not actively locked) with details `{ actorUserId, clientIp }`; write the audit row before clearing the tracker so a failed audit leaves the lock intact. Record `panel_login_ip_lock.settings_changed` with details `{ actorUserId, previous, current }` atomically in the same transaction as the settings update.
- **FR-015 (Panel UI for IP locks)**: The manager panel UI for listing/clearing client IP locks and viewing/editing IP lock thresholds is defined solely by `specs/001-panel-login-lock/ui-spec.md` (roles Manager and Owner; hidden for Operator). Implementation waits on the Ui/Ux amendment that supplies that file.
- **FR-016 (IPv4-mapped IPv6 normalisation)**: Every client-IP tracker key (failures, list, unlock, eviction) uses `LoginAttemptTracker.NormalizeClientIp`: IPv4-mapped IPv6 addresses (`::ffff:a.b.c.d`) normalise to the IPv4 form; plain IPv6 is unchanged; loopback (including mapped loopback) remains untracked.

### Key Entities

- **LoginAttemptTracker entry** (in-memory): key (string), failure count, `lastFailureAt`, optional `lockedUntil`.
- **Operator user** (existing DB entity): unchanged schema; lock state not persisted.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

| ID | Criterion | Verification (test names) |
|----|-----------|---------------------------|
| **SC-001 / AC-1** | Lock window, 429 on 5th and while locked, 15-minute expiry | `real_login_after_four_wrong_pins_succeeds_and_resets_count`, `four_wrong_pins_return_401_invalid_login_body_unchanged`, `fifth_wrong_pin_returns_429_login_locked_with_ruled_message_and_extras`, `right_pin_during_lock_returns_429_and_no_cookie`, `lock_ends_after_15_minutes_on_test_clock`, tracker: `four_failures_do_not_lock`, `fifth_failure_locks_until_now_plus_15_minutes`, `locked_at_14m59s_open_at_15m00s`, `expiry_resets_count_next_cycle_needs_five_again`, `success_resets_count`, `failures_while_locked_do_not_extend_lock` |
| **SC-002 / AC-2** | Ordinal exact key, independence | `key_is_ordinal_exact_string_no_case_or_whitespace_folding`, `five_failed_attempts_as_upper_case_name_do_not_lock_the_real_account`, `leading_space_name_has_its_own_key_and_does_not_lock_the_real_account`, `usernames_are_independent`, `two_usernames_lock_independently`, `unknown_username_locks_with_same_status_and_body_shape`, `inactive_user_counts_like_unknown_and_never_logs_in`, `lock_applies_to_operator_manager_and_owner`, `existing_cookie_survives_a_lock` |
| **SC-003 / AC-3** | Unlock roles and effects | `manager_unlocks_operator_then_right_pin_logs_in_at_once`, `other_manager_unlocks_locked_manager`, `owner_unlocks_locked_manager_and_manager_unlocks_locked_owner`, `manager_cannot_unlock_own_id_403_self_unlock_forbidden`, `operator_unlock_returns_403_and_lock_stays`, `operator_unlock_of_own_id_returns_403_forbidden_not_self_unlock`, `anonymous_unlock_returns_401`, `unlock_unknown_id_returns_404_not_found`, `unlock_when_not_locked_returns_204_and_audits_noop`, `after_unlock_five_more_wrong_pins_are_needed`, `unlock_clears_lock_and_count` |
| **SC-004 / AC-4** | List + audit | `users_list_shows_is_locked_and_locked_until_then_false_and_null`, `login_locked_audit_has_user_id_no_actor_no_pin`, `unlock_audit_has_actor_and_target_and_no_pin`, `failed_attempts_and_unknown_names_write_no_audit_rows`, `concurrent_wrong_pins_lock_once_and_audit_once` |
| **SC-005 / AC-5** | Constant work, cap, separation | `unknown_user_and_wrong_pin_each_verify_exactly_one_hash`, `locked_attempt_verifies_no_hash`, `tracker_has_its_own_constants_and_no_kiosk_types`, `panel_lock_and_kiosk_setup_lock_do_not_affect_each_other`, `concurrent_failures_report_exactly_one_lock_transition`, cap tests, `lock_is_cleared_by_a_server_restart_by_design` |
| **SC-006 / AC-6** | Real hash/login/cookie | Named real-login tests + mutant M17 |
| **SC-007 / AC-7** | Diff hygiene | Allowed paths only; no kiosk tracker edits; overlap limited to three PR51 files; `git diff` checks |
| **SC-008 / AC-8** | FailureWindow gaps | `three_failures_then_one_15_minutes_later_does_not_lock`, `failure_at_exactly_5_minutes_restarts_count_at_one`, `failure_at_4m59s_continues_the_count`, `five_failures_spaced_inside_the_window_lock`, `after_5_minute_gap_count_restarts_at_one_and_four_more_inside_window_lock`, HTTP counterparts listed in brief |

**Mutants**: M1–M28 per brief §9.4; each behavioral fix has a killing test.

---

## Implementation boundaries (this slice)

### In scope (code paths)

- New: `LoginAttemptTracker.cs`, `LoginAttemptTrackerTests.cs`, `PanelLoginLockTests.cs`, `docs/specs/panel-login-lock.md`.
- Touch: `OperatorAuthService.cs`, `OperatorControllers.cs`, `ServerApplication.cs` (DI only).
- Tests: 21 tracker + 34 HTTP (55 total); never wrong PIN for seeded `manager`/`operator`; unique usernames via users API.

### Out of scope

- Panel UI (`wwwroot/**`), kiosk lock, migrations, `Retry-After`, loopback unlock, session expiry, change-PIN, PR51 conflict resolution.

### Layering (Rule 2b)

- Counting, window, lock decision: `LoginAttemptTracker` + `OperatorAuthService.LoginAsync` + unlock in `OperatorUserService`.
- Controllers: HTTP mapping only; `ListUsers` reads `isLocked` / `lockedUntilUtc` from service/tracker.

---

## Assumptions (spec phase)

1. Binding decisions in brief §8 items 1–16 and N2–N4 are final; no OPEN product questions.
2. Username lookup at `OperatorAuthService.cs:18` remains case-sensitive exact match (unchanged).
3. Official 429 copy comes later from Ui/Ux (N3); interim sentence is fixed for this slice.
4. PR51 overlap list file may live outside the repo; AC-7 uses brief overlap table for the three allowed files.

---

## Open questions

*(Empty — brief §8 is binding; coordinator may request plan/tasks after بن approves this spec.)*

---

## Clarifications

1. **Spec header vs implement token (Q1):** FR/SC tables gate verification; header metadata corrected to match this r2 staging branch and issued implement token. *(بن ruling 2026-12-03 04:55 Tehran)*
2. **Cap full — untracked username (Q2):** When all 10,000 tracker entries are actively locked, a new untracked name is never locked — only `401 invalid_login`, no throw; accepted technical DoS bound. *(بن ruling 2026-12-03 04:55 Tehran)* Clar 2 (amended by بن 2026-12-08 per F1): When all 10,000 entries are locked, a new untracked name is never tracked or locked, and a WRONG PIN gives 401 invalid_login with no throw. A CORRECT PIN for a real operator always logs in normally (F1).
3. **Eviction “oldest” (Q3):** Among non-locked entries at capacity, “oldest” means smallest `lastFailureAt`; ties break by ordinal key compare (`StringComparer.Ordinal`). *(بن ruling 2026-12-03 04:55 Tehran)*
4. **Login decision atomicity (D1):** `LoginAsync` must hold a per-key gate for the full check → verify → record/success sequence so no in-flight correct PIN succeeds after the fifth failure is recorded; `RegisterSuccess` must not clear an active lock set by a concurrent failure. *(بن technical ruling 2026-12-03 06:40 Tehran)*
5. **Per-IP failure limit (Q-b):** Keyed by `HttpContext.Connection.RemoteIpAddress` only (must not trust `X-Forwarded-For` or other headers); loopback addresses are not tracked; bounded map with the same `MaxEntries` eviction and post-eviction capacity rules as usernames. Default IP thresholds are 20 failures in a 15-minute window with a 15-minute lock duration, configurable via the singleton settings row (see Q-d / FR-012). *(صادق ruling 2026-12-03 15:43 Tehran — verbatim: «۲) برای هر دستگاه (IP) هم محدودیت باشد»; threshold defaults updated per Q-d 2026-12-08; technical details by بن)* **Addition (r7):** window semantics are **sliding** — see Clarification 11 (eviction ordinal tie-break from Clarification 3 still applies to IP entries).
6. **Manager and Owner IP lock visibility and unlock (Q-c):** *(صادق ruling 2026-12-08 — verbatim)* «مدیر قفل IP را در پنل ببیند و باز کند» — applies to both Manager and Owner per Clarification 8.
7. **IP lock threshold configuration (Q-d):** *(صادق ruling 2026-12-08 — verbatim)* «آستانه‌ی قفل IP تنظیم اپراتور باشد با پیش‌فرض ۲۰ در ۱۵ دقیقه» — configurable by Manager and Owner per Clarification 8.
8. **IP lock management roles (2026-12-08):** *(صادق via بن, 2026-12-08 — verbatim)* «مدیر و مالک» — Manager AND Owner can list/unlock client IP locks and view/update IP lock settings; every other role receives 403 `forbidden` with no side effects.
9. **Self-IP unlock allowed (BQ1):** *(صادق, card t1301s5128, 2026-12-08 11:46 Asia/Tehran — verbatim)* «۱) آره، مدیر/مالک می‌تونه قفل IP خودش رو هم باز کنه» — a Manager or Owner MAY unlock the IP lock of their own current client IP (204, lock cleared, audit written).
10. **Unified 429 lock message (BQ2):** *(صادق, card t1312s5161, 2026-12-08 11:49 Asia/Tehran — verbatim)* «۲) یه پیام کلی برای هر دو حالت، بدون جزئیات», refined by *(صادق, card t1312s5166, 2026-12-08 11:50 Asia/Tehran — verbatim)* «تایم n دقیقه توی متن باشه و یا با مدیر تماس بگیرید هم باشه». Exact text, identical for account lock and IP lock: «ورود موقتاً امکان‌پذیر نیست. لطفاً {n} دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.» Technical rulings *(بن, 2026-12-08)*: `{n}` = remaining lock time rounded up to whole minutes, minimum 1, Persian digits (`۰-۹`); if both an account lock and an IP lock apply, `{n}` is the larger of the two remaining times; the message reveals neither the lock type nor the failure count.
11. **Per-IP failure window is SLIDING (2026-12-08):** *(بن technical note, 2026-12-08 — review N7 / QA R1 confirmed)* The IP counter locks when `WrongLimit` failures fall inside any interval of `FailureWindow` ending at the latest failure; a failure stops counting when `now - failureTime >= FailureWindow` (age exactly equal to the window no longer counts). Lock on the WrongLimit-th in-window failure for `LockDuration`; failures while locked are ignored; when the lock expires the counter starts empty; the lock window itself is not extended. Defaults 20 / 15 min / 15 min remain live-configurable. Memory is bounded to at most `WrongLimit - 1` timestamps per IP entry. The **username** lock keeps its ruled **gap** rule (FR-001/FR-002); do not change username window semantics.
12. **Full username table never blocks a correct PIN (2026-12-08):** *(بن F1 ruling, review r3 §3, 2026-12-08)* When `ReservePinVerifySlot` returns `NotTrackableCapacityFull`, verify the real PIN without tracking the name: correct PIN of an active user → normal success (200, cookie) as an untracked success; wrong PIN → 401 `invalid_login` and the failure counts against the client IP; unknown/inactive → dummy hash, 401, IP failure counted. Exactly one hash verification on every path (FR-005). Actively locked names still return 429. No 500. Read together with Clarification 2 as amended (2026-12-08 per F1); Clarification 2 is not superseded.

---

## Changelog

- v0.1 (2026-12-03): Initial P2 spec from KERNEL v4 brief and owner rulings.
- v0.2 (2026-12-03): Header + Clarifications (بن rulings Q1–Q3, r2 staging).
