# Tasks: Console per-count default rates (067)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (plan **r6**)  
**Branch**: `cursor/ps5-online-per-controller`  
**Status**: Stage 1 — **STOP before implement**.  
**Rule**: TDD RED→GREEN; allow-list only; **no `wwwroot/**`**; one migration after **065 AuthEpoch**; `gameclub_test_*` for DB tests.

**Clarify**: **0 open** — Q1–Q5 + amendments in `spec.md`; BL-3 **(ii)** in plan §1.

**Reports**: r6 PLAN GO `3e611347`; REPORT-r5 closed; **F-R6-1..2** traceability (`plan.md` § Decisions traced, owner **t2676u**).

---

## Phase 0 — Gates

- [ ] T000 **PR-R1** merged on `main`
- [ ] T001 **065 `AuthEpoch`** on `main`; 067 timestamp > latest after rebase (F-5)
- [ ] T002 `APPROVED: implement specs/067-ps5-online-per-controller`
- [ ] T003 Clarify + BL-3 **(ii)** locked in `spec.md` / `plan.md`
- [ ] T004 Stage 3 allow-list only (`plan.md` r6)

---

## Phase 1 — Billing RED (`ConsolePerCountDefaultBillingTests.cs`)

- [ ] T1.1 Card console id set includes `ps5` and synthetic `xbox`; online 2p keys resolve (**MK-06**)
- [ ] T1.2 `console` / `table` / PC keys unchanged (**MK-07**)
- [ ] T1.7 **F-R4-4**: fixture `pool-2` (`TimedTable`, not virtual) in scope; `buffet-only` excluded from admin + card set
- [ ] T1.3 Legacy-null per **slice**: null-only day slice — count 2 day 37 min → **105_000** (**MK-04**)
- [ ] T1.4 Strict per-count slice: missing count 2 → `tariff_not_found` (**MK-05**)
- [ ] T1.5 Night legacy slice (P-4): counts 2 and 4 at night → **220_000** hourly, not day null (**MK-13** killer target)
- [ ] T1.6 Day per-count + night null-only slices coexist (**MK-14** killer target)

---

## Phase 2 — Legacy snapshot + bill literals RED

**Files**: `ConsolePerCountDefaultLegacySnapshotTests.cs`, `ConsolePerCountDefaultBillLiteralTests.cs`  
**P-6**: every test segment has **no** game title / game hourly snapshot.

**Literals (P-8)** — pilot seed online null 170_000 / 220_000; rounding 5_000 Up; see `plan.md` §3.1.  
**Non-pilot `xbox`**: day 100_000 — count 2 day 37 min → **65_000**.

- [ ] T2.1 Path **(a)** open: **2** day 37 min **105_000**; **4** day 60 min **170_000**; **4** night 60 min **220_000**; **2** night 37 min **140_000**; cross 08:10–08:47 **2** **125_000**
- [ ] T2.2 Path **(b)** pending bill at `FrozenAtUtc`: same literals as T2.1 for frozen instants
- [ ] T2.3 Path **(c)** paused: **2** day 37 min **105_000**; **4** night 60 min **220_000**; **2** night 37 min **140_000**
- [ ] T2.4 Path **(d)** checkout: **2** day 37 min **105_000**; **4** night 60 min **220_000**; **4** day 60 min **170_000**
- [ ] T2.5 Path **(e)** transfer preview hourly: **2** night **220_000**; **4** day **170_000**; **2** day **170_000**
- [ ] T2.6 Path **(f)** hall grid: **2** day 37 min **105_000**; **4** night 60 min **220_000**; **4** day 60 min **170_000**
- [ ] T2.7 Path **(g)** per-count slice missing count 2 → `tariff_not_found`
- [ ] T2.8 Bill literals: 37 min day/night; cross 08:00–09:00 **195_000**; 08:10–08:47 **125_000**; 10% then 10_000 fixed **85_000** (wrong order **90_000**); 100% → **0**
- [ ] T2.9 `xbox` legacy path **(a)** count 2 day 37 min **65_000**
- [ ] T2.10 Mid-session count 1→3 on post-edit per-count snapshot uses 3-count rate
- [ ] T2.11 **BL-R4-1 / MK-18** (`F-R5-2,F-R5-3`): DB insert `xbox` Console group; station via **stations/admin** API; PUT rates; **HTTP bill/quote only** — night 37 min **95_000**; cross 08:00–09:00 **125_000** (`plan.md` §1.1)
- [ ] T2.12 **BL-R5-1 / MK-19** + **F-R6-2**: `xbox` online **2p** session → assert **`RateCardSnapshotId != 0`**; bill 37 min **daytime** via **HTTP** through snapshot → **65_000**; then **raise** live `xbox` online day rate in DB; same session bill **still 65_000** (Q3-A)

---

## Phase 3 — Migration RED (`ConsolePerCountDefaultMigrationTests.cs`, `gameclub_test_*`)

- [ ] T3.1 Pre-067 fixture: console online null **123_000** / **234_000**; full `rate_lines` dump
- [ ] T3.2 **Up**: only console online null rows change; copy literals; band; delete null (**MK-01**–**03**, **12**)
- [ ] T3.3 **P-2** duplicate null same slice → Up aborts (**MK-16**)
- [ ] T3.4 **Down**: idempotent; both bands (**MK-08**); **P-3** Up→Down row equality **only** when four equal amounts after Up; after edit count 3, Down uses count-1 amount (**MK-11**)
- [ ] T3.4b **P-1** Down with counts 2–4 only (no 1): null amount = count **2** row (**MK-17**)
- [ ] T3.5 `rate_card_snapshots` byte-identical (F-3)
- [ ] T3.6 Fresh DB → migrate → seed → 8 online rows per pilot console group, no null; reset path same; 3p quote **170_000** (**MK-15** / P-7)

**Checkpoint (F-4)**: T3.2+ fail until migration exists; T3.1 passes on pre-067 migration level.

---

## Phase 4 — Admin RED (`ConsolePerCountDefaultAdminTests.cs`)

- [ ] T4.1 PUT `ps5` / `xbox` four online day + night → **200** (**MK-10**)
- [ ] T4.2 GET per-count distinct
- [ ] T4.3 Duplicate / invalid / operator **403** (F-6)
- [ ] T4.4 Partial PUT → **409** `tariff_not_found` (F-7)

---

## Phase 5 — Game keys RED (**F-2** code-stage blocker; Console-kind only per **F-R5-4**)

- [ ] T5.1 `ConsoleRateKeysAsync` includes `(Online, null)` when any **Console** kind group has per-count online base rows — **not** TimedTable (**MK-09**)
- [ ] T5.2 console-options lists Online before/after Up

---

## Phase 6 — GREEN (allow-list)

- [ ] T6.1 `RateCardBuilder`/`RateCard` id set; **`DeserializeSnapshot` + `LoadAsync`** query `station_groups` (**BL-R5-1**); empty `rate_lines` → `PilotSeed.CreateCard()` with pilot set `{ps5, console, table}` (**F-R6-1**); `Catalog.cs` legacy-null (**F-R4-1**, **MK-06**, **13**, **14**, **19**)
- [ ] T6.2 `ConsoleTableRateAdminService` (F-R4-4 Kind predicate)
- [ ] T6.3 Seed, cards, `LiveDatabaseReset`; **`BuildCardFromDbLines` §1.1** — ps5 band unconditional (**F-R5-1**); generic `{groupId}-special-hours` (**MK-18**)
- [ ] T6.4 `GameTariffService.ConsoleRateKeysAsync` (F-2)
- [ ] T6.5 Migration `067ConsolePerCountDefaultRates` + Designer + snapshot
- [ ] T6.6 Update tests that assumed console online null rows

---

## Phase 7 — Mutants + regression

- [ ] T7.1 **MK-01..MK-19** killed by named tests
- [ ] T7.2 `VariantCWave2*` console/table; PC; game online single-row unchanged
- [ ] T7.3 `scripts/agent/test.sh all` green

---

## Phase 8 — Hygiene

- [ ] T8.1 `tail -c1 <file> | od -An -tx1` → ` 0a` on every changed file
- [ ] T8.2 PR body per AGENTS.md
