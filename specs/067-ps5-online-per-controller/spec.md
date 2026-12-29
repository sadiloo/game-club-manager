# Feature Specification: PS5 online per-controller base rates (067)

**Feature Branch**: `cursor/ps5-online-per-controller` (git); SpecKit dir `specs/067-ps5-online-per-controller/`

**Created**: 2026-12-29

**Status**: Stage 1 Spec Kit — plan **r3** (closes REPORT-r2 NO-GO). **0 open clarify questions** (بن technical ~04:57 + amendments ~05:06). **STOP before implement**. **NO PR this push**. **NO product code**.

**Input**: Owner decision (صادق, 2026-12-29 04:48 Tehran, `t2640u`, relayed by Ben): in this release, every per-controller console **base** rate — online **and** offline — for PS5 must be complete, editable, saved, and used by billing. Binding UX spec: `/cursor/stores/bot/briefs/ps5-online-per-controller/04-rates.md` (sha256 `b60235e6736048f039ff7e389020ef506997c268df57443731f6b87609759279`) — D-R1: all **16** console base-rate cells (1–4 controllers × online/offline × day/night) editable, saved, and used at session start. **Server only**; front-end rates page (`wwwroot/**`) is out of this PR.

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, 0.1.1).

**Classification (planned Stage 3)**: Money / billing + operator rate admin + one EF migration. TDD RED→GREEN. Domain logic in `GameClub.Billing` + server services; thin controllers. Zero invented Persian copy. `PackageRemoval*` untouched.

---

## Goal

After Stage 3 (post-GO):

1. **Group-default** PS5 online base rates per controller 1–4: editable, saved in `rate_lines`, used at session start (D-R1 / UX `04-rates.md`).
2. **Admin** uses `StationKind.Console` (+ `table` id); **billing** recognizes `ps5` by group id like `console`/`table` (plan BL-3 **(i)**).
3. **Legacy snapshots** (null PS5 online rows only): counts 1–4 bill via the null row; **per-count cards** strict exact match (Q5-A amended). Live DB after Up: strict only.
4. **Migration** (Q1-A amended): `WHERE NOT EXISTS` copy from null; delete null when four counts exist; **Down** always one null per band (count-1 if unequal), idempotent; snapshots table untouched.
5. **Seed / reset** insert 8 PS5 online per-count rows (170_000 / 220_000), not null.
6. **Per-game** online stays one row; `console-options` keeps **Online** (F-2). **Station/game rate layers** out of scope — `plan.md` § Resolver extensibility.
7. UI (`wwwroot/**`) **out of scope**.

---

## Scope fence

### Stage 1 (this push) — ONLY

- `specs/067-ps5-online-per-controller/**`

### Stage 3 allow-list (planned; not this push)

See `plan.md` r3: `Catalog.cs`, `ConsoleTableRatePolicy`, `PilotSeed`/`GameTimerReference` cards, `RateConfigService.PilotSeedLines`, `ConsoleTableRateAdminService`, `GameTariffService`, `LiveDatabaseReset`, migration **`067Ps5OnlinePerController`** after **065 AuthEpoch**, legacy-snapshot + bill-literal + migration tests on `gameclub_test_*`.

### Strictly forbidden (Stage 3)

- `src/GameClub.Server/wwwroot/**` (operator UI)
- `PackageRemoval*`
- Invented Persian product copy
- Weakening money tests or new `Skip=`
- Per-game or **station-layer** online per-count (owner deferred; group-default only in 067)
- Opening / closing / merging a PR in Stage 1

---

## Preflight (P0) — verified on `8817b74f`

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Feature dir | **PASS** — `specs/067-ps5-online-per-controller` |
| UX binding sha256 | **PASS** — `b60235e6736048f039ff7e389020ef506997c268df57443731f6b87609759279` |
| Schema change for `PlayerCount` | **PASS (none expected)** — `RateLineEntity.PlayerCount` already nullable (`Entities.cs:517`) |
| Clarify | **PASS** — **0 open**; Q1–Q5 locked (بن technical, 2026-12-29 ~04:57) — § Clarifications |

### Station groups and `StationKind` (ground truth)

| Group id | `StationKind` | Seeded in | Role |
| --- | --- | --- | --- |
| `ps5` | `Console` | `DomainServices.cs:1432` | PS5 stations; **online per-count blocked today** |
| `console` | `Console` | `DomainServices.cs:1488–1493` | Generic console; per-count online **today** via id check |
| `table` | `TimedTable` | `DomainServices.cs:1498–1503` | Billiard/table; per-count online **today** via id check |
| `pc-normal`, `pc-vip` | `Pc` | `DomainServices.cs:1430–1431` | PC — online count-less |
| `buffet-only` | `TimedTable` | `DomainServices.cs:1467–1472` | Virtual — not in console-table admin |

Enum: `StationKind` — `Pc = 0`, `Console = 1`, `TimedTable = 2` (`Catalog.cs:3–8`).

**Ben direction**: per-controller online pricing policy follows **`StationKind.Console`** and preserves explicit behaviour for ids `console` and `table` (table is not `Console` kind but remains in console-table admin via `AllowedGroupIds`).

### Rate storage today

| Layer | Persistence on `main` |
| --- | --- |
| Branch base + night band | `rate_lines` — `IsSpecialBand` false = day base, true = 00:00–08:30 band (`Entities.cs:519–520`; built in `RateConfigService.BuildCardFromDbLines` `181–244`) |
| Weekday / special-day tariff tables | **Not persisted** in PostgreSQL on `main`; server passes `SpecialDayCalendar.Empty` at runtime (e.g. `OperatorBillService.cs:315`, `StationStartQuoteService.cs:47`) |
| Session freeze | `RateCardSnapshotEntity.Json` stores `StoredRateLine` copies (`RateConfigService.cs:105–114`, `166–171`) |

Pilot PS5 online seed: one base + one band row, `PlayerCount` **null** (`RateConfigService.PilotSeedLines` `311`, `316`).

### Admin API today

- `ConsoleTableRateAdminService.EffectivePlayerCount` forces `PlayerCount = null` for PS5 online (`119–125`).
- `UpsertCellAsync` stores PS5 online with `players = null` (`128–140`).
- `ValidateCells` duplicate-key uses effective keys — four PS5 online cells collapse → **400** (`109–114`).
- `AllowedGroupIds` includes `ps5`, `console`, `table` (`17–22`).

### Billing resolution today

- `TariffKey.Create`: online player count allowed only when `PilotSeed.IsConsoleOrTableGroup(groupId)` — **excludes `ps5`** (`Catalog.cs:169–179`).
- `TariffKey.ForSegment`: PS5 online calls `Create(..., null)` — ignores player count (`Catalog.cs:194–199`).
- `RateResolver.Resolve` precedence: special day → time band → weekday → base (`Catalog.cs:588–611`).
- `IsConsoleOrTableGroup` = ids `console` \| `table` only (`PilotSeed.cs:26–28`).

### UI (out of scope, evidence only)

- PS5 online cells for `playerCount > 1` render «—» (`app.js:8760–8761`); save dedupes online cells for `ps5` (`8824–8828`).

---

## User scenarios

### US1 — Manager saves four PS5 online base cells (P1)

A manager PUTs eight PS5 online values (four day + four night) plus offline matrix to `PUT /api/operator/console-table-rates/ps5`. Server persists distinct `rate_lines` per `PlayerCount` 1–4 for online. A later GET shows each cell.

**Independent test**: PUT 16 cells all &gt; 0; GET `rows[1].onlineDay` ≠ `rows[0].onlineDay` when values differ; DB has four online day rows with distinct `PlayerCount`.

### US2 — Billing uses per-count PS5 online after edit (P1)

PS5 session with 2 players online bills at the hourly rate stored for online / 2 controllers / current band, not the 1-controller rate.

**Independent test**: Set online day rates 80k/110k for 1 vs 2 players; start 2-player online session; quote/bill uses 110k/hr (worked example numbers).

### US3 — Migration preserves money (P1)

For a fixed session fixture (segments + snapshot id or inline snapshot JSON) priced before migration, applying migration then repricing with the **same** snapshot and segments yields **identical** total toman.

**Independent test**: Billing-only test on synthetic snapshot containing legacy null online PS5 lines; migration SQL/data seed; `SessionPricer` before == after.

### US4 — Live card equivalence without manager edit (P1)

After migration copies null → 1..4 with equal `HourlyToman`, a **new** session start on PS5 online (any player count 1–4) still resolves the same hourly as before migration for the same band/day.

**Independent test**: Compare `RateResolver.Resolve` for ps5 online 2p before DB state vs after migration seed, no manual edits.

### US5 — Console + table ids unchanged (P2)

`console` and `table` groups continue to accept and bill per-count online as on `8817b74f`.

**Independent test**: Existing `VariantCWave2*` console/table tests remain green (may extend for mutants).

### US6 — Validation rejects bad PUT (P2)

Duplicate effective keys, player count &lt;1 or &gt;4, non-positive rates still 400; unknown group unchanged.

**Independent test**: HTTP PUT matrix on `ps5` and `console`.

---

## Functional requirements

- **FR-001**: Per-controller **online** rate storage and tariff keys for groups with `StationKind.Console`, plus existing `table` id behaviour (TimedTable).
- **FR-002**: `PUT /api/operator/console-table-rates/{groupId}` accepts four online player counts for PS5; rejects duplicates (behavioural).
- **FR-003**: EF migration copies PS5 online `rate_lines` with `PlayerCount IS NULL` to counts 1–4 (base + special band), **deletes** the null row; Down restores the null row; full row amount audit in tests (`plan.md` §4).
- **FR-004**: No change to `GameRateLineEntity` online-per-count rules in this release (`GameTariffService` `64`, `172`, `289`, `338`).
- **FR-005**: Mid-session segments and existing snapshots keep billed amounts stable (**US3**).
- **FR-006**: Mutant catalog in `plan.md` — each killed by behavioural test, not source regex.

---

## Non-goals

- Operator rates UI (`wwwroot/**`).
- **Station-specific** overrides (e.g. VIP station rates) and **per-game** per-controller rates (e.g. FC27); owner precedence between those layers still open (`plan.md` § Resolver extensibility).
- Weekday/special-day **DB** tables (none on `main`).
- PC / VR online player-count pricing.

---

## Implement gates (record only)

1. **`PR-R1`** (rates UI / release train named by owner) merged before Stage 3 implement (`plan.md`).
2. **Migration order**: **065 `AuthEpoch`** merged first; **067** later timestamp; one migration PR at a time; regenerate Designer/snapshot after rebase (F-5).
3. Explicit `APPROVED: implement specs/067-ps5-online-per-controller`.

---

## Clarifications

**Decided by بن (technical), 2026-12-29** (~04:57). None of Q1–Q5 is a business question; Q3 is already decided by binding UX `04-rates.md` §3.9.

| ID | Answer | Verbatim ruling |
| --- | --- | --- |
| **Q1** | **A** | Delete the null row after the copy. Down restores it. Add a test for the round-trip of amounts (Up then Down gives identical rows and amounts). |
| **Q2** | **A** | Decide by `StationKind.Console`. `table` (`TimedTable`) keeps its id path. |
| **Q3** | **A** | Snapshot only, per `04-rates.md` §3.9. |
| **Q4** | **A** | `rate_lines` only (base + band). |
| **Q5** | **A** | Fail-closed, exact `PlayerCount` match only. |

**Amendments (بن technical, 2026-12-29 ~05:06)** — supersede where noted:

| Topic | Ruling |
| --- | --- |
| **Legacy snapshot (amends Q5)** | Rule applies **only** when the card has **no** PS5 online per-count rows and **has** the null row — counts 1–4 use that null row. Cards with per-count rows: strict exact match; missing count → `tariff_not_found`, never 0 or another price. Tests: hand literals; open, paused, pending at `FrozenAtUtc`, checkout, transfer preview, hall grid; 1–4 day/night/cross 08:30; mutants for rule removed / over-applied. |
| **BL-3 (amends Q2)** | **(i)** Billing: `ps5` by id like `console`/`table` in `TariffKey` / resolver. Admin PUT/GET: `StationKind.Console`; `table` keeps id path. |
| **Down (amends Q1)** | Always restore **exactly one** null row per band; amount = **count 1** when counts differ; skip if null exists; idempotent; `rate_lines.Id` need not match. |

Report: `REPORT-r2.md` sha256 `cf362d42918e257f296f3379a54fdf9b3831371c19a3449c0db2e0679d9f6899`. Roster: `clarify-questions.md` (**RESOLVED**).
