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