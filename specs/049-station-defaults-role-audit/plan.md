# Implementation Plan: Station defaults role gate + audit (Issue #13)

**Branch**: `cursor/station-defaults-role-audit` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/049-station-defaults-role-audit/spec.md` (**AC-1..AC-5**; locked **Q1=B** / **Q2=B**; **0 open clarify questions**). Issue **#13** Lane A; **FULL gate**.

**Stage 2**: `plan` + `tasks` + `analyze` only. **STOP before implement.** **NO PR**. **NO product code this push.**

**Base**: `main` `daf6016d2efe85b1a91268ae214e42ddbb7737a9`.

**Clarify**: **0 open**. Q1=B → `Action = "settings.station_defaults"`. Q2=B → `DetailsJson = { stationId, before: { playerCount, mode }, after: { playerCount, mode } }` with actor on `ActorUserId` via `AuditService.AppendAsync`. Persian: unified `forbidden` API catalog; `cp.err.forbidden.manager` recorded out-of-fence.

## Summary

On base `daf6016d`, `PATCH /api/operator/stations/{stationId}/defaults` (`OperatorPanelController.UpdateDefaults`) loads a station via raw `AppDbContext`, optionally mutates `DefaultPlayerCount` / `DefaultPlayMode`, always `SaveChangesAsync`, and returns **200** — **no** role check, **no** audit.

Stage 3 (after explicit implement approval) will:

1. Move defaults update into **`StationService`** (DDD): inject `OperatorContext`; `RequireManager`-equivalent gate (Manager+Owner); apply today’s silent-ignore field rules; detect no-op; on real change append **one** audit via `AuditService` then save; return updated values for the thin controller response.
2. Thin `UpdateDefaults` to delegate to `StationService` (no role/audit logic left in the controller beyond HTTP mapping).
3. Add behavioural HTTP(+optional unit) tests that RED on base for Operator-403 / audit-on-change / no-op-no-audit, then GREEN after product edits.
4. Kill reachable mutants with behavioural proofs only; **no** migration; fence off bill/payment/wwwroot/`PackageRemoval*`.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 |
| Primary types | `StationService` (DomainServices.cs), thin `UpdateDefaults`, `AuditService`, `OperatorContext` |
| Audit | `Action = "settings.station_defaults"`; details Q2-B; `ActorUserId` from `AuditService` |
| Storage | Existing `stations` + `audit_log` — **no migration** |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory` / `[Collection("server")]`; optional DB-free unit with `Host=invalid.invalid` pattern |
| Target | Linux ubuntu net10 CI proves Server tests (HTTP + Postgres) |
| Gate profile | **FULL** — behavioural AC-1..AC-5 + reachable mutant kill; TDD; exact-SHA CI |
| Constraints | Stage 2 = specs only; Stage 3 = allow-list only; zero Lane bill/wwwroot; zero invented Persian; zero regex proofs |
| Scale | StationService ctor + one update method; thin controller; 1–2 new test files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **Q1=B** | `settings.station_defaults` | Constant audit action; tests filter on this string |
| **Q2=B** | `{ stationId, before:{playerCount,mode}, after:{playerCount,mode} }` + `ActorUserId` | Serialize anonymous/camelCase keys; `mode` = `PlayMode.ToString()`; assert before≠after on change |
| `@Ui/Ux` / `forbidden` | Unified catalog message; manager token out of fence | Throw `ApiException(403,"forbidden",…)`; do not edit `BillingExceptionUserMessages` |
| No-op | Applied equals pre-request → 0 audit | Compare after apply-rules; skip `AppendAsync`/`Stage` when equal |
| Validation | Keep silent ignore | Do not add new 400 codes |
| DDD | Service owns logic | Controller thin; inject `OperatorContext` into `StationService` |
| Fence | Off bill / CounterPayment / wwwroot / PackageRemoval | Explicit forbidden list |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/049-*/**` only | PASS |
| Planned Stage 3 fence = allow-list; zero forbidden paths | PASS |
| FULL gate: AC-1..AC-5 + reachable mutants behavioural | PASS |
| TDD RED→GREEN | PASS — tasks require RED first |
| DDD: logic in `StationService`, not controller | PASS |
| Zero regex/source-text proofs; zero invented Persian | PASS |
| No migration | PASS |
| Stage 2 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/049-station-defaults-role-audit/
├── spec.md                 # Feature spec + locked clarify (0 open)
├── clarify-questions.md    # Roster; Q1=B / Q2=B resolved
├── plan.md                 # This file
├── tasks.md                # Ordered TDD tasks + mutant matrix
└── analyze.md              # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Controllers/OperatorControllers.cs
└── UpdateDefaults / UpdateDefaultsRequest only — thin delegate to StationService

src/GameClub.Server/Services/DomainServices.cs
└── StationService only
    ├── ctor: add OperatorContext (keep AppDbContext + AuditService)
    ├── UpdateDefaultsAsync(...) — RequireManager → load → apply → no-op? → audit+save
    └── private RequireManager() matching existing Manager+Owner / 403 "forbidden"

tests/GameClub.Server.Tests/
├── StationDefaultsRoleAuditTests.cs       # NEW — HTTP + Postgres AC-1..AC-5
└── StationDefaultsRoleAuditUnitTests.cs   # NEW optional — DB-free Operator throw / no-op unit
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `OperatorControllers.cs` (`UpdateDefaults` path only) | `OperatorBillService.cs` |
| `DomainServices.cs` (`StationService` only) | `CounterPaymentRecording.cs` |
| New tests under `tests/GameClub.Server.Tests/**` | `wwwroot/**` |
| `specs/049-station-defaults-role-audit/**` | `PackageRemoval*` any path |
| | `Data/Migrations/**`, `AppDbContext` model edits, Middleware rewrites |
| | `.github/**`, `.cursor/**`, `scripts/**`, Kiosk/Guard/Shell/installer |

**Structure decision (normative flow)**:

```csharp
// StationService.UpdateDefaultsAsync (sketch — Stage 3)
RequireManager(); // Manager|Owner else ApiException(403, "forbidden", ...)
var id = StationIdNormalizer.Normalize(stationId);
var station = await db.Stations.FirstOrDefaultAsync(...) ?? throw not_found;
var before = (station.DefaultPlayerCount, station.DefaultPlayMode);
// apply PlayerCount 1..4 / Mode parse (today's rules)
if (no change vs before) {
  // no audit; optional SaveChanges skip; return current
}
await audit.AppendAsync(
  "settings.station_defaults",
  new {
    stationId = id,
    before = new { playerCount = before.Count, mode = before.Mode.ToString() },
    after = new { playerCount = station.DefaultPlayerCount, mode = station.DefaultPlayMode.ToString() },
  },
  ct);
// AppendAsync already SaveChanges; if Stage+single save preferred, match RoundingSettings pattern
return station;
```

Controller becomes: call service → `Ok(new { station.Id, station.DefaultPlayerCount, mode = station.DefaultPlayMode.ToString() })`.

Do **not** keep role/audit logic in the controller. Do **not** change `BillingExceptionUserMessages`. Do **not** add a migration.

---

## Detailed design (verified against `daf6016d`)

### 1. Role gate (AC-1, AC-2)

Mirror existing private `RequireManager()` bodies (`OperatorAuthService.cs:358–362`, `RoundingSettingsService.cs:235–240`):

- Allow `UserRole.Manager` and `UserRole.Owner`.
- Else throw `ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.")`.
- Middleware maps message → catalog `شما اجازهٔ این کار را ندارید.`

Call **before** mutating the station entity. Prefer before DB write; 404 for unknown station may still occur after the role check (Manager/Owner) as today.

### 2. Apply rules + no-op (AC-4)

Preserve today’s apply semantics:

- `PlayerCount is int pc && pc is >= 1 and <= 4` → set `DefaultPlayerCount`.
- `Mode is not null && Enum.TryParse<PlayMode>(Mode, true, out var mode)` → set `DefaultPlayMode`.
- Otherwise leave field unchanged (silent ignore).

**No-op** iff both stored values equal their pre-apply snapshots after those rules. On no-op: **zero** `settings.station_defaults` rows; return current values with **200**.

### 3. Audit on real change (AC-3 / Q1=B / Q2=B)

Exactly one new row:

| Field | Value |
| --- | --- |
| `Action` | `settings.station_defaults` |
| `ActorUserId` | `operatorContext.UserId` via `AuditService` |
| `DetailsJson` | `{ "stationId": "...", "before": { "playerCount": N, "mode": "Offline|Online" }, "after": { "playerCount": M, "mode": "..." } }` |

Partial change (only count or only mode) still produces **one** row with both before/after objects reflecting full default pair.

Prefer `audit.AppendAsync` (existing `StationService` style) **or** `Stage` + single `SaveChanges` (rounding style). Either is fine if exactly one row commits with the station mutation; do not double-save conflicting audits.

### 4. Thin controller (DDD / FR-006)

Replace inline `AppDbContext` use in `UpdateDefaults` with `stations.UpdateDefaultsAsync(...)`. Keep `UpdateDefaultsRequest` shape. Success JSON shape unchanged.

### 5. DI

`StationService` primary ctor today: `(AppDbContext db, AuditService audit)`. Add `Operator.OperatorContext context`. `AddScoped<StationService>()` already registered — no other DI file edit required if primary ctor injection resolves.

### 6. Tests (TDD)

New `StationDefaultsRoleAuditTests.cs` (HTTP + Postgres):

- Operator change attempt → 403 `forbidden`; DB unchanged; audit count for action unchanged (**AC-1**).
- Manager change → 200 + DB + one audit with Q1/Q2 fields + `ActorUserId` (**AC-2**, **AC-3**).
- Owner change → same (**AC-2**, **AC-3**).
- Manager no-op (same values / non-applying body) → 200; audit count unchanged (**AC-4**).
- Optional: anonymous → 401 plain text (regression).

Optional unit file: Operator `UpdateDefaultsAsync` throws 403 before write (`Host=invalid.invalid` pattern).

Assert via HTTP status, JSON `code`, EF reads of station + `AuditLog` — **never** regex on source.

### 7. Mutant intents (reachable; kill behaviourally)

| ID | Intent | Killer |
| --- | --- | --- |
| **MI-1** | Drop role gate → Operator succeeds | AC-1 HTTP |
| **MI-2** | Allow Operator in RequireManager | AC-1 HTTP |
| **MI-3** | Reject Owner | Owner AC-2 HTTP |
| **MI-4** | Wrong 403 code/status | AC-1 exact `forbidden` + 403 |
| **MI-5** | Audit on no-op | AC-4 count |
| **MI-6** | Skip audit on real change | AC-3 count + latest row |
| **MI-7** | Wrong `Action` string | AC-3 filter/assert |
| **MI-8** | Missing/wrong `stationId` in details | AC-3 DetailsJson |
| **MI-9** | Null/wrong `ActorUserId` | AC-3 ActorUserId |
| **MI-10** | Missing/swapped before/after | AC-3 DetailsJson values |
| **MI-11** | Mutate before role check (Operator write then fail) | AC-1 DB unchanged |
| **MI-12** | Always SaveChanges + Stage even when no-op path forgotten | AC-4 |

Zero survivors on app/product code. Record any unreachable MI with rationale in Stage 3 notes.

---

## Complexity tracking

| Item | Why needed |
| --- | --- |
| Inject `OperatorContext` into `StationService` | Role gate + actor path for defaults without controller logic |
| Explicit no-op compare | AC-4; base always SaveChanges and never audited |
| before/after in details | Q2=B lock (not optional) |

No new projects, no migration, no new middleware.

---

## Implementation phases (Stage 3 — after GO)

| Phase | Goal | Verify |
| --- | --- | --- |
| A | RED tests AC-1 / AC-3 / AC-4 on base | Targeted test filter fails for the right reasons |
| B | GREEN `StationService` + thin controller | Same filter green; fence clean |
| C | Kill MI-1..MI-12 behaviourally | Each mutant RED then restored; `git status --short` clean |
| D | Full `scripts/agent/test.sh all` once; CRLF=0 | Green; exact-SHA CI later |

---

## Out of scope (plan)

- `wwwroot/**` / `cp.err.forbidden.manager` wiring
- Editing `BillingExceptionUserMessages` / inventing Persian
- New validation codes; migrations; bill/payment paths; `PackageRemoval*`
- Opening a PR; implementing without `APPROVED: implement 049-station-defaults-role-audit`
