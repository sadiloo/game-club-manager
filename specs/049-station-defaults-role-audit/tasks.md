# Tasks: Station defaults role gate + audit (Issue #13)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/station-defaults-role-audit`  
**Status**: Stage 2 — tasks written; **STOP before implement**.  
**Rule**: **FULL gate**. TDD — **RED tests first** on base `daf6016d`, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. Zero regex/source-text proofs. Zero invented Persian. Zero migrations. Strictly OFF `OperatorBillService.cs`, `CounterPaymentRecording.cs`, `wwwroot/**`, `PackageRemoval*`.

Cover **AC-1..AC-5**; kill reachable **MI-1..MI-12**. Locked **Q1=B** / **Q2=B**.

**Audit constants (frozen)**:

- `Action` = `settings.station_defaults`
- `DetailsJson` = `{ stationId, before: { playerCount, mode }, after: { playerCount, mode } }`
- Actor = `AuditLogEntry.ActorUserId` via `AuditService.AppendAsync`

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement 049-station-defaults-role-audit` (parent GO) before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list in `plan.md` / `spec.md`; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** + **Q1=B** / **Q2=B** + `@Ui/Ux` Persian notes still hold
- [ ] T003 [P] Confirm base SHA `daf6016d2efe85b1a91268ae214e42ddbb7737a9` ancestry; ground-truth pins still match (`UpdateDefaults` `:163–182` ungated; `StationService` ctor `(db, audit)` `:44`; `AuditService` sets `ActorUserId`; catalog `forbidden`)
- [ ] T004 [P] Confirm fence never includes `OperatorBillService.cs`, `CounterPaymentRecording.cs`, `wwwroot/**`, `PackageRemoval*`, migrations, `AppDbContext` model, Middleware, `.github/**`
- [ ] T005 [P] Confirm no catalog/Persian edits planned; API 403 uses existing `forbidden` → `شما اجازهٔ این کار را ندارید.`

**Checkpoint**: Implement unlocked; fence + clarify locks confirmed. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`. Manager = `("manager","1234")`; Owner = `("owner","5678")`; Operator = `CreateOperatorClientAsync()`. Use a real seeded station id (factory/create as needed). Assert HTTP status + JSON `code` + EF station columns + `AuditLog` counts/rows for `settings.station_defaults`. Parse `DetailsJson` with `JsonDocument` (behavioural). No sleeps/retries. No `Skip=`.

**Files**:

- `tests/GameClub.Server.Tests/StationDefaultsRoleAuditTests.cs` (NEW — required)
- `tests/GameClub.Server.Tests/StationDefaultsRoleAuditUnitTests.cs` (NEW — optional but preferred for DDD/MI-11)

### US1 — Operator deny + row unchanged

- [ ] T1.1 [US1] **AC-1**: Operator PATCH that would change defaults → **403**, JSON `code == "forbidden"` (**MI-1**, **MI-2**, **MI-4**) — **must RED on base** (200 today)
- [ ] T1.2 [P] [US1] **AC-1**: same attempt → station `DefaultPlayerCount` / `DefaultPlayMode` unchanged (**MI-11**) — **RED on base** if write succeeded
- [ ] T1.3 [P] [US1] **AC-1**: same attempt → `AuditLog` count for `settings.station_defaults` unchanged

### US2 — Manager / Owner allow + audit shape

- [ ] T1.4 [US2] **AC-2**/**AC-3**: Manager PATCH changes playerCount and/or mode → **200** `{ id, defaultPlayerCount, mode }`; DB matches; exactly **+1** audit row with `Action == "settings.station_defaults"` (**MI-6**, **MI-7**) — **must RED on base** (0 audits today)
- [ ] T1.5 [P] [US2] **AC-3**: that audit row `ActorUserId` == manager’s user id (**MI-9**); `DetailsJson` has `stationId`, `before.playerCount`/`before.mode`, `after.playerCount`/`after.mode` with correct before/after (**Q2=B**, **MI-8**, **MI-10**)
- [ ] T1.6 [P] [US2] **AC-2**/**AC-3**: Owner PATCH real change → **200** + DB + one audit with Owner `ActorUserId` (**MI-3**)

### US3 — No-op + DDD / auth baseline

- [ ] T1.7 [US3] **AC-4**: Manager PATCH same applied values already stored → **200**; DB unchanged; audit count for action unchanged (**MI-5**, **MI-12**) — may be green on base for “no audit” but keep as regression; on green product must stay zero
- [ ] T1.8 [P] [US3] **AC-4**: Manager PATCH non-applying body (e.g. out-of-range playerCount only / unparsable mode only / empty) → DB unchanged; 0 new `settings.station_defaults` rows
- [ ] T1.9 [P] [US3] Anonymous PATCH → **401** plain `"Operator login required."` (middleware regression)
- [ ] T1.10 [US3] **Unit** (optional): `StationService.UpdateDefaultsAsync` with `OperatorContext.Role == Operator` throws `ApiException` 403 `"forbidden"` before mutate (**DDD**, **MI-1**/**MI-11**)

**Checkpoint**: Phase 1 tests exist; **T1.1 / T1.4 fail for the right reasons on base**. No Skip. No product green yet. Record RED evidence (log path / filter).

---

## Phase 2 — GREEN product (allow-list only)

**Allow-list**: `DomainServices.cs` (`StationService` only), `OperatorControllers.cs` (`UpdateDefaults` only), plus Phase 1 test files.

- [ ] P2.1 Extend `StationService` ctor with `OperatorContext`; add private `RequireManager()` (Manager+Owner → else 403 `"forbidden"`)
- [ ] P2.2 Add `UpdateDefaultsAsync(stationId, playerCount?, mode?, ct)`: `RequireManager` → normalize/load (404 `not_found`) → snapshot before → apply today’s silent-ignore rules → if no-op return without audit → else `audit.AppendAsync("settings.station_defaults", Q2-B payload, ct)` (or Stage+SaveChanges equivalent) (**Q1=B**, **Q2=B**, **AC-3**, **AC-4**)
- [ ] P2.3 Thin `UpdateDefaults`: delegate to `stations.UpdateDefaultsAsync`; map to existing Ok JSON shape; remove raw `AppDbContext` use from this action (**DDD**, **FR-006**)
- [ ] P2.4 Do **not** edit `BillingExceptionUserMessages`, migrations, `AppDbContext` model, Middleware, bill/payment/wwwroot/`PackageRemoval*`
- [ ] P2.5 All T1.* green; existing factory/SS14 defaults callers still green (Manager/Owner path)
- [ ] P2.6 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "StationDefaultsRoleAudit"` green; Release `-warnaserror` 0W/0E
- [ ] P2.7 Diff fence: only Stage 3 allow-list + specs; CRLF=0; trailing LF; no new `Skip=`

**Checkpoint**: AC-1..AC-5 green through real HTTP/DB (+ unit if present); forbidden paths untouched.

---

## Phase 3 — Mutants (MI-1..MI-12)

Apply one mutant at a time on app/product code; confirm named RED behavioural test; restore; confirm GREEN. Zero regex/source-text killers. `git status --short` clean after each restore.

- [ ] V1 **MI-1** Drop RequireManager / skip gate → RED T1.1 → restore
- [ ] V2 **MI-2** Allow Operator in RequireManager → RED T1.1 → restore
- [ ] V3 **MI-3** Reject Owner → RED T1.6 → restore
- [ ] V4 **MI-4** Wrong status/code (e.g. 401 / `not_found`) → RED T1.1 → restore
- [ ] V5 **MI-5** Audit on no-op → RED T1.7/T1.8 → restore
- [ ] V6 **MI-6** Skip audit on change → RED T1.4 → restore
- [ ] V7 **MI-7** Wrong Action string → RED T1.4/T1.5 → restore
- [ ] V8 **MI-8** Missing/wrong stationId in details → RED T1.5 → restore
- [ ] V9 **MI-9** Null/wrong ActorUserId → RED T1.5 → restore
- [ ] V10 **MI-10** Missing/swapped before/after → RED T1.5 → restore
- [ ] V11 **MI-11** Mutate before role check → RED T1.2 (and T1.1) → restore
- [ ] V12 **MI-12** Stage/Append on no-op path → RED T1.7 → restore
- [ ] V13 Record kill evidence; full `scripts/agent/test.sh all` (net10.0) once at end

**Checkpoint**: 12/12 reachable mutants killed behaviourally; zero survivors; no regex proofs.

---

## Phase 4 — Polish

- [ ] T3.1 [P] Confirm controller `UpdateDefaults` stays thin; role/audit only in `StationService`
- [ ] T3.2 [P] Confirm Action/`DetailsJson` match Q1=B / Q2=B exactly; mode strings = `PlayMode.ToString()`
- [ ] T3.3 [P] Confirm zero migration; zero `BillingExceptionUserMessages` edit; fence holds
- [ ] T3.4 [P] Confirm no new `Skip=`; CRLF=0; trailing LF
- [ ] T3.5 Stop before PR until parent GO; exact-SHA CI is Stage 3 merge gate (**SC-005**)
- [ ] T3.6 Do **not** write `APPROVED: implement` from this Stage 2 push

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN).
- P2.1–P2.3 before P2.5.
- Phase 3 mutants only after green.
- T1.2–T1.3 / T1.5–T1.6 / T1.8–T1.9 marked [P] where independent.

## Implementation strategy

1. Gate → RED Operator-403 + audit-on-change tests (fail on base).
2. GREEN `StationService.UpdateDefaultsAsync` + thin controller.
3. Kill MI-1..MI-12; full test run; wait for implement/PR GO.
