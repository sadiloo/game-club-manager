# Implementation Plan: PS5 online per-controller base rates (067) — **r2**

**Branch**: `cursor/ps5-online-per-controller` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**: Locked UX D-R1 (`04-rates.md` sha256 `b60235e…9279`); product ruling `t2640u`; clarify **Q1–Q5 locked** by بن (technical), 2026-12-29 ~04:57 — [clarify-questions.md](./clarify-questions.md) (**RESOLVED**).

**Stage 1**: `plan` + `tasks` only. **STOP before implement.** **NO PR this push.** **NO product / test / migration code.**

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

---

## Summary

PS5 (`ps5`, `StationKind.Console`) is excluded from `PilotSeed.IsConsoleOrTableGroup` (`PilotSeed.cs:26–28`), so admin forces online `PlayerCount = null` (`ConsoleTableRateAdminService.cs:118–140`) and billing ignores online player count (`Catalog.cs:169–199`). Owner requires all **16** base matrix cells for PS5 like Figma/UX.

Stage 3 will:

1. Introduce a single **pricing policy** function (billing + server) driven by **`StationGroupEntity.Kind`** with explicit preservation for ids `console` and `table` (see design §1).
2. Update `ConsoleTableRateAdminService` validation, upsert, and GET shaping for PS5 and **any `StationKind.Console` group** (Q2-A); `table` id path unchanged.
3. Update `TariffKey.Create` / `ForSegment` (and call sites if needed) to use the policy instead of id-only `IsConsoleOrTableGroup` for **online** per-count.
4. Adjust `GameTariffService.ConsoleRateKeysAsync` (`161–179`) so PS5 online per-count base rows are eligible keys for **offline-shaped** game options only — still **exclude** online per-count game rows (`172`, `289`, `338`) this release.
5. Ship one EF migration **`067Ps5OnlinePerController`**: copy PS5 online null `rate_lines` → counts 1–4 (base + band), **delete null** (Q1-A); Down restores null and removes copies; **full amount audit** in tests (§4.1).
6. RED behavioural tests first: HTTP PUT/GET, billing equivalence, snapshot repricing (Q3-A), migration Up/Down + **Up→Down round-trip row audit** (Q1-A) on isolated `gameclub_test_*` database.

---

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Billing netstandard2.0 + net10.0; Server net10.0 |
| Storage | PostgreSQL `rate_lines`; snapshots `rate_card_snapshots` JSON (`StoredRateLine`) |
| Schema | `PlayerCount` already `int?` on `RateLineEntity` — **no column change expected** |
| Testing | `scripts/agent/test.sh`; Billing unit + `GameClubWebApplicationFactory` HTTP+EF; migration pattern like `PcInternetRatesMigrationTests.cs` |
| Constraints | TDD; DDD; money mutants behavioural; zero invented Persian; `PackageRemoval*` off limits |
| UI | **Out of scope** — `wwwroot/**` unchanged in this spec |

---

## Implement gates (mandatory)

| Gate | Action |
| --- | --- |
| **PR-R1** | Do **not** start Stage 3 until owner-named **PR-R1** (rates UI / release front-end) is merged on `main`. This spec is server-only but release coordination is sequential. |
| **Migration mutex** | Only one migration PR at a time. Before implement, confirm no open migration PR on `main`; latest applied model at base is `20261223235021_057FirstRunSetupAndCleanInstaller`. Rebase and wait if another migration lands first. |
| **Clarify** | **PASS** — **0 open**; Q1–Q5 locked بن technical 2026-12-29 (~04:57). |
| **Approval** | Explicit `APPROVED: implement specs/067-ps5-online-per-controller`. |

---

## Constitution check (Stage 1)

| Gate | Status |
| --- | --- |
| Stage 1 = specs only | PASS |
| Clarify locked (Q1–Q5) | PASS |
| File fence Stage 1 = `specs/067-*/**` | PASS |
| TDD planned | PASS |
| Migration Postgres test planned | PASS |
| No `wwwroot` in allow-list | PASS |
| Stage 1 **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/067-ps5-online-per-controller/
├── spec.md
├── clarify-questions.md
├── plan.md
└── tasks.md
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Billing/
├── Catalog.cs                          # TariffKey policy hook
├── PilotSeed.cs                        # Optional: deprecate or narrow IsConsoleOrTableGroup usage
└── ConsoleTableRatePolicy.cs           # NEW — kind + id rules (preferred over controller logic)

src/GameClub.Server/Operator/
└── ConsoleTableRateAdminService.cs       # PUT/GET/validate/effective player count

src/GameClub.Server/Services/
├── RateConfigService.cs                # Only if snapshot/card build needs policy alignment
└── GameTariffService.cs                # ConsoleRateKeysAsync filter (lines 161–179); no online game per-count

src/GameClub.Server/Data/Migrations/
├── <timestamp>_067Ps5OnlinePerController.cs
├── <timestamp>_067Ps5OnlinePerController.Designer.cs
└── AppDbContextModelSnapshot.cs        # allow-list if EF updates snapshot

tests/GameClub.Billing.Tests/
└── Ps5OnlinePerControllerBillingTests.cs   # NEW — TariffKey, RateResolver, SessionPricer equivalence

tests/GameClub.Server.Tests/
├── Ps5OnlinePerControllerAdminTests.cs       # NEW — HTTP PUT/GET ps5
└── Ps5OnlinePerControllerMigrationTests.cs   # NEW — Up/Down on gameclub_test_*
```

### Stage 3 forbidden

- `src/GameClub.Server/wwwroot/**`
- `PackageRemoval*`
- Per-game online `PlayerCount` persistence changes beyond `ConsoleRateKeysAsync` eligibility
- `.github/**`, unrelated migrations

---

## Detailed design

### 1. Console per-controller pricing policy (kind-first)

**Verified groups on `8817b74f`:**

| `groupId` | `StationKind` | Today: online per-count via `IsConsoleOrTableGroup` | Target |
| --- | --- | --- | --- |
| `ps5` | `Console` | No | **Yes** |
| `console` | `Console` | Yes (id in set) | **Yes** (unchanged) |
| `table` | `TimedTable` | Yes (id in set) | **Yes** (unchanged — id exception for non-Console kind) |

**Proposed API** (names illustrative):

```csharp
// GameClub.Billing — pure, testable
public static bool SupportsOnlinePlayerCountTariffs(string groupId, StationKind? kind)
{
    if (string.Equals(groupId, PilotSeed.TableGroupId, StringComparison.Ordinal))
        return true;
    return kind == StationKind.Console;
}
```

Admin service loads `StationGroupEntity.Kind` by `groupId` on PUT/GET (already queries group for display name `169`).

**`PilotSeed.IsConsoleOrTableGroup`**: Narrow to admin/back-compat call sites or reimplement as wrapper over policy + ids so **mutant “revert to id-only”** is test-killable.

**PC / VR**: `kind == Pc` — online remains count-less (`Catalog.cs:174–177`).

### 2. Admin PUT / GET (`ConsoleTableRateAdminService`)

| Area | Today (`8817b74f`) | Target |
| --- | --- | --- |
| `ValidateCells` | `isConsoleTable = IsConsoleOrTableGroup` | Use policy with DB kind |
| `EffectivePlayerCount` | PS5 online → null `120–122` | PS5 online → `cell.PlayerCount` |
| `UpsertCellAsync` | PS5 online stored null `128–140` | Store 1–4 |
| `LoadGroupAsync` | PS5 online shared across rows `178–183` | Per-row online from lines |
| Duplicates | Four online PUT → duplicate key `109–114` | Accept four distinct keys |

**Q2-A**: Admin/billing policy follows `StationKind.Console` for online per-count; `AllowedGroupIds` may still gate HTTP routes but new Console groups must not require id allow-list for tariff policy. `table` remains id-based (`TimedTable`).

### 3. Billing (`TariffKey`, `RateResolver`)

- `TariffKey.ForSegment`: for online + policy true → `Create(groupId, mode, playerCount)` with 1–4.
- `TariffKey.Create`: same policy instead of `IsConsoleOrTableGroup` only.
- `RateResolver.Resolve` unchanged precedence (`588–611`); keys differ so correct per-count base/band lines apply.

**Snapshots** (`RateConfigService.DeserializeSnapshot` `117–137`) — **Q3-A**:

- Open sessions bill from `RateCardSnapshotId` only; live `rate_lines` edits do not affect them (`04-rates.md` §3.9).
- Existing snapshot JSON may still contain legacy null online lines; repricing with that JSON must remain identical (**US3**, **M-08**). DB migration deleting null rows does not rewrite stored snapshots.

**Tariff resolution** — **Q5-A**: exact `PlayerCount` match only; no null-row wildcard for segmented play at counts 1–4 (fail-closed / `tariff_not_found` if missing).

### 4. Data migration

**Scope (Q4-A)**: PostgreSQL `rate_lines` only — `IsSpecialBand = false` (day base) and `IsSpecialBand = true` (night band). No weekday/special-day tables on `main`.

**Up** — for each row where `GroupId = 'ps5'`, `PlayMode = 'Online'`, `PlayerCount IS NULL`:

1. Insert rows for `PlayerCount` 1..4 with identical `HourlyToman`, `IsSpecialBand`, `PlayMode`, `GroupId`.
2. **Delete** the source null row (**Q1-A**).

**Down** (**Q1-A**):

1. For each quadruplet (same `IsSpecialBand`) where all four `HourlyToman` values are equal, delete the four per-count rows and insert one null `PlayerCount` row with that hourly.
2. Must restore **byte-identical** pre-Up row set and amounts for the test fixture in §4.1.

**No price change** until manager edit: copied hourlies equal legacy null.

#### 4.1 Full migration amount audit (required in tests)

Tests MUST snapshot every PS5 **online** `rate_lines` row as `(GroupId, PlayMode, IsSpecialBand, PlayerCount, HourlyToman)` and assert exact equality for **before**, **after Up**, and **after Up then Down** (= before).

**Pilot / seed fixture** (`RateConfigService.PilotSeedLines` + `GameTimerReference` on fresh DB):

| Phase | GroupId | Mode | Band | PlayerCount | HourlyToman |
| --- | --- | --- | --- | --- | --- |
| **Before Up** | `ps5` | Online | day (`IsSpecialBand=false`) | `null` | `170_000` |
| **Before Up** | `ps5` | Online | night (`IsSpecialBand=true`) | `null` | `220_000` |
| **After Up** | `ps5` | Online | day | `1` | `170_000` |
| **After Up** | `ps5` | Online | day | `2` | `170_000` |
| **After Up** | `ps5` | Online | day | `3` | `170_000` |
| **After Up** | `ps5` | Online | day | `4` | `170_000` |
| **After Up** | `ps5` | Online | night | `1` | `220_000` |
| **After Up** | `ps5` | Online | night | `2` | `220_000` |
| **After Up** | `ps5` | Online | night | `3` | `220_000` |
| **After Up** | `ps5` | Online | night | `4` | `220_000` |
| **After Up** | *(no null online ps5 rows)* | | | | |

**After Down** must match **Before Up** exactly (two rows). Branches with extra PS5 online null rows in customer DBs must appear in the **before** table and satisfy the same copy/delete/restore rules.

Implement `AssertPs5OnlineRateLinesMatch(expected)` shared by Up, Down, and round-trip tests. This audit complements mutants **M-02**, **M-03**, **M-04**.

**Postgres test** (`Ps5OnlinePerControllerMigrationTests`):

- Mint isolated DB `gameclub_test_<12hex>` (existing harness pattern).
- §4.1 tables asserted; **Up → Down** round-trip (**Q1-A**).
- Include `AppDbContextModelSnapshot.cs` in commit allow-list if EF touches it.

### 5. Per-game rates — future-proofing (no behaviour change)

Today (`GameTariffService.cs`):

- `TryGetLineAsync` online `PlayerCount` always null `64`.
- `ConsoleRateKeysAsync` filters **out** online rows with `PlayerCount != null` `172`.
- Save path sets online `PlayerCount` null `289`; validation uses count-less online keys `338`.

**This release**: After base rates store PS5 online 1–4, **do not** expose them as game online options — keep filter that game online remains a single row. Document extension:

- When owner approves: drop filter at `172`, store `PlayerCount` for online in `289`, extend `TryGetLineAsync` / `ValidateConsoleOptionRowsAsync` to pass player count — **no change to TariffKey policy** required if game lines remain separate from `rate_lines`.

### 6. Money mutant catalog (behavioural killers — each required)

| ID | Mutant (intent) | Behavioural killer |
| --- | --- | --- |
| **M-01** | Policy reverted to `IsConsoleOrTableGroup` id check only (drops `ps5`) | PS5 online 2p still bills null-key rate / PUT stores null — must fail |
| **M-02** | Migration copies wrong `HourlyToman` or skips `IsSpecialBand` band rows | Assert 4+4 rows with exact amounts pre/post |
| **M-03** | Migration only updates base, not band | Night band quote changes incorrectly — band row counts |
| **M-04** | Null row still wins over per-count row when both exist | Q1-A deletes null; if reintroduced, Q5-A exact match — segment at 2p must not use null (**M-04** + audit) |
| **M-05** | `ForSegment` still maps PS5 online to null | 2-player quote ≠ 1-player after distinct rates saved |
| **M-06** | Duplicate-cell validation removed | PUT two identical online day 1p → 400 |
| **M-07** | `LoadGroupAsync` still mirrors single online across rows | GET after asymmetric PUT shows wrong row values |
| **M-08** | Snapshot repricing changes after migration (code path) | Fixed snapshot JSON + segments → same total before/after deploy code |
| **M-09** | `table` / `console` online per-count regresses | Existing VariantC console/table PUT tests / golden amounts |
| **M-10** | Game tariff accidentally enables online per-count | Game title save still one online row; keys unchanged |

No regex-on-source proofs. Kill via xUnit assertions on HTTP status, DB rows, and toman totals.

### 7. Billing equivalence tests (required)

1. **Legacy snapshot**: Build `BranchRatesSnapshot` from snapshot JSON with PS5 online null lines; price representative PS5 online segment 1p and 2p — totals unchanged after migration **SQL on a clone of lines embedded in snapshot** (not live DB).
2. **Live card post-migration**: DB seed null → migrate copy → `RateResolver` for ps5 online 1..4 all equal legacy hourly; after manager edits only affected count changes.
3. **Mid-session**: Session with `RateCardSnapshotId` set; add segment or repricing path uses snapshot loader (`DomainServices.cs:263–265`, `OperatorBillService.cs:1493–1498`) — amount unchanged when live `rate_lines` edited.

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

Do not implement until: **PR-R1 merged**, **migration mutex clear**, **`APPROVED: implement specs/067-ps5-online-per-controller`**. (Clarify: **done**.)
