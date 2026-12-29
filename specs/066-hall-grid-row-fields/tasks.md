# Tasks: Hall grid row fields — r3

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (BL-1..BL-4, REPORT-r2 `413ce7aa`)  
**Branch**: `cursor/hall-grid-row-fields`  
**Status**: Stage 2 r3 — **STOP before implement**.

**Test DB**: `GAMECLUB_TEST_DATABASE` with **`gameclub_test_`** prefix (**F-3**).

**Oracle**: hand-computed literals only in assertions — **no** `BuildCharge` / `PrepaidPlanner` in the expectation path (**BL-4**).

---

## Phase 0 — Gate

- [ ] T000 `APPROVED: implement specs/066-hall-grid-row-fields`
- [ ] T001 PR-R1 merged; rebase; diff ∩ PR-R1 methods = ∅
- [ ] T002 r3 BL fixes in spec/plan

---

## Phase 1 — RED (`HallGridRowFieldsGridTests.cs`)

### Core + F-4 / F-5

- [ ] T1.1 Playing: `groupName`, `startedAtUtc` (**M1**, **M9**)
- [ ] T1.2 Waiting + manual: `startedAtUtc` = session start (**F-5**)
- [ ] T1.3 Idle/buffet null JSON members (**F-5**, **M19**)
- [ ] T1.4 Exact `prepaidKind` strings (**F-4**)

### BL-4 elapsed literals

- [ ] T1.5 Playing + pause (wall > active) (**M4**)
- [ ] T1.6 Paused + open pause (**M8**)
- [ ] T1.7 **90s** and **61s** whole seconds
- [ ] T1.8 FreeUse wall literal (**M6**, **M22**)

### BL-2 frozen anchors

- [ ] T1.9 PC waiting, `FrozenAtUtc ≠ OpenedAtUtc`, hand literal (**M24**)
- [ ] T1.10 Console waiting bill
- [ ] T1.11 Manual, checkpoint > start (**M25**)
- [ ] T1.12 Manual, no checkpoint → start anchor
- [ ] T1.13 Resolve manual no `endAt`; bill `FrozenAtUtc`; waiting elapsed == manual (**M26**)
- [ ] T1.14 Clock advance: frozen unchanged (**M16**)

### BL-3

- [ ] T1.15 Waiting + pause history, hand literal (**M27**)

### BL-1 stored max + DB guard (e)

- [ ] T1.16 **(a)** Ss14-class: **1200** at 14:19; 14:25/14:30 still **1200**; DB unchanged (**M17**)
- [ ] T1.17 **(b)** Game rate change → grid = new stored, ≠ old (**M18**)
- [ ] T1.18 **(b)** PC internet toggle (separate)
- [ ] T1.19 **(c)** PC amount no event = `ForAmount` stored grant (**M23**)
- [ ] T1.20 **(d)** Paused amount, clock in pause → max stable
- [ ] T1.21 **(e)** After GETs T1.16–20: `PrepaidBookedActiveSeconds`, `PrepaidEndAlertSent`, `RowVersion` unchanged

### BL-4 boundaries

- [ ] T1.22 `cur == max`
- [ ] T1.23 `cur == max + 1`
- [ ] T1.24 Amount prepaid day/night band (active max literal)

### F-2

- [ ] T1.25 Two Playing tiles; clock advances per `UtcNow` read (**M15**)

---

## Phase 2 — GREEN

- [ ] P2.1 `OperatorGridTileRowFields.cs` — stored booked; frozen anchors; no GET recalc
- [ ] P2.2 Batch `Segments`/`Pauses` all occupied sessions (**BL-3**; **F-1** note)
- [ ] P2.3 Six fields wired; no open-segment on frozen tiles
- [ ] P2.4 No PR-R1 methods; no grid persistence
- [ ] P2.5 Green `HallGridRowFields` filter

---

## Phase 3 — Release

- [ ] P3.1 `build.sh` Server
- [ ] P3.2 `test.sh all`
- [ ] P3.3 Diff ⊆ allow-list
