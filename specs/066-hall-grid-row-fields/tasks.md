# Tasks: Hall grid row fields — r4

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (REPORT-r3 `055e1968`, BL-R3-1/2)  
**Branch**: `cursor/hall-grid-row-fields`  
**Status**: Stage 2 r4 — **STOP before implement**.

**Test DB**: `GAMECLUB_TEST_DATABASE` with **`gameclub_test_`** prefix (**F-3**).

**Oracle**: assert literals from **plan.md §Literal fixtures** (FX-01..FX-17). **No** `BuildCharge` / `PrepaidPlanner` in the expectation path. T1.17/T1.19 assert **hand literals**, not only `==` DB column.

**Mutants**: full **M1–M27** table in `plan.md` — every mutant has a killer task below.

---

## Phase 0 — Gate

- [ ] T000 `APPROVED: implement specs/066-hall-grid-row-fields`
- [ ] T001 PR-R1 merged; rebase; diff ∩ PR-R1 methods = ∅
- [ ] T002 r4: fixture table + M1–M27 in plan

---

## Phase 1 — RED (`HallGridRowFieldsGridTests.cs`)

### Identity, legacy, kinds (M1–M2, M9, M12–M14, M19–M21)

- [ ] **T1.1** Playing: `groupName` = seeded `Name` (≠ `id`) + `startedAtUtc` (**M1**, **M2**, **M9**)
- [ ] **T1.2** Waiting + manual: `startedAtUtc` = session `StartedAtUtc` (**F-5**)
- [ ] **T1.4** Exact `prepaidKind` `"Duration"` / `"Amount"` / `"None"` on representative tiles (**M12**, **F-4**)
- [ ] **T1.29** Idle Free: `prepaidKind=="None"`, both numerics **null** (**M13**, **M21**)
- [ ] **T1.30** Playing tile: legacy `status`, `groupId`, `linkedCustomer`, `amountToman` unchanged (**M14**)
- [ ] **T1.31** Buffet `buffet-only`: all **six** new keys present; every value **null** (**M19**, **M20**)
- [ ] **T1.32** Idle **Free**, **Broken**, **Reserved**: `activeElapsedSeconds` **null** (**M5**)

### Duration prepaid + numerics (M11–M12)

- [ ] **T1.28** Duration prepaid Playing: `prepaidKind=="Duration"`; `prepaidBookedActiveSeconds` = literal **2700** (FX-17) (**M11**, **M12**)

### FreeUse (M6, M10, M22)

- [ ] **T1.8** FreeUse: wall literal (e.g. start 10:00, `now` 10:05:30 → **330** s); `noContact:true` still wall (**M6**, **M22**)
- [ ] **T1.27** FreeUse: top-level `startedAtUtc` equals free-use start (**M10**)

### Literal elapsed — FX table (M3–M4, M7–M8, M24–M27)

- [ ] **T1.5** FX-01 Playing + pause → **1200** active (**M3**, **M4**, **M7**)
- [ ] **T1.6** FX-02 Paused + open pause → **900** (**M8**)
- [ ] **T1.7** FX-03a **90** s; FX-03b **61** s
- [ ] **T1.9** FX-04 PC waiting `FrozenAtUtc ≠ OpenedAtUtc` → **1080** (**M24**)
- [ ] **T1.10** FX-05 Console waiting → **600**
- [ ] **T1.11** FX-06 Manual checkpoint anchor → **720** (**M25**)
- [ ] **T1.12** FX-07 Manual no checkpoint → **480**
- [ ] **T1.13** FX-08 Resolve manual; bill freeze; waiting elapsed == manual (**M26**)
- [ ] **T1.14** Advance clock: frozen tiles unchanged (**M16**)
- [ ] **T1.15** FX-09 Waiting + pause history → **540** (**M27**)

### Stored amount max (M17–M18, M23) + DB guard

- [ ] **T1.16** FX-10 Ss14-class: grid max literal **1200** @ 14:19, 14:25, 14:30; DB unchanged (**M17**)
- [ ] **T1.17** FX-11a/11b: pre-game literal **1020**; post-game-change literal **1200** (not only DB) (**M18**)
- [ ] **T1.18** FX-12 PC internet toggle: grid max = post-toggle **hand literal** (**M18** pattern)
- [ ] **T1.19** FX-13 PC `ForAmount`: @ **14:30** assert max literal **1380**, active **1800** (**M23**)
- [ ] **T1.20** Paused amount-prepaid: clock during pause → max literal unchanged (**BL-1d**)
- [ ] **T1.21** After T1.16–T1.20 GETs: DB `PrepaidBookedActiveSeconds`, `PrepaidEndAlertSent`, `RowVersion` unchanged

### Boundaries (M11 pattern)

- [ ] **T1.22** FX-14 `cur == max` → **1800** / **1800**
- [ ] **T1.23** FX-15 `cur == max + 1` → **1801** / **1800**
- [ ] **T1.24** FX-16 day/night band **00:00–08:30** boundary; max literal **2100**

### Single `now` per GET (M15)

- [ ] **T1.25** Two Playing tiles; test clock advances on **each** `UtcNow` read (**M15**, **F-2**)

**Checkpoint**: RED on base for missing fields / BL-1 drift / wrong frozen anchor.

---

## Phase 2 — GREEN

- [ ] P2.1 `OperatorGridTileRowFields.cs` — stored booked; frozen anchors; no GET recalc
- [ ] P2.2 Batch `Segments`/`Pauses` (**BL-3**)
- [ ] P2.3 Six fields; no open-segment on frozen tiles
- [ ] P2.4 No PR-R1 methods; no grid persistence
- [ ] P2.5 **F-1** (best-effort): batch directory/snapshots if low-risk in tile path only
- [ ] P2.6 Green `HallGridRowFields` filter

---

## Phase 3 — Release

- [ ] P3.1 `build.sh` Server
- [ ] P3.2 `test.sh all`
- [ ] P3.3 Diff ⊆ allow-list
