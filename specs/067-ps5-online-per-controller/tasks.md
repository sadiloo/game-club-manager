# Tasks: PS5 online per-controller base rates (067)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (plan **r3**)  
**Branch**: `cursor/ps5-online-per-controller`  
**Status**: Stage 1 — **STOP before implement**.  
**Rule**: TDD RED→GREEN; allow-list only; **no `wwwroot/**`**; one migration after **065 AuthEpoch**; `gameclub_test_*` for DB tests.

**Clarify**: **0 open** — Q1–Q5 + amendments (~05:06) in `spec.md` § Clarifications.

---

## Phase 0 — Gates

- [ ] T000 **PR-R1** merged on `main`
- [ ] T001 **065 `AuthEpoch`** on `main`; no concurrent migration PR; 067 timestamp > latest migration after rebase (F-5)
- [ ] T002 `APPROVED: implement specs/067-ps5-online-per-controller`
- [ ] T003 Clarify + amendments still locked in `spec.md`
- [ ] T004 Stage 3 allow-list only (`plan.md` r3)

---

## Phase 1 — Billing RED (`Ps5OnlinePerControllerBillingTests.cs`)

- [ ] T1.1 `SupportsOnlinePlayerCountByGroupId("ps5")` true; `TariffKey.ForSegment` ps5 online 2p → count 2 (**MK-06**)
- [ ] T1.2 `console` / `table` / PC keys unchanged; build card from PS5 per-count lines — no throw (BL-3 i)
- [ ] T1.3 **Legacy-null rule**: snapshot with null only — 1p–4p day/night/cross 08:30 hand literals unchanged (**MK-04**)
- [ ] T1.4 **Strict per-count**: card with per-count rows, count 2 missing → `tariff_not_found` (**MK-05**)

---

## Phase 2 — Legacy snapshot + bill literals RED

**Files**: `Ps5OnlinePerControllerLegacySnapshotTests.cs`, `Ps5OnlinePerControllerBillLiteralTests.cs`

- [ ] T2.1 Legacy snapshot: open session paths (a) — counts 1–4, day, night, cross-band
- [ ] T2.2 Pending bill recompute at `FrozenAtUtc` (b)
- [ ] T2.3 Paused session (c); checkout (d); transfer preview (e); hall grid `BuildCharge` (f) (BL-1)
- [ ] T2.4 Bill literals: 37 min, rounding on, percent+fixed (percent first, PO row 64), 100% discount — hand toman vs pre-upgrade legacy snapshot; post-migration live card unchanged amounts when equal per-count
- [ ] T2.5 Mid-session count change 1→3 on post-edit per-count snapshot uses 3-count rate

---

## Phase 3 — Migration RED (`Ps5OnlinePerControllerMigrationTests.cs`, `gameclub_test_*`)

- [ ] T3.1 Pre-067 schema/data: seed/null fixture **123_000** / **234_000**; capture full `rate_lines` dump
- [ ] T3.2 **Up**: only PS5 online rows change; amounts copied from null, not constants (**MK-01**); band copied (**MK-02**); null deleted (**MK-03**)
- [ ] T3.3 Pre-existing count row kept (same + different amount); Up twice no-op (**MK-12**)
- [ ] T3.4 **Down**: always one null per band; count-1 when unequal (**MK-11**); idempotent twice (**MK-08**); Up→Down row round-trip
- [ ] T3.5 `rate_card_snapshots` byte-identical after Up and Down (F-3)
- [ ] T3.6 Fresh DB → migrate → seed → 8 PS5 online rows, no null; 3p quote **170_000** (BL-2)

**Checkpoint (F-4)**: T3.2+ fail until migration + product exist; T3.1 passes on pre-067 migration level.

---

## Phase 4 — Admin RED (`Ps5OnlinePerControllerAdminTests.cs`)

- [ ] T4.1 PUT ps5 four online **day** + four **night** → **200** (**MK-10**)
- [ ] T4.2 GET per-count online day/night distinct (**MK-10** mirror load)
- [ ] T4.3 Duplicate / invalid count / ≤0 → **400**; operator → **403** (F-6)
- [ ] T4.4 Partial PUT: missing count → start quote **409** `tariff_not_found` (F-7)

---

## Phase 5 — Game keys RED

- [ ] T5.1 `ConsoleRateKeysAsync` includes `(Online, null)` when PS5 has only per-count online base rows (**MK-09**)
- [ ] T5.2 console-options + manager title list still show Online before/after Up (F-2)

---

## Phase 6 — GREEN (allow-list)

- [ ] T6.1 `ConsoleTableRatePolicy` + `Catalog.cs` legacy-null lookup + group-id policy (BL-3 i)
- [ ] T6.2 `ConsoleTableRateAdminService` (Kind on admin)
- [ ] T6.3 Seed: `PilotSeedLines`, `CreateCard`, `CreatePs5Card`, `LiveDatabaseReset`
- [ ] T6.4 `GameTariffService.ConsoleRateKeysAsync` (F-2)
- [ ] T6.5 Migration `067Ps5OnlinePerController` + Designer + snapshot after rebase
- [ ] T6.6 Fix tests that assumed PS5 online null rows (same amounts, stricter)

---

## Phase 7 — Mutants + regression

- [ ] T7.1 All **MK-01..MK-12** killed by named tests (§8 plan)
- [ ] T7.2 `VariantCWave2*` console/table; PC; game online single-row unchanged (GO 6)
- [ ] T7.3 `scripts/agent/test.sh all` green (GO 7–8)

---

## Phase 8 — Hygiene

- [ ] T8.1 `tail -c1 <file> | od -An -tx1` → ` 0a` on every changed file
- [ ] T8.2 PR body per AGENTS.md
