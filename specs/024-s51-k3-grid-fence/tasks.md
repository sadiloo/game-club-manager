# Tasks: S51-K3 FU-2 — Operator Grid Kiosk Connectivity Restart Fence

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-k3-grid-fence`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first**, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. Zero regex/source-text proofs. Zero edits to `GameClubWebApplicationFactory.cs`, `ServerApplication.cs`, Shell Windows IntegrationTests, migrations, UI, `.github`. Stage 1 push of specs only; **no PR** until later GO.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/024-s51-k3-grid-fence` (and any review notes on M-01..M-09)
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental product edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `264755ae693839e5274c5d7c8ebd1acdfaf72e691a704f6e185ebc3b5aad8407` unchanged
- [ ] T003 [P] Confirm fence: `git diff --name-only` will never include `GameClubWebApplicationFactory.cs`, `ServerApplication.cs`, `tests/GameClub.Shell.Windows.IntegrationTests/**`, migrations, `wwwroot/**`, `.github/**`

---

## Phase 1 — RED tests (no product green yet)

**Harness**: Existing `GameClubWebApplicationFactory` (or collection factory that already exposes `Clock` + `ProcessStartClock`). Set `factory.ProcessStartClock.ProcessStartedUtc` explicitly; reset to `DateTime.MinValue` in `DisposeAsync`. Real `GET /api/operator/grid`. Expect RED until Phase 2 (especially AC-1).

**File**: `tests/GameClub.Server.Tests/OperatorGridKioskConnectivityRestartFenceTests.cs` (name may vary; must stay under Server.Tests).

### US1 — restart fence + boundaries

- [ ] T1.1 [US1] AC-1: `processStart=T`, `now=T+5s`, `LastSeenUtc=T−1s` → grid `kioskConnected==false`; `kioskLastSeenUtc` raw equals stored (kills M-01, M-02, M-07)
- [ ] T1.2 [P] [US1] AC-2: `processStart=T`, `LastSeenUtc=T+2s`, `now=T+10s` → `true` (kills M-03, M-05)
- [ ] T1.3 [P] [US1] AC-3: `LastSeenUtc==processStart` (now=start+5s) → `true`; `processStart−1ms` → `false`
- [ ] T1.4 [P] [US1] AC-4: processStart far past; `LastSeenUtc==now−15s` → `true`; `now−15s−1ms` → `false` (kills M-06)
- [ ] T1.5 [P] [US1] AC-5: `LastSeenUtc==null` → `false`; no device → `false`; only revoked device → `false` (supports M-04)

### US2 — idle/play paths, selection, parity, non-PC

- [ ] T1.6 [US2] AC-6: same fenced rule on idle PC path (`:1297`) and open-session PC path (`:1366`) (kills M-09)
- [ ] T1.7 [P] [US2] M-08 setup: two non-revoked devices — older with fresh LastSeen, newer with stale — grid follows newer `PairedAtUtc`
- [ ] T1.8 [P] [US2] AC-7: for same station/instant, grid `kioskConnected` equals `KioskLastSeenConnectivity.IsConnected` / SessionInternetSupport shared-rule outcome
- [ ] T1.9 [P] [US2] AC-9: non-PC station `kioskConnected==false`; existing `PcInternetGridTests` (and peers) still green unmodified

**Checkpoint**: Phase 1 tests exist; AC-1 fails for the right reason on base (RED). No Skip. No product green.

---

## Phase 2 — GREEN product (allow-list only)

- [ ] P2.1 Add required `IKioskServerProcessStartClock processStartClock` to `OperatorGridService` primary ctor (`OperatorBillService.cs` — grid class only)
- [ ] P2.2 Convert `BuildInternetFields` to instance (or pass `processStartedUtc`) and replace `:1481` with `KioskLastSeenConnectivity.IsConnected(device?.LastSeenUtc, now, processStartClock.ProcessStartedUtc)`
- [ ] P2.3 Preserve device `OrderByDescending(PairedAtUtc)`, raw `kioskLastSeenUtc`, non-PC `Empty`, and all other internet fields
- [ ] P2.4 Confirm **no** `ServerApplication.cs` / factory edits; DI resolves new ctor param via existing singleton
- [ ] P2.5 All T1.1–T1.9 green
- [ ] P2.6 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "<new tests>"` green
- [ ] P2.7 Diff fence check: only allow-list + specs

**Checkpoint**: AC-1..AC-9 green through real host; factory untouched.

---

## Phase 3 — Mutants (M-01..M-09)

- [ ] V1 Apply M-01 → RED on T1.1 → restore → GREEN
- [ ] V2 Apply M-02 → RED on T1.1 → restore → GREEN
- [ ] V3 Apply M-03 → RED on T1.2 → restore → GREEN
- [ ] V4 Apply M-04 → RED on T1.1 and/or T1.5 → restore → GREEN
- [ ] V5 Apply M-05 → RED on T1.2 → restore → GREEN
- [ ] V6 Apply M-06 → RED on T1.4 → restore → GREEN
- [ ] V7 Apply M-07 → RED on T1.1 (real DI host) → restore → GREEN
- [ ] V8 Apply M-08 → RED on T1.7 → restore → GREEN
- [ ] V9 Apply M-09 → RED on T1.6 → restore → GREEN
- [ ] V10 Record kill evidence; `git status --short` clean after each restore; full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0 on touched files

**Checkpoint**: 9/9 mutants killed behaviourally; no regex proofs.

---

## Phase 4 — Polish

- [ ] T3.1 [P] Confirm no inline `AddSeconds(-15)` connectivity check remains in `OperatorGridService.BuildInternetFields`
- [ ] T3.2 [P] Confirm follow-up still outstanding: open free-use grid contact at `GetGridAsync` `:1234–1243` unchanged
- [ ] T3.3 [P] Confirm `DisposeAsync` resets `ProcessStartedUtc`; DB name carries `gameclub_test_` guard; no new `Skip=`
- [ ] T3.4 Stop before PR until parent GO; exact-SHA CI 5/5 is Stage 3 merge gate (SC-005)

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN).
- P2.1 before P2.2; P2.5 after both.
- Phase 3 mutants only after green + review comfort with locked M-01..M-09.
- T1.2–T1.5 / T1.7–T1.9 marked [P] where independent scenarios in the same or separate test methods; T1.1 and T1.6 may share fixtures carefully.

## Implementation strategy

1. Gate → RED grid HTTP/DB tests (AC-1 red on base).
2. GREEN ctor inject + shared-rule delegation in `OperatorGridService` only.
3. Kill M-01..M-09; full test run; wait for PR GO.
