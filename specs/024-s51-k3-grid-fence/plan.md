# Implementation Plan: S51-K3 FU-2 — Operator Grid Kiosk Connectivity Restart Fence

**Branch**: `cursor/s51-k3-grid-fence` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/024-s51-k3-grid-fence/spec.md` (AC-1..AC-9, M-01..M-09; **0 open business questions**).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until Stage 1 review + explicit implement approval.

**Base**: `main` `b709173483488a88bf92b5bd3c1a1be43fcbe650`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

**Criteria**: `/cursor/stores/bot/s51-k3-grid-fence/criteria.md` sha256 `264755ae693839e5274c5d7c8ebd1acdfaf72e691a704f6e185ebc3b5aad8407`.

## Summary

Inject existing `IKioskServerProcessStartClock` into `OperatorGridService` and replace the inline wall-15s check at `BuildInternetFields` `:1481` with `KioskLastSeenConnectivity.IsConnected(device?.LastSeenUtc, now, processStartClock.ProcessStartedUtc)`. Prove AC-1..AC-9 and kill M-01..M-09 via real `GET /api/operator/grid` HTTP/DB tests under `tests/GameClub.Server.Tests/**` only. No `ServerApplication.cs` / factory / UI / migration / Shell-integration edits.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 |
| Primary types | Evolve `OperatorGridService` only; reuse `IKioskServerProcessStartClock`, `KioskLastSeenConnectivity` |
| Storage | Existing `KioskDevices.LastSeenUtc` (no migration) |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory` / collection factories with `Clock` + `ProcessStartClock`; real HTTP grid |
| Target | Linux / ubuntu net10 CI proves Server tests (DB-backed grid) |
| Constraints | Strict file fence; TDD RED→GREEN; zero regex proofs; CRLF=0; no new Skip; zero PR #114 overlap |
| Scale | One service wiring + targeted grid tests |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business/UX | **0 open** | No product-policy forks; no new copy |
| Free-use grid contact `:1234–1243` | Out of fence (criteria §1) | Document follow-up only; do not change |
| DI registration | Existing singleton resolves new ctor param | **No** `ServerApplication.cs` edit |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| Strict fence (OperatorGridService + Server.Tests only) | PASS |
| TDD RED→GREEN; no weakened asserts | PASS — tasks require RED first |
| Behavioural HTTP/DB proofs; zero regex | PASS |
| Zero overlap with PR #114 | PASS |
| Push Stage 1 specs only; **no PR** this stage | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/024-s51-k3-grid-fence/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Operator/OperatorBillService.cs
└── OperatorGridService ONLY
    ├── primary ctor: add IKioskServerProcessStartClock processStartClock (required)
    ├── GetGridAsync: unchanged aside from BuildInternetFields gaining process start
    └── BuildInternetFields: replace :1481 inline 15s with KioskLastSeenConnectivity.IsConnected

tests/GameClub.Server.Tests/
├── OperatorGridKioskConnectivityRestartFenceTests.cs   # NEW — AC-1..AC-9 HTTP/DB killers
└── (optional small helpers colocated / private in test file) — factory UNCHANGED
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `src/GameClub.Server/Operator/OperatorBillService.cs` (`OperatorGridService` only) | `GameClubWebApplicationFactory.cs` |
| New/targeted files under `tests/GameClub.Server.Tests/**` | `ServerApplication.cs` |
| `specs/024-s51-k3-grid-fence/**` | Migrations; `wwwroot/**` / UI; `.github/**` |
| | `tests/GameClub.Shell.Windows.IntegrationTests/**` (PR #114) |
| | `OperatorBillService` billing class edits; any other `src/**` |

**Structure decision**: Keep `BuildInternetFields` as a private helper on `OperatorGridService`. Because it is currently `private static` and the process-start clock is a primary-ctor capture, Stage 3 MUST either (a) convert it to an **instance** method and read `processStartClock.ProcessStartedUtc`, or (b) keep it static and add a `DateTime processStartedUtc` parameter from `GetGridAsync`. Prefer **(a)** — matches SessionInternetSupport’s “service owns the clock, helper evaluates the rule” shape and avoids threading an extra arg through both call sites (`:1269`, `:1333`). Normative line:

```csharp
var kioskConnected = KioskLastSeenConnectivity.IsConnected(
    device?.LastSeenUtc,
    now,
    processStartClock.ProcessStartedUtc);
```

Do **not** pass `DateTime.MinValue`, `clock.UtcNow`, or `now` as process start.

---

## Detailed design (verified against `b7091734`)

### 1. Ctor + DI (AC-8 / M-07)

**Current** (`OperatorBillService.cs:1213–1217`):

```csharp
public sealed class OperatorGridService(
    AppDbContext db,
    SessionService sessions,
    IClock clock,
    RateConfigService rates)
```

**Target**:

```csharp
public sealed class OperatorGridService(
    AppDbContext db,
    SessionService sessions,
    IClock clock,
    RateConfigService rates,
    IKioskServerProcessStartClock processStartClock)
```

- Required parameter — no default value.
- `ServerApplication.cs:169` `AddScoped<OperatorGridService>()` stays; DI already has `AddSingleton<IKioskServerProcessStartClock, KioskServerProcessStartClock>()` at `:152`.
- `OperatorBillService` class ctor untouched.
- No `new OperatorGridService(` call sites exist (verified).

### 2. Connectivity delegation (AC-1..AC-5 / M-01..M-06)

**Current** (`:1481`):

```csharp
var kioskConnected = device?.LastSeenUtc is DateTime seen && seen >= now.AddSeconds(-15);
```

**Target**: call `KioskLastSeenConnectivity.IsConnected` as above.

Preserve unchanged in the same method:
- Non-PC early return `InternetGridFields.Empty` (`:1472–1475`)
- Device pick: `Where(StationId).OrderByDescending(PairedAtUtc).FirstOrDefault()` (`:1478–1480`)
- `KioskLastSeenUtc: device?.LastSeenUtc` raw (`:1519`)
- All other internet/toggle/rate preview fields

### 3. Idle vs playing projection (AC-6 / M-09)

Both idle (`:1269` → `:1297`) and play (`:1333` → `:1366`) already project `idleInet` / `playInet` from `BuildInternetFields`. One helper fix covers both paths — do not fork connectivity per path.

### 4. Test seams (reuse, do not edit factory)

| Seam | Location | Usage |
| --- | --- | --- |
| `factory.Clock` (`TestMutableClock`) | `GameClubWebApplicationFactory` | Set `now` for AC timelines |
| `factory.ProcessStartClock` (`MutableKioskServerProcessStartClock`) | same | Set `ProcessStartedUtc`; **reset to `DateTime.MinValue` in `DisposeAsync`** (pattern: `KioskLastSeenRestartFenceDbTests`) |
| `S3TestHelpers.ResetAsync` / `RegisterPc` / `StartSession` | existing | Seed PC + session |
| Pair device helpers | existing collection tests (`KioskHttpLastSeenContactTests`, `KioskLastSeenRestartFenceDbTests`) | Pair non-revoked device; set `LastSeenUtc` via EF |
| Operator client | `CreateOperatorClientAsync` | `GET /api/operator/grid` |

Collection: prefer existing `"server"` or `"pr52-r4-http-lastseen"` depending on which factory the new tests need; do **not** invent a new factory type that edits `GameClubWebApplicationFactory.cs`.

DB guard: tests must run only under existing `gameclub_test_*` isolation (factory already enforces).

### 5. Parity with SessionInternetSupport (AC-7)

Reference implementation (`SessionInternetSupport.cs:246–259`):

```csharp
return KioskLastSeenConnectivity.IsConnected(
    device?.LastSeenUtc,
    clock.UtcNow.UtcDateTime,
    processStart.ProcessStartedUtc);
```

Grid test for AC-7: for the same station after seeding LastSeen + clocks, assert grid JSON `kioskConnected` equals `KioskLastSeenConnectivity.IsConnected(...)` (and/or internet-toggle `kioskConnected` when a session is open — same rule).

### 6. Mutant map (locked; behavioural killers only)

| ID | Mutation | Named killer |
| --- | --- | --- |
| M-01 | Revert `:1481` to `seen >= now.AddSeconds(-15)` | AC-1 → expect `false` |
| M-02 | Pass `DateTime.MinValue` as processStartedUtc | AC-1 → `false` |
| M-03 | Pass `now` as processStartedUtc | AC-2 → expect `true` |
| M-04 | Use `PairedAtUtc` instead of `LastSeenUtc` | AC-1 (paired after start, last-seen before) / AC-5 null |
| M-05 | Use `clock.UtcNow` as process start | AC-2 → `true` |
| M-06 | Window 0 / inline `-16` s | AC-4 both edges |
| M-07 | Drop ctor param; local `DateTime.MinValue` | AC-1 through real DI host |
| M-08 | `OrderBy(PairedAtUtc)` instead of descending | Two devices: older fresh / newer stale → expect newer’s result |
| M-09 | Hard-code `kioskConnected = true` on idle **or** play path | AC-6 both paths |

Rules: one mutant at a time; compile; RED on named test; restore; kill only recorded PIDs; no `pkill -f` / `-P`. Optional pure helper extract may add local non-DB extras for M-01..M-06 — not required if HTTP/DB killers already cover them.

### 7. Follow-up (not this PR)

`GetGridAsync` `:1234–1243` still passes raw `LastSeenUtc` into `KioskFreeUseReadModel.ForOpenRow` for open free-use `noContact` on the grid. Deliberately unchanged (criteria §1 / PR #112 Option A / N1).

---

## Implementation phases (Stage 3 preview)

1. **RED**: Author HTTP/DB grid tests for AC-1..AC-9 under `tests/GameClub.Server.Tests/**` — expect AC-1 red on base.
2. **GREEN**: Ctor inject + `BuildInternetFields` delegation only in `OperatorGridService`.
3. **Mutants**: Kill M-01..M-09 one-by-one; restore clean tree after each.
4. **Verify**: `scripts/agent/build.sh` Server; targeted Server.Tests; full `scripts/agent/test.sh all` once; fence + CRLF checks.

## Complexity tracking

None — single ctor param + one-line rule delegation; reuses existing domain helper and DI seam.
