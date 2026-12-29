# Implementation Plan: PS5 online per-controller base rates (067) — **r3**

**Branch**: `cursor/ps5-online-per-controller` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**: Plan review **NO-GO** on r2 — full report `/cursor/stores/bot/briefs/ps5-online-per-controller/REPORT-r2.md` (sha256 `cf362d42918e257f296f3379a54fdf9b3831371c19a3449c0db2e0679d9f6899`). Clarify Q1–Q5 + **amendments** بن technical ~05:06 in `spec.md` § Clarifications.

**Stage 1**: plan + tasks only. **STOP before implement.** **NO PR this push.**

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

**Scope (owner t2655u via Ben)**: **group-default** `rate_lines` per-count only. Station-specific and per-game layers are **out of this PR** — see § **Resolver extensibility**.

---

## Plan r3 — closure of REPORT-r2

| ID | Status | Where |
| --- | --- | --- |
| **BL-1** Legacy snapshots + Q5 | **Closed** | §3 legacy compatibility |
| **BL-2** Seed / reset null rows | **Closed** | §2.2, §5 seed |
| **BL-3** Billing `StationKind` | **Closed** | §1 BL-3 option **(i)** |
| **BL-4** Migration safety | **Closed** | §4 Up/Down |
| **BL-5** Independent audits + mutants | **Closed** | §4.2–4.3, §8 |
| **F-1** Goal 4 wording | **Closed** | `spec.md` Goal 4 |
| **F-2** `ConsoleRateKeysAsync` | **Closed** | §6 (**code-stage blocker**) |
| **F-3** Snapshots byte-identical | **Closed** | §4.4 |
| **F-4** T3 checkpoint | **Closed** | `tasks.md` Phase 3 |
| **F-5** Migration queue 065 | **Closed** | §7 mutex |
| **F-6** Night PUT / 403 | **Closed** | `tasks.md` Phase 2 |
| **F-7** Partial PUT | **Closed** | §2.3 |

---

## Summary

Enable PS5 **group-default** online base rates per controller 1–4 (admin + live `rate_lines`), migrate legacy null rows safely, keep **legacy snapshot** sessions bill-identical, refresh seeds/resets to per-count shape, and preserve `console` / `table` / PC / game-tariff behaviour.

---

## 1. Billing policy — BL-3 option **(i)** (amends Q2-A)

`TariffKey.Create`, `ForSegment`, `RateResolver.Resolve`, and `RateCardBuilder.AddBase` / `AddBandRate` only receive **`groupId`**, not `StationKind` (`Catalog.cs:579–588`; callers `Sessions.cs`, `Accounts.cs`).

**Locked decision (بن ~05:06)**: **Billing** treats **`ps5` by group id** the same as `console` / `table` for online per-count keys. **Admin** PUT/GET uses **`StationGroupEntity.Kind == StationKind.Console`** (plus existing `table` id path). Documented **deviation from pure Q2-A** on the billing side only; admin remains kind-based for new Console groups on allowed routes.

**Implementation**: Replace `PilotSeed.IsConsoleOrTableGroup(groupId)` in `TariffKey.Create` / online branch of `ForSegment` with `ConsoleTableRatePolicy.SupportsOnlinePlayerCountByGroupId(groupId)` = true for `ps5`, `console`, `table` ids (ordinal), false otherwise for online count keys. PC online stays count-less.

**Tests (green on base where applicable)**:

- `console` / `table` online 1–4 keys unchanged.
- PC online `Create` still throws if `playerCount` set.
- `RateCardBuilder` with PS5 online per-count lines does **not** throw *"Online and VR rates are not priced per player count"*.

Admin `ConsoleTableRateAdminService` uses DB **Kind** for validation/upsert (Console kind + `table` id).

---

## 2. Admin API

### 2.1 PUT/GET (`ConsoleTableRateAdminService`)

| Area | Target |
| --- | --- |
| Policy | `StationKind.Console` + `table` id; per-count online 1–4 for PS5 |
| Storage | Distinct `rate_lines` rows per `PlayerCount` |
| GET | Per-row online day/night, not mirrored |

### 2.2 Validation (F-6)

- Day and night online matrix cells (four counts each per PUT).
- Operator without Manager/Owner → **403** `forbidden`.
- Amount ≤ 0, count ∉ 1–4, duplicate effective keys → **400**.

### 2.3 Partial PUT (F-7)

PUT is **partial upsert** (sent cells only). A manager may leave counts unwritten; **missing count fails closed** at session start / quote: `tariff_not_found` → 409 on start quote (`StationStartQuoteService.cs:58–60`) with UX empty-state message pattern — never 0 toman, never another count’s price.

---

## 3. Legacy snapshot compatibility — BL-1 (amends Q5-A)

**Live `rate_lines` after Up**: no PS5 online null rows; strict exact `PlayerCount` (Q5-A).

**Cards from snapshot JSON (and legacy shape)** — **legacy-null rule**:

> Applies **only** when the card has **no** PS5 online row with non-null `PlayerCount` for that `(PlayMode=Online, IsSpecialBand)` slice **and** **has** the null `PlayerCount` row. Then segments with counts **1–4** resolve that **null** row (same hourly for every count — pre-067 behaviour).  
> When the card has **any** per-count PS5 online row for that slice, **strict Q5**: exact `PlayerCount` only → missing count = `tariff_not_found`, never 0, never null row, never another count’s price.

Implement at **rate lookup** (`RateCard.TryBase` / `TryBand` or single helper used by `RateResolver.Resolve`) — not by rewriting snapshot JSON.

**Hand-computed literal tests** (no “engine equals engine” only):

| Path | Coverage |
| --- | --- |
| (a) Legacy snapshot null 170_000 day / 220_000 night | PS5 online **1p–4p**; **day**, **night**, **cross 08:30** |
| (b) Open session + pending bill | Recompute at `FrozenAtUtc` (`OperatorBillService.cs:538,674`) |
| (c) **Paused** session repricing |
| (d) Checkout / bill confirm |
| (e) Transfer preview |
| (f) Hall grid / `BuildCharge` (066 consumer) |
| (g) Post-migration **per-count** card with count **2** row deleted | `tariff_not_found`, no charge, no 0 |

**Mid-session player count 1→3** on **post-edit** card uses **3-count rate from session snapshot** (Q3-A); separate case with distinct per-count hourlies.

Bill-level literals must include: odd minutes (**37**), rounding on, level **percent + fixed** (**percent first**, PO row 64 pattern), **exactly 100%** discount — assert **literal toman** before vs after Up for (legacy snapshot start) and (post-migration live card, no edit).

---

## 4. Data migration — BL-4 (amends Q1-A)

**Mutex (F-5)**: **After** spec **`065` `AuthEpoch`** migration is on `main` (predecessor). **`067Ps5OnlinePerController`** timestamp **must be later** than latest migration at implement rebase; regenerate **Designer + `AppDbContextModelSnapshot.cs`** after rebase. One migration PR at a time.

**Scope (Q4-A)**: `rate_lines` only (base + band).

### 4.1 Up (idempotent)

For each `rate_lines` row: `GroupId='ps5'`, `PlayMode='Online'`, `PlayerCount IS NULL`:

1. For each `PlayerCount` in (1,2,3,4), `INSERT … SELECT … WHERE NOT EXISTS` matching unique key `(GroupId, PlayMode, PlayerCount, IsSpecialBand)` — copy **`HourlyToman` from the null row**, not seed constants (**BL-5**).
2. If a per-count row **already exists**, **keep it** (even when amount differs — pre-existing manager value).
3. **Delete null row only when** counts **1,2,3,4** all exist for that `IsSpecialBand`.
4. **Second Up**: no-op.

### 4.2 Down (idempotent, amends Q1-A ~05:06)

Per `IsSpecialBand` band for PS5 online:

1. If a **null** row already exists → **skip** (no-op for that band).
2. Else if per-count rows exist: **delete** rows 1–4; **insert exactly one** null row with `HourlyToman` = **count-1** amount when counts differ; when all four equal, that common amount.
3. **`rate_lines.Id` need not be preserved** — nothing references it; snapshots/FKs unaffected.
4. **Down twice**: no-op.

### 4.3 Audits

**Pilot seed fixture** (post-067 seed shape — §5): after fresh migrate+seed, 8 PS5 online rows @ 170_000 / 220_000, **no null**.

**Non-seed fixture** (BL-5): e.g. day null **123_000**, night null **234_000** → Up copies literals; **full `rate_lines` dump** before/after Up — **only PS5 online rows change** (PS5 offline, `console`, `table`, PC unchanged).

**Tests on `gameclub_test_*`**: pre-existing count row (same amount / **different** amount); Up twice; Down after editing count 3; Down twice; round-trip on non-seed amounts; Up→Down row equality.

### 4.4 Snapshots table (F-3)

Assert migration **Up** and **Down** leave `rate_card_snapshots` rows **byte-identical** (no SQL touches snapshots).

---

## 5. Seed, pilot cards, test reset — BL-2

`MigrateAsync()` runs **before** `DatabaseSeed.EnsureAsync` (`ServerApplication.cs:111–113`). Post-067:

| File | Change |
| --- | --- |
| `RateConfigService.PilotSeedLines` (`311`, `316`) | PS5 online **1–4** day @ `170_000`, night @ `220_000` — **no null** |
| `PilotSeed.CreateCard()` empty fallback | Same |
| `GameTimerReference.CreatePs5Card()` | Same |
| `LiveDatabaseReset.RestorePs5ConsoleTableRateLinesAsync` (`40–56`) | Restore **8** per-count rows, not null |

**Test**: fresh DB → migrate → seed → 8 PS5 online rows, no null; PS5 online **3p** start quote hourly **170_000**.

Update any test that asserted PS5 online **null** `rate_lines` to per-count **same amounts** — never weaken asserts.

---

## 6. Game tariffs — F-2 (**code-stage blocker**)

After Up, PS5 has only per-count online base rows; filter at `GameTariffService.cs:172` would remove **all** `(Online, *)` keys if only PS5 were Console online.

**Locked behaviour**: `ConsoleRateKeysAsync` emits **exactly one** `(PlayMode.Online, playerCount: null)` key when **any** `StationKind.Console` group has **any** online **base** (`!IsSpecialBand`) `rate_lines` row (including per-count PS5 rows). Still **do not** emit per-count online game keys; save path keeps online `PlayerCount` null (`289`, `338`).

**Tests**: `GET` console-options + manager title list **before and after** Up — **Online** option still present; game save still single online row.

---

## 7. Implement gates (GO criteria 8)

| Gate | Action |
| --- | --- |
| **PR-R1** | Merged before Stage 3 |
| **065 AuthEpoch** | On `main` before **067** migration |
| **067 timestamp** | Later than latest migration after rebase; regenerate Designer/snapshot |
| **Approval** | `APPROVED: implement specs/067-ps5-online-per-controller` |
| **CI** | Exact-SHA green; Manager/Owner-only; **no `wwwroot`** |

---

## 8. Concrete mutants (locked before implement — BL-5)

Each row: exact edit intent + **named runtime test**. No source-regex proofs.

| ID | Exact mutant edit | Named killer test |
| --- | --- | --- |
| **MK-01** | Migration Up writes hard-coded `170_000`/`220_000` instead of `SELECT` from null row | `Migration_Up_copies_non_seed_null_amounts_123000_234000` |
| **MK-02** | Up skips `IsSpecialBand=true` band | `Migration_Up_copies_night_band_234000` |
| **MK-03** | Up keeps null row after copy | `Migration_Up_deletes_null_when_four_counts_exist` |
| **MK-04** | Remove legacy-null lookup helper | `Legacy_snapshot_ps5_online_2p_cross_0830_hand_total_unchanged` |
| **MK-05** | Legacy rule also runs when per-count rows exist | `Per_count_card_missing_count_2_tariff_not_found_not_null_fallback` |
| **MK-06** | Drop `ps5` from `SupportsOnlinePlayerCountByGroupId` | `Ps5_online_2p_put_and_quote_use_per_count_rate` |
| **MK-07** | Drop `table` from group-id policy | `Table_online_2p_key_unchanged` |
| **MK-08** | Down restores day null but not night | `Migration_Down_restores_both_bands_idempotent` |
| **MK-09** | `ConsoleRateKeysAsync` filter removes all Online keys | `Console_options_lists_online_after_ps5_per_count_seed` |
| **MK-10** | `EffectivePlayerCount` forces PS5 online null on PUT | `Put_ps5_four_online_day_cells_returns_200` |
| **MK-11** | Down uses “all equal” collapse only (old r2) | `Migration_Down_after_edit_count_3_restores_null_uses_count_1_amount` |
| **MK-12** | Up blind insert duplicates / aborts on existing count | `Migration_Up_keeps_existing_count_row_different_amount` |

---

## Resolver extensibility (owner rate model — no behaviour in 067)

Owner model (**t2655u**): three **layers**, each with its own per-controller amounts and (later) special-hour tables:

1. **Group default** — `rate_lines` for `ps5` / `console` / `table` (**067 scope**).
2. **Station** — e.g. VIP override on a station (default 100/200 vs VIP 200/400).
3. **Game** — e.g. FC27 title rates (150/300); precedence vs station layer **still open with owner**.

**Extension points 067 must preserve** (do **not** hard-code “only ps5” in `SessionPricer`):

- **`TariffKey`** remains `(groupId, mode, playerCount?)` — station/game layers add **parallel** selectors (`segment.GameHourlyRateToman`, future station override table), not a rewrite of group keys.
- **`RateResolver.Resolve`** stays group-key + time precedence; station/game overrides apply **after** or **instead of** group quote at segment level (existing game fields on `PlaySegment`).
- **Snapshot JSON** remains a flat `StoredRateLine` list today; future layers can add schema version or overlay tables without breaking v2 snapshots.
- **067 must not** implement station/game per-count, special-hour matrices for those layers, or precedence between station vs game — only document hooks in `plan.md` / minimal policy surface in `Catalog.cs`.

---

## Stage 3 allow-list

```text
src/GameClub.Billing/
├── Catalog.cs                    # TariffKey + legacy-null lookup
├── ConsoleTableRatePolicy.cs     # NEW — group-id policy (+ admin kind helper if shared)
├── PilotSeed.cs                  # CreateCard PS5 online 1–4
└── GameTimerReference.cs         # CreatePs5Card

src/GameClub.Server/Operator/
└── ConsoleTableRateAdminService.cs

src/GameClub.Server/Services/
├── RateConfigService.cs          # PilotSeedLines + card build if needed
└── GameTariffService.cs          # ConsoleRateKeysAsync F-2

src/GameClub.Server/Data/Migrations/
├── <timestamp>_067Ps5OnlinePerController.cs
├── <timestamp>_067Ps5OnlinePerController.Designer.cs
└── AppDbContextModelSnapshot.cs

tests/GameClub.Billing.Tests/
└── Ps5OnlinePerControllerBillingTests.cs

tests/GameClub.Server.Tests/
├── Ps5OnlinePerControllerAdminTests.cs
├── Ps5OnlinePerControllerMigrationTests.cs
├── Ps5OnlinePerControllerLegacySnapshotTests.cs   # BL-1 paths (a–g)
├── Ps5OnlinePerControllerBillLiteralTests.cs      # hand toman, discounts, 37 min
└── LiveDatabaseReset.cs            # PS5 restore shape

# Forbidden: wwwroot/**, PackageRemoval*, unrelated migrations, station/game override tables
```

---

## Verification (Stage 3)

```bash
scripts/agent/build.sh src/GameClub.Billing/GameClub.Billing.csproj
scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj
scripts/agent/test.sh tests/GameClub.Billing.Tests/GameClub.Billing.Tests.csproj --filter "FullyQualifiedName~Ps5OnlinePerController"
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~Ps5OnlinePerController"
scripts/agent/test.sh all
```

---

## HARD STOP

Implement only after: **PR-R1**, **065 AuthEpoch** on `main`, **067** migration queued correctly, **`APPROVED: implement specs/067-ps5-online-per-controller`**. Clarify + r3 plan: **ready for code-stage GO when review accepts r3**.
