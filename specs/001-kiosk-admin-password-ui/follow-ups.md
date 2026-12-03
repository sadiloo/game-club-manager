# Follow-ups (out of slice A PR scope)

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