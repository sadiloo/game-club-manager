# Implementation Plan: Audit actor for sweep and machine-key close (Issue #14)

**Branch**: `cursor/audit-actor-sweep-machine-stop` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/053-audit-actor-sweep-machine-stop/spec.md` (locked **Q1=B Q2=A Q3=A Q4=A Q5=A Q6=A Q7=A Q8=A Q9=A Q10=A Q11=A**; **0 open clarify questions**). Issue **#14** Lane B.

**Stage 2**: `plan` + `tasks` + `analyze` only. **STOP before implement.** **NO PR**. **NO product / test / migration code this push.**

**Base**: `main` `a55b3ea5145cb20a5efd8354985ae45373c02c91`.

## Summary

On base `a55b3ea5`, `AuditService.Stage` stores only `ActorUserId = OperatorContext.UserId`. Sweep `DeadPcMonitor` inserts `session.stop` without `AuditService` and without actor fields. Machine-key `POST /api/sessions/{id}/stop` therefore writes null-actor close rows. Companion `internet.auto_on` / `pc_overshoot` are staged inside `OperatorBillService.CreatePcPendingBillAsync` (`OperatorBillService.cs:855–911`), which this lane **must not edit**.

Stage 3 (after explicit implement approval) will:

1. Add nullable `ActorKind` (`varchar(32)`) via one EF migration named after this spec ID.
2. Make `AuditService.Stage` write a consistent actor pair:
   - operator user present → `ActorUserId = userId`, `ActorKind = "operator"`
   - else ambient `"system"` / `"machine-key"` → `ActorUserId = null`, that `ActorKind`
   - else → both null (out-of-scope writers)
3. Propagate non-operator kinds through a **scoped `AuditActorContext`** so companion `AppendAsync` calls inside untouched `OperatorBillService.cs` inherit `"system"` or `"machine-key"`.
4. Route sweep `session.stop` through `AuditService` and set ambient `"system"` on the per-session sweep scope.
5. Add a thin machine-key stop entry on `SessionService` that sets ambient `"machine-key"`; `SessionsController.Stop` only delegates.
6. Prove with behavioural EF tests (TDD RED→GREEN) and kill the mutant catalog below. Leave `GET /api/audit`, `openapi.json`, kiosk closes, login-lock, and historical rows unchanged.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 |
| Primary types | `AuditService`, new `AuditActorContext`, `DeadPcMonitor`, `SessionService`, thin `SessionsController.Stop` |
| Storage | PostgreSQL `audit_log` + **one** migration |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory`; `CreateClientWithKey()`; `CreateOperatorClientAsync()`; EF reads of `AuditLog` |
| Target | Linux ubuntu net10 CI proves Server tests |
| Constraints | Stage 2 = specs only; Stage 3 allow-list only; **zero** `OperatorBillService.cs`; zero wwwroot/OpenAPI; TDD; DDD; zero regex proofs |
| Scale | One column; one scoped context; ~4 product files + migration artifacts + 1–2 test files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **Q1=B** | Close rows + `internet.auto_on` + `pc_overshoot` | Tests assert companions on first PC close |
| **Q2=A** | `"system"` / `"machine-key"` / `"operator"` | Freeze those three strings; max length 32 is enough |
| **Q3=A** | Only `POST /api/sessions/{id}/stop` is machine-key | Do **not** set ambient kind in shared `StopAsync`; kiosk callers unchanged |
| **Q4=A** | Nullable `ActorKind` max 32; keep `ActorUserId` | One migration; no sentinel GUIDs; no JSON-only actor |
| **Q5=A** | Both sweep entries `"system"` | `DeadPcMonitor` sets `"system"`; internal HTTP must not set `"machine-key"` |
| **Q6=A** | Sweep `session.stop` via `AuditService` | Remove `DeadPcMonitor` direct `AuditLog.Add` |
| **Q7=A** | Operator pair; no mixed attribution | `AuditService` prefers operator user over ambient kind |
| **Q8=A** | Forward-only; trigger untouched | Migration `AddColumn` only; no `UPDATE audit_log`; do not edit `Program.cs` |
| **Q9=A** | Read API / OpenAPI untouched | Tests read EF, not `GET /api/audit` |
| **Q10=A** | Login-lock unchanged | Do not edit `PanelLoginLockTests.cs`; new tests may read the row |
| **Q11=A** | Zero UI / Persian / wwwroot | No copy work |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/053-*/**` only | PASS |
| Planned Stage 3 fence respects Lane B | PASS — `OperatorBillService.cs` forbidden |
| TDD RED→GREEN | PASS — tasks require RED first |
| DDD: actor logic in services, thin controller | PASS |
| Zero regex/source-text proofs; zero invented Persian | PASS |
| One migration named after spec ID | PASS |
| Stage 2 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/053-audit-actor-sweep-machine-stop/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Data/Entities/Entities.cs
└── AuditLogEntry.ActorKind (string?)

src/GameClub.Server/Data/AppDbContext.cs
└── AuditLogEntry mapping: ActorKind HasMaxLength(32), optional

src/GameClub.Server/Data/Migrations/
├── <timestamp>_053AuditActorSweepMachineStop.cs          # AddColumn only
├── <timestamp>_053AuditActorSweepMachineStop.Designer.cs
└── AppDbContextModelSnapshot.cs                         # ActorKind on AuditLogEntry

src/GameClub.Server/Services/AuditActorContext.cs         # NEW scoped ambient kind
src/GameClub.Server/Services/DomainServices.cs
├── AuditService — resolve actor pair (Q7)
├── DeadPcMonitor — set "system"; AppendAsync session.stop
└── SessionService — StopFromMachineKeyAsync sets "machine-key" then StopAsync

src/GameClub.Server/Controllers/ApiControllers.cs
└── SessionsController.Stop only — thin delegate to StopFromMachineKeyAsync

src/GameClub.Server/ServerApplication.cs
└── AddScoped<AuditActorContext>()

tests/GameClub.Server.Tests/
└── AuditActorSweepMachineStopTests.cs                   # NEW behavioural HTTP+EF
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| Paths in the allow-list above | `src/GameClub.Server/Operator/OperatorBillService.cs` |
| `specs/053-audit-actor-sweep-machine-stop/**` | `src/GameClub.Server/wwwroot/**` |
| | `src/GameClub.Server/openapi.json` |
| | `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs` |
| | `tests/GameClub.Server.Tests/PanelLoginLockTests.cs` |
| | `src/GameClub.Server/Program.cs` |
| | `AuditController` / `GET /api/audit` |
| | Kiosk `StopAsync` callers |
| | `ApiKeyMiddleware` (must not stamp every API-key request) |
| | `PackageRemoval*` |
| | `.github/**`, `.cursor/**`, `scripts/**` |

**Structure decision — companion propagation without editing `OperatorBillService.cs`**:

`CreatePcPendingBillAsync` is owned by `OperatorBillService.cs`. It already calls `audit.AppendAsync("pc_overshoot", …)` and `audit.AppendAsync("internet.auto_on", …)`. Those calls resolve the **same scoped** `AuditService` as the close. Stage 3 therefore:

1. Registers scoped `AuditActorContext { string? NonOperatorKind }`.
2. Injects it into `AuditService`.
3. Sets `NonOperatorKind = "system"` at the start of each `DeadPcMonitor` per-session scope, **before** `CreatePcPendingBillAsync`.
4. Sets `NonOperatorKind = "machine-key"` in `SessionService.StopFromMachineKeyAsync`, **before** `StopAsync` (which calls `CreatePcPendingBillAsync` on PC).
5. Leaves kiosk / other callers on plain `StopAsync` with ambient kind unset.

`AuditService.Stage` then applies Q7:

```csharp
if (operatorContext.UserId is Guid userId)
{
    actorUserId = userId;
    actorKind = "operator";
}
else if (auditActorContext.NonOperatorKind is "system" or "machine-key")
{
    actorUserId = null;
    actorKind = auditActorContext.NonOperatorKind;
}
else
{
    actorUserId = null;
    actorKind = null;
}
```

Operator presence **wins**. Ambient `"machine-key"` on a request that also has an operator cookie still writes the operator pair. `"operator"` is never written with a null user id.

Do **not** put this logic in `SessionsController` beyond a one-line delegate. Do **not** set ambient kind in `ApiKeyMiddleware`. Do **not** edit `OperatorBillService.cs`.

Sweep `session.stop` after Q6:

```csharp
auditActorContext.NonOperatorKind = "system";
await operatorBills.CreatePcPendingBillAsync(session, lastAccepted, "auto_close", "auto-close", ct);
await audit.AppendAsync("session.stop", new { sessionId = session.Id, reason = "auto-close" }, ct);
```

Keep the existing `{ sessionId, reason = "auto-close" }` payload. `AppendAsync` already `SaveChanges`; the surrounding sweep transaction still commits bill + audits together.

---

## Detailed design (verified against `a55b3ea5`)

### 1. Schema (Q4=A, Q8=A)

- Entity: `public string? ActorKind { get; set; }`
- EF: optional, `HasMaxLength(32)`
- Migration name: contains `053AuditActorSweepMachineStop` (or `053-audit-actor-sweep-machine-stop`); timestamp **after** `20261220140000`
- `Up`: `AddColumn<string>(name: "ActorKind", table: "audit_log", maxLength: 32, nullable: true)`
- `Down`: drop that column
- **No** `UPDATE` / backfill SQL
- Do not touch `Program.ApplyAuditImmutabilityAsync`

### 2. Ambient context

New scoped class, not `AsyncLocal` (sweep uses explicit DI scopes; scoped context matches `AuditService` / `OperatorContext` lifetimes). Not stored on `OperatorContext` (that type is operator identity).

### 3. Machine-key entry (Q3=A, DDD)

`SessionsController.Stop` today calls `sessions.StopAsync(id, ct)`. Change only that action to `sessions.StopFromMachineKeyAsync(id, ct)`. Shared `StopAsync` stays the kiosk/operator implementation and does **not** set `"machine-key"`.

Operator `force-logout` keeps calling `StopAsync` with a populated `OperatorContext` → `"operator"`.

### 4. Sweep (Q5=A, Q6=A)

`DeadPcMonitor` already resolves `AuditService` in the per-item scope and currently ignores it for `session.stop`. Resolve `AuditActorContext` from the same scope, set `"system"`, call `CreatePcPendingBillAsync`, then `audit.AppendAsync("session.stop", …)`.

Hosted service and `POST /api/internal/dead-pc-sweep` need **no** actor logic.

### 5. Operator rows (Q7=A)

Every `AuditService.Stage` with `OperatorContext.UserId` writes `"operator"`. This includes operator start / force-logout / settings, not only closes. Out-of-scope unauthenticated writers stay null/null.

### 6. Tests (TDD)

New `AuditActorSweepMachineStopTests.cs`, `[Collection("server")]`, factory clients:

- Machine-key: `factory.CreateClientWithKey()`
- Operator: `factory.CreateOperatorClientAsync()`
- Sweep HTTP: `POST /api/internal/dead-pc-sweep` on the machine-key client after advancing the fake clock ≥ 10 minutes past last checkpoint (reuse scenario 13 timing)
- Hosted sweep: enable factory background sweep the same way `ScopeGapIntegrationTests.hosted_dead_pc_sweep_auto_closes_with_fake_clock` does
- Assert EF `ActorKind` / `ActorUserId`; parse `DetailsJson` with `JsonDocument`
- `pc_overshoot`: arrange a PC close that produces `OvershootAlert` (grace/overshoot path already used by B2 tests); if a given arrange does not emit the row, the companion test still requires `internet.auto_on`
- No `Skip=`; no sleeps except the existing hosted-sweep poll already used by ScopeGap if the hosted path is reused; prefer the internal HTTP sweep for deterministic close
- Do **not** assert actor via `GET /api/audit`

RED on base: `ActorKind` is absent / tests fail because in-scope rows are not `"system"` / `"machine-key"`. Schema may land with the RED tests so they compile; writer behaviour must still be RED before GREEN product attribution.

### 7. Mutant intents (reachable; kill behaviourally)

| ID | Intent | Killer |
| --- | --- | --- |
| **MI-1** | Sweep `session.stop` `ActorKind` not `"system"` | US1 HTTP/hosted EF assert |
| **MI-2** | Sweep still direct-inserts without `AuditService` / without kind | US1 `ActorKind` |
| **MI-3** | Internal HTTP sweep labelled `"machine-key"` | US1 internal sweep assert `"system"` |
| **MI-4** | Hosted sweep labelled differently from HTTP sweep | US1 both entries |
| **MI-5** | Machine-key PC `session.stop` not `"machine-key"` | US2 PC stop |
| **MI-6** | Machine-key console `session.stop` not `"machine-key"` | US2 console stop |
| **MI-7** | Machine-key close writes a non-null `ActorUserId` | US2 `ActorUserId` null |
| **MI-8** | Sweep `internet.auto_on` not `"system"` | US1 companion |
| **MI-9** | Machine-key `internet.auto_on` not `"machine-key"` | US2 companion |
| **MI-10** | In-scope `pc_overshoot` actor mismatch | US1/US2 overshoot companion when row exists |
| **MI-11** | Operator `force-logout` not `"operator"` or loses `ActorUserId` | US3 force-logout |
| **MI-12** | Operator `AuditService` row missing `"operator"` | US3 operator start |
| **MI-13** | Ambient non-operator kind overwrites operator user | US3 mixed cookie + machine-key stop |
| **MI-14** | `"operator"` written with null `ActorUserId` | US3 pair consistency |
| **MI-15** | Kiosk logout `session.stop` stamped `"machine-key"` | US4 kiosk logout |
| **MI-16** | `user.login_locked` gets a non-null `ActorKind` | US4 login-lock read |
| **MI-17** | Machine-key `session.start` stamped `"machine-key"` | US4 machine-key start |
| **MI-18** | `session.stop` `Action` or `DetailsJson` reason changed | US1/US2 payload asserts |
| **MI-19** | `GET /api/audit` response shape changed | US regression: GET still `{id, action}` only |
| **MI-20** | Migration backfills historical `ActorKind` | New-row asserts + no historical rewrite required; optional EF check that a pre-inserted null stays null if a fixture exists — otherwise migration SQL review is **not** a source-regex proof; behavioural: existing login-lock/kiosk new rows stay null |
| **MI-21** | Ambient kind set in `ApiKeyMiddleware` (all API-key audits stamped) | US4 machine-key start |
| **MI-22** | Shared `StopAsync` always sets `"machine-key"` | US4 kiosk logout + US3 force-logout |

Zero survivors on app/product code. Zero source-regex killers.

---

## Complexity tracking

| Item | Why needed |
| --- | --- |
| New `ActorKind` column | Q4=A; `ActorUserId` cannot name system/machine-key |
| Scoped `AuditActorContext` | Companions live in fenced `OperatorBillService.cs` |
| `StopFromMachineKeyAsync` | Q3=A: shared `StopAsync` must not stamp kiosk closes |
| Operator-wins rule in `AuditService` | Q7=A |

No new projects. No OpenAPI. No UI.

---

## Implementation phases (Stage 3 — after GO)

| Phase | Goal | Verify |
| --- | --- | --- |
| A | RED behavioural tests on base | Targeted filter fails for missing actor attribution |
| B | GREEN schema + writers + thin controller | Same filter green; `OperatorBillService.cs` untouched |
| C | Kill MI-1..MI-22 behaviourally | Each mutant RED then restored |
| D | Full `scripts/agent/test.sh all` once; CRLF=0 | Green |

---

## Out of scope (plan)

- Editing `OperatorBillService.cs`
- Kiosk actor labels; login-lock test edits; backfill; trigger edits
- `GET /api/audit` / `openapi.json` / wwwroot / Persian
- Implementing without `APPROVED: implement specs/053-audit-actor-sweep-machine-stop`
- Opening a PR in Stage 2
