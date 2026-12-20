# Implementation Plan: S51-K3 — Kiosk Heartbeat & `LastSeen` Recovery After Server Restart

**Branch**: `cursor/s51-k3-kiosk-heartbeat-lastseen` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/021-s51-k3-kiosk-heartbeat-lastseen/spec.md` (G1–G4, AC-1..AC-9, MI-1..MI-10; **0 open business questions**).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until review locks concrete mutants and an explicit implement approval for `specs/021-s51-k3-kiosk-heartbeat-lastseen`.

**Base**: `main` `d1c1c720824fc336a2ee2a95cf6867bd10f483f1`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Add a shared server rule `KioskLastSeenConnectivity` gated by a once-per-process `IKioskServerProcessStartClock`, wire it into in-lane call sites (`SessionInternetSupport`, free-use live-contact), and bypass the HTTP LastSeen 30 s throttle when stored LastSeen is before process start. On the kiosk, kick one heartbeat on every `Connected` transition without a second concurrent loop, decide NoResponse from monotonic ack age, and keep down-state pacing + session adopt→Playing. Prove with deterministic Server + Kiosk.Core tests and a Windows real server-restart integration test. **Option A**: zero file overlap with PR #110 — do **not** touch `OperatorBillService.cs:1442` (follow-up after #110).

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0; Kiosk.Core netstandard/net10.0 (+ net48 compile); Windows integration net48/net10 |
| Primary types | NEW `KioskLastSeenConnectivity`, `IKioskServerProcessStartClock` / `KioskServerProcessStartClock`; evolve middleware, SessionInternetSupport, free-use read path, `KioskRuntime`, `KioskStationStatus` |
| Storage | Existing `KioskDevices.LastSeenUtc` (no migration) |
| Testing | xUnit via `scripts/agent/test.sh`; fake `IClock` + fake process-start clock (Server); fake transport + `TestDelayAsync` / `TestHeartbeatInterval` (Core); Windows out-of-process server restart harness |
| Target | Linux proves Server + Core unit; Windows CI proves net48 + kiosk integration (K12) |
| Constraints | Option A fence (no PR #110 files); one shared rule; once-per-process start clock; zero sleeps in unit correctness; zero regex proofs; DEV-28 named if seen |
| Scale | Per-device LastSeen + per-kiosk heartbeat loop |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business/UX | **0 open** (Q8 / B12 / D3 already technical) | No product-policy forks; no new copy |
| Option A sequencing | Ship shared rule + in-lane sites + kiosk half now; grid `:1442` after #110 | Stage 3 allow-list excludes `OperatorBillService.cs` and all PR #110 paths |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| Option A zero PR #110 overlap | PASS — fence listed below |
| TDD RED→GREEN; no weakened asserts | PASS — tasks require RED first |
| Deterministic unit tests (no sleep / no regex) | PASS |
| Windows K12 real-restart proof planned | PASS |
| No push / no PR this stage (user Stage 1 stop) | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/021-s51-k3-kiosk-heartbeat-lastseen/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/
├── Kiosk/
│   ├── KioskLastSeenConnectivity.cs              # NEW — shared pure rule
│   ├── IKioskServerProcessStartClock.cs          # NEW
│   ├── KioskServerProcessStartClock.cs           # NEW — capture once at construction
│   ├── KioskDeviceAuthMiddleware.cs              # EVOLVE — throttle bypass when LastSeen < process start
│   ├── KioskFreeUseReportService.cs              # EVOLVE only if needed to pass process start into read model
│   └── KioskFreeUseReadModel.cs                  # EVOLVE — fence pre-start LastSeen as not live contact
├── Services/
│   └── SessionInternetSupport.cs                 # EVOLVE — IsKioskConnectedAsync → shared rule
└── ServerApplication.cs                          # EVOLVE — DI singleton process-start clock

src/GameClub.Kiosk.Core/
└── Runtime/
    ├── KioskRuntime.cs                           # EVOLVE — Connected kick; monotonic last-ack; Stop cancels kick
    └── KioskStationStatus.cs                     # EVOLVE — NoResponse from monotonic age (API may add overload / elapsed param)

tests/GameClub.Server.Tests/
├── KioskLastSeenConnectivityTests.cs             # NEW — fence + 15 s window (fake clocks)
├── KioskHttpLastSeenContactTests.cs              # ADAPT/ADD — first contact after restart writes despite throttle
└── (new or extended) SessionInternetSupport / free-use fence tests — asserts add-only on existing suites

tests/GameClub.Kiosk.Core.Tests/
├── KioskHeartbeatConnectedKickTests.cs           # NEW — kick, concurrency, stop, pacing
├── KioskMonotonicAckNoResponseTests.cs           # NEW — ±1 h wall jump
└── KioskReconnectCoreTests.cs                    # KEEP — add-only if needed; never weaken

tests/GameClub.Kiosk.Windows.IntegrationTests/
└── Server/ (or adjacent) WindowsKioskServerRestartLastSeenTests.cs  # NEW — real process restart K12 proof
```

### Stage 3 file fence — zero overlap with PR #110

| Allow (this PR) | Forbidden (PR #110 / Option A) |
| --- | --- |
| `src/GameClub.Server/Kiosk/KioskLastSeenConnectivity.cs` (new) | `src/GameClub.Server/Operator/OperatorBillService.cs` |
| `src/GameClub.Server/Kiosk/IKioskServerProcessStartClock.cs` (new) | `src/GameClub.Server/Operator/MemberBillComposer.cs` |
| `src/GameClub.Server/Kiosk/KioskServerProcessStartClock.cs` (new) | `src/GameClub.Billing/Accounts.cs` |
| `src/GameClub.Server/Services/SessionInternetSupport.cs` | `src/GameClub.Billing/Payments.cs` (and any `PaymentSplitter.cs`) |
| `src/GameClub.Server/Kiosk/KioskFreeUseReportService.cs` | `src/GameClub.Server/Operator/CounterPaymentRecording.cs` |
| `src/GameClub.Server/Kiosk/KioskFreeUseReadModel.cs` | `src/GameClub.Server/Operator/OperatorBuffetServices.cs` |
| `src/GameClub.Server/Kiosk/KioskDeviceAuthMiddleware.cs` | `src/GameClub.Server/Controllers/OperatorControllers.cs` |
| `src/GameClub.Server/ServerApplication.cs` (DI only) | `src/GameClub.Server/Services/DomainServices.cs` |
| `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs` | `tests/GameClub.Billing.Tests/**` incl. `S51_12_*` / `S51_15_*` |
| `src/GameClub.Kiosk.Core/Runtime/KioskStationStatus.cs` | `tests/GameClub.Server.Tests/S51_12_*` / `S51_15_*` |
| New/non-weakening tests under Server.Tests, Kiosk.Core.Tests, Kiosk.Windows.IntegrationTests | `specs/018-s51-12-15-*/**` |
| `specs/021-s51-k3-kiosk-heartbeat-lastseen/**` | Any other PR #110 path |

**Follow-up (not this PR):** after #110 merges, one-line change at `OperatorBillService.cs:1442` to call `KioskLastSeenConnectivity`.

**Structure decision**: Keep LastSeen as persisted UTC; fence at read time with process start. Do not invent a new DB column. Kiosk kick interrupts/cancels the interval delay rather than spawning a second supervisor loop.

---

## Detailed design

### 1. `IKioskServerProcessStartClock` / `KioskServerProcessStartClock`

```csharp
internal interface IKioskServerProcessStartClock
{
    DateTime ProcessStartedUtc { get; }
}
```

- **Production**: singleton registered in `ServerApplication.cs`; constructor captures `IClock.UtcNow.UtcDateTime` **once** (or `DateTime.UtcNow` at construction if clock not yet available — prefer injected `IClock` at host build so tests can freeze).
- **Tests**: fake with mutable/fixed `ProcessStartedUtc`.
- **Ban (MI-2)**: reading “now” as process start on every call; shifting start with wall clock after capture in production.

### 2. `KioskLastSeenConnectivity` (shared pure rule)

```csharp
internal static class KioskLastSeenConnectivity
{
    public static bool IsConnected(DateTime? lastSeenUtc, DateTime nowUtc, DateTime processStartedUtc)
        => lastSeenUtc is DateTime seen
           && seen >= processStartedUtc
           && seen >= nowUtc.AddSeconds(-15);

    // Free-use / live-contact: treat pre-start LastSeen as absent for presence.
    public static DateTime? EffectiveLastContactUtc(DateTime? lastSeenUtc, DateTime processStartedUtc)
        => lastSeenUtc is DateTime seen && seen >= processStartedUtc ? seen : null;
}
```

- Exact helper shape may use instance methods with injected start clock — behaviour above is normative.
- **MI-1**: omitting `seen >= processStartedUtc` must fail SC-001.
- **MI-3**: any in-lane site reintroducing `AddSeconds(-15)` alone must fail review/mutant.

### 3. `SessionInternetSupport.IsKioskConnectedAsync`

- Replace local `device.LastSeenUtc >= now.AddSeconds(-15)` (`:254`) with `KioskLastSeenConnectivity.IsConnected(..., processStart.ProcessStartedUtc)`.
- Inject / resolve `IKioskServerProcessStartClock` via the existing call path (parameter or scoped service — Stage 3 picks the minimal seam that keeps callers compiling).

### 4. Free-use live contact

- `KioskFreeUsePresence` keeps **180 s** NoContact for post-start contacts.
- Before calling presence, map LastSeen through `EffectiveLastContactUtc` (or equivalent) so pre-start LastSeen → null → not “live”.
- Touch `KioskFreeUseReadModel` / `KioskFreeUseReportService` only as needed to pass process start; do not change report JSON field names.

### 5. `KioskDeviceAuthMiddleware` throttle bypass (AC-2 / MI-4)

Current (`:55-62`): write if `lastSeen is null || age >= 30`.

Add: **also write** when `lastSeen < processStartedUtc` (even if age &lt; 30 s).

```text
write if lastSeen is null
      OR (contactUtc - lastSeen) >= 30s
      OR lastSeen < processStartedUtc
```

### 6. Kiosk Connected kick (AC-3 / MI-5 / MI-6 / MI-7)

In `KioskRuntime`:

- On `ForwardConnectionStatus` when phase == `Connected`, signal a kick (e.g. cancel/replace the interval `Task.Delay` via linked CTS, or set a kick flag observed by the loop) so the next attempt runs promptly.
- **Must not** start a second `RunHeartbeatAsync` / increment supervisor loop unboundedly for kicks alone.
- `HeartbeatLoopStartCount` remains a supervisor metric; kicks do not spawn extra supervisors.
- Link kick CTS to heartbeat/stop token; after Stop/Dispose, kick is no-op; no leaked CTS/Task per reconnect; no unobserved exceptions.
- After kick Invoke (or attempt), resume normal `TestHeartbeatInterval` cadence.
- One Invoke in flight: if already invoking, kick does not overlap a second Invoke.

### 7. Monotonic ack age (AC-7 / MI-8)

- On successful ack, record monotonic timestamp (`_monotonic.ElapsedMilliseconds` or injected clock) in addition to or instead of wall UTC for NoResponse.
- `KioskStationStatus.ResolveState` (and callers) compare elapsed monotonic age to `NoServerResponseAfterSeconds` (12), not `utcNow - lastHeartbeatAckUtc`.
- Keep `LastSuccessfulHeartbeatAckUtc` for display/logs if useful; NoResponse MUST NOT depend on it.
- Tests: advance monotonic independently of any `DateTime`; ±1 h wall jump leaves decision unchanged.

### 8. Down-state pacing (AC-6 / MI-9)

- Preserve: delay on every loop iteration (including failure path); supervisor `Task.Delay(100ms)` between loop restarts; `HeartbeatTransportFailed` 30 s monotonic debounce.
- Connected kick while down: at most one extra attempt per Connected edge, not a spin.
- Assert attempt counts over fake-time windows in Core tests.

### 9. Session continuity (AC-5 / MI-10)

- Do not clear `_sessionId` on transport Connected/Disconnected.
- Keep `ApplyAcknowledgement` adopt→Playing order unchanged.
- Heartbeat request continues to send `SessionId` when non-empty.
- Regression pins in existing Core tests; add reconnect-with-session assertion if gap exists.

### 10. Windows K12 real-restart proof

New integration test (Windows harness) that:

1. Pairs/runs a kiosk against the live out-of-process server.
2. Restarts the **server process** (not Guard; not DEV-28).
3. Asserts with log evidence:
   - Server reports not connected before first post-restart heartbeat.
   - Server reports connected within AC-4 bound after listening.
   - Kiosk receives ≥1 ack after restart.
   - No manual re-pair.
4. Does **not** rewrite harness exit code/result.
5. If DEV-28 appears, fail/report by that name — do not silently retry as K12.

Reuse `OutOfProcessLiveServer` / `KioskIntegrationBackend.DeviceLastSeenUtcAsync` patterns where possible.

### 11. Test plan (deterministic + Windows)

| Scenario | Pins |
| --- | --- |
| LastSeen before start → not connected | AC-1, MI-1, MI-2 |
| LastSeen ≥ start and within 15 s → connected | AC-1 |
| SessionInternetSupport uses shared rule | AC-1, MI-3 |
| Free-use pre-start LastSeen not live | AC-1, MI-3 |
| HTTP first contact after restart writes despite &lt;30 s age | AC-2, MI-4 |
| Hub heartbeat flips connected | AC-2 |
| Connected → immediate Invoke | AC-3, MI-5 |
| N reconnects → ≤N kicks, one loop / one in-flight | AC-3, MI-6 |
| Stop → no Invokes / kick no-op | AC-8, MI-7 |
| ±1 h wall jump NoResponse unchanged | AC-7, MI-8 |
| Down-state pacing bound + debounce | AC-6, MI-9 |
| SessionId retained; adopt→Playing | AC-5, MI-10 |
| Existing R1..R7 / HTTP LastSeen / ReconnectCore / status | AC-9 |
| Windows real restart four evidence points | AC-4, SC-005 |

### 12. Mutant candidates (review locks concrete diffs before Stage 3)

| Intent | Candidate kill idea (not yet locked) |
| --- | --- |
| **MI-1** | `IsConnected` omits `seen >= processStartedUtc` |
| **MI-2** | Process start read as `clock.UtcNow` per call / shifted after capture |
| **MI-3** | `SessionInternetSupport` (or free-use) keeps local `AddSeconds(-15)` / unfenced LastSeen |
| **MI-4** | Middleware throttle still skips when LastSeen &lt; process start |
| **MI-5** | Connected does not kick (full interval wait) |
| **MI-6** | Kick starts second concurrent loop / overlapping Invoke / HeartbeatLoopStartCount growth |
| **MI-7** | Kick/loop runs after Stop; CTS not linked |
| **MI-8** | NoResponse still uses `DateTime.UtcNow - LastSuccessfulHeartbeatAckUtc` |
| **MI-9** | Failure path drops delay / supervisor restart without ≥100 ms; failures not reset on ack |
| **MI-10** | `_sessionId` cleared/reset on reconnect |

---

## Complexity tracking

| Violation | Why needed | Simpler alternative rejected because |
| --- | --- | --- |
| New process-start clock + shared helper | AC-1 / MI-1–3 require one fence everywhere in-lane | Only editing SessionInternetSupport leaves free-use / future sites divergent; clearing LastSeen on startup is destructive and races multi-instance |
| Connected kick seam | AC-3 / G2 | Shortening the global interval would flood while down (violates AC-6) |
| Defer OperatorBillService `:1442` | Option A zero overlap with open PR #110 | Editing `:1442` now collides with billing PR files |

---

## Implementation notes (Stage 3)

- Use `scripts/agent/build.sh` / `scripts/agent/test.sh` per AGENTS.md.
- Linux: Server + Kiosk.Core net10.0 tests; net48 Kiosk.Core **compile** via build script.
- Windows CI on PR head required for K12 integration proof (SC-007).
- Trailing LF / `CRLF=0` on all touched text files.
- Diff fence check before push: zero paths from the Forbidden table.
