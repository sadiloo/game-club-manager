# Implementation Plan: Console per-count default rates (067) — **r5**

**Branch**: `cursor/ps5-online-per-controller` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**:

- REPORT-r4 NO-GO (`/cursor/stores/bot/briefs/ps5-online/REPORT-r4.md`, sha256 `b83a400d1bf062f26488fe1cb991047c2e5f16198b369b9568396e87be33b32a`) — **BL-R4-1** closed in r5.
- REPORT-r2 / REPORT-r3-partial — closed in r3–r4.
- Owner scope (صادق / Ben): **067 = bottom layer only** — group-default per-count online **and** offline matrices (1–4 controllers) for **every** `StationKind.Console` group (`ps5`, `console`, new groups such as `xbox`, …). Layers 1–2 (station price group, per-count game rates per console kind) are **spec 068** — not in 067.

**Stage 1**: plan + tasks only. **STOP before implement.** **NO PR this push.**

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

**Binding UX**: `/cursor/stores/bot/briefs/page-specs/04-rates.md` (sha256 `b60235e6736048f039ff7e389020ef506997c268df57443731f6b87609759279`) — all **16** base cells per console group in the matrix are editable, saved, used at session start (D-R1). Server only; `wwwroot/**` out of scope.

**Today's precedence (unchanged in 067)**: on each segment, a **game** snapshot on `PlaySegment` wins over the group card (`Sessions.cs:525–536`). 067 does **not** reorder that. **068** will define station price group vs game vs group default.

---

## Plan r5 — closure matrix

| ID | Status | Where |
| --- | --- | --- |
| **BL-R4-1** Night bands for new Console groups | **Closed** | §1.1, §8 MK-18 |
| **F-R4-1** `RateCardBuilder` id set at construction | **Closed** | §1 |
| **F-R4-2** §3.2 rows (c)–(f) aligned | **Closed** | §3.2 |
| **F-R4-3** Migration fixture rounding note | **Closed** | §3.1 |
| **F-R4-4** Kind-based per-count scope (no `table` id) | **Closed** | §1, §2, tasks T1.7 |
| **BL-1..BL-5, P-1..P-9, MK-01..17** | **Closed** | r3–r4 |
| **F-2** `ConsoleRateKeysAsync` | **Code-stage blocker** | §6 |

---

## Summary

For every in-scope station group: enable **group-default** per-count matrices (admin + `rate_lines`), migrate legacy null online rows, keep legacy snapshots bill-identical (per-slice null rule), refresh seeds/resets, and preserve PC / game-tariff behaviour. **No hard-coded group ids** for per-count scope — only Kind rules + card id set at build time.

---

## 1. Billing policy — BL-3 option **(ii)** + **F-R4-4**

`TariffKey.Create` / `ForSegment` run inside `RateCardBuilder.AddBase` / `AddBandRate` **before** a `RateCard` exists (`Catalog.cs:442, 454`). **`RateCardBuilder` must receive `onlinePerCountGroupIds` at construction** (or via a fluent method called before any `Add*`); `Build()` copies the set onto `RateCard.OnlinePerCountGroupIds`. **`TariffKey` uses the builder-held set** during `Add*`; on built cards, policy reads `RateCard.OnlinePerCountGroupIds`.

Keep a **default overload** (pilot-id fallback or empty set + legacy `IsConsoleOrTableGroup`) for call sites **outside** the Stage 3 allow-list: `Sessions.cs:231` (`ValidateSession`) and `RateConfigService.DeserializeSnapshot` / legacy unit tests that construct `RateCardBuilder` without DB groups.

**Per-count scope (Admin + Billing, identical)** — **F-R4-4**:

```text
Kind == StationKind.Console
  || (Kind == StationKind.TimedTable && Id != BuffetSaleConstants.VirtualGroupId)
```

Server builds **`OnlinePerCountGroupIds`** at card/snapshot time from `station_groups` matching that predicate. Billing stays DB-free; ids travel on the card. `ConsoleTableRatePolicy.SupportsOnlinePlayerCount(groupId, card)` → `card.OnlinePerCountGroupIds.Contains(groupId)`. Replace `PilotSeed.IsConsoleOrTableGroup` in `TariffKey` online paths + legacy-null lookup (§3).

**Tests (billing)**:

- `console` / `table` online 1–4 keys unchanged on pilot card.
- PC online `Create` still throws if `playerCount` set.
- Synthetic builder with `{ "xbox" }` + per-count online lines does not throw.
- **F-R4-4**: second non-virtual `TimedTable` group (fixture `pool-2`) is in `OnlinePerCountGroupIds` and accepts per-count PUT; `buffet-only` is **not** in the set and rejects console-table admin routes.

Admin `ConsoleTableRateAdminService`: list/allow groups by the **same Kind predicate**; no `AllowedGroupIds` hash of fixed ids.

### 1.1 `BuildCardFromDbLines` night bands — **BL-R4-1**

**Defect on `main`:** `RateConfigService.BuildCardFromDbLines` (`:181–241`) registers `TimeBand`s and `AddBandRate` for `IsSpecialBand` rows only for hard-coded `ps5`, `console`, `table`, and `pc-*`. Night rates for a new `StationKind.Console` group (e.g. `xbox`) are stored in `rate_lines` but **never** wired to a band → night sessions bill at **day** rates.

**Fix (T6.1 / T6.3)** — after loading `onlinePerCountGroupIds`:

1. For **each** `groupId` in that set that has any `IsSpecialBand = true` row in `lines`:
   - **Keep existing band ids** for pilot groups: `ps5` → `GameTimerReference.SpecialHours` / `SpecialBandId`; `console` → `PilotSeed.ConsoleSpecialHours` / `ConsoleSpecialBandId`; `table` → `PilotSeed.TableSpecialHours` / `TableSpecialBandId`; `pc-*` unchanged.
   - **All other** in-scope groups (e.g. `xbox`, fixture `pool-2`): `AddBand` a `TimeBand` with id **`"{groupId}-special-hours"`**, window **00:00–08:30** (`GameTimerReference.SpecialStart` / `SpecialEnd`), same semantics as PS5.
2. In the `IsSpecialBand` loop: route each row to `AddBandRate` with the band id from step 1 (pilot ids above, else `"{groupId}-special-hours"`).

**Server integration test (required — not unit-only)** — `ConsolePerCountDefaultXboxNightIntegrationTests` (or Phase 2 RED):

1. Seed/create `xbox` with `Kind = Console`; PUT online count-1 (or equal 1–4) day **100_000**, night **150_000** via console-table admin API.
2. Through **`RateConfigService.LoadAsync`** (reload card from DB) **or** operator HTTP bill/quote on a PS5-like session on an `xbox` station: assert payable totals match hand math:
   - **37 min wholly in night band** (e.g. 02:00–02:37): 150_000×37/60 = 92_500 → **95_000** after 5_000 Up invoice rounding.
   - **08:00–09:00 crossing 08:30**: 30×150_000/60 + 30×100_000/60 = 75_000 + 50_000 = **125_000**.
3. **MK-18** killer: `BuildCardFromDbLines` omits generic Console `TimeBand` / `AddBandRate` branch → this test fails (night would bill 65_000 / 100_000 instead).

---

## 2. Admin API

### 2.1 PUT/GET

| Area | Target |
| --- | --- |
| Policy | F-R4-4 Kind predicate (Console or non-virtual TimedTable) |
| Storage | Distinct `rate_lines` per `PlayerCount` 1–4 for **online and offline** on every console group |
| GET | Per-row online/offline day/night, not mirrored |

### 2.2 Validation (F-6)

Day and night online (and offline) matrix cells; Operator without Manager/Owner → **403**; amount ≤ 0, count ∉ 1–4, duplicate keys → **400**.

### 2.3 Partial PUT (F-7)

Partial upsert; missing count → `tariff_not_found` at quote/start (**409** on start quote).

---

## 3. Legacy snapshot compatibility — BL-1 (amends Q5-A)

**Live `rate_lines` after Up**: no console-group online null rows; strict exact `PlayerCount` (Q5-A).

**Snapshot JSON — legacy-null rule** (evaluated **per slice**, not whole card):

> Slice = `(GroupId, PlayMode=Online, IsSpecialBand)` for a group in the snapshot's **`OnlinePerCountGroupIds`** set (or legacy behaviour for pre-067 known ids).  
> **Legacy-null applies** for that slice only when: the slice has **no** row with non-null `PlayerCount` **and** **has** a `PlayerCount IS NULL` row. Then segments with counts **1–4** resolve that **null** row for lookups in **that slice**.  
> If **any** per-count row exists **in that slice**, **strict Q5** for that slice: exact `PlayerCount` only → missing count = `tariff_not_found`.  
> **Band before fall-through (P-4)**: legacy-null is decided inside `TryBand` / band resolution for the active special-hours band (`Catalog.cs:597–611`). A night segment must not use a day null row because band lookup failed and fell through to base. Implement in one helper used by `TryBase`/`TryBand` paths used by `RateResolver.Resolve`.

**067 does not change game-over-group precedence** (§ header). **P-6**: all legacy-path tests use sessions **without** `GameTitleId` / game hourly snapshot on segments.

### 3.1 Hand-computed literals — P-8 (re-verified)

Assumptions: `BillingPolicy.Default` (1-min granularity, partial ceiling, remainder nearest — `MoneyMath.cs:36`); line charge `hourly × minutes / 60` nearest toman (`MoneyMath.cs:86–112`); invoice rounding seed **5_000 Up** whole invoice (`PilotSeed.CounterRounding`).

**Pilot seed online** (null legacy or equal per-count 1–4): day **170_000**, night **220_000**.

| Case | Raw toman | After 5_000 Up (invoice) |
| --- | --- | --- |
| 60 min day, counts 1–4 | 170_000 | 170_000 |
| 60 min night | 220_000 | 220_000 |
| 37 min day | 104_833 | 105_000 |
| 37 min night | 135_667 | 140_000 |
| 08:00–09:00 crosses 08:30 (30 min night + 30 min day) | 195_000 | 195_000 |
| 08:10–08:47 (20 min night + 17 min day) | 121_500 | 125_000 |
| 37 min day, **10% then** fixed 10_000 (percent first, PO row 64) | 84_350 | **85_000** |
| Same, **fixed first** (wrong order mutant) | 85_350 | **90_000** |
| 100% discount | 0 | 0 |

**Non-pilot console group `xbox`** (fixture-only rates: day **100_000**, night **150_000**):

| Case | Raw | 5_000 Up |
| --- | --- | --- |
| 60 min day / night | 100_000 / 150_000 | same |
| 37 min day | 61_667 | 65_000 |
| 37 min night | 92_500 | 95_000 |
| 08:00–09:00 cross | 125_000 | 125_000 |

**Migration audit fixture** (null day **123_000**, night **234_000**) — amounts are **raw line rates**; 60 min at those hourlies = **123_000** / **234_000** unrounded (5_000 Up invoice → **125_000** / **235_000**). 37 min day raw **75_850** → **80_000** rounded.

### 3.2 Path coverage — P-5, P-6

Each path uses **no game** on segments. Assert **literal payable toman** (or hourly where noted) for **count 2** and **count 4**, plus **one night** case per path.

| Path | Assertion (each row: count **2**, count **4**, and **one night** case) |
| --- | --- |
| **(a)** Open session, legacy snapshot | **2** day 37 min **105_000**; **4** day 60 min **170_000**; **4** night 60 min **220_000**; **2** night 37 min **140_000**; cross 08:10–08:47 **2** → **125_000** |
| **(b)** Pending bill at `FrozenAtUtc` | Same literals as (a) at frozen instant |
| **(c)** Paused session | **2** day 37 min **105_000**; **4** night 60 min **220_000**; **2** night 37 min **140_000** |
| **(d)** Checkout / bill confirm | **2** day 37 min **105_000**; **4** night 60 min **220_000**; **4** day 60 min **170_000** |
| **(e)** Transfer preview (**hourly**, not total) | **2** night **220_000**/hr; **4** day **170_000**/hr; **2** day **170_000**/hr |
| **(f)** Hall grid `BuildCharge` | **2** day 37 min **105_000**; **4** night 60 min **220_000**; **4** day 60 min **170_000** gross |
| **(g)** Per-count card, count **2** row deleted | `tariff_not_found` |
| **(P-4)** Legacy night slice | Snapshot: night null **220_000**, day per-count absent; **no** night per-count rows. Count **2** at 02:00 → hourly **220_000**; count **4** at 07:00 → **220_000** (must not use day null 170_000) |

**`xbox`**: duplicate (a) for count **2** day 37 min → **65_000** on `xbox` legacy snapshot (100_000 day null).

Mid-session player count 1→3 on post-edit per-count snapshot uses **3-count** rate from session snapshot (Q3-A).

---

## 4. Data migration — BL-4

**Mutex (F-5)**: After **`065` `AuthEpoch`** on `main`. Migration **`067ConsolePerCountDefaultRates`** timestamp later than latest at implement rebase; regenerate Designer + snapshot. One migration PR at a time.

**Scope (Q4-A)**: `rate_lines` only (base + `IsSpecialBand`).

**Groups**: every row where `GroupId` belongs to a `StationKind.Console` group (join or pre-migrated id list in SQL) and `PlayMode = 'Online'` and `PlayerCount IS NULL`. **`table` / PC / offline-only rows** unchanged unless console offline null migration is in scope — **offline** console groups already use per-count; migrate **online** nulls only.

### 4.1 Up (idempotent)

For each qualifying null online row:

1. **P-2**: If **more than one** null row exists for the same `(GroupId, PlayMode, IsSpecialBand)`, **Up fails** (migration throws; server does not start). Test: `Migration_Up_duplicate_null_rows_aborts`.
2. For `PlayerCount` in (1,2,3,4): `INSERT … SELECT … WHERE NOT EXISTS` on unique key; copy **`HourlyToman` from the single null row** (not seed constants).
3. Keep existing per-count rows if present.
4. Delete null row only when counts 1–4 all exist for that slice.
5. Second Up: no-op.

### 4.2 Down (idempotent)

Per console group, online, `IsSpecialBand` slice:

1. If null row already exists → skip.
2. Else delete per-count rows 1–4 present; insert **exactly one** null row:
   - Amount = count-**1** `HourlyToman` when all four counts exist and are equal → that common value.
   - When counts differ: amount = count-**1** row if present.
   - **P-1**: When count-**1** row is **missing** but other counts exist: amount = row with **minimum existing `PlayerCount`** among {1,2,3,4}. (No app path deletes arbitrary count rows today; test seeds this shape on `gameclub_test_*` only.)
3. `rate_lines.Id` not preserved.
4. Down twice: no-op.

**P-3**: **Up→Down full row equality** for a slice is asserted only when, after Up, all four counts still have **equal** `HourlyToman`. After a manager edits one count, Down restores count-1 (or P-1 lowest-count) amount **by design** — not a round-trip identity test.

### 4.3 Audits

Non-seed null **123_000** / **234_000**; full `rate_lines` dump — only **console online** rows touched; PS5 offline, `console`, `table`, PC unchanged.

### 4.4 Snapshots (F-3)

`rate_card_snapshots` byte-identical after Up and Down.

---

## 5. Seed, pilot cards, test reset — BL-2

| File | Change |
| --- | --- |
| `RateConfigService.PilotSeedLines` | Every console group seeded online **1–4** @ 170_000 day / 220_000 night — **no null** |
| `PilotSeed.CreateCard()` / `GameTimerReference.CreatePs5Card()` | Per-count online 1–4 |
| `LiveDatabaseReset` | Restore **8** online rows per console group in reset path, not null |

**P-7 / T3.6**: `Migration_fresh_db_seed_and_reset_have_no_console_online_null_rows` — after migrate → seed → assert 8 rows per pilot console group; invoke **`LiveDatabaseReset`** path used in server tests → still no null online rows for `ps5`/`console`; PS5 online **3p** quote **170_000**. This test is the named killer for **MK-15** (reset reintroducing null) and seed shape.

---

## 6. Game tariffs — F-2 (**code-stage blocker**)

When every console group has only per-count online base rows, `GameTariffService.ConsoleRateKeysAsync` (`:172`) must still emit **exactly one** `(PlayMode.Online, playerCount: null)` key when **any** group with `Kind == StationKind.Console` has **any** online base (`!IsSpecialBand`) `rate_lines` row (including per-count rows). Still **no** per-count online **game** keys; save keeps online `PlayerCount` null (`289`, `338`). Filter keys off **DB Kind**, not `ps5` id list.

Tests: `console-options` + manager title list before/after Up — **Online** present.

---

## 7. Implement gates

PR-R1 merged; **065** on `main`; approval string; CI exact-SHA; no `wwwroot`.

---

## 8. Concrete mutants (locked)

| ID | Mutant | Killer test |
| --- | --- | --- |
| **MK-01** | Up uses hard-coded 170/220 instead of SELECT null | `Migration_Up_copies_non_seed_null_amounts_123000_234000` |
| **MK-02** | Up skips night band | `Migration_Up_copies_night_band_234000` |
| **MK-03** | Up keeps null after copy | `Migration_Up_deletes_null_when_four_counts_exist` |
| **MK-04** | Remove legacy-null helper | `Legacy_snapshot_console_online_2p_cross_0830_hand_total_125000` |
| **MK-05** | Legacy rule when slice has per-count rows | `Per_count_slice_missing_count_2_tariff_not_found` |
| **MK-06** | Omit group id from card console set | `Console_online_2p_quote_uses_per_count_rate_xbox` |
| **MK-07** | Drop non-virtual TimedTable from card set | `Table_online_2p_key_unchanged` |
| **MK-08** | Down restores day null only | `Migration_Down_restores_both_bands_idempotent` |
| **MK-09** | `ConsoleRateKeysAsync` drops Online | `Console_options_lists_online_after_per_count_seed` |
| **MK-10** | Admin forces online null on PUT | `Put_console_four_online_day_cells_returns_200` |
| **MK-11** | Down uses “all equal collapse” only | `Migration_Down_after_edit_count_3_restores_null_uses_count_1_amount` |
| **MK-12** | Up blind insert on existing count | `Migration_Up_keeps_existing_count_row_different_amount` |
| **MK-13** | **P-9** Night legacy uses day null | `Legacy_snapshot_console_online_2p_night_uses_night_null_not_day_fallback` |
| **MK-14** | **P-9** Whole-card gate (day per-count disables night null) | `Legacy_snapshot_night_null_still_applies_when_day_slice_has_per_count` |
| **MK-15** | **P-7** Reset inserts null online rows | `Migration_fresh_db_seed_and_reset_have_no_console_online_null_rows` |
| **MK-16** | Up ignores duplicate null policy | `Migration_Up_duplicate_null_rows_aborts` |
| **MK-17** | Down ignores P-1 lowest-count rule | `Migration_Down_missing_count_1_uses_lowest_existing_count_2_amount` |
| **MK-18** | **BL-R4-1** Omit generic Console `TimeBand` / `AddBandRate` in `BuildCardFromDbLines` | `Xbox_night_37min_bills_95000_cross_0830_bills_125000_integration` |

---

## Resolver extensibility (068 — no behaviour in 067)

Owner model (three layers, **future** precedence):

1. **Station price group** (e.g. VIP) — per-count matrices + special hours (**068**).
2. **Game rate** per console kind — per-count online/offline (**068**); missing count for a game falls back to **layer 3**.
3. **Console kind group default** — `rate_lines` per group (**067**).

**067 hooks**:

- `TariffKey` / group card unchanged at base; 068 adds selectors on `PlaySegment` and/or parallel tables **after** or **instead of** group quote per 068 rules.
- `RateCard.OnlinePerCountGroupIds` is the extension point for per-count keys without id hard-coding.
- **Game snapshot still beats group** until 068 explicitly changes `ResolveQuote` ordering.
- Snapshot schema may gain version/overlays later; v2 flat `StoredRateLine` list remains valid for 067 cards.

---

## Stage 3 allow-list

```text
src/GameClub.Billing/
├── Catalog.cs                    # RateCardBuilder id set + RateCard + TariffKey + legacy-null
├── ConsoleTableRatePolicy.cs     # NEW — Kind/card policy
├── PilotSeed.cs
└── GameTimerReference.cs

src/GameClub.Server/Operator/
└── ConsoleTableRateAdminService.cs

src/GameClub.Server/Services/
├── RateConfigService.cs          # BuildCardFromDbLines bands (§1.1) + id set
└── GameTariffService.cs          # ConsoleRateKeysAsync (F-2)

src/GameClub.Server/Data/Migrations/
├── <timestamp>_067ConsolePerCountDefaultRates.cs
├── *.Designer.cs
└── AppDbContextModelSnapshot.cs

tests/GameClub.Billing.Tests/
└── ConsolePerCountDefaultBillingTests.cs

tests/GameClub.Server.Tests/
├── ConsolePerCountDefaultAdminTests.cs
├── ConsolePerCountDefaultMigrationTests.cs
├── ConsolePerCountDefaultLegacySnapshotTests.cs
├── ConsolePerCountDefaultBillLiteralTests.cs
├── ConsolePerCountDefaultXboxNightIntegrationTests.cs   # BL-R4-1 / MK-18
└── LiveDatabaseReset.cs

# Forbidden: wwwroot/**, PackageRemoval*, 068 station/game override tables
```

---

## Verification (Stage 3)

```bash
scripts/agent/build.sh src/GameClub.Billing/GameClub.Billing.csproj
scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj
scripts/agent/test.sh tests/GameClub.Billing.Tests/GameClub.Billing.Tests.csproj --filter "FullyQualifiedName~ConsolePerCountDefault"
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~ConsolePerCountDefault"
scripts/agent/test.sh all
```

---

## HARD STOP

Implement only after gates in §7 and **`APPROVED: implement specs/067-ps5-online-per-controller`**. Plan **r5** closes REPORT-r4 **BL-R4-1** and **F-R4-1..F-R4-4**.
