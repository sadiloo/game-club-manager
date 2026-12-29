# Tasks: Hall grid row fields (G-10)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/hall-grid-row-fields`  
**Status**: Stage 2 — tasks written; **STOP before implement**.  
**Rule**: Server FULL gate. TDD RED→GREEN. **Wait for PR-R1 merge** + locked Q1–Q6 before product edits. Fence: `plan.md` allow-list. Zero regex proofs. Zero invented Persian. Zero migrations. No `wwwroot` edits. No hub edits.

Mutants **M1..M15** from `plan.md`.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Explicit `APPROVED: implement specs/066-hall-grid-row-fields`
- [ ] T001 [P] **PR-R1 merged** — rebase `cursor/hall-grid-row-fields` onto current `main`; confirm no conflict in `OperatorGridService` tile region
- [ ] T002 [P] **0 open clarify questions** — Q1–Q6 answers in `spec.md` § Clarifications
- [ ] T003 [P] Confirm allow-list only: `OperatorGridTileRowFields.cs`, `OperatorGridService` tile blocks, `HallGridRowFieldsGridTests.cs`
- [ ] T004 [P] Confirm base grid route `OperatorControllers.cs:66–67` → `GetGridAsync` `OperatorBillService.cs:1233+`

**Checkpoint**: Implement unlocked. No product code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`, operator auth, `GET /api/operator/grid`, `JsonElement` assertions. Use test `IClock` / known `StartedAtUtc` + pause rows where needed (follow patterns in `StationTileAwaitingBillGridTests.cs`, `PcInternetGridTests.cs`).

**File**: `tests/GameClub.Server.Tests/HallGridRowFieldsGridTests.cs` (NEW)

### US1 — groupName + startedAtUtc + legacy unchanged

- [ ] T1.1 [US1] Playing PC: `groupName` equals seeded `StationGroupEntity.Name` (**M1**, **M2**) — **RED on base**
- [ ] T1.2 [P] [US1] Same tile: `startedAtUtc` equals session `StartedAtUtc` (**M9**) — **RED on base**
- [ ] T1.3 [P] [US1] Same tile: `status`, `groupId`, `linkedCustomer.name`, `amountToman` unchanged vs pre-change snapshot (**M14**)

### US2 — activeElapsedSeconds (Ben explicit)

- [ ] T1.4 [US2] Playing: `activeElapsedSeconds` non-null; matches billing active seconds at grid `now` with no open pause (**M7**, **M4** inverse)
- [ ] T1.5 [US2] Paused with open pause: elapsed excludes pause window vs wall clock (**M8**, **M4**)
- [ ] T1.6 [US2] FreeUse station: `activeElapsedSeconds` non-null per locked Q4 (**M6**)
- [ ] T1.7 [P] [US2] Idle `Free`: `activeElapsedSeconds` JSON null (**M5**)
- [ ] T1.8 [P] [US2] `Broken` / `Reserved` idle: `activeElapsedSeconds` null (**M5**)
- [ ] T1.9 [P] [US2] Post-clarify: Waiting / Manual / buffet per Q2/Q3 (add cases when answers lock)

### US3 — prepaid snapshot

- [ ] T1.10 [US3] Duration prepaid Playing: `prepaidKind=="Duration"`, `prepaidBookedActiveSeconds` matches entity, budget null or set (**M12**)
- [ ] T1.11 [P] [US3] Amount prepaid: distinct booked vs `prepaidAmountBudgetToman` (**M11**)
- [ ] T1.12 [P] [US3] Idle Free: prepaid shape per locked Q6 (**M13**)

### US2 — FreeUse start time

- [ ] T1.13 [US2] FreeUse: top-level `startedAtUtc` equals free-use start (**M10**)

**Checkpoint**: T1.1, T1.2, T1.4–T1.6 fail on base for missing/wrong fields. Record RED in commit message or spec follow-up.

---

## Phase 2 — GREEN backend (allow-list)

- [ ] P2.1 Add `src/GameClub.Server/Operator/OperatorGridTileRowFields.cs` with helpers from `plan.md`
- [ ] P2.2 Wire six fields into idle, occupied, buffet `new { }` in `GetGridAsync` only
- [ ] P2.3 Reuse loaded session (segments/pauses) for elapsed when already loaded for `LiveAmountAsync`
- [ ] P2.4 Do **not** edit `VoidAsync`, C2C, controllers, hub, migrations
- [ ] P2.5 Green: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~HallGridRowFields"`

**Checkpoint**: HTTP tests green.

---

## Phase 3 — Release verification

- [ ] P3.1 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` (0 warnings / 0 errors)
- [ ] P3.2 `scripts/agent/test.sh all`
- [ ] P3.3 `git diff --name-only` ⊆ allow-list

**Checkpoint**: Ready for PR (human/coordinator opens — agent does not open PR unless asked).