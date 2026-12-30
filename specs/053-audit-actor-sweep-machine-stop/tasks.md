# Tasks: Audit actor for sweep and machine-key close (Issue #14)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/audit-actor-sweep-machine-stop`  
**Status**: Stage 2 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first** on base `a55b3ea5`, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. **`OperatorBillService.cs` 100% untouched.** Zero regex/source-text proofs. Zero invented Persian. One migration. OFF `wwwroot/**`, `openapi.json`, `OpenApiOperatorRoutesDriftTests.cs`, `PanelLoginLockTests.cs`, `Program.cs`, `PackageRemoval*`.

Locked: **Q1=B Q2=A Q3=A Q4=A Q5=A Q6=A Q7=A Q8=A Q9=A Q10=A Q11=A**.

**Frozen tokens**: `"system"` | `"machine-key"` | `"operator"`. Column `ActorKind` nullable max 32. `ActorUserId` unchanged.

**Companion mechanism (normative)**: scoped `AuditActorContext` + `AuditService` read. Do **not** edit `CreatePcPendingBillAsync`.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/053-audit-actor-sweep-machine-stop` before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and Q1–Q11 locks still hold
- [ ] T003 [P] Confirm base SHA `a55b3ea5145cb20a5efd8354985ae45373c02c91` ancestry; `CreatePcPendingBillAsync` still in `OperatorBillService.cs:855–911`; `DeadPcMonitor` still direct-inserts `session.stop`; `AuditService.Stage` still sets only `ActorUserId`
- [ ] T004 [P] Confirm fence never includes `OperatorBillService.cs`, `wwwroot/**`, `openapi.json`, `OpenApiOperatorRoutesDriftTests.cs`, `PanelLoginLockTests.cs`, `Program.cs`, kiosk stop callers, `ApiKeyMiddleware`, `PackageRemoval*`

**Checkpoint**: Implement unlocked. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`. Machine-key = `CreateClientWithKey()`. Operator = `CreateOperatorClientAsync()`. Sweep HTTP = `POST /api/internal/dead-pc-sweep`. Hosted sweep may reuse the factory flag from `ScopeGapIntegrationTests`. Assert EF `AuditLog.ActorKind` / `ActorUserId` and `DetailsJson` via `JsonDocument`. Never regex source. Never use `GET /api/audit` as the actor oracle.

**File**: `tests/GameClub.Server.Tests/AuditActorSweepMachineStopTests.cs` (NEW)

Schema may be added only as needed for tests to compile; in-scope actor asserts must still **RED** until writers are implemented.

### US1 — Sweep

- [ ] T1.1 [US1] Internal sweep due PC close → `session.stop` `reason=auto-close`, `ActorKind=="system"`, `ActorUserId==null` (**MI-1**, **MI-2**, **MI-3**) — **RED on base**
- [ ] T1.2 [P] [US1] Same close → `internet.auto_on` `reason=auto_close` same actor pair (**MI-8**) — **RED on base**
- [ ] T1.3 [P] [US1] Hosted sweep due close → same `"system"` pair on `session.stop` (**MI-4**) — **RED on base**
- [ ] T1.4 [P] [US1] When the close emits `pc_overshoot`, that row matches the sweep actor pair (**MI-10**)

### US2 — Machine-key close

- [ ] T1.5 [US2] Machine-key PC `POST /api/sessions/{id}/stop` (no cookie) → `session.stop` `reason=stop`, `ActorKind=="machine-key"`, `ActorUserId==null` (**MI-5**, **MI-7**) — **RED on base**
- [ ] T1.6 [P] [US2] Same PC stop → `internet.auto_on` `reason=pc_stop` same actor pair (**MI-9**) — **RED on base**
- [ ] T1.7 [P] [US2] Machine-key console stop → `session.stop` `"machine-key"` / null user; **no** requirement for `internet.auto_on` (**MI-6**)
- [ ] T1.8 [P] [US2] When machine-key PC stop emits `pc_overshoot`, that row is `"machine-key"` / null user (**MI-10**)
- [ ] T1.9 [P] [US2] In-scope `session.stop` `Action` and `DetailsJson` reasons unchanged (**MI-18**)

### US3 — Operator consistency

- [ ] T1.10 [US3] Operator `force-logout` → `session.stop` `ActorKind=="operator"`, `ActorUserId==` operator id (**MI-11**, **MI-22**)
- [ ] T1.11 [P] [US3] Operator station start → `session.start` `ActorKind=="operator"` and non-null `ActorUserId` (**MI-12**, **MI-14**)
- [ ] T1.12 [P] [US3] Machine-key stop **with** operator cookie → operator pair, **not** `"machine-key"` (**MI-13**)

### US4 — Out of scope + read API

- [ ] T1.13 [US4] Kiosk logout `session.stop` → `ActorKind==null`, `ActorUserId==null` (**MI-15**, **MI-22**)
- [ ] T1.14 [P] [US4] `user.login_locked` → `ActorUserId==null`, `ActorKind==null` (**MI-16**); do **not** edit `PanelLoginLockTests.cs`
- [ ] T1.15 [P] [US4] Machine-key `POST /api/sessions` `session.start` → `ActorKind==null` (**MI-17**, **MI-21**)
- [ ] T1.16 [P] [US4] `GET /api/audit` still returns objects with only `id` and `action` (**MI-19**, **Q9=A**)

**Checkpoint**: T1.1 / T1.5 fail for the right reasons on base. No Skip. No product attribution green yet.

---

## Phase 2 — GREEN product (allow-list only)

- [ ] P2.1 Add `AuditLogEntry.ActorKind`; map max length 32 in `AppDbContext`; one migration `*053AuditActorSweepMachineStop*`; update Designer + snapshot; **no** backfill SQL (**Q4=A**, **Q8=A**)
- [ ] P2.2 Add scoped `AuditActorContext`; register in `ServerApplication`; inject into `AuditService`
- [ ] P2.3 `AuditService.Stage` writes the Q7 pair (operator wins; else ambient `"system"`/`"machine-key"`; else null/null)
- [ ] P2.4 `DeadPcMonitor`: set `"system"` on the item scope; `CreatePcPendingBillAsync`; `audit.AppendAsync("session.stop", { sessionId, reason = "auto-close" })`; remove direct `AuditLog.Add` (**Q5=A**, **Q6=A**)
- [ ] P2.5 `SessionService.StopFromMachineKeyAsync`: set `"machine-key"` then existing `StopAsync`. Do **not** change shared `StopAsync` to stamp kiosk callers (**Q3=A**)
- [ ] P2.6 Thin `SessionsController.Stop` → `StopFromMachineKeyAsync` only
- [ ] P2.7 Do **not** edit `OperatorBillService.cs`, `Program.cs`, `AuditController`, `openapi.json`, wwwroot, kiosk callers, `ApiKeyMiddleware`, `PanelLoginLockTests.cs`
- [ ] P2.8 All T1.* green; existing sweep / stop / login-lock / S3 actor tests still green
- [ ] P2.9 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "AuditActorSweepMachineStop"` green
- [ ] P2.10 Diff fence: only allow-list + specs; `OperatorBillService.cs` absent from diff; CRLF=0; trailing LF

**Checkpoint**: SC-001..SC-006 green through HTTP/EF; forbidden paths untouched.

---

## Phase 3 — Mutants (MI-1..MI-22)

Apply one mutant at a time on app/product code; confirm named RED behavioural test; restore; confirm GREEN. Zero regex/source-text killers.

- [ ] V1 **MI-1** Sweep stop kind wrong → RED T1.1
- [ ] V2 **MI-2** Restore direct insert / skip AuditService → RED T1.1
- [ ] V3 **MI-3** Internal sweep `"machine-key"` → RED T1.1
- [ ] V4 **MI-4** Hosted ≠ HTTP kind → RED T1.3
- [ ] V5 **MI-5** Machine-key PC stop kind wrong → RED T1.5
- [ ] V6 **MI-6** Console stop kind wrong → RED T1.7
- [ ] V7 **MI-7** Machine-key stop writes a user id → RED T1.5
- [ ] V8 **MI-8** Sweep `internet.auto_on` kind wrong → RED T1.2
- [ ] V9 **MI-9** Machine-key `internet.auto_on` kind wrong → RED T1.6
- [ ] V10 **MI-10** `pc_overshoot` actor mismatch → RED T1.4/T1.8
- [ ] V11 **MI-11** force-logout not operator pair → RED T1.10
- [ ] V12 **MI-12** Operator start missing `"operator"` → RED T1.11
- [ ] V13 **MI-13** Ambient kind overwrites operator → RED T1.12
- [ ] V14 **MI-14** `"operator"` with null user → RED T1.11
- [ ] V15 **MI-15** Kiosk logout stamped machine-key → RED T1.13
- [ ] V16 **MI-16** login_locked gets ActorKind → RED T1.14
- [ ] V17 **MI-17** machine-key start stamped → RED T1.15
- [ ] V18 **MI-18** stop Action/DetailsJson changed → RED T1.9
- [ ] V19 **MI-19** GET `/api/audit` shape changed → RED T1.16
- [ ] V20 **MI-20** Out-of-scope new rows backfilled/stamped → RED T1.14/T1.15
- [ ] V21 **MI-21** ApiKeyMiddleware stamps all key requests → RED T1.15
- [ ] V22 **MI-22** Shared StopAsync always machine-key → RED T1.13 and T1.10
- [ ] V23 Record kill evidence; full `scripts/agent/test.sh all` (net10.0) once at end

**Checkpoint**: 22/22 reachable mutants killed behaviourally; zero survivors.

---

## Phase 4 — Polish

- [ ] T3.1 [P] Confirm `SessionsController.Stop` stays thin; actor rules live in `AuditService` / `SessionService` / `DeadPcMonitor`
- [ ] T3.2 [P] Confirm `OperatorBillService.cs` git diff is empty
- [ ] T3.3 [P] Confirm one migration; no trigger edit; no OpenAPI/wwwroot/Persian
- [ ] T3.4 [P] Confirm no new `Skip=`; CRLF=0; trailing LF
- [ ] T3.5 Do **not** write `APPROVED: implement` from this Stage 2 push
- [ ] T3.6 Stop before PR until parent GO

---

## Dependencies & execution order

- Phase 0 blocks product work.
- Phase 1 RED before Phase 2 GREEN.
- P2.1–P2.3 before close-path wiring.
- Phase 3 mutants only after green.

## Implementation strategy

1. Gate → RED sweep + machine-key actor tests.
2. GREEN schema, `AuditService`, ambient context, sweep + machine-key entry.
3. Kill MI-1..MI-22; full test run; wait for implement/PR GO.
