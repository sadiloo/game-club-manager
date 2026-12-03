# Follow-ups (out of slice A PR scope)

## Known items (paste into PR body)

- **kiosk-hash-sync (P-8):** kiosk may advance `credentialsVersion` before local hashes refresh; see below.
- **Concurrent create, same password (roles differ):** pre-existing; both may get **204**.
- **S-1 burst race:** parallel wrong-old PUTs can interleave counts (not a regression); see below.
- **S-1 locked attempts:** **429** does not add `kiosk.credential_old_password_failed` audit rows.
- **Create guards:** `ON CONFLICT` and advisory lock are individually redundant defences (r3c).

## kiosk-hash-sync

**Status:** Real defect on `main` — not introduced by slice A; not fixed in this PR.

**Location:** `src/GameClub.Kiosk/Services/KioskHostService.cs` — `OnHeartbeatAcknowledged` (≈489–492) assigns `_credentialsVersion = ack.CredentialsVersion` **before** `RefreshCredentialHashesAsync()` completes; failures in the config pull are swallowed (`RefreshCredentialHashesAsync` ≈1110–1149: non-success HTTP and exceptions are ignored with no rollback of the version).

**Impact:** Kiosk may treat credential hashes as current while local `KioskSetupStore` still holds stale `kioskManagerHash` / `kioskOperatorHash` after a server password change.

**Repro (conceptual):**

1. Pair a kiosk; note stored hashes in local setup.
2. Change kiosk manager password from Shell/server so `credentialsVersion` in heartbeat ack increments.
3. Force `/api/kiosk/stations/{id}/config` to fail or return without hash fields (network drop or error response).
4. Observe `_credentialsVersion` advanced in memory but setup file hashes unchanged — kiosk continues with old hash until a later successful pull.

**Slice A note:** Shell tray dialog and server `PUT`/`oldPassword` are unrelated; track under a future kiosk runtime fix.

## Concurrent first-time create (same password)

**Status:** Pre-existing on `26c03a5`; unchanged by slice A r3/r3c.

If a **manager** and an **operator** each issue a first-time `PUT` for **different roles** but the **same `newPassword`** concurrently, both requests can succeed (**204**). This is distinct from the per-role first-time race (eight parallel manager creates → one 204, seven 409 after r3c).

## Kiosk credential create guards (ON CONFLICT vs advisory lock)

**Status:** Implementation detail; both are present after r3c but each is **individually sufficient** for the create-race story under test: the unique-role constraint + `ON CONFLICT` path alone yields 409 for losing inserts, and the per-role `pg_advisory_xact_lock` alone serializes first-time creates for that role. Keeping both is defensive redundancy, not a requirement that both fire for correctness.

## S-1 wrong-old burst race (check-then-act)

**Status:** Pre-existing behaviour with in-memory counter; not treated as a regression for this PR.

Eight parallel manager `PUT`s with wrong `oldPassword` on the same role (each with its own HTTP client / session) can race on `RegisterWrongOld`: observed mix such as **4×400** `kiosk_old_password_wrong` and **4×429** `kiosk_old_password_locked`, with **8** `kiosk.credential_old_password_failed` audit rows (failures that returned 400), while the final count may be fewer than eight logical failures. Repro needs parallel clients, not a single shared `HttpClient`.

## S-1 audit on locked attempts

**Status:** By design in r3d.

When the fifth wrong old triggers **429** `kiosk_old_password_locked`, or a subsequent attempt hits the lock window, the server does **not** append an extra `kiosk.credential_old_password_failed` audit row for the **429** itself (only the counted wrong-old **400** paths audit before incrementing the lock counter).