# Tasks: Operator poll / background paths preserve `#error` (Issue #25)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/operator-poll-preserve-errors`  
**Status**: Stage 2 Spec Kit complete. **STOP before implement.** **NO PR.**  
**Rule**: **FULL gate**. TDD — **RED tests first** (AC-1 / AC-2 red on base), then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. Zero regex/source-text proofs. Zero invented Persian. Zero UI copy/layout. Zero Lane 2 / server `.cs` overlap.

Cover **AC-1..AC-17**; kill reachable concrete mutants for **MI-1..MI-13** (13/13 reachable under OC-2 = A / OC-4 = A).

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement 048-operator-poll-preserve-errors` (parent GO) before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list in `plan.md` / criteria §5; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** + **OC-1..OC-7** still hold; criteria sha256 `2634623a834fad5bddb838aa258079b4186cd376f8545577c9d3fdd0c8ea22b5` unchanged
- [ ] T003 [P] Confirm base SHA `2b41baa5a90ec79f8cbc28d370d638f980d4a275` ancestry; ground-truth pins still match (`app.js:301` clear; `:976` chip foreground; `:1118`/`:346`/`:1102`/`:1249`/`:2015`/`:2073` background; `:322–324` failure paint; pll `:5515` suppressError; IM11A N6/r6c-*)
- [ ] T004 [P] Confirm fence will never include server `.cs`, `index.html`, CSS, existing selftest edits, `specs/047-*`, `.github/**`, Kiosk/Shell/installer

**Checkpoint**: Implement unlocked; fence + OC locks confirmed. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: New jsdom selftest modelled on `void-role-visibility-selftest.mjs` (real `app.js`; record `setInterval`; fake `signalR`; login via `#loginBtn`). Seed `#error` with a known sentinel. Invoke recorded callbacks — **no sleeps**.

**Files**:
- `tests/GameClub.Server.Tests/Scripts/operator-poll-preserve-errors-selftest.mjs` (NEW)
- `tests/GameClub.Server.Tests/OperatorPollPreserveErrorsJsTests.cs` (NEW)

### US1 — Chip + success paths preserve `#error`

- [ ] T1.1 [US1] **AC-1**: Active `#error` + successful chip GET + invoke 60000 ms callback → `#error` cleared — **must be RED on base** (chip is foreground today) (**MI-1** evidence)
- [ ] T1.2 [US1] **AC-2**: Same setup after fix target — `#error` exactly unchanged **and** `#serverStatusChip` content updates (**MI-1**, **MI-13**) — assert exists in RED suite; fails on base for the preserve half
- [ ] T1.3 [P] [US1] **AC-3**: Active `#error` + chip GET HTTP 500 / network reject → `#error` unchanged; chip empty failure state (**MI-2**, **OC-4 = A**)
- [ ] T1.4 [US1] **AC-4**: Active `#error` + successful P1 poll requests → invoke 10000 ms callback → `#error` unchanged; request log matches baseline set (`/grid`, prepaid tiles, `/low-stock`, pending c2c, wallet pending) (**MI-3..MI-7**)
- [ ] T1.5 [P] [US1] **AC-5**: Selected session + active `#error` + successful prepaid → invoke 5000 ms callback → `#error` unchanged (**MI-4**, **MI-8**)
- [ ] T1.6 [P] [US1] **AC-6**: Fake SignalR `gridRefresh` + active `#error` + success → `#error` unchanged (**MI-3**)

### US2 — Background failure gate + pll regression

- [ ] T1.7 [US2] **AC-8 non-empty**: Active non-empty `#error` + background `/grid` (and/or poll peer) HTTP 4xx/5xx via P1/P3/P4 callbacks → `#error` unchanged (**MI-12**, **OC-2 = A**) — **expect RED on base**
- [ ] T1.8 [P] [US2] **AC-8 empty / IM11A**: Empty `#error` + `api("/api/operator/grid", { background: true })` HTTP 500 → `#error` painted (same contract as N6/r6c-3); must stay green on base and after fix
- [ ] T1.9 [P] [US2] **AC-7**: Manager + active `#error` + invoke 30000 ms pll poll (success + failure) and expiry refresh if reachable → `#error` unchanged (**MI-11**)

### US3 — Foreground, cpLayer, non-regression baselines

- [ ] T1.10 [US3] **AC-9**: After preserved `#error`, foreground `api()` without `background` (e.g. `#loadInvoiceBtn` with valid number, or equivalent) clears previous `#error` on the call (**MI-9**, **MI-10**)
- [ ] T1.11 [P] [US3] **AC-10**: Foreground failure after preserved error replaces `#error` with the new message
- [ ] T1.12 [P] [US3] **AC-11**: Busy `cpLayer` — `showError` still routes to dialog; background preserve does not rewrite `showError` routing
- [ ] T1.13 [P] [US3] **AC-12**: Per-scenario request count = baseline; zero `console.error`; zero jsdom errors
- [ ] T1.14 [P] [US3] **AC-13 baseline**: Existing Scripts selftests including `income-month-table-selftest` N6/r6c-1c / N6/r6c-3 remain green unmodified (do not edit them)
- [ ] T1.15 [P] [US3] **AC-14 / AC-17 harness rules**: No dismiss control expected; no sleeps/retries/`[Skip]`; timers only via recorded callbacks
- [ ] T1.16 [P] [US3] Wire `OperatorPollPreserveErrorsJsTests.cs` → `NodeScriptRunner` for the new selftest

**Checkpoint**: Phase 1 tests exist; **AC-1 and AC-8 non-empty fail for the right reasons on base**. AC-8 empty stays green. No Skip. No product green yet.

---

## Phase 2 — GREEN product (allow-list only)

**Allow-list**: `app.js` only (plus the two new test files from Phase 1). **Forbidden**: `index.html`, CSS, server `.cs`, existing test edits.

- [ ] P2.1 In `refreshServerStatusChip`, pass `{ background: true, suppressError: true }` to `api("/api/operator/server-status", …)` (**OC-4 = A**, **AC-2**, **AC-3**)
- [ ] P2.2 In `api()` failure path, when `isBackground && !skipErrorPaint` and `#error.textContent` is already non-empty, skip `showError(msg)` but still throw; when empty, still `showError(msg)` (**OC-2 = A**, **AC-8**)
- [ ] P2.3 Confirm `showError` busy-`cpLayer` branch (`:179–182`) behaviour unchanged (**AC-11**)
- [ ] P2.4 Confirm foreground clear at `!isBackground` (`:300–302`) unchanged (**OC-1 = A**, **AC-9**)
- [ ] P2.5 Confirm no `index.html` / CSS / Persian / dismiss edits (**OC-3 = A**, **AC-14**)
- [ ] P2.6 Confirm no edits to existing selftests; IM11A N6/r6c-* still green (**AC-13**)
- [ ] P2.7 Confirm no server `.cs` / Lane 2 / `specs/047-*` touches (**AC-15**)
- [ ] P2.8 All T1.1–T1.16 green on Stage 3 head
- [ ] P2.9 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "OperatorPollPreserveErrors|IncomeMonth|…"` as needed green
- [ ] P2.10 Diff fence check: only Stage 3 allow-list + specs; CRLF=0; trailing LF; no new `Skip=`

**Checkpoint**: AC-1..AC-15 green through real shipped `app.js`; IM11A untouched; UI untouched.

---

## Phase 3 — Mutants (reachable MI-*)

Apply one at a time on Stage 3 head; named RED behavioural test; restore; `git status --short` clean.

- [ ] V1 **MI-1** Revert chip to foreground `api()` → RED on T1.2 (AC-2) → restore → GREEN
- [ ] V2 **MI-2** Chip failure paints/clears `#error` (e.g. drop suppressError and/or paint in `catch`) → RED on T1.3 → restore → GREEN
- [ ] V3 **MI-3** Remove `{ background: true }` from `refreshGrid` → RED on T1.4 and/or T1.6 → restore → GREEN
- [ ] V4 **MI-4** Remove `{ background: true }` from `refreshPrepaidGlobalAlerts` → RED on T1.4 / T1.5 → restore → GREEN
- [ ] V5 **MI-5** Remove `{ background: true }` from `refreshLowStock` → RED on T1.4 → restore → GREEN
- [ ] V6 **MI-6** Remove `{ background: true }` from `refreshPendingC2c` → RED on T1.4 → restore → GREEN
- [ ] V7 **MI-7** Remove `{ background: true }` from `refreshPendingWalletTopups` → RED on T1.4 → restore → GREEN
- [ ] V8 **MI-8** Remove `{ background: true }` from `refreshPrepaidStatus` → RED on T1.5 → restore → GREEN
- [ ] V9 **MI-9** Invert `isBackground` clear guard → RED on T1.2 / T1.4 / T1.10 → restore → GREEN
- [ ] V10 **MI-10** Default missing `background` to true → RED on T1.10 / T1.11 → restore → GREEN
- [ ] V11 **MI-11** Drop pll `suppressError: true` → RED on T1.9 failure case → restore → GREEN
- [ ] V12 **MI-12** Remove non-empty `#error` preserve gate → RED on T1.7 → restore → GREEN
- [ ] V13 **MI-13** Chip skips its request entirely → RED on T1.2 chip-update assert → restore → GREEN
- [ ] V14 Record kill evidence for all MIs; full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0 on touched files

**Checkpoint**: All MI-1..MI-13 killed behaviourally; no regex proofs; no survivors.

---

## Phase 4 — Polish / CI gate

- [ ] T3.1 [P] Confirm chip uses both `background` and `suppressError`; failure gate only for background non-suppress when non-empty
- [ ] T3.2 [P] Confirm zero Lane 2 / server `.cs` / `index.html` / CSS / existing-selftest overlap
- [ ] T3.3 [P] Confirm zero invented Persian; zero dismiss UI; IM11A unmodified and green
- [ ] T3.4 [P] Confirm no new `Skip=`; CRLF=0; no source-regex AC proofs; no sleeps
- [ ] T3.5 **AC-16**: Exact-SHA `ci.yml` all jobs green on the Stage 3 PR HEAD (merge gate)
- [ ] T3.6 **AC-17**: Final `git diff --name-only <base>...HEAD` ⊆ Stage 3 allow-list + specs; timers callback-driven only
- [ ] T3.7 Stop before merge until parent GO; do not write implement approval token yourself

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN); **AC-1 and AC-8 non-empty red on base are mandatory**.
- P2.1–P2.2 before P2.8.
- Phase 3 mutants only after green.
- T1.3 / T1.5 / T1.6 / T1.8 / T1.9 / T1.11–T1.16 marked [P] where independent.

## Implementation strategy

1. Gate → RED chip-clear (AC-1) + RED background-failure overwrite (AC-8 non-empty) on base; keep AC-8 empty green.
2. GREEN chip `{ background: true, suppressError: true }` + `api()` non-empty preserve gate; UI/server/existing tests untouched.
3. Kill MI-1..MI-13 behaviourally; full test run; exact-SHA CI; wait for PR GO.
