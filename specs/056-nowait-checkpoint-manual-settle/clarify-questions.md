# /speckit.clarify — 056-nowait-checkpoint-manual-settle (**RESOLVED**)

**Feature dir**: `specs/056-nowait-checkpoint-manual-settle`  
**Spec**: `spec.md` § Clarifications — **answers locked** (Q1=A, Q2=A, Q3=A = بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`).  
**Round**: clarify complete. This file remains the question roster. Answers are recorded verbatim in `spec.md`.

**Standing model authorization:** صادق (`t2184u`, 2026-12-23) authorized running remaining issues on plain Auto.

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## TECHNICAL

### Q1. Lock-wait mechanism

**Tag**: TECHNICAL

**Answer (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`): Q1 = A**

**`Q1 = A` (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`):** Transaction-scoped `SET LOCAL lock_timeout` + `SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE` (PostgreSQL `55P03` mapped to `409 session_busy`; zero pool leak).

**Options** (historical)

- **A)** PostgreSQL native `SET LOCAL lock_timeout = '<bounded ms>'` + `SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE` (zero CPU spin, transaction-scoped, still raises `55P03` → `409 session_busy` on genuine contention beyond the timeout). ← **LOCKED**
- **B)** Application-level retry loop on `55P03` around `FOR UPDATE NOWAIT` with bounded attempts and short delay.
- **C)** Product owners name another mechanism.

### Q2. Scope of bounded wait in `SessionService`

**Tag**: TECHNICAL

**Answer (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`): Q2 = A**

**`Q2 = A` (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`):** Bounded wait applied to `ResolveManualSettleAsync` ONLY (via `TimeSpan? lockWaitTimeout` on `ExecuteWithSessionWriteLockAsync`), keeping all other `ExecuteWithSessionWriteLockAsync` callers (`RecordCheckpointAsync`, `PauseAsync`, `StopAsync`, `ChangePlayerCountAsync`) and unrelated `NOWAIT` call sites (`SessionGameSupport.cs`, `SessionInternetSupport.cs`) on fast `NOWAIT` untouched.

**Live-code note (not a new question):** `ResumeAsync` and `RecordAcceptedCheckpointsAsync` also call `ExecuteWithSessionWriteLockAsync` on `88662ae7`. Q2=A still applies the wait to `ResolveManualSettleAsync` ONLY, so those two callers stay on fast `NOWAIT`.

**Options** (historical)

- **A)** Apply bounded wait ONLY to `ResolveManualSettleAsync` (via a `TimeSpan? lockWaitTimeout` parameter on `ExecuteWithSessionWriteLockAsync`), keeping other helper callers on fast `NOWAIT`. ← **LOCKED**
- **B)** Apply bounded wait to ALL `SessionService.ExecuteWithSessionWriteLockAsync` callers.
- **C)** Product owners name another scope.

### Q3. Bounded timeout duration

**Tag**: TECHNICAL

**Answer (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`): Q3 = A**

**`Q3 = A` (بن, 2026-12-23 13:11 Tehran, `ask-izgfvq`):** Default `2000ms` (`2s`) in production, overridable via options/DI in tests (e.g., `200ms–500ms`) for fast deterministic timeout verification.

**Options** (historical)

- **A)** Default `2000ms` (2s) in production, configurable (via options/config, e.g. `200ms`–`500ms` in tests) so the genuine-contention `409 session_busy` test runs fast and deterministically. ← **LOCKED**
- **B)** Fixed hardcoded `2000ms` (2s) with no test override.
- **C)** Product owners name another duration.

---

## BUSINESS

None. Issue #20 expected behaviour, S3-13 settle money, and Stage 0 AC-1..AC-10 already fix the product outcome: a raced checkpoint + settle must not linger in `ManualSettle`, must not double-bill, and must keep the existing HTTP codes.

## PERSIAN UI COPY

None. This lane changes no UI and invents no Persian copy. Existing `session_busy` operator text stays in `BillingExceptionUserMessages`.

---

## Stop condition

**0 open clarify questions.** Stage 1 `plan` / `tasks` / `analyze` follow. **STOP before implement.**
