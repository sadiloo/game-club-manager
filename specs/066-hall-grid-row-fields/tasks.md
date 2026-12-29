# Tasks: Hall grid row fields (G-10) — r2

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/hall-grid-row-fields`  
**Status**: Stage 2 r2 — **0 open clarify**; **STOP before implement**.  
**Locked**: **Q1=A Q2=B Q3=A Q4=A Q5=A Q6=A**. Mutants **M1..M22**.

---

## Phase 0 — Gate

- [ ] T000 `APPROVED: implement specs/066-hall-grid-row-fields`
- [ ] T001 PR-R1 merged; rebase onto `main`
- [ ] T002 Confirm Q1–Q6 in `spec.md` § Clarifications
- [ ] T003 Allow-list only: `OperatorGridTileRowFields.cs`, tile blocks in `OperatorGridService`, `HallGridRowFieldsGridTests.cs`

---

## Phase 1 — RED tests (`HallGridRowFieldsGridTests.cs` NEW)

### US1 — Core fields

- [ ] T1.1 Playing: `groupName`, `startedAtUtc` (**M1**, **M2**, **M9**) — **RED on base**
- [ ] T1.2 Legacy fields unchanged (**M14**)

### US2 — Elapsed (Playing / Paused / FreeUse)

- [ ] T1.3 Playing: `activeElapsedSeconds` = charge at `now` (**M7**, **M4**)
- [ ] T1.4 Paused + open pause (**M8**)
- [ ] T1.5 FreeUse wall seconds (**M6**, **M22**)
- [ ] T1.6 Free / Broken / Reserved: null (**M5**)
- [ ] T1.7 FreeUse top-level `startedAtUtc` (**M10**)

### US2 — Frozen elapsed (Q2=B)

- [ ] T1.8 `AwaitingPayment` + `PendingBill`: frozen `activeElapsedSeconds`; advance `IClock`; value unchanged (**M16**)
- [ ] T1.9 `Manual settle` without bill (rejected-checkpoint seed): frozen; advance clock; unchanged (**M16**)

### US3 — Prepaid (Q1=A, Q6=A)

- [ ] T1.10 Duration prepaid: entity booked on tile (**M12**)
- [ ] T1.11 Amount prepaid: **`prepaidBookedActiveSeconds`** rate unchanged — stable across two GETs at same `now`
- [ ] T1.12 Amount prepaid: **mid-session game rate change** — grid max updates (**M17**, **M18**); not stale stored-only
- [ ] T1.13 Amount prepaid: partially used — `activeElapsedSeconds` < `prepaidBookedActiveSeconds`
- [ ] T1.14 Idle Free: `prepaidKind=="None"`, numerics null (**M13**, **M21**)

### US3 — Buffet (Q3=A)

- [ ] T1.15 `buffet-only` tile: six new keys present; all null (**M19**, **M20**)

**Checkpoint**: RED on base for T1.1, T1.3, T1.8, T1.11–T1.12.

---

## Phase 2 — GREEN backend

- [ ] P2.1 `OperatorGridTileRowFields.cs` — read-only amount grant; frozen/wall/live elapsed branches
- [ ] P2.2 Wire six fields on idle, occupied, buffet tiles only
- [ ] P2.3 No VoidAsync/C2C/money-path edits
- [ ] P2.4 Green filter `FullyQualifiedName~HallGridRowFields`

---

## Phase 3 — Release

- [ ] P3.1 `build.sh` Server project
- [ ] P3.2 `test.sh all`
- [ ] P3.3 `git diff --name-only` ⊆ allow-list
