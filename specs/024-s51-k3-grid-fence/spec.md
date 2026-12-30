# Feature Specification: S51-K3 FU-2 — Operator Grid Kiosk Connectivity Restart Fence

**Feature Branch**: `cursor/s51-k3-grid-fence` (git); SpecKit dir `specs/024-s51-k3-grid-fence`

**Created**: 2026-12-20

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Push of Stage 1 artifacts only; **no PR**.

**Input**: Locked Criteria (`/cursor/stores/bot/s51-k3-grid-fence/criteria.md`, sha256 `264755ae693839e5274c5d7c8ebd1acdfaf72e691a704f6e185ebc3b5aad8407`) — **AC-1..AC-9**, **M-01..M-09** verbatim. Completes the post-#112 / Option A follow-up deferred from `specs/021-s51-k3-kiosk-heartbeat-lastseen` (grid `kioskConnected` at `OperatorGridService.BuildInternetFields`).

**Base commit**: `b709173483488a88bf92b5bd3c1a1be43fcbe650` (`main`)

**Scope fence (Stage 3)**:
- **Allow**: `src/GameClub.Server/Operator/OperatorBillService.cs` — **`OperatorGridService` only** (ctor + `GetGridAsync` / `BuildInternetFields` wiring). New/targeted tests under `tests/GameClub.Server.Tests/**`. This `specs/024-*/**`.
- **Forbidden**: `GameClubWebApplicationFactory.cs`, `ServerApplication.cs`, migrations, UI/`wwwroot/**`, `.github/**`, `tests/GameClub.Shell.Windows.IntegrationTests/**` (zero overlap with PR #114), `OperatorBillService` class body (non-grid), any other `src/**` file.

**Product / UX**: No new operator-facing copy, panels, or screens. `kioskConnected` / `kioskLastSeenUtc` JSON field names and shapes stay. Restart “not connected” semantics already ruled technical (021 Q8 / B12 / D3).

---

## Goal

Make `GET /api/operator/grid` `kioskConnected` use the same restart-fenced rule as the rest of the server: `KioskLastSeenConnectivity.IsConnected(lastSeen, now, processStartedUtc)`. After a server process restart, a PC station’s pre-start `LastSeenUtc` MUST NOT show connected on the operator grid even when still inside the wall-clock 15 s window. Wire by injecting existing `IKioskServerProcessStartClock` into `OperatorGridService` and replacing the sole remaining inline `AddSeconds(-15)` connectivity check.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `b709173483488a88bf92b5bd3c1a1be43fcbe650` |
| Criteria hash | **PASS** — sha256 `264755ae693839e5274c5d7c8ebd1acdfaf72e691a704f6e185ebc3b5aad8407` |
| Feature dir | **PASS** — `specs/024-s51-k3-grid-fence` (local highest `022`; open PR #114 holds `023-webview2-reports-test`) |
| Git branch | **PASS** — `cursor/s51-k3-grid-fence` |
| Goal already met on base? | **NO** — see ground truth |
| Fence vs PR #114 | **PASS** — Shell Windows IntegrationTests forbidden |

### Observed `main` (`b7091734`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Target site | `Operator/OperatorBillService.cs:1481` inside **`OperatorGridService.BuildInternetFields`** (private static, ~1463–1525). Class starts at `:1213`. |
| Current connected check | `var kioskConnected = device?.LastSeenUtc is DateTime seen && seen >= now.AddSeconds(-15);` — **no** restart fence |
| `OperatorGridService` ctor | `(AppDbContext db, SessionService sessions, IClock clock, RateConfigService rates)` — **no** `IKioskServerProcessStartClock` |
| DI | `ServerApplication.cs:169` `AddScoped<OperatorGridService>()`; process-start clock already `AddSingleton<IKioskServerProcessStartClock, KioskServerProcessStartClock>()` at `:152` |
| Sole consumer | `OperatorControllers.cs:35` → `GET /api/operator/grid`; no `new OperatorGridService(` in src/ or tests/ |
| JSON fields | Idle path `:1297` / play path `:1366` set `kioskConnected` from `InternetGridFields.KioskConnected`; `kioskLastSeenUtc` is raw `device?.LastSeenUtc` (`:1519`) |
| Device selection | Non-revoked devices loaded `:1224`; per-station newest by `PairedAtUtc` descending `:1478–1480`; non-PC → `InternetGridFields.Empty` (`KioskConnected=false`) `:1472–1475` |
| Shared rule | `Kiosk.KioskLastSeenConnectivity.IsConnected(DateTime? lastSeenUtc, DateTime nowUtc, DateTime processStartedUtc)` + `ConnectedWithinSeconds = 15` |
| Process-start clock | `IKioskServerProcessStartClock.ProcessStartedUtc`; prod `internal sealed KioskServerProcessStartClock`; test seam `MutableKioskServerProcessStartClock` |
| Factory seam | `GameClubWebApplicationFactory.ProcessStartClock` = `MutableKioskServerProcessStartClock(DateTime.MinValue)` DI-substituted; reset to `MinValue` in collection dispose — **do not edit factory** |
| Parity reference | `SessionInternetSupport.IsKioskConnectedAsync` already calls `KioskLastSeenConnectivity.IsConnected` with injected process start (`:246–259`) |
| Out-of-fence follow-up | `GetGridAsync` `:1234–1243` feeds raw `LastSeenUtc` into `KioskFreeUseReadModel.ForOpenRow` (open free-use `noContact` on grid) — **not** restarted-fenced here; record only |

---

## Clarifications

### `/speckit.clarify` — 2026-12-20

**0 open business questions.**

Rationale (locked criteria § header + §1–§3): AC-1..AC-9, the sole target site, DI/ctor shape, shared-rule reuse, and out-of-fence free-use grid contact are already decided. Restart “not connected” window remains technical (021 Q8 / B12 / D3). No new operator UI copy. No product-policy forks.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain.

Technical design choices locked by criteria (not business Qs):
- Inject required `IKioskServerProcessStartClock` into `OperatorGridService` primary ctor (no optional/default, no `DateTime.MinValue` fallback, no `new KioskServerProcessStartClock` inside the service).
- Delegate connectivity to `KioskLastSeenConnectivity.IsConnected`; remove inline `AddSeconds(-15)`.
- No `ServerApplication.cs` edit (existing singleton resolves the new ctor param).
- Free-use open-row `noContact` via raw LastSeen at `:1234–1243` stays out of this lane (follow-up).

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-grid** | Operator grid still uses wall 15 s only at `:1481` after PR #112 fenced SessionInternetSupport / free-use / middleware | **AC-1..AC-9** — inject process-start clock; delegate to shared rule; prove via real `GET /api/operator/grid` |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Restart-fenced grid connectivity (Priority: P1)

As an operator viewing the station grid after a server restart, every PC station whose kiosk has not yet contacted this process MUST show `kioskConnected: false` even when persisted `LastSeenUtc` is still within 15 s of wall now. After a post-start LastSeen within the 15 s window, the same tile MUST show `true`. Raw `kioskLastSeenUtc` MUST still return the persisted value.

**Why this priority**: Closes the last unfenced operator-facing connectivity signal left after S51-K3 / PR #112.

**Independent Test**: Real HTTP `GET /api/operator/grid` against `GameClubWebApplicationFactory` with `factory.Clock` + `factory.ProcessStartClock.ProcessStartedUtc` set explicitly; PC station + paired non-revoked device; assert JSON `kioskConnected` / `kioskLastSeenUtc`. Reset `ProcessStartedUtc` to `DateTime.MinValue` in `DisposeAsync`. DB name must carry `gameclub_test_` guard (existing factory isolation).

**Acceptance Scenarios**:

1. **Given** `processStart = T`, `now = T+5s`, `LastSeenUtc = T−1s` (within wall 15 s, before start), **When** `GET /api/operator/grid`, **Then** `kioskConnected == false` and `kioskLastSeenUtc` equals the raw stored value (**AC-1**, **M-01**, **M-02**, **M-07**).
2. **Given** `processStart = T`, `LastSeenUtc = T+2s`, `now = T+10s`, **When** grid is read, **Then** `kioskConnected == true` (**AC-2**, **M-03**, **M-05**).
3. **Given** `LastSeenUtc == processStart` with `now = start+5s`, **When** grid is read, **Then** `true`; **Given** `LastSeenUtc == processStart − 1 ms`, **Then** `false` (**AC-3**).
4. **Given** processStart far in the past, **When** `LastSeenUtc == now − 15 s`, **Then** `true`; **When** `now − 15 s − 1 ms`, **Then** `false` (**AC-4**, **M-06**).
5. **Given** `LastSeenUtc == null`, or no device for the station, or only a revoked device, **When** grid is read for that PC station, **Then** `kioskConnected == false` (**AC-5**, **M-04** partial).

---

### User Story 2 — Idle + playing paths + device selection parity (Priority: P1)

As an operator, the same restart fence MUST apply on an idle PC tile (`:1297` path) and on a station with an open session (`:1366` path). Newest non-revoked device by `PairedAtUtc` remains the contact source. Non-PC stations stay `kioskConnected == false`. Grid `kioskConnected` MUST match `SessionInternetSupport`’s shared-rule result for the same station/instant.

**Why this priority**: Prevents a false “connected” on one tile path while the other is fenced; keeps operator internet actions and grid chips consistent.

**Independent Test**: Same factory/HTTP grid tests covering idle vs open-session PC stations; two-device PairedAtUtc ordering; console/non-PC tile; compare grid boolean to `KioskLastSeenConnectivity.IsConnected` / SessionInternetSupport outcome for the same clock instant (**AC-6**, **AC-7**, **AC-9**, **M-08**, **M-09**).

**Acceptance Scenarios**:

1. **Given** an idle PC with post-start LastSeen in window, **When** grid is read, **Then** `kioskConnected == true`; same for a Playing PC (**AC-6**, **M-09**).
2. **Given** two non-revoked devices on one station (older fresh LastSeen / newer stale LastSeen), **When** grid is read, **Then** result follows the **newer** `PairedAtUtc` device (**AC** device selection / **M-08**).
3. **Given** the same station/instant, **When** comparing grid `kioskConnected` to SessionInternetSupport’s shared-rule evaluation, **Then** they are equal (**AC-7**).
4. **Given** a non-PC station, **When** grid is read, **Then** `kioskConnected == false`; existing grid field tests stay green unmodified (**AC-9**).

---

### User Story 3 — Required DI wiring, no local rule copy (Priority: P1)

As a maintainer, `OperatorGridService` MUST take `IKioskServerProcessStartClock` as a required constructor parameter and MUST call `KioskLastSeenConnectivity.IsConnected` — no optional default, no `DateTime.MinValue` fallback, no constructing `KioskServerProcessStartClock` inside the service, no remaining inline `AddSeconds(-15)` connectivity check in `BuildInternetFields`.

**Why this priority**: Locks the architecture so the factory’s DI-substituted clock actually drives the grid (proves **AC-8** / **M-07** behaviourally).

**Independent Test**: AC-1 through the real host with factory clock substitution proves the injected seam is live; no source-regex proofs.

**Acceptance Scenarios**:

1. **Given** the real test host with `ProcessStartClock` set to T and LastSeen before T, **When** grid is read, **Then** `false` — proving the DI seam is used (**AC-8**, **M-07**).
2. **Given** Stage 3 complete, **When** reviewing `BuildInternetFields`, **Then** connectivity is only via `KioskLastSeenConnectivity.IsConnected` (**AC-8**, **M-01**).

---

### Edge Cases

- Pre-start LastSeen exactly 1 ms before process start → not connected (AC-3).
- LastSeen exactly at `now − 15 s` with processStart far past → connected; 1 ms older → not (AC-4).
- Only revoked device(s) on station → treated as no usable device → `false` (AC-5); revoked rows are already excluded from the `:1224` load.
- Non-PC / `InternetGridFields.Empty` unchanged (AC-9).
- Open free-use `noContact` on grid (`:1234–1243`) intentionally unchanged this lane.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: For PC stations, `GET /api/operator/grid` MUST set `kioskConnected` false when `LastSeenUtc` is before `IKioskServerProcessStartClock.ProcessStartedUtc`, even if within wall 15 s of now. `kioskLastSeenUtc` MUST still expose the raw persisted value.
- **FR-002 (AC-2 / AC-3 / AC-4)**: `kioskConnected` MUST be true only when `KioskLastSeenConnectivity.IsConnected(device?.LastSeenUtc, now, processStartedUtc)` is true (LastSeen ≥ process start **and** within `ConnectedWithinSeconds` = 15 of now), including the documented start and window boundaries.
- **FR-003 (AC-5)**: Null LastSeen, no device for station, and only-revoked-device cases MUST yield `kioskConnected == false` for PC stations.
- **FR-004 (AC-6)**: Idle (`:1297`) and open-session (`:1366`) paths MUST both use the same fenced `BuildInternetFields` result — no path-local hard-code.
- **FR-005 (AC-7)**: For the same station/instant, grid `kioskConnected` MUST equal the shared-rule value used by `SessionInternetSupport` (both via `KioskLastSeenConnectivity.IsConnected`).
- **FR-006 (AC-8)**: `OperatorGridService` MUST take `IKioskServerProcessStartClock` as a required primary-ctor parameter (no optional/default, no MinValue fallback, no in-service `new KioskServerProcessStartClock`). Connectivity MUST delegate to `KioskLastSeenConnectivity.IsConnected`; no inline `AddSeconds(-15)` connectivity check may remain in `BuildInternetFields`.
- **FR-007 (AC-9)**: Non-PC stations remain `kioskConnected == false` via `InternetGridFields.Empty`. All other grid fields stay behaviourally unchanged; existing grid tests stay green unmodified.
- **FR-008 (device selection / M-08)**: Among non-revoked devices for a station, newest by `PairedAtUtc` remains the LastSeen source (`OrderByDescending(PairedAtUtc).FirstOrDefault()`).
- **FR-009 (fence)**: Stage 3 MUST NOT edit `GameClubWebApplicationFactory.cs`, `ServerApplication.cs`, migrations, UI, `.github/**`, or `tests/GameClub.Shell.Windows.IntegrationTests/**`.
- **FR-010 (TDD / proofs)**: Failing real HTTP/DB grid tests first (AC-1 red on base), then green. Kill **M-01..M-09** with behavioural DB/HTTP tests only — **zero** source-regex proofs. New DB tests carry `gameclub_test_` DB guard and reset `ProcessStartedUtc` in `DisposeAsync`.
- **FR-011 (follow-up, out of scope)**: Open free-use grid `noContact` / `lastContactUtc` via raw LastSeen at `GetGridAsync` `:1234–1243` is **not** changed here (PR #112 Option A / N1). Record as follow-up only.

### Key Entities

- **OperatorGridService**: scoped service building operator grid tiles; sole Stage 3 app edit site.
- **IKioskServerProcessStartClock**: existing once-per-process start instant (already DI-registered).
- **KioskLastSeenConnectivity**: existing shared pure rule (`IsConnected`, `ConnectedWithinSeconds = 15`).
- **InternetGridFields.KioskConnected / KioskLastSeenUtc**: grid JSON projection fields.
- **KioskDevice.LastSeenUtc / PairedAtUtc / IsRevoked**: device contact + selection inputs.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: AC-1..AC-9 all proven by real `GET /api/operator/grid` HTTP/DB tests on ubuntu net10 CI (PC station, paired non-revoked device where applicable).
- **SC-002**: M-01..M-09 each compile, applied one at a time, produce a named RED behavioural test, then restored (`git status --short` clean). 9/9 killed. No regex/source-text killers.
- **SC-003**: Release `-warnaserror` 0W/0E for GameClub.Server(+.Tests); local non-DB Server tests green; full `scripts/agent/test.sh all` (net10.0) green once at end of Stage 3.
- **SC-004**: Diff fence: only allow-list paths + this specs dir; CRLF=0; no new `Skip=`.
- **SC-005**: Exact-SHA CI 5/5 green on the reviewed Stage 3 SHA (ubuntu net10, windows net48+net10, kiosk integration, shell, installer) — Stage 3 gate, not Stage 1.

---

## Assumptions

- `KioskLastSeenConnectivity` and `IKioskServerProcessStartClock` from PR #112 remain the normative rule and seam; this lane only wires the grid.
- Factory already substitutes `MutableKioskServerProcessStartClock`; tests set `ProcessStartedUtc` explicitly and reset in `DisposeAsync` without editing the factory.
- `AddScoped<OperatorGridService>()` continues to resolve the new ctor param via existing singleton registration — no `ServerApplication.cs` change.
- Spec number `024` is correct because open PR #114 owns `specs/023-webview2-reports-test/`.
- Follow-up free-use grid contact fence (`:1234–1243`) is intentionally deferred.

---

## Out of scope

- Editing `ServerApplication.cs` / `GameClubWebApplicationFactory.cs`
- Migrations, UI, `.github/**`, Shell Windows IntegrationTests (PR #114)
- Changing 15 s window, heartbeat, middleware throttle, or SessionInternetSupport
- Fencing open free-use `noContact` on the grid (`:1234–1243`)
- Any `OperatorBillService` (billing) class changes
- `/speckit.implement` in Stage 1
