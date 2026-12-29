# Feature Specification: Rate groups (068)

**Feature branch**: `cursor/rate-groups-068`  
**SpecKit dir**: `specs/068-rate-groups`  
**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, PR #163 / installer 0.1.1)

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` only**. **STOP before implement**. **NO PR**. **NO application, test, or migration code in Stage 1.**

**Binding design** (read-only; Persian UI strings MUST be copied from these sources — **do not invent Persian text**):

| Source | Use |
| --- | --- |
| `/cursor/stores/bot/briefs/page-specs/inventory-reconcile/04-rates.md` | §3.9, §3.10 (session-start groups + «گروه‌های نرخ ثابت»), gap table G2/G3/G3b/G7 |
| `/cursor/stores/bot/briefs/page-specs/inventory-reconcile/09-stations-buffet.md` | §3.1, §10 |
| `/cursor/stores/bot/briefs/page-specs/inventory-reconcile/01-hall.md` | Session-start flow (D-SB1) |
| `/cursor/stores/bot/briefs/page-specs/inventory-reconcile/11-overlays.md` | §3.4 session-start dialog |
| `/cursor/stores/bot/briefs/release-freeze/FEATURE-INVENTORY-8817b74f.md` | Ground truth @ `8817b74f` |
| `/cursor/stores/bot/briefs/release-freeze/FRONTEND-COMPONENT-CONVENTIONS.md` | Panel component rules |

**Reference only** (not merged in Stage 1): spec **067** / branch `cursor/ps5-online-per-controller` — PS5 per-controller online matrix; **068’s EF migration runs after 067’s migration** on the integration branch.

---

## Owner-locked model (do not reopen)

1. A station may link to a **fixed rate group** («گروه نرخ ثابت», e.g. VIP). The group owns a **full per-count matrix**: 1–4 controllers × online/offline × day/night (16 base cells) plus the **existing** special-hour band (`IsSpecialBand` / 00:00–08:30). **Games do not affect** fixed-group stations.
   - **This release**: fixed groups apply to **Console** and **TimedTable** stations. **VR is not in this release** for fixed groups.
   - Group CRUD on the rates page. Delete only when **no station** is linked.
   - Cannot change a station’s fixed group link while that station has an **open** session (same class of statuses as today’s group change guard).
2. A **regular station** chooses a **session-start rate group** at session start: «معمولی» (kind default), «آنلاین» (kind online session group), or a **game** (e.g. FC27). Each option has its **own full per-count matrix** (per Ben — see `clarify-questions.md` **CQ-068-D-R1**). **Game rates are per console kind** (FC27 on PS5 may differ from FC27 on Xbox).
3. **Precedence** when resolving the hourly rate for billing:
   1. Fixed rate group linked to the station (if any),
   2. Else game rate for the **console kind** (station’s billing group / kind id) and active session-start choice,
   3. Else console kind **default** matrix (spec **067** completes PS5 online per-count; 068 consumes that shape).
   If a game has **no** rate for a given controller count + mode + band, **fall back** to the kind default for that same count + mode + band.
4. The **special-hour band** (00:00–08:30) stays as today. **No new per-layer special-hour rules.**
5. **Today @ `8817b74f`** (must change in 068):
   - Game snapshot **wins over** group rates (`GameClub.Billing/Sessions.cs` `ResolveQuote` ~525–536).
   - Game **online** rate is **count-less** and **kind-independent** (`GameTariffService.TryGetLineAsync` ~60–65; `GameRateLineEntity` unique index without console kind).
   - **No** fixed rate groups (`StationEntity` has no fixed-group link).

**Money rules (strict)**:

- **Snapshot** the resolved rate **source** and **amounts** on the session **segment** at start and on every pricing-relevant change (game change, transfer, controller-count change). **Open sessions are never repriced** when admin edits rate tables.
- Specify behaviour for **transfer** between a fixed-group station and a regular station, and for **game change** on a fixed-group station (see open clarify questions until locked).
- Tests: **TDD**, hand-computed **literal** fixtures with arithmetic shown in test names/comments.
- Cover **every precedence branch** and the **game → kind fallback**.
- **Locked behavioural mutants** on app/money code, each killed by a **named** runtime test (include precedence-order swaps and fallback removal).
- **One** EF migration, idempotent `Up`/`Down`, preserve existing data. Map today’s global game rates onto **each console kind** they apply to. **Queue after 067’s migration**; name per plan (`068RateGroups`).

---

## Goal

Deliver backend, billing, API, and manager-panel behaviour so Checkpoint matches D-SB1 / §3.10:

- Managers configure **per console kind** default matrices, **per-kind game** matrices (full 16 + band), and **fixed rate groups**.
- Managers link stations to fixed groups (stations UI).
- Operators start console / timed-table sessions with **rate group** selection where required; quotes reflect **game** and **fixed** paths.
- Billing uses the **new precedence** and snapshots; running sessions keep start snapshots.

---

## Functional requirements

### FR-001 — Data model

- **Fixed rate group** entity: stable id, unique name, collection of rate lines (same shape as `RateLineEntity`: group id, play mode, player count, `IsSpecialBand`, hourly toman).
- **Station** optional `FixedRateGroupId` (null = regular station). Reject link changes when station has open session.
- **Console kind** continues as `StationGroupEntity` with `Kind = Console` (inventory G1); 068 adds APIs/UI to manage kinds and their default matrices per §3.10.
- **Game rate lines** include **console kind id** (`StationGroupId`); uniqueness on `(GameTitleId, StationGroupId, PlayMode, PlayerCount, IsSpecialBand)` (exact shape in plan).
- **Segment / session snapshots** store enough to bill without re-resolving live tables: rate source kind (fixed / game / kind-default / kind-online), ids, hourly + band hourly, game title id when applicable, and session-start rate group key.

### FR-002 — Pure resolver (`GameClub.Billing`, DB-free)

- Single pure function (e.g. `SessionRateResolver.Resolve(...)`) implementing precedence **§ Owner-locked model (3)** and special band via existing `RateCard` / `GameTariffPricing` band rules for game night rates.
- Inputs: station flags (fixed group id), console kind group id, session-start rate group selection, play mode, player count, instant, frozen rate card + game lines + fixed group lines.
- Output: `RateQuote` + snapshot DTO for persistence.

### FR-003 — EF migration `068RateGroups`

- Runs **after** migration from spec **067** on the same branch chain.
- Idempotent `Up`/`Down`; preserve rows.
- **Game rates**: for each legacy `GameRateLineEntity` row, create per–console-kind copies on every seeded console kind (`ps5`, `console`, and any other `StationKind.Console` groups present).
- **Seeding (D-R1 / Ben)** — full matrix per game per kind:
  - **Offline** counts **1–3**: copy existing `HourlyToman` / `NightHourlyToman` per count.
  - **Offline count 4**: if a legacy offline-4 row exists for that game, use it; else **copy count 3** values for both day and special band.
  - **Online**: legacy single row (`PlayerCount == null`) → create **four** online rows (counts 1–4) with the **same** day and special-band amounts as the legacy online row.
- **Fixed groups**: new tables; no required seed.
- **Station** fixed link: nullable column, default null.

### FR-004 — API (manager)

- **Fixed rate group** CRUD + matrix save; delete blocked when `station count > 0` (Persian errors from §3.10).
- **Station** create/update: set/clear `FixedRateGroupId` (stations admin API).
- **Console kind** default matrix + **session-online** matrix** per kind (or equivalent storage — see plan).
- **Game tariff** CRUD: rates scoped to **selected console kind**; full matrix validation (all 16 base cells required for save, > 0).
- **Session start** (`POST .../start`): accept **session rate group** parameter (kind default / kind online / game id). Persist on session + first segment snapshot.
- **Start quote** (`GET .../start-quote`): accept same parameter; resolve with resolver; return label compatible with §3.4 / §3.9 (existing Persian messages where applicable).
- **Transfer** / **game change** / **player count change**: new segment snapshots via resolver; behaviours for fixed ↔ regular per locked clarify answers.

### FR-005 — Panel (manager)

Per `FRONTEND-COMPONENT-CONVENTIONS.md`:

- Page modules compose components; fetch in `api/` only.
- Rates sub-view §3.10: station-kind tabs, default + per-kind game cards (**full matrix UI** post D-R1), fixed-group section.
- Stations form §3.1: fixed-group select + link text from brief.
- Hall session-start overlay §3.4: rate group control order **ایستگاه ← گروه نرخ ← تعداد دسته**; copy from briefs only.

### FR-006 — Audit

- `fixed_rate_group.create` | `update` | `delete` with group id, name, actor.
- `station.fixed_rate_group` on link change (station id, before/after group id).
- Extend existing `rate.change` / `game_title.*` payloads where needed to include `stationGroupId` or fixed group id (no new Persian strings).

### FR-007 — Tests & mutants

- **Billing.Tests**: resolver fixtures — literals for fixed beats game, game beats kind default, fallback when game count missing, band selection.
- **Server.Tests**: HTTP start/quote with rate group; fixed station ignores game; delete fixed group blocked; migration integration smoke (matrix shape).
- **Mutants**: listed in `plan.md`; each killed by named test (precedence swap, remove fallback, game-over-fixed regression).

---

## Out of scope (068)

- VR fixed groups and VR-specific release UI.
- Weekday / special-day rate tables (still unused in server).
- PC rate-group selection at session start (PC remains online-only single player).
- `PackageRemoval*` paths (untouched).
- PR creation in Stage 1.

---

## Acceptance criteria (Stage 3)

| ID | Criterion |
| --- | --- |
| AC-1 | Fixed-group station uses fixed matrix at start; changing global game tariffs does not change its open session charge. |
| AC-2 | Regular console station start with game rate group snapshots game lines for that **console kind**; precedence fixed > game > kind default. |
| AC-3 | Missing game rate for controller count N falls back to kind default for N (hand-computed test). |
| AC-4 | Game online rates are stored and resolved **per controller count** per console kind. |
| AC-5 | Station fixed-group link cannot change during open session; delete fixed group blocked when stations linked. |
| AC-6 | Migration: every legacy game rate duplicated per console kind; online legacy row → four online counts; offline 4 seeded per plan. |
| AC-7 | All locked mutants killed by named tests. |

---

## Ground truth @ `8817b74f` (read-only)

| Area | Location |
| --- | --- |
| Precedence bug | `Sessions.cs` `ResolveQuote` |
| Game line shape | `Entities.cs` `GameRateLineEntity`; `GameTariffService` |
| Start session | `DomainServices.cs` ~763–804 |
| Start quote | `StationStartQuoteService.cs` |
| Transfer new segment | `SessionTransfer.cs` ~136–146 (no game snapshot carry) |
| Rate lines | `RateLineEntity`; `ConsoleTableRateAdminService` |
| Special band | `GameTimerReference.cs`; `RateLineEntity.IsSpecialBand` |
