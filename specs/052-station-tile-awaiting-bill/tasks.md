# Tasks: Station tile awaiting-bill strip (Issue #24)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/station-tile-awaiting-bill`  
**Status**: Stage 2 — tasks written; **STOP before implement**.  
**Rule**: **FULL gate**. TDD — **RED tests first** on base `b39e40ce`, then GREEN allow-list only. Fence: `plan.md` Stage 3 allow-list. Zero regex/source-text proofs. Zero invented Persian. Zero migrations. Zero new routes. OFF `openapi.json`, `OpenApiOperatorRoutesDriftTests.cs`, `OperatorControllers.cs`, `cp-layer.js`, `PackageRemoval*`.

Locked: **Q1=B Q2=A Q3=C Q4=B Q5=A Q6=A Q7=A Q8=A** (2026-12-22 18:33 Tehran). Mutants **M1..M25**.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/052-station-tile-awaiting-bill` before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and locked Q1–Q8 still hold
- [ ] T003 [P] Confirm base ancestry `b39e40ce`; `PickTileSession` still `:1429–1450`; grid still drops non-primary sessions
- [ ] T004 [P] Confirm fence never includes `openapi.json`, drift tests, controllers, `cp-layer.js`, migrations, `PackageRemoval*`

**Checkpoint**: Implement unlocked. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**HTTP harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`, operator client, `GET /api/operator/grid`.  
**UI harness**: jsdom loads real `index.html` + `app.js` + `cp-layer.js` (same pattern as `void-role-visibility-selftest.mjs`). Mock `GET /api/operator/grid` payloads. Assert DOM text, `aria-label`, bill GET URLs, `#error`, grid refetch count. No sleeps/retries. No `Skip=`.

**Files**:

- `tests/GameClub.Server.Tests/StationTileAwaitingBillGridTests.cs` (NEW)
- `tests/GameClub.Server.Tests/Scripts/station-tile-awaiting-bill-selftest.mjs` (NEW)
- `tests/GameClub.Server.Tests/StationTileAwaitingBillUiTests.cs` (NEW)

### US1 / HTTP — remaining waiting bills on the grid

- [ ] T1.1 [US1] Live path: PC start → checkpoint → rejected checkpoint → start again → resolve manual-settle → grid primary `status=="Playing"` and `awaitingBills.length==1` with waiting `sessionId` + stored `collectibleToman` (**M1**, **M5**, **M10**) — **must RED on base**
- [ ] T1.2 [P] [US1] Same tile: primary `sessionId` / `amountToman` still the live session (**M10**, **M11**)
- [ ] T1.3 [P] [US1] Unresolved `ManualSettle` + new `Open` → `awaitingBills` length 0 (**M3**)
- [ ] T1.4 [P] [US1] DB-seed `BillOpen` sibling beside `Open`/`Paused` → that `BillOpen` id is in `awaitingBills` (**M4**)
- [ ] T1.5 [US2] Two remaining waiting bills → length 2, primary excluded, ordered by `startedAtUtc` asc then `sessionId` asc (**M2**, **M6**)
- [ ] T1.6 [P] [US2] Equal `startedAtUtc` → smaller `sessionId` first (**M7**)
- [ ] T1.7 [P] [US1] `collectibleToman` equals stored pending collectible, not a distinct unrounded value (**M8**, **M9**)
- [ ] T1.8 [P] [US3] Idle Free tile and buffet-only tile include `awaitingBills: []` (**M24**)
- [ ] T1.9 [P] [US1] `AwaitingPayment` without `PendingBill` is omitted (**M25**)
- [ ] T1.10 [P] [US3] Console `Paused` primary + waiting bill → `awaitingBills.length==1` and tile `status=="Paused"` (**Q3=C**)

### US1–US2 / UI — chip, copy, cpPick, Q8

- [ ] T1.11 [US1] Mock grid count 0 → no `.tile-awaiting-bill-chip` (**M12** inverse / SC-004) — may pass on base; keep as regression
- [ ] T1.12 [US1] Mock grid count 1 → chip present; text `صورتحساب در انتظار پرداخت`; `aria-label` locked singular with FSI/PDI station id (**M12**, **M17**, **M18**) — **must RED on base**
- [ ] T1.13 [US1] Count 1 click → `GET /api/operator/sessions/{waitingId}/bill`; session-actions stay hidden (**M13**)
- [ ] T1.14 [US1] Count 1 tile-body click still runs primary `onTileClick` (Playing → session actions)
- [ ] T1.15 [US2] Count 2 → chip text `⁨۲⁩ صورتحساب در انتظار پرداخت`; click opens `cpPick` with locked title/body/`انصراف`; bill GET not called yet (**M14**)
- [ ] T1.16 [US2] `cpPick` rows oldest first; titles `جلسهٔ ⁨HH:mm⁩`; trailing Persian amount + ` تومان` (**M15**, **M16**, **M19**)
- [ ] T1.17 [US2] Select first row → bill GET for oldest `sessionId`; cancel → no bill GET
- [ ] T1.18 [P] [US2] Unusable clocks → oldest row title `صورتحساب ⁨۱⁩` (**M20**, **Q7=A**)
- [ ] T1.19 [P] [US1] Chip keydown Enter opens the same path as click and does not trigger tile body (**FR-006**)
- [ ] T1.20 [US1] Failed waiting-bill GET → `#error` shows mocked API message; grid is fetched again (**M21**, **M22**, **Q8=A**)
- [ ] T1.21 [P] [US3] Chip min-height ≥ 40px desktop; ≥ 44px at width 767 (**M23**)
- [ ] T1.22 [P] Wrapper `StationTileAwaitingBillUiTests` runs the selftest and asserts `station-tile-awaiting-bill-selftest: ok`

**Checkpoint**: T1.1 and T1.12 fail for the right reasons on base. Record RED log paths.

---

## Phase 2 — GREEN backend (allow-list)

- [ ] P2.1 Keep `PickTileSession` / `MapStatus` unchanged
- [ ] P2.2 Group full session lists per station; add `SelectAwaitingBills` (**Q1=B**, **Q2=A**, **Q4=B**, **Q5=A**, **Q6=A**)
- [ ] P2.3 Add `awaitingBills` to idle, occupied, and buffet-only tile objects (**FR-001**, **M24**)
- [ ] P2.4 Do **not** edit controllers, `openapi.json`, migrations, `cp-layer.js`
- [ ] P2.5 T1.1–T1.10 green: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~StationTileAwaitingBillGrid"`

**Checkpoint**: HTTP AC green. UI still RED until Phase 3.

---

## Phase 3 — GREEN UI (allow-list)

- [ ] P3.1 Add `.tile-awaiting-bill-chip` CSS in `index.html` (warning gold, full width, 40px / 44px `<768px`)
- [ ] P3.2 In `refreshGrid`, append chip when `awaitingBills.length>=1`; locked labels; `stopPropagation` on click/Enter/Space
- [ ] P3.3 Count 1 → `openBillScreen`; count `>=2` → `cpPick` oldest-first with locked copy and fallback chain
- [ ] P3.4 Q8=A: catch bill-open failure, keep `#error`, `await refreshGrid()`
- [ ] P3.5 T1.11–T1.22 green
- [ ] P3.6 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted StationTileAwaitingBill filter green

**Checkpoint**: US1–US3 green. Primary tile behaviour unchanged.

---

## Phase 4 — Mutants + FULL gate

- [ ] T4.1 Apply each reachable mutant **M1..M25** locally; confirm the named killer test fails; revert mutant
- [ ] T4.2 Record mutant kill log under `/tmp` (do not commit weakened product)
- [ ] T4.3 Release `-warnaserror` build of `src/GameClub.Server/GameClub.Server.csproj` → 0W/0E
- [ ] T4.4 `scripts/agent/test.sh all` green
- [ ] T4.5 Fence: `git diff --name-only` ⊆ allow-list; `openapi.json` / drift tests / controllers / `cp-layer.js` / migrations / `PackageRemoval*` untouched; LF-only; no new `Skip=`

**Checkpoint**: FULL gate ready for review. Stage 3 still requires the implement token. This Stage 2 push stops here.

---

## Dependencies

- Phase 0 before any Stage 3 edit
- Phase 1 RED before Phase 2/3 product edits
- Phase 2 before Phase 3 (UI reads `awaitingBills`)
- Phase 4 after GREEN
- No parallel product edits across the same files

## Implementation strategy (Stage 3)

1. RED HTTP + jsdom  
2. Grid `awaitingBills`  
3. Chip + `cpPick` + Q8  
4. Mutants + Release + full test run  
5. Stop for review; do not open a PR unless `develop` asks
