# /speckit.clarify — 053-audit-actor-sweep-machine-stop

**Feature dir**: `specs/053-audit-actor-sweep-machine-stop`  
**Spec**: `spec.md` § Clarifications — **OPEN**.  
**Round**: Stage 1 clarify. Questions below are unanswered. Do **not** treat any option as selected.  
**Base inspected**: `main` `a55b3ea5145cb20a5efd8354985ae45373c02c91`.

Issue #14 asks that sweep and machine-key close audit rows carry a clear actor (system / machine key / similar). Live inspection found more null-actor writers than those two paths. This file lists the open questions only.

**STOP at clarify.** No `plan.md` / `tasks.md` / `analyze.md`. No implementation. No PR.

---

## BUSINESS

### Q1. Which live null-actor audit writers are in Issue #14 scope?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Context**: Issue #14 names sweep and machine-key close. On `a55b3ea5`, `ActorUserId` is also null for many other live writers: machine-key station/session/rate APIs, kiosk device audits, unauthenticated `user.login_locked`, kiosk `StopAsync` callers, and sweep companion rows `internet.auto_on` / `pc_overshoot`. `PanelLoginLockTests` currently **requires** `user.login_locked` to keep `ActorUserId` null.

**Options**

- **A)** Literal Issue #14 only: dead-PC sweep `session.stop` (`reason=auto-close`) and machine-key `POST /api/sessions/{id}/stop` `session.stop` (`reason=stop`). Companion and other null-actor rows stay as today.
- **B)** Those two `session.stop` rows **plus** companion audits written on the same close (`internet.auto_on`, and `pc_overshoot` when it fires). Other null-actor writers stay as today.
- **C)** Every live `audit_log` writer that currently persists a null / omitted actor, including kiosk, login-lock, and other machine-key APIs.

---

### Q2. What exact actor values distinguish operator vs sweep vs machine-key?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Context**: Issue #14 says “system / machine key / similar” but does not freeze strings or enum members. Operator rows today store the operator `Guid` in `ActorUserId`. Sweep and machine-key rows store null. Tests and any future reader need frozen values.

**Options**

- **A)** Two non-operator labels: `system` for sweep, `machine-key` for API-key close. Operator rows keep the operator user id and need no extra non-operator label.
- **B)** Three non-operator labels: `system` (sweep), `machine-key` (API-key close), and `kiosk` (kiosk-originated close / kiosk audits), plus operator user id for cookie-authenticated writes.
- **C)** Product owners name the exact actor set and spellings (including whether operator rows get an explicit operator kind).

---

### Q3. Which `StopAsync` callers count as “machine-key close”?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Context**: `SessionService.StopAsync` is shared. Live callers: `POST /api/sessions/{id}/stop` (API key), kiosk logout, kiosk heartbeat grace stop, kiosk operator-lock, and operator `POST /api/operator/sessions/{id}/force-logout`. Only the operator force-logout normally has `OperatorContext.UserId`. The others all write `session.stop` with `reason=stop` and a null actor today. There is no operator `POST .../stop`.

**Options**

- **A)** Only `POST /api/sessions/{id}/stop` is machine-key close. Kiosk `StopAsync` callers stay unchanged unless Q1 = C.
- **B)** Every `StopAsync` caller with a null operator user is in scope, including kiosk logout / grace / operator-lock, using the Q2 actor rules.
- **C)** Product owners list the exact `StopAsync` callers in scope and whether kiosk callers share the machine-key actor or get a distinct actor.

---

## TECHNICAL

### Q4. How is the non-operator actor stored?

**Tag**: TECHNICAL (بن)

**Context**: `audit_log` columns today are `Id`, `AtUtc`, `Action`, `DetailsJson`, `ActorUserId`. There is no actor-kind column. `AuditService.Stage` writes only `ActorUserId = operatorContext.UserId`. AGENTS.md allows at most one EF migration per PR, named after the spec ID. Lane B is the migration lane if a migration is needed. `audit_log` is append-only.

**Options**

- **A)** Add column(s) such as `ActorKind` and/or `ActorLabel` (exact names/types from the chosen Q2 values) and one EF migration named after `053-audit-actor-sweep-machine-stop`. Keep `ActorUserId` for operator users.
- **B)** No schema change. Keep writing `ActorUserId` as today and put the non-operator actor inside `DetailsJson` on in-scope rows.
- **C)** No new columns. Store reserved sentinel `Guid` values in existing `ActorUserId` for sweep and machine-key (operator rows keep real user ids).

---

### Q5. Do hosted sweep and `POST /api/internal/dead-pc-sweep` share one actor?

**Tag**: TECHNICAL (بن)

**Context**: Both call `DeadPcMonitor.RunDueClosuresAsync`. The HTTP entry is API-key authenticated. The hosted service has no HTTP caller. Both write the same `session.stop` / `reason=auto-close` shape today, with a null actor.

**Options**

- **A)** Same actor for both paths (both are sweep / system close).
- **B)** Different actors: hosted sweep = system/sweep; internal HTTP sweep = machine-key.
- **C)** Product owners name the actor for each of the two entry points.

---

### Q6. Should `DeadPcMonitor` keep writing `audit_log` directly?

**Tag**: TECHNICAL (بن)

**Context**: Sweep `session.stop` is the only live product path that inserts `AuditLogEntry` without `AuditService`. It omits `ActorUserId`. `AuditService` is scoped and would see an empty `OperatorContext` inside the sweep’s new DI scope. Companion sweep audits already go through `AuditService` via `CreatePcPendingBillAsync`. Lane B fence stays off `OperatorBillService.cs` grid/tile work; companion rows already originate there.

**Options**

- **A)** Route sweep `session.stop` through `AuditService.Stage` / `AppendAsync`, and make `AuditService` able to record the clarified non-operator actor.
- **B)** Keep the direct `db.AuditLog.Add` in `DeadPcMonitor`, and set the clarified actor fields on that insert.
- **C)** Product owners name another write path (for example a dedicated sweep audit helper) that still stays inside the Lane B fence.

---

### Q7. How must operator-authenticated rows look after this change?

**Tag**: TECHNICAL (بن)

**Context**: Operator actions, including `force-logout`, currently store `ActorUserId = OperatorContext.UserId`. Several operator audits also echo `actor` / `actorUserId` inside `DetailsJson`. Issue #14 does not ask to change operator attribution. A new actor-kind column would still need a value (or null) on operator rows.

**Options**

- **A)** Operator rows keep `ActorUserId =` acting operator user. If Q4 adds kind/label columns, those columns mark the row as operator.
- **B)** Operator rows stay byte-for-byte as today (`ActorUserId` only). New actor representation is written only on in-scope non-operator rows.
- **C)** Product owners name the operator-row representation, including whether JSON actor echoes stay.

---

### Q8. Existing rows with null `ActorUserId`: backfill or forward-only?

**Tag**: TECHNICAL (بن)

**Context**: Live DBs can already contain null-actor rows from sweep, machine-key APIs, kiosk, login-lock, and the historical `rate.migrate_pc_online` insert. Postgres trigger `audit_log_no_update` rejects `UPDATE` and `DELETE`. EF also rejects Modified/Deleted `AuditLogEntry`. A backfill cannot be a normal application update.

**Options**

- **A)** Forward-only. New in-scope rows get the clarified actor. Existing null rows stay null.
- **B)** Backfill in-scope historical rows only (Q1 set), using a migration/SQL path that respects or deliberately suspends the append-only trigger.
- **C)** Backfill every existing `audit_log` row whose `ActorUserId` is null, including login-lock and historical migration inserts.

---

### Q9. Must any audit read API expose the new actor field(s)?

**Tag**: TECHNICAL (بن)

**Context**: `GET /api/audit` returns `{ Id, Action }` only. `openapi.json` documents that GET as 200 OK with no schema. There is no `/api/operator/audit`. `wwwroot` does not call `/api/audit` on this SHA. Lane B says do not add new `/api/operator/*` routes or touch `openapi.json` unless strictly required. Tests today read actor from EF, not from `GET /api/audit`.

**Options**

- **A)** Leave `GET /api/audit` and `openapi.json` unchanged. Actor is stored and asserted from the database / tests only.
- **B)** Extend `GET /api/audit` to return the clarified actor field(s), and update `openapi.json` only as required for that existing route.
- **C)** Product owners name the exact read contract (fields, route, OpenAPI) if neither A nor B is acceptable.

---

### Q10. May `user.login_locked` keep `ActorUserId` null?

**Tag**: TECHNICAL (بن)

**Context**: `PanelLoginLockTests.login_locked_audit_has_user_id_no_actor_no_pin` asserts `Assert.Null(row.ActorUserId)`. Login is unauthenticated, so `AuditService` stores null today. A global “null actor is forbidden” rule would break that locked test. Issue #14 does not mention login-lock.

**Options**

- **A)** Leave `user.login_locked` unchanged, including the existing null-actor test, unless Q1 = C.
- **B)** Give `user.login_locked` an explicit non-operator actor and update that test to the clarified representation.
- **C)** Product owners state whether login-lock is in or out, and the required actor if it is in.

---

## PERSIAN UI COPY

### Q11. Does this lane need any Persian actor labels?

**Tag**: PERSIAN UI COPY (@Ui/Ux) / BUSINESS (صادق)

**Context**: Lane B fence forbids invented Persian copy. This lane stays off `app.js` / `index.html` / `wwwroot/**`. `GET /api/audit` currently returns English action strings only. No live operator screen renders audit actors on this SHA.

**Options**

- **A)** No UI and no Persian copy in this lane. Stored actor values stay the English/code tokens chosen in Q2.
- **B)** If Q9 exposes actor on `GET /api/audit`, the HTTP payload still uses English/code tokens only; no Persian labels.
- **C)** @Ui/Ux later supplies Persian labels for a future UI; this lane still ships zero Persian strings and does not touch `wwwroot/**`.

---

## Stop condition

**11 open clarify questions (Q1–Q11).** Do **not** write `plan.md`, `tasks.md`, or `analyze.md`. Do **not** implement. Do **not** open a PR.
