# Feature Specification: Console per-count default rates (067)

**Feature Branch**: `cursor/ps5-online-per-controller` (git); SpecKit dir `specs/067-ps5-online-per-controller/`

**Created**: 2026-12-29

**Status**: Stage 1 Spec Kit — plan **r5** (REPORT-r4 BL-R4-1 + F-R4-1..4). **0 open clarify questions**. **STOP before implement**. **NO PR this push**. **NO product code**.

**Scope (owner)**: **Group-default** per-controller matrices (online **and** offline, 1–4 controllers) for **every** `StationKind.Console` station group — the **bottom layer** of the rate model. Station price groups and per-game per-count rates are **spec 068** (documented in `plan.md` § Resolver extensibility only).

**Input**: Binding UX: `/cursor/stores/bot/briefs/page-specs/04-rates.md` (sha256 `b60235e6736048f039ff7e389020ef506997c268df57443731f6b87609759279`) — D-R1: all **16** console base-rate cells per group editable, saved, used at session start. **Server only**; `wwwroot/**` out of scope.

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, 0.1.1).

**Classification (planned Stage 3)**: Money / billing + operator rate admin + one EF migration. TDD RED→GREEN. `PackageRemoval*` untouched.

**Precedence unchanged in 067**: game snapshot on segment beats group card (`Sessions.cs:525–536`). 068 may change ordering.

---

## Goal

After Stage 3 (post-GO):

1. **Group-default** per-count **online** base rates (and persisted offline matrices) for **all** `StationKind.Console` groups: editable, in `rate_lines`, used at session start (D-R1).
2. **Admin + billing** share **F-R4-4** Kind scope; **billing** uses **BL-3 (ii)** — `RateCard.OnlinePerCountGroupIds` on the built card; `BuildCardFromDbLines` wires night bands for every in-scope group (**BL-R4-1**).
3. **Legacy snapshots**: per-slice null-row rule for console **online** (see `plan.md` §3); per-count slices strict (Q5-A). Live DB after Up: strict only.
4. **Migration**: all console online null rows → counts 1–4; duplicate null per slice fails Up (P-2); Down idempotent (P-1, P-3).
5. **Seed / reset**: per-count online rows (pilot: 170_000 day / 220_000 night), no null.
6. Per-game online stays one row; `console-options` keeps **Online** (F-2 code-stage). **068** layers not implemented.
7. UI (`wwwroot/**`) **out of scope**.

---

## Scope fence

### Stage 1 (this push) — ONLY

- `specs/067-ps5-online-per-controller/**`

### Stage 3 allow-list

See `plan.md` r4.

### Strictly forbidden (Stage 3)

- `src/GameClub.Server/wwwroot/**`
- `PackageRemoval*`
- Invented Persian product copy
- Weakening money tests or new `Skip=`
- Station price-group or per-game per-count layers (068)
- Changing game-over-group precedence
- Opening / closing / merging a PR in Stage 1

---

## Preflight (P0) — verified on `8817b74f`

| Check | Result |
| --- | --- |
| Base SHA | **PASS** |
| Feature dir | **PASS** |
| UX binding sha256 | **PASS** — `b60235e6…9279` |
| `PlayerCount` schema | **PASS** — already nullable |
| Clarify | **PASS** — 0 open |

### Station groups (ground truth)

| Group id | `StationKind` | Notes |
| --- | --- | --- |
| `ps5`, `console`, future `xbox`, … | `Console` | 067 online per-count default layer |
| `table`, other non-virtual `TimedTable` | `TimedTable` | Per-count via F-R4-4 Kind rule |
| `buffet-only` | `TimedTable` | Virtual — **excluded** |
| `pc-*` | `Pc` | Online count-less |
| `buffet-only` | `TimedTable` | Virtual |

Enum: `Catalog.cs:3–8`.

### Today vs target

- Billing: `PilotSeed.IsConsoleOrTableGroup` excludes `ps5` online counts (`Catalog.cs:169–199`).
- Admin: PS5 online forced to `PlayerCount` null (`ConsoleTableRateAdminService.cs:118–140`).
- PS5 online seed: null rows (`RateConfigService.PilotSeedLines` `311`, `316`).

---

## User scenarios

### US1 — Manager saves per-count online matrix (P1)

PUT eight online values (four day + four night) per console group; distinct `rate_lines` per `PlayerCount` 1–4.

### US2 — Billing uses per-count online (P1)

2-player online session bills the 2-controller hourly for that group/band.

### US3 — Migration preserves money (P1)

Same snapshot + segments → identical total after Up (`plan.md` §3.1 literals).

### US4 — Live card equivalence (P1)

After Up with equal copy, new sessions match pre-migration hourly for each count 1–4.

### US5 — Non-console unchanged (P2)

`table`, PC, existing `console` behaviour preserved; tests include non-pilot `xbox` fixture.

### US6 — Validation (P2)

400/403 as today on bad PUT.

---

## Functional requirements

- **FR-001**: Per-count matrices for F-R4-4 groups; night bands on card for all such groups with `IsSpecialBand` rows.
- **FR-002**: PUT accepts four online counts per console group.
- **FR-003**: Migration for **all** console online null rows; audits in `plan.md` §4.
- **FR-004**: No per-count **game** online rows (`GameTariffService`).
- **FR-005**: Legacy snapshots stable (US3); legacy tests **without game** on segments (P-6).
- **FR-006**: Mutants `plan.md` §8.

---

## Non-goals

- `wwwroot/**`, 068 layers, weekday DB tables, PC online per-count, changing game vs group precedence.

---

## Implement gates

1. **PR-R1** merged before Stage 3.
2. **065 `AuthEpoch`** before **067** migration.
3. `APPROVED: implement specs/067-ps5-online-per-controller`.

---

## Clarifications

| ID | Answer | Summary |
| --- | --- | --- |
| **Q1** | **A** | Delete null after Up; Down restores (P-1/P-2/P-3 in plan). |
| **Q2** | **A** + **BL-3 (ii)** | Console by Kind on admin; billing via card console id set. |
| **Q3** | **A** | Snapshot only (`04-rates.md` §3.9). |
| **Q4** | **A** | `rate_lines` base + band. |
| **Q5** | **A** | Exact match; legacy-null per slice (P-4). |

**Reports**: REPORT-r4 `b83a400d…b32a`; prior rounds closed. Roster: `clarify-questions.md` (**RESOLVED**).
