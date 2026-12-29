# Implementation Plan: Rate groups (068)

**Branch**: `cursor/rate-groups-068` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Stage 1**: `specify` + `clarify` + `plan` + `tasks` only. **STOP before implement.** **NO PR.**

**Base**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b`

**Clarify**: **CQ-068-D-R1** locked (**Answered by Ben**). **CQ-068-01..06 open** — plan assumes **recommended** options where noted; revise after lock.

**067 dependency**: Merge/rebase onto branch containing **067** migration (PS5 online per-count). **068** adds exactly **one** migration file pair:

- `src/GameClub.Server/Data/Migrations/{timestamp}_068RateGroups.cs` (+ Designer)
- **Must be ordered after** 067’s migration in the chain (timestamp/name after 067 on integration branch).

---

## Summary

1. **Schema** — fixed rate groups + rate lines; `stations.FixedRateGroupId`; game rates keyed by console kind; segment snapshot columns for rate resolution metadata.
2. **Billing** — `SessionRateResolver` (pure, in `GameClub.Billing`); wire `Sessions.ResolveQuote` to new precedence (fixed → game → kind default, with fallback).
3. **Server** — admin services + operator start/quote/transfer/game/count endpoints snapshot via resolver.
4. **Panel** — rates §3.10 UI + stations §3.1 + hall start §3.4 per briefs; components per conventions.
5. **Tests** — TDD literals in Billing.Tests + Server.Tests; behavioural mutants killed by name.

---

## Technical context

| Item | Value |
| --- | --- |
| Stack | ASP.NET Core .NET 10, PostgreSQL, vanilla JS panel |
| Billing | `GameClub.Billing` netstandard2.0 + net10.0 |
| Tests | `scripts/agent/test.sh` — `GameClub.Billing.Tests`, `GameClub.Server.Tests` (Postgres) |
| Money | `long` toman; existing `IsSpecialBand` band 00:00–08:30 |
| UI | `wwwroot/operator/` → migrate toward `components/` + `api/` per conventions |
| Constraints | One migration; no repricing open sessions; `PackageRemoval*` untouched; no invented Persian |

---

## Clarifications applied

| ID | Status | Plan consequence |
| --- | --- | --- |
| **CQ-068-D-R1** | **Answered by Ben** | Full 16+ band matrix for every group including games; migration expansion below; UI/game API validation |
| **CQ-068-01** | Open (rec. A) | TimedTable start dialog includes rate group |
| **CQ-068-02** | Open (rec. A1) | Transfer re-resolve destination; kind-default group; clear game |
| **CQ-068-03** | Open (rec. A+C) | Server 409 + hide game change UI |
| **CQ-068-04** | Open (rec. A) | Separate storage for kind «آنلاین» session matrix |
| **CQ-068-05** | Open (rec. A) | Console kind create API |
| **CQ-068-06** | Open (rec. A) | Migrate game rates to all console kinds |

---

## Entities & migration (`068RateGroups`)

### New / changed tables (conceptual)

| Entity | Purpose |
| --- | --- |
| `fixed_rate_groups` | Id, name (unique) |
| `fixed_rate_group_lines` | Same columns as `rate_lines` but FK to fixed group |
| `stations.FixedRateGroupId` | Nullable FK |
| `game_rate_lines.StationGroupId` | NOT NULL after Up; part of unique index |
| `play_segments` (+ optional session) | Snapshot: `RateResolutionSource`, `FixedRateGroupId?`, `SessionRateGroupKey?`, `ConsoleKindGroupId`, existing game fields |

**Kind session-online rates**: `rate_lines` rows **or** parallel table keyed by `(ConsoleKindGroupId, SessionRateGroupKind=Online)` — prefer **`rate_lines`** with synthetic group ids `"{kindId}:session-online"` **only if** CQ-068-04 **B** wins; if **A** wins, dedicated `kind_session_online_lines` mirror of `rate_lines` without overloading `GroupId`. **Default (rec. A)**: table `kind_session_rate_lines` with `StationGroupId` + standard line shape.

### Migration `Up` (idempotent patterns)

1. Add columns/tables with `IF NOT EXISTS` guards where PostgreSQL allows; use EF migration baseline style of repo.
2. **Game rates transform** (per kind id in `SELECT Id FROM station_groups WHERE Kind = 0` (= Console)):
   - For each row in legacy `game_rate_lines` (no `StationGroupId`):
     - **Offline** + `PlayerCount` 1,2,3 → insert per kind with same hourly/night.
     - **Offline** + `PlayerCount` 4 → insert if legacy exists; else **copy count 3** day + night.
     - **Online** + `PlayerCount` NULL → insert **four** rows (`PlayerCount` 1..4) same hourly/night.
   - Drop old unique index; drop rows with null kind; add new index.
3. **Stations**: add nullable `FixedRateGroupId` FK.
4. **Down**: reverse in safe order; restore global game lines by collapsing kinds (document loss of per-kind divergence).

### Post-067 assumption

Kind default / PS5 matrices already store online per-count (067). 068 **does not** re-fix PS5 admin service behaviour.

---

## Resolver (`GameClub.Billing`)

```text
SessionRateResolver.Resolve(
  SessionRateContext ctx,
  RateCard kindCard,
  IReadOnlyDictionary<...> fixedGroupLines,
  IReadOnlyDictionary<...> gameLinesForKind,
  DateTimeOffset instant)
  → RateQuote + SessionRateSnapshot
```

**Algorithm** (owner-locked):

1. If `ctx.FixedRateGroupId` set → lookup fixed group line for mode/count/band.
2. Else if session-start group is **game** → lookup game line for **console kind**; on miss → kind default (same mode/count/band).
3. Else if session-start group is **آنلاین** → kind session-online matrix.
4. Else → kind default matrix (`RateResolver.Resolve` on kind group id).

**Special band**: use existing `RateCard.BandAt(kindGroupId, time)` for band id; game night uses `GameTariffPricing` rules when source is game.

**DB-free**: all data passed in; unit tests construct in-memory dictionaries with literal toman values.

---

## API surface (Stage 3)

| Area | Endpoints / changes |
| --- | --- |
| Fixed groups | `GET/POST /api/operator/fixed-rate-groups`, `PUT/DELETE .../{id}`, matrix body = 16 cells + band rows |
| Stations | Extend admin PATCH/create with `fixedRateGroupId` |
| Console kinds | `POST /api/operator/console-kinds` (if CQ-068-05 A) + existing console-table-rates extended per kind |
| Kind session-online | `GET/PUT .../console-kinds/{id}/session-online-rates` |
| Games | Extend game tariff API with `stationGroupId` path or query; validate full matrix |
| Start | `POST .../start` + `start-quote`: `sessionRateGroup` enum/json (`kind_default`, `kind_online`, `game:{id}`) |
| Transfer / game / count | Call snapshot helper after segment mutation |

**Errors**: reuse Persian from briefs (`برای این ترکیب نرخ پایه تعریف نشده است.`، §3.10 delete guard, station open session).

---

## Panel components (conventions)

| Component (file) | Responsibility |
| --- | --- |
| `components/RateKindTabs.js` | §3.10 station-kind segmented control |
| `components/RateMatrixCard.js` | 4×4 + band editor shared by default / online / fixed / game |
| `components/FixedRateGroupList.js` | §3.10 fixed section |
| `components/FixedRateGroupDialog.js` | Create group + empty matrix |
| `components/StationFixedGroupSelect.js` | §3.1 select + link |
| `components/SessionStartRateGroup.js` | §3.4 selector |
| `api/ratesApi.js`, `api/fixedRateGroupsApi.js` | fetch only |

Page module `pages/settings-rates.js` (or existing wave-2 bundle split) wires state.

---

## Audit log

| Action | Payload (camelCase JSON) |
| --- | --- |
| `fixed_rate_group.create` | `{ fixedRateGroupId, name }` |
| `fixed_rate_group.update` | `{ fixedRateGroupId, name }` |
| `fixed_rate_group.delete` | `{ fixedRateGroupId, name }` |
| `station.fixed_rate_group` | `{ stationId, beforeFixedRateGroupId, afterFixedRateGroupId }` |
| `rate.change` | extend with `scope: "kind_default" \| "kind_session_online" \| "fixed"` as needed |

---

## Test matrix (literal fixtures)

| ID | Scenario | Expected source | Notes |
| --- | --- | --- | --- |
| T-1 | Fixed station, any game snapshot on segment | Fixed group | Game ignored |
| T-2 | Regular + game group, count 2 online day | Game | Kind id = ps5 |
| T-3 | Game missing count 4 offline | Kind default | Fallback |
| T-4 | Regular معمولی offline | Kind default | |
| T-5 | Regular آنلاین online day count 3 | Kind session-online | Mode locked online |
| T-6 | Band 02:00 game with night rate | Game + band | Arithmetic in comment |
| T-7 | Start quote matches start session snapshot | — | HTTP |
| T-8 | Migration row counts | 4 online per legacy online | DB integration |

Example literal (T-3): kind default offline count 4 = 140_000; game offline count 4 missing; expect 140_000/hr at 10:00.

---

## Locked behavioural mutants (money / session code)

Each mutant is a deliberate single-change defect; Stage 3 PR must kill **all** via named tests.

| ID | Mutant | Killer test (name) |
| --- | --- | --- |
| **M068-1** | Restore old order: game snapshot before fixed group in `ResolveQuote` | `ResolveQuote_FixedGroup_Wins_Over_GameSnapshot` |
| **M068-2** | Remove game→kind fallback when game line missing | `Resolve_GameMissingCount_FallsBack_ToKindDefault` |
| **M068-3** | Swap precedence: kind default before game | `Resolve_Game_Beats_KindDefault` |
| **M068-4** | Re-resolve live rates for open session on admin save | `OpenSession_Keeps_StartSnapshot_After_RateEdit` |
| **M068-5** | Use `PlayerCount=null` for online game lookup | `GameOnline_UsesPerCount_Line` |
| **M068-6** | Apply game tariff on fixed-group station | `FixedStation_GameChange_DoesNotAlter_Snapshot` |

Mutant workflow: optional `MutantRunner` or manual flip gates documented in `tasks.md`; CI runs **normal** tests (mutants verified in Stage 3 gate).

---

## Stage 3 file fence (preview)

**Allow**: `GameClub.Billing/**` (resolver + sessions), `GameClub.Server/**` (entities, migration, services, controllers, operator), `tests/GameClub.Billing.Tests/**`, `tests/GameClub.Server.Tests/**`, `wwwroot/operator/**`, `specs/068-rate-groups/**`

**Forbid**: `PackageRemoval*`, unrelated kiosk contracts, second migration, invented Persian strings.

---

## Constitution check (Stage 1)

| Gate | Status |
| --- | --- |
| Spec Kit only — no product code | PASS (this push) |
| D-R1 recorded; not left open | PASS |
| Plan covers entities, migration, resolver, API, panel, audit, tests, mutants | PASS |
| One migration after 067 | PASS |
| TDD + literals + mutants specified | PASS |
| NO PR | PASS |
