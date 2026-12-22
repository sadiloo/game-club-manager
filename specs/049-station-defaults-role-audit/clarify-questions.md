# /speckit.clarify — 049-station-defaults-role-audit

**Feature dir**: `specs/049-station-defaults-role-audit`  
**Spec**: `spec.md` § Clarifications — **RESOLVED** (Q1=B, Q2=B).  
**Round**: clarify complete (بن, 2026-12-22 14:20 Asia/Tehran). This file remains the question roster; answers are normative in `spec.md`.  
**Base inspected**: `main` `daf6016d2efe85b1a91268ae214e42ddbb7737a9`.

Issue #13 / Lane A behavioural criteria (Operator 403 `forbidden`, Manager/Owner may change, audit on real change with actor + station id, no audit on no-op, no migration) are frozen in `spec.md`.

**Settled (do not re-ask)** — see `spec.md` § Clarifications:

- Operator → 403 + code `forbidden`; row unchanged; 0 audit.
- Manager + Owner may change; existing 200 shape kept.
- API 403 message = unified catalog `شما اجازهٔ این کار را ندارید.` (RequireManager + S51-02 mapping).
- Locked UI token `cp.err.forbidden.manager` = `فقط مدیر یا مالک می‌تواند این کار را انجام دهد.` recorded; **no** `wwwroot/**` in this lane; **no** new catalog key.
- No-op = applied defaults equal pre-request values → 0 audit.
- Keep today’s silent-ignore validation; no migration; TDD/DDD/fence/`PackageRemoval*` rules.
- **Q1 = B:** Audit `Action` = `settings.station_defaults`.
- **Q2 = B:** Audit `DetailsJson` = `{ stationId, before: { playerCount, mode }, after: { playerCount, mode } }`; actor on `ActorUserId` via `AuditService.AppendAsync`.

---

## BUSINESS

None.

---

## TECHNICAL (بن) — answered

### Q1. Audit `Action` string for a successful defaults change — **ANSWERED: B**

**Tag**: TECHNICAL (بن)

**Context**: Criterion AC-3 requires one audit row on a real change but does **not** name `AuditLogEntry.Action`. On `daf6016d`, station entity audits use the `station.*` family (`station.register`, `station.update`, `station.deactivate` in `StationService` / `DomainServices.cs`). Branch settings often use `settings.*` or dotted names (`settings.destination_card`, `rounding.settings`, `cafe.settings.kiosk_free_idle`). Defaults are columns on `StationEntity`, so either family is arguable. Stage 3 tests and mutant killers need one frozen action string.

**Options**

- **A)** `station.defaults` — new action in the existing `station.*` family (parallel to `station.update` / `station.deactivate`).
- **B)** `settings.station_defaults` — treat defaults as a settings write (parallel to `settings.*` admin mutations). ← **SELECTED**
- **C)** `station.update_defaults` — explicit verb form still under `station.*` (agent must not invent a fourth string).

**Answer (بن, 2026-12-22 14:20 Asia/Tehran)**: **B** — Audit `Action` string is `settings.station_defaults`.

**Impact**: Freezes the `Action` filter used by behavioural tests, audit queries, and mutant proofs.

---

### Q2. Audit `DetailsJson` payload shape (station id + how much else) — **ANSWERED: B**

**Tag**: TECHNICAL (بن)

**Context**: AC-3 requires the audit row to include the **actor** and the **station id**. On `daf6016d`, `AuditService.Stage`/`AppendAsync` always sets **`ActorUserId = operatorContext.UserId`** (column). Station audits put `stationId` inside `DetailsJson` (e.g. `station.deactivate` → `{ stationId }`; `station.update` → `{ stationId, name, groupId }`). Rounding settings audits use `{ before, after }` without a separate actor echo in JSON. The brief does not say whether defaults audits must capture before/after values or only the station id.

**Options**

- **A)** Minimum: `DetailsJson` = `{ stationId }` only; actor solely via `ActorUserId` column (matches `station.deactivate` minimalism + AC-3 literal).
- **B)** Settings-style: `DetailsJson` = `{ stationId, before: { playerCount, mode }, after: { playerCount, mode } }` with mode as the stored `PlayMode` string; actor via `ActorUserId` only (matches `rounding.settings` before/after usefulness). ← **SELECTED**
- **C)** After-only echo: `DetailsJson` = `{ stationId, playerCount, mode }` (post-change values only); actor via `ActorUserId` only (closest to `station.update`’s “fields touched” style).

**Answer (بن, 2026-12-22 14:20 Asia/Tehran)**: **B** — Audit `DetailsJson` shape is `{ stationId, before: { playerCount, mode }, after: { playerCount, mode } }`, with actor stored on `ActorUserId` as standard in `AuditService.AppendAsync`.

**Impact**: Chooses forensic detail and what HTTP/DB tests must assert on `DetailsJson`.

---

## PERSIAN UI COPY

None open.

| Token | Status | Verbatim |
| --- | --- | --- |
| `forbidden` (API catalog) | **Settled** — use existing | `شما اجازهٔ این کار را ندارید.` |
| `cp.err.forbidden.manager` | **Settled** — recorded; out of this lane’s file fence | `فقط مدیر یا مالک می‌تواند این کار را انجام دهد.` |

---

## Stop condition

**0 open clarify questions.** Proceed to `plan.md` → `tasks.md` → `analyze.md`. **STOP before implement.**
