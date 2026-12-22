# Tasks: S51-04 cp-layer follow-ups Items 1–7 (Issue #95)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-04-cp-layer-followups`  
**Status**: Stage 3 implement — Stage 2 **ADJ-1..ADJ-4** binding.  
**Rule**: TDD — **RED** AC-1 (error path count=2) + AC-7 (body inert) on base first, then **GREEN** product hunks (OC-1/OC-2/OC-3 + **ADJ-2** post-try refresh), then assertion-only coverage (**ADJ-1/3/4**) + mutants.  

**Fence (Stage 3)**:
- `src/GameClub.Server/wwwroot/operator/app.js` — F4 try/catch/finally `:1640–1666` + delete `:4054–4082` only
- `src/GameClub.Server/wwwroot/operator/cp-layer.js` — `setPageInert` + `runWithBusy` only
- `tests/GameClub.Server.Tests/Scripts/s51-04-cp-layer-selftest.mjs` (add)
- `tests/GameClub.Server.Tests/Scripts/s51-04-flows-selftest.mjs` (add)
- `tests/GameClub.Server.Tests/S51_04_CpLayerHistoryE2eTests.cs` (additions only)
- `specs/040-s51-04-cp-layer-followups/**`

**Forbidden**: `index.html`, CSS/copy, other `src/**`, `*RoundingSettings*`, `S51_09_*`, other selftests, `.github/**`, `package*.json`, `specs/010-*`, `specs/039-*`, `Skip =`, weakened asserts, edits to `enqueueOrRun`/`cpConfirm`/`awaitDrop`/`buildHeader`.

Specs-only push this stage; **no PR** until parent GO for implement. Cover **AC-1..AC-10**, **OC-1..OC-4**, mutants **A-*** / **T-***. Gate: **FULL / `speed-1`**.

---

## Phase 0 — Gate (before any src/test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/040-s51-04-cp-layer-followups` (or parent GO) before writing product/test code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `index.html` / Lane 1 / other selftests / `.github/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** + **OC-1..OC-4** still hold; criteria sha256 `cf9edcf678e9a5de29f6b06abe5fe9cc0195c7d3227640cca1c5d52e947b94f6` unchanged
- [ ] T003 [P] Confirm base SHA `fd5a4f9705f6a0edd296e94ef7f2d7ada6cb5ee2` ancestry; reconfirm F4 `finally` refresh at `:1665`, catch at `:1653`, body fallback `:292–294`, abortController `:621–623`, AbortError map `:652`, dead helpers `:4054–4082`; Lane 1 overlap 0

---

## Phase 1 — RED (product proofs on base)

**Purpose**: Prove Item 1 double-refresh and Item 7 body-inert on unfixed code. Test additions only in this phase (product still broken).

- [ ] T1.1 [US1] Add AC-1 flows asserts: after F4 error submit (target-error and/or session-error), grid GET delta **=== 1** (expect **RED** on base: actual **2**)
- [ ] T1.2 [P] [US1] Add AC-1 success-path exact count **=== 1** (may already be 1 on base via finally-only once — keep as guard for A-F4-NO-SUCCESS-REFRESH)
- [ ] T1.3 [US3] Add AC-7 selftest: fixture **without** `#app`; open confirm; assert body and `#cpLayerRoot` never `inert`/`aria-hidden` (expect **RED** on base: body inert)
- [ ] T1.4 [P] Capture RED evidence (assertion messages / PIDs); do **not** “fix” by accepting count 2 or body inert
- [ ] T1.5 [P] Confirm existing F4 rebuild / M-FOCUS-TRAP / timeout selftests still green on base where unchanged

**Checkpoint**: Deterministic RED on AC-1 error count and AC-7; no product edit yet.

---

## Phase 2 — GREEN product fixes (Items 1, 5, 7 + Item 6 delete)

**Allow-list hunks only.**

- [ ] T2.1 [US1] Apply **OC-1** + **ADJ-2**: keep catch `await refreshGrid()`; place success `refreshGrid()` **after** the `try/catch` (not inside `try`); remove `finally` refresh (**FR-001**; kills A-F4-DOUBLE)
- [ ] T2.2 [US1] Confirm rebuild + `throw e` unchanged (**A-F4-NO-CATCH-REFRESH** / **A-F4-SWALLOW** guards)
- [ ] T2.3 [US1] Re-run AC-1 → **GREEN** (error count 1, success count 1, radios reflect refreshed grid)
- [ ] T2.4 [US3] Apply **OC-3**: remove body fallback + unused `var app` in `setPageInert`; never push body (**FR-008**)
- [ ] T2.5 [US3] Re-run AC-7 → **GREEN**; existing M-FOCUS-TRAP with `#app` still green (**A-INERT-APP**)
- [ ] T2.6 [US2] Apply **OC-2**: keep AbortError→TIMEOUT_MSG at `:652`; delete dead `layer.abortController` block `:621–623`
- [ ] T2.7 [US2] Add AC-5 unit test (immediate AbortError reject; timeout ≫) → TIMEOUT_MSG, stay open, busy cleared, later cancel `false` → **GREEN**
- [ ] T2.8 [P] [US2] Re-run existing timeout / busy selftests → still green (abortController removal equivalent)
- [ ] T2.9 [US7] Delete `app.js:4054–4082`; `git grep` ss14 helpers over src/tests = 0 (**AC-6**)

**Checkpoint**: Items 1/5/6/7 green; product diffs only in fenced hunks.

---

## Phase 3 — Assertion-only coverage (Items 2, 3, 4)

- [ ] T3.1 [US4] **AC-3**: no-`onConfirm` primary → `true`; cancel / Esc / scrim / × → `false`; once each; focus restore; inert cleared (**A-CONFIRM-NOCB-FALSE** / **T-NOCB**)
- [ ] T3.2 [US6] **AC-2**: in `e2e_s51_04_overflow_and_rtl_and_toast_phone`, add title vs close X asserts; keep existing asserts (**T-RTL**)
- [ ] T3.3 [US5] **AC-4** + **ADJ-1**: one evaluate cancel+`cpAlert({title:'during-drop'})`; same-turn probe (no panel / title≠during-drop); waitForFunction; owns `cpLayer` while open; GoBack → `marker==='pre'`; no cpLayer; no sleeps; wording ≤500 ms (**OC-4**, **A-DROP-GUARD**, **T-DROP**)
- [ ] T3.4 [P] Confirm **no** product edits to `enqueueOrRun` / `cpConfirm` / `awaitDrop` / `buildHeader` / `index.html`

**Checkpoint**: AC-2/3/4 killable; fence still clean.

---

## Phase 4 — Preservation + local verify (AC-8)

- [ ] T4.1 [P] [US8] Confirm no existing assert deleted/weakened; success banners still print; 0 `Skip =`
- [ ] T4.2 [US8] Run `node tests/GameClub.Server.Tests/Scripts/s51-04-cp-layer-selftest.mjs` → ok
- [ ] T4.3 [US8] Run `node tests/GameClub.Server.Tests/Scripts/s51-04-flows-selftest.mjs` → ok
- [ ] T4.4 [P] [US8] Run all sibling `s51-*.mjs` selftests (12+) green
- [ ] T4.5 [US8] `dotnet build tests/GameClub.Server.Tests -c Release -warnaserror`; `S51_04*` green; Server test count > baseline
- [ ] T4.6 [P] `scripts/agent/test.sh all` once at end (Linux net10.0)

**Checkpoint**: AC-8 + local suite green.

---

## Phase 5 — Mutants + CI fence (`speed-1`)

- [ ] V1 **A-F4-DOUBLE**: restore finally refresh → AC-1 red (count 2) → revert → green
- [ ] V2 **A-F4-NO-CATCH-REFRESH**: drop catch refresh → AC-1 red (0 / stale radios) → revert → green
- [ ] V3 **A-F4-NO-SUCCESS-REFRESH**: drop success refresh → AC-1 red → revert → green
- [ ] V4 **A-F4-SWALLOW**: remove `throw e` → existing+AC-1 red → revert → green
- [ ] V5 **A-ABORT-MAP**: delete/alter `:652` → AC-5 red → revert → green
- [ ] V6 **A-INERT-BODY**: re-add body fallback → AC-7 red → revert → green
- [ ] V7 **A-INERT-APP**: drop `#app` target / skip clear → M-FOCUS-TRAP/AC-7 red → revert → green
- [ ] V8 **A-DROP-GUARD**: remove `|| pendingDrop` → AC-4 red → revert → green
- [ ] V9 **A-CONFIRM-NOCB-FALSE**: no-onConfirm closes cancel → AC-3 red → revert → green
- [ ] V10 **T-RTL / T-COUNT / T-DROP / T-NOCB / T-ABORT / T-BODY**: confirm each kill intent → restore
- [ ] C1 Diff fence: only allow-listed hunks + test additions + `specs/040-*/**`; **0** `index.html` / Lane 1 / other selftests / `.github/**` / `package*.json` / `specs/010-*` / `specs/039-*`
- [ ] C2 Grep: no Skip; no weakened asserts; no committed mutant; no UI copy/layout churn; ss14 helpers gone from src/tests
- [ ] C3 Trailing LF / `CRLF=0` on touched text files
- [ ] C4 `pull_request` CI: **5/5 green** on exact Stage 3 SHA → `speed-1`
- [ ] C5 If scratch CI ever used (not required by fence): separate script file, no code in `run: |`, `yaml.safe_load` check — and still **no** `.github/**` unless fence expanded by parent

**Checkpoint**: 0 app survivors; QA kills documented; fence clean; CI 5/5.

---

## Phase 6 — Polish / close

- [ ] T6.1 [P] Record RED→GREEN + mutant kill evidence as parent requires (bot store / PR body in implement stage)
- [ ] T6.2 [P] Reconfirm zero user-visible UI copy/layout diff; `@Ui/Ux` not needed
- [ ] T6.3 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all src/test work.
- Phase 1 RED before Phase 2 GREEN.
- Phase 3 may follow GREEN (assertion-only; may be authored after RED tests exist).
- Phase 4 after all ACs present.
- Phase 5 after GREEN; C4 needs full PR CI; V* scratch then restore.
- **A-*** and **T-*** are mandatory behavioural kills (empirical).

## Implementation strategy

1. Gate → RED AC-1 (count 2) + AC-7 (body inert) on base.
2. GREEN: OC-1 F4 refresh; OC-3 setPageInert; OC-2 AbortError keep + abortController delete; Item 6 delete.
3. Add AC-2/3/4/5 coverage; preserve AC-8.
4. Mutants + fence + 5/5 CI.
5. Never commit mutants; never touch `index.html` / Lane 1 / forbidden files.

## Notes

- Catch refresh is load-bearing for `F4_TARGET_ERROR_CODES` rebuild — never drop it.
- Close window wording is **`awaitDrop`/`pendingDrop` ≤ 500 ms`**, not 180 ms (**OC-4**).
- `enqueueOrRun` / `cpConfirm` product code stays as-is; tests kill A-DROP-GUARD / A-CONFIRM-NOCB-FALSE.
- Linux runs net10.0 selftests via node + Server.Tests; Windows CI covers Chromium E2E / net48.
