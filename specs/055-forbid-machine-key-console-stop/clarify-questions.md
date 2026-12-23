# /speckit.clarify — 055-forbid-machine-key-console-stop (**RESOLVED**)

**Feature dir**: `specs/055-forbid-machine-key-console-stop`  
**Spec**: `spec.md` § Clarifications — **answers locked** (Final Product Decision + Q1–Q6 = صادق `t2172s7955` / بن, 2026-12-23 05:47 Tehran, `ask-52jntg`).  
**Round**: clarify complete. This file remains the question roster; do **not** edit options to “pick” winners here. Answers are recorded verbatim in `spec.md`.

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## BUSINESS

### Product decision. May a machine key stop a console session?

**Tag**: BUSINESS (صادق)

**Answer (صادق, `t2172s7955`, locked 2026-12-23 05:47 Tehran, `ask-52jntg` via بن):**

Stopping a console session via the machine-key path (`POST /api/sessions/{id}/stop`) is forbidden and must only be possible from the operator panel.

### Q1. What HTTP status, code, and envelope does the refusal use?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Answer (locked 2026-12-23 05:47 Tehran, `ask-52jntg`):**

HTTP `403 Forbidden`, code `machine_console_stop_forbidden`, standard `{error, code, message}` error envelope.

**Options** (historical, Stage 0)

- **A)** 403 `machine_console_stop_forbidden` ← **LOCKED**
- **B)** 409
- **C)** 400 `not_pc` (reuse)

### Q2. Are Paused console sessions also forbidden on the machine-key path?

**Tag**: BUSINESS (صادق)

**Answer (locked 2026-12-23 05:47 Tehran, `ask-52jntg`):**

Yes — `Paused` console sessions are also forbidden via the machine-key path.

**Options** (historical, Stage 0)

- **A)** Yes, every console status that can still be playing/paused ← **LOCKED**
- **B)** Open only
- **C)** Product owners name the statuses

### Q3. Is a refused attempt audited?

**Tag**: BUSINESS (صادق)

**Answer (locked 2026-12-23 05:47 Tehran, `ask-52jntg`):**

Zero side effects — write NO audit log row for a rejected attempt.

**Options** (historical, Stage 0)

- **A)** Un-audited ← **LOCKED**
- **B)** Audit `session.stop_refused`
- **C)** Product owners name another audit

### Q4. Does operator `force-logout` on consoles stay allowed?

**Tag**: BUSINESS (صادق)

**Answer (locked 2026-12-23 05:47 Tehran, `ask-52jntg`):**

Operator `force-logout` on consoles remains allowed and untouched.

**Options** (historical, Stage 0)

- **A)** Yes, it is the operator panel ← **LOCKED**
- **B)** Also forbid force-logout on consoles
- **C)** Product owners decide

### Q5. Mixed `X-Api-Key` + operator cookie on `/api/sessions/{id}/stop` for a console?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Answer (locked 2026-12-23 05:47 Tehran, `ask-52jntg`):**

A request carrying both `X-Api-Key` and an operator cookie on `/api/sessions/{id}/stop` for a console must still be rejected (`403 machine_console_stop_forbidden`).

**Options** (historical, Stage 0)

- **A)** Refused ← **LOCKED**
- **B)** Allowed as operator
- **C)** Product owners decide

### Q6. Precedence versus existing 404 / 409?

**Tag**: TECHNICAL (بن)

**Answer (locked 2026-12-23 05:47 Tehran, `ask-52jntg`):**

Check order: `404 not_found` first, then console guard (`403 machine_console_stop_forbidden`) BEFORE the `409` state check.

**Options** (historical, Stage 0)

- **A)** New refusal before existing 409s; 404 first ← **LOCKED**
- **B)** Existing 409s first
- **C)** Product owners pin another order

---

## Resolved without a new product question

These Stage 0 items are **not** open. They are answered by the Stage 1 brief / Stage 0 fence / live code, and are recorded here so clarify stays at **0 open**:

- **Q7** Document the new 4xx in `openapi.json`? **Resolved: no.** Lane B fence is **OFF** `openapi.json` (zero overlap with Lane A #9). Follow-up after #9 if needed.
- **Q8** Close Issue #23 with this PR? **Process**, not a product rule. Stage 1 opens no PR.
- **TimedTable / `!= Pc` vs `== Console`**: Stage 0 called these equivalent because it assumed `StationKind` has only Pc and Console. Live `Catalog.cs` also has `TimedTable = 2` (seeded virtual `buffet-only`). The locked product decision is **console** sessions. Guard keys on `StationKind.Console`. TimedTable stays on today’s path. This is applying the lock, not a new business choice.
- **English `message` text**: Q1 locked the envelope, not Persian copy. `/api/sessions/*` is not `/api/operator/*`, so the thrown English `ApiException` message is returned. Zero invented Persian. Technical default recorded in `spec.md` FR-014.

No `[NEEDS CLARIFICATION]` markers remain.

---

## Stop condition

**0 open clarify questions.** Stage 1 `plan` / `tasks` / `analyze` follow. **STOP before implement.**
