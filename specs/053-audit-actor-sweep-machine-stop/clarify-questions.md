# /speckit.clarify — 053-audit-actor-sweep-machine-stop (**RESOLVED**)

**Feature dir**: `specs/053-audit-actor-sweep-machine-stop`  
**Spec**: `spec.md` § Clarifications — **answers locked** (Q1=B, Q2=A, Q3=A, Q4=A, Q5=A, Q6=A, Q7=A, Q8=A, Q9=A, Q10=A, Q11=A = بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`).  
**Round**: clarify complete. This file remains the question roster; do **not** edit options to “pick” winners here. Answers are recorded verbatim in `spec.md`.

**0 open clarify questions.** Stage 2 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## BUSINESS

### Q1. Which live null-actor audit writers are in Issue #14 scope?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q1 = B**

Scope is dead-PC sweep `session.stop` (`reason=auto-close`) + machine-key `POST /api/sessions/{id}/stop` `session.stop` (`reason=stop`) **plus** companion audits written during those same closes (`internet.auto_on`, `pc_overshoot`).

**Options** (historical)

- **A)** Literal Issue #14 `session.stop` rows only
- **B)** Those two `session.stop` rows **plus** companion audits ← **LOCKED**
- **C)** Every live null-actor writer

### Q2. What exact actor values distinguish operator vs sweep vs machine-key?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q2 = A**

Exact English code tokens: `"system"` (dead-PC sweep), `"machine-key"` (`POST /api/sessions/{id}/stop`), and `"operator"` (operator-authenticated rows with `ActorUserId != null`).

**Options** (historical)

- **A)** Tokens `"system"`, `"machine-key"`, and `"operator"` ← **LOCKED**
- **B)** Add a distinct `"kiosk"` token
- **C)** Product owners name another set

### Q3. Which `StopAsync` callers count as “machine-key close”?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q3 = A**

Only `POST /api/sessions/{id}/stop` counts as `"machine-key"`. Kiosk `StopAsync` callers (`logout`, `grace`, `operator-lock`) remain unchanged in this PR.

**Options** (historical)

- **A)** Only `POST /api/sessions/{id}/stop` ← **LOCKED**
- **B)** Every null-operator `StopAsync` caller
- **C)** Product owners list callers/actors

---

## TECHNICAL

### Q4. How is the non-operator actor stored?

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q4 = A**

Add a single nullable `ActorKind` string column (max length 32) on `audit_log` via one clean EF migration (named after `053-audit-actor-sweep-machine-stop`; no migration conflict since Lane A `#24` has zero migrations). Keep `ActorUserId` (`Guid?`) unchanged for operator user IDs.

**Options** (historical)

- **A)** New `ActorKind` column + one migration ← **LOCKED**
- **B)** `DetailsJson` only
- **C)** Sentinel GUIDs in `ActorUserId`

### Q5. Do hosted sweep and `POST /api/internal/dead-pc-sweep` share one actor?

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q5 = A**

Both hosted `DeadPcSweepBackgroundService` and `POST /api/internal/dead-pc-sweep` write `ActorKind = "system"`.

**Options** (historical)

- **A)** Same actor `"system"` for both ← **LOCKED**
- **B)** Hosted = system; internal HTTP = machine-key
- **C)** Product owners name each

### Q6. Should `DeadPcMonitor` keep writing `audit_log` directly?

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q6 = A**

Route `DeadPcMonitor` sweep `session.stop` through `AuditService.Stage`/`AppendAsync` with explicit `actorKind` support (remove the direct `db.AuditLog.Add` bypass in `DeadPcMonitor`).

**Options** (historical)

- **A)** Route through `AuditService` ← **LOCKED**
- **B)** Keep direct insert
- **C)** Product owners name another path

### Q7. How must operator-authenticated rows look after this change?

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q7 = A**

When `OperatorContext.UserId` is present, `AuditService.Stage` writes both `ActorUserId = userId` and `ActorKind = "operator"`. Never allow a non-operator `actorKind` override to erase a real operator `ActorUserId` (or vice versa — keep operator vs non-operator attribution mutually consistent and explicit).

**Options** (historical)

- **A)** Operator rows keep `ActorUserId` and set `ActorKind = "operator"` ← **LOCKED**
- **B)** Operator rows unchanged (`ActorKind` left null)
- **C)** Product owners name another representation

### Q8. Existing rows with null `ActorUserId`: backfill or forward-only?

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q8 = A**

Forward-only. Do NOT backfill historical null rows and do NOT alter the Postgres `audit_log_no_update` append-only trigger.

**Options** (historical)

- **A)** Forward-only ← **LOCKED**
- **B)** Backfill in-scope historical rows
- **C)** Backfill every null `ActorUserId` row

### Q9. Must any audit read API expose the new actor field(s)?

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q9 = A**

Leave `GET /api/audit` and `openapi.json` completely untouched in this PR (DB schema + audit writers + tests only).

**Options** (historical)

- **A)** Leave read API and OpenAPI untouched ← **LOCKED**
- **B)** Extend `GET /api/audit`
- **C)** Product owners name another contract

### Q10. May `user.login_locked` keep `ActorUserId` null?

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q10 = A**

Leave `user.login_locked` and `PanelLoginLockTests` unchanged (`ActorUserId = null`, `ActorKind = null`).

**Options** (historical)

- **A)** Leave login-lock unchanged ← **LOCKED**
- **B)** Give login-lock an explicit actor
- **C)** Product owners decide

---

## PERSIAN UI COPY

### Q11. Does this lane need any Persian actor labels?

**Tag**: PERSIAN UI COPY (@Ui/Ux) / BUSINESS (صادق)

**Answer (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`): Q11 = A**

Zero UI, zero Persian copy, zero `wwwroot/**` edits.

**Options** (historical)

- **A)** No UI and no Persian copy ← **LOCKED**
- **B)** HTTP English/code tokens only if a read API changed
- **C)** @Ui/Ux later; this lane still ships zero Persian

---

## Stop condition

**0 open clarify questions.** Stage 2 `plan` / `tasks` / `analyze` follow. **STOP before implement.**
