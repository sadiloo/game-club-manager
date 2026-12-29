# Tasks: PS5 online per-controller base rates (067)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/ps5-online-per-controller`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first** on base `8817b74f`, then GREEN allow-list only. Fence: `plan.md` Stage 3 allow-list. **OFF** `wwwroot/**`. One migration. Zero invented Persian. `PackageRemoval*` untouched.

**Open clarify**: `clarify-questions.md` — implement blocked until **0 open**.

---

## Phase 0 — Gates (before any product edit)

- [ ] T000 Confirm **PR-R1** merged on `main` (owner release gate)
- [ ] T001 Confirm **no other migration PR** in flight; rebase to latest `main` migration
- [ ] T002 Confirm explicit `APPROVED: implement specs/067-ps5-online-per-controller`
- [ ] T003 Confirm **0 open clarify questions**; record locked answers in `spec.md` § Clarifications
- [ ] T004 [P] Re-read Stage 3 allow-list; tree has no out-of-fence edits

**Checkpoint**: No code until T000–T004 pass.

---

## Phase 1 — RED tests (billing, no admin green yet)

**File**: `tests/GameClub.Billing.Tests/Ps5OnlinePerControllerBillingTests.cs` (NEW)

- [ ] T1.1 `TariffKey.ForSegment` ps5 online 2 players yields key with `PlayerCount == 2` — **RED on base** (**M-05**)
- [ ] T1.2 `RateResolver` after synthetic card with per-count PS5 online lines returns different hourlies for 1 vs 2 players — **RED on base**
- [ ] T1.3 **Equivalence**: snapshot/card built from legacy null PS5 online lines prices session X; replay with same snapshot JSON after policy change → identical total (**M-08**)
- [ ] T1.4 `console` / `table` online 2p keys still per-count — green on base (guard **M-09**)

**Checkpoint**: T1.1–T1.2 fail for right reason on `8817b74f`.

---

## Phase 2 — RED tests (HTTP admin)

**File**: `tests/GameClub.Server.Tests/Ps5OnlinePerControllerAdminTests.cs` (NEW)

**Harness**: `[Collection("server")]`, manager client, `S3TestHelpers.ResetAsync`.

- [ ] T2.1 PUT ps5 with four online day cells (counts 1–4, distinct valid hourlies) → **200** — **RED on base** (duplicate 400 today, **M-06** inverse)
- [ ] T2.2 GET ps5 reflects four distinct `onlineDay` values in `rows` — **RED on base** (**M-07**)
- [ ] T2.3 PUT ps5 duplicate online day 1p → **400** (**M-06**)
- [ ] T2.4 PUT ps5 online playerCount 0 or 5 → **400**
- [ ] T2.5 After T2.1, start PS5 online 2p session quote uses 2-player online day rate — **RED on base** (**M-01**)

**Checkpoint**: T2.1 fails on base (400 duplicate).

---

## Phase 3 — Migration RED + GREEN

**File**: `tests/GameClub.Server.Tests/Ps5OnlinePerControllerMigrationTests.cs` (NEW)

Pattern: `PcInternetRatesMigrationTests.cs` — isolated `gameclub_test_*`, `Migrate`, `IMigrator`.

- [ ] T3.1 Seed ps5 online null base + band rows; **Up** → four rows each; hourlies unchanged (**M-02**, **M-03**)
- [ ] T3.2 **Down** restores shape per locked Q1
- [ ] T3.3 Post-Up billing equivalence: `RateConfigService.LoadAsync` card prices ps5 online 2p same as pre-Up null-key quote (**US4**)

**Checkpoint**: T3.1 fails before migration exists.

---

## Phase 4 — GREEN product (allow-list only)

- [ ] T4.1 Add `ConsoleTableRatePolicy` (or equivalent) in Billing
- [ ] T4.2 Wire `TariffKey.Create` / `ForSegment` to policy (**M-05**)
- [ ] T4.3 Update `ConsoleTableRateAdminService` validate/upsert/load (**M-07**)
- [ ] T4.4 Adjust `GameTariffService.ConsoleRateKeysAsync` per plan §5 (no online game per-count)
- [ ] T4.5 Add EF migration `067Ps5OnlinePerController` + designer + snapshot if needed
- [ ] T4.6 Implement Down per locked Q1

**Checkpoint**: Phase 1–3 tests green. No `wwwroot` edits.

---

## Phase 5 — Mutant / regression sweep

- [ ] T5.1 Run VariantCWave2 console-table rate tests — still green (**M-09**)
- [ ] T5.2 Game tariff tests — online still single-row per title (**M-10**)
- [ ] T5.3 Document manual mutant checklist in PR body (M-01..M-10) — each mapped to test name
- [ ] T5.4 `scripts/agent/test.sh all` green

**Checkpoint**: Ready for review PR (opened by `develop` / owner process, not Stage 1).

---

## Phase 6 — Deliverables hygiene

- [ ] T6.1 Every touched file ends with LF — verify `tail -c1 <file> | od -An -tx1`
- [ ] T6.2 PR description: summary / spec rules / files / tests / not done / open questions (per AGENTS.md)
