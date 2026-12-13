# Panel login lock (operator accounts)
Status: Approved (server slice)    Version: 1    Owner: Sadegh

## Goal
Limit brute-force guessing on `POST /api/operator/auth/login`: five consecutive wrong PINs inside a five-minute failure window lock the account for fifteen minutes (in-memory, per username). Managers and the owner can clear a lock early.

## In scope
- In-memory `LoginAttemptTracker` (not persisted; not shared with kiosk setup lock).
- Login responses: unchanged `401 invalid_login` below five failures; `429 login_locked` when locked or on the fifth wrong attempt inside the window.
- `GET /api/operator/users`: `isLocked`, `lockedUntilUtc` (ISO-8601 UTC or null).
- `POST /api/operator/users/{id}/unlock` (manager/owner).
- Audit: `user.login_locked` (once per lock transition), `user.unlocked`, `user.unlock_noop`.

## Out of scope
- Kiosk first-run setup lock (`KioskSetupLockTracker`).
- Panel UI copy beyond the interim 429 message noted below.

## Rules
1. Key = username string as received (`null` → empty); ordinal, case-sensitive, no trim.
2. Wrong limit 5; lock duration 15 minutes; failure window 5 minutes (gap ≥ window restarts count at 1).
3. Lock check runs before any PIN hash work; correct PIN while locked still returns `429`.
4. Successful login clears failure count and lock state for that key.
5. Server process restart clears all lock state **by design** (break-glass).

## API contract

### `POST /api/operator/auth/login`
| Status | `code` | Notes |
|--------|--------|-------|
| 200 | — | Session cookie set; failure count cleared. |
| 401 | `invalid_login` | Body unchanged vs base `8c188639` (wrong PIN, unknown, or inactive). |
| 429 | `login_locked` | **Interim** Persian `message` (N3; may change before panel UI ships): «این حساب به‌خاطر ۵ رمز اشتباه، ۱۵ دقیقه قفل شده است. مدیر می‌تواند قفل را باز کند.» Extras: `retryAfterSeconds` (int, ceil, min 1), `lockedUntilUtc` (ISO-8601 UTC). No `Retry-After` header. |

### `POST /api/operator/users/{id}/unlock`
| Status | `code` | Audit |
|--------|--------|-------|
| 204 | — | `user.unlocked` if was locked; `user.unlock_noop` if not. |
| 401 | — | Anonymous. |
| 403 | `forbidden` | Operator role. |
| 403 | `self_unlock_forbidden` | Manager/owner unlocking own id. |
| 404 | `not_found` | Unknown user id. |

### `GET /api/operator/users`
Existing fields unchanged; add `isLocked` (bool) and `lockedUntilUtc` (ISO-8601 UTC string or null).

## Persistence and restart
Lock state lives only in the server process. **Restart clears every lock and failure count** without DB migration; this is intentional (operators use unlock or wait for expiry after restart).

## Changelog
- v1 (2026-12-03): server slice with 55 tests (21 tracker + 34 HTTP).
