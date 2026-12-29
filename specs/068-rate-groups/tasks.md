# Tasks: Rate groups (068)

**Branch**: `cursor/rate-groups-068` | **Spec**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

**Rule**: TDD RED→GREEN. **CQ-068-D-R1** locked. Resolve **CQ-068-01..06** before implement GO. One migration **`068RateGroups`** after **067**. `PackageRemoval*` untouched. No invented Persian.

**Stage 1**: checkboxes document Stage 3 order only — **do not implement** until approved.

---

## Phase 0 — Preflight

- [ ] T0.1 Rebase on branch with **067** migration merged; confirm migration order (067 then 068).
- [ ] T0.2 Lock remaining clarify answers in `clarify-questions.md` + `spec.md`.
- [ ] T0.3 Add `APPROVED: implement specs/068-rate-groups` (human gate).

---

## Phase 1 — Migration & entities (RED: schema tests / smoke)

- [ ] T1.1 RED: Server test expects `FixedRateGroup` + `Station.FixedRateGroupId` + `GameRateLine.StationGroupId` — fails on `8817b74f`.
- [ ] T1.2 GREEN: Add entities + `068RateGroups` Up/Down (idempotent); update snapshot.
- [ ] T1.3 RED: Migration test — legacy game with offline 1–3 + online null → per kind counts 1–4 online identical; offline 4 from legacy or copy 3.
- [ ] T1.4 GREEN: SQL/Data migration in `068RateGroups` per plan § Migration.
- [ ] T1.5 Segment/session snapshot columns + EF mapping.

---

## Phase 2 — Resolver (Billing.Tests, DB-free)

- [ ] T2.1 RED: `ResolveQuote_FixedGroup_Wins_Over_GameSnapshot` with literals (fixed 50_000 vs game 90_000).
- [ ] T2.2 GREEN: Implement `SessionRateResolver` + wire `Sessions.ResolveQuote`.
- [ ] T2.3 RED: `Resolve_Game_Beats_KindDefault` (game 80_000 vs kind 70_000).
- [ ] T2.4 RED: `Resolve_GameMissingCount_FallsBack_ToKindDefault` (T-3 literals).
- [ ] T2.5 RED: `Resolve_KindSessionOnline_Beats_KindDefault` when start group = آنلاین.
- [ ] T2.6 RED: Band case T-6 (game night + `IsSpecialBand` clock).
- [ ] T2.7 GREEN: Complete resolver branches + fallback.

---

## Phase 3 — Server services & API

- [ ] T3.1 `FixedRateGroupAdminService` CRUD + delete guard + `rate.change` / audit actions.
- [ ] T3.2 Extend `OperatorStationAdminService` for `FixedRateGroupId` + open-session guard + audit.
- [ ] T3.3 `GameTariffService`: per-kind lines, full matrix validation (16 base cells), save/load.
- [ ] T3.4 Kind session-online rates service (pending CQ-068-04 lock).
- [ ] T3.5 Console kind create (if CQ-068-05 A) + rates endpoints per §3.10.
- [ ] T3.6 `DomainServices` start session: accept `sessionRateGroup`, write snapshot on first segment.
- [ ] T3.7 `StationStartQuoteService`: same parameter + resolver labels (Persian from briefs).
- [ ] T3.8 Transfer / player count / game change: snapshot helper; transfer per CQ-068-02; game on fixed per CQ-068-03.
- [ ] T3.9 RED→GREEN HTTP tests AC-1..AC-6 (`OpenSession_Keeps_StartSnapshot_After_RateEdit`, delete blocked, etc.).

---

## Phase 4 — Panel (manager)

- [ ] T4.1 `api/fixedRateGroupsApi.js` + `api/ratesApi.js` extensions.
- [ ] T4.2 `RateMatrixCard` — full 16 + band (D-R1).
- [ ] T4.3 Rates page §3.10: kind tabs, default + game cards, fixed section (`FixedRateGroupList`, dialog).
- [ ] T4.4 Stations §3.1 `StationFixedGroupSelect` + column.
- [ ] T4.5 Hall `SessionStartRateGroup` §3.4 order; quote wiring; TimedTable per CQ-068-01.
- [ ] T4.6 Hide game change for fixed stations (CQ-068-03 C).

---

## Phase 5 — Mutants (behavioural killers)

- [ ] T5.1 Document flip points in branch notes; kill **M068-1** .. **M068-6** per [plan.md](./plan.md) table.
- [ ] T5.2 CI: full `scripts/agent/test.sh all` (net10) green.

---

## Verification gate (Stage 3 done)

- [ ] V1 Billing targeted tests for resolver filters pass.
- [ ] V2 Server migration + HTTP suite pass on Postgres.
- [ ] V3 No edits under `PackageRemoval*`.
- [ ] V4 Single migration `068RateGroups` in PR.
- [ ] V5 Manual: manager rates §3.10 + start dialog quote matches session snapshot.

---

## Implementation strategy

1. **Migration first** on 067 branch — unblocks per-kind game data.
2. **Resolver + Billing tests** — pure literals before HTTP.
3. **Start + quote** — smallest vertical slice for AC-2.
4. **Fixed groups + stations** — AC-5.
5. **Panel** last — depends on API shapes.
6. **Mutants** — verify killers after GREEN baseline.
