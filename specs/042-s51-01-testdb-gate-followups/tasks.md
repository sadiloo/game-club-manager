# Tasks: S51-01 test-DB leftover gate follow-ups (Issue #87)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-01-testdb-gate-followups`  
**Status**: Stage 1 — tasks written; **STOP before implement.** **NO PR** this stage.  
**Rule**: Test/CI-only TDD under **`t1566` lean / `speed-1`**. Fence = criteria §3 allow-list **only**.  
**`0 src/**`**, **0** `S51_03_*` / `specs/009-s51-03-strict-money-input/**` (Lane 1), **0** other feature tests, **0** `scratch-ci.yml` / other ci.yml steps, **0** `tests/GameClub.Kiosk.Windows.IntegrationTests/**`, **0** `installer/**` / `scripts/**` / `wwwroot/**` / `*.csproj` package changes.  
`ci.yml` edits **only** inside `"test net10"` lines **75–92** (**OC-6**).  
No Skip; no retry; no `|| true`; no `continue-on-error`; no sleep; no weakened/deleted asserts; no custom xUnit framework/orderer; no app-code mutants; no 20× loops; no committed scratch RED files.  
Cover **AC-1..AC-10**, **OC-1..OC-6**, RED **R-1..R-8** + control. Gate: exact-SHA 5/5 CI + verified RED demos.

---

## Phase 0 — Gate (before any harness/CI edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/042-s51-01-testdb-gate-followups` (or parent GO) before writing test/CI code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md` / criteria §3; working tree has no accidental `src/**` / Lane 1 / out-of-fence edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** still holds; **OC-1..OC-6** unchanged; criteria sha256 `3b79973d8b43d0293b1e5576214e876cca68a95e0cadebd3356ede82a68afaa1` unchanged
- [ ] T003 [P] Confirm base SHA `9cd993d3e2515c8832be54551d75d626cd97431a` ancestry; ground-truth pins still match (`ci.yml` 75–92; PrefixedTestDatabase scan/teardown/marker; gate fixture on `server` only)

**Checkpoint**: Implement unlocked; fence + OC locks confirmed. No code yet.

---

## Phase 1 — RED-first gap demos on base (optional evidence; scratch only)

**Purpose**: On base `9cd993d3` (+ demo only), show gaps before GREEN. Scratch-only / not committed.

- [ ] T1.1 [P] Scratch: show `"test net10"` log has **no** Server.Tests LEFTOVER line at default verbosity
- [ ] T1.2 [P] Scratch: leak outside `server` scheduled after it → ends **green** (ProcessExit hide)
- [ ] T1.3 [P] Scratch: leaked `gc_pr4_mig_*` / `gameclub_test_sqlchk_*` → ends **green**
- [ ] T1.4 [P] Scratch: unset template in Release → `note=no_template` and no gate failure (when no DB path runs)
- [ ] T1.5 [P] Follow **scratch-workflow rule**: separate `.ps1`/`.py`/`.sh` (no code in `run: |`); local `yaml.safe_load` before push; delete `agent/scratch/*` after capture

**Checkpoint**: Gap evidence recorded (or skipped if already in criteria). No GREEN yet.

---

## Phase 2 — Pre-cleanup record + widen scan + unset template (harness)

**Allow-list**: `GameClubPrefixedTestDatabase.cs` primarily; `GameClubTestDatabaseLeftoverGateFixture.cs` only if needed; **keep** `server` throw.

- [ ] T2.1 [US2] Record leftover result **before** DisposeLeaked/DropTracked in suite teardown path (**OC-1**, **AC-2**)
- [ ] T2.2 [US1] Ensure marker write still produces `LEFTOVER_GAMECLUB_TEST_DATABASES count=… names=[…]`; missing write remains fail-closed at CI (**AC-1**, **AC-5**)
- [ ] T2.3 [US3] Widen leftover listing/filter per **OC-2**: count every test-created DB except template datname + `gameclub_test`/`gameclub_test_ci` (include `gc_pr4_mig_*`, `gameclub_test_sqlchk_*`, all 8 stem prefixes) (**AC-3**)
- [ ] T2.4 [US4] Unset/blank template: fail in CI/Release naming `GAMECLUB_TEST_DATABASE`; Debug keeps list-only (**OC-4**, **AC-8b**)
- [ ] T2.5 [P] [US5] Catch audit: no new empty/log-and-continue on gate path; do **not** exclude live-owned DBs from gate count (**AC-5**, **AC-8a**); FU-1 Dispose catch may stay log-only only if leftover still counted
- [ ] T2.6 [P] Keep N-1 factory restore behaviour untouched in this file's callers; RequiredTests N-1 Facts stay green (**AC-9**)

**Checkpoint**: Harness can observe pre-cleanup leftovers and widened names; unset template fail-closed in CI/Release.

---

## Phase 3 — `"test net10"` marker gate (CI)

**Allow-list**: `.github/workflows/ci.yml` lines **75–92** only (**OC-6**).

- [ ] T3.1 [US1] Inside existing `"test net10"` step only: after `dotnet test`, enforce marker check — fail on missing/unreadable/stale or `count > 0`; echo attributable Server.Tests LEFTOVER line at default verbosity (**AC-1**, **OC-1**)
- [ ] T3.2 [P] [US1] Keep `rc=${PIPESTATUS[0]}` and Shell-count block intact; elevate/`exit` so leftover failure fails the step (**OC-6**)
- [ ] T3.3 [P] [US2] Same check covers Kiosk IT leftovers in this step (**OC-5**); do **not** edit G2 step 112–129
- [ ] T3.4 [P] Stale-marker defense (truncate/step-local/BaseDirectory attribution) so earlier runs cannot satisfy the check (**AC-1**)

**Checkpoint**: CI step fail-closed on marker; no new workflow step.

---

## Phase 4 — Serial comment + real-path tests + stale log

**Allow-list**: `GameClubTestDatabaseRequiredTests.cs` and/or new `S51_01_*`; optional collection wiring files; `red-green-log.md`; factory catch-audit-only if needed.

- [ ] T4.1 [US5] Keep `DisableTestParallelization`; add why-comment at assembly attribute (`:7`) — process env rewrite, statics, cluster-wide scan (**OC-3**, **AC-6**)
- [ ] T4.2 [US4] Add real-path G1 test: factory with unset/blank env throws naming `GAMECLUB_TEST_DATABASE` (**AC-4**(i))
- [ ] T4.3 [US4] Add real-path G2 test: port 5432 refused before connect via real factory/DB path (**AC-4**(ii))
- [ ] T4.4 [P] Existing direct-call guard tests may stay; do not loosen; do not count as AC-4 proof
- [ ] T4.5 [US5] Correct `specs/003-forms-s51-01-testdb/red-green-log.md` — supersede `959/959` and `numstat 4 4`; note 960/960 + AMENDMENT 4 `+8/−6`; `/tmp` not preserved (**AC-7**)
- [ ] T4.6 [P] If collection fixture wiring needed under OC-1, edit only allow-listed definition lines; prefer teardown+CI record over attaching fixtures to every collection

**Checkpoint**: Serial documented; real-path G1/G2 present; log corrected.

---

## Phase 5 — GREEN verify + RED demos R-1..R-8

**Scratch-workflow rule (mandatory for every scratch push)**:
1. Separate `.ps1` / `.py` / `.sh` script file — **NO** code embedded in `run: |`
2. Local **`yaml.safe_load`** check before push (e.g. `scripts/agent/validate-scratch-ci.py` or equivalent)
3. Branch `agent/scratch/<name>` only; never merge; never PR
4. After verify: delete **all** `agent/scratch/*`; capture `SCRATCH_BRANCH_DELETED` + empty `git ls-remote --heads origin 'agent/scratch/*'`
5. Parent commit = implementation SHA; `git diff` shows only demo files; clean up leaked DBs; port 55432; never touch `gameclub_test` / `gameclub_test_ci` / `gameclub_mig_test_*`

- [ ] T5.1 [US1] **R-1**: clean implementation SHA → LEFTOVER `count=0` visible in `"test net10"`
- [ ] T5.2 [US1] **R-2**: marker deleted/unwritable → step fails
- [ ] T5.3 [US2] **R-3**: leak outside `server` → fails; name printed; not hidden by ProcessExit
- [ ] T5.4 [US3] **R-4**: leaked `gc_pr4_mig_<hex>` → fails naming it
- [ ] T5.5 [US3] **R-5**: leaked `gameclub_test_sqlchk_<hex>` → fails; plus stem prefix demo (e.g. `gameclub_test_harnesssql_`) for **OC-2**
- [ ] T5.6 [US4] **R-6**: shared `server` factory cleanup skipped → fails (**AC-8a**; live-owned not excluded)
- [ ] T5.7 [US4] **R-7**: unset template Release/CI → fails naming `GAMECLUB_TEST_DATABASE`
- [ ] T5.8 [US2] **R-8**: baseline `gameclub_test_<12hex>` in `server` → still fails
- [ ] T5.9 [P] **Control**: template labels present → green `count=0`
- [ ] T5.10 [P] Delete all scratch branches after evidence; no demo files on feature branch

**Checkpoint**: All R-1..R-8 + control verified; scratch gone.

---

## Phase 6 — Exact-SHA CI + fence + non-weakening

- [ ] T6.1 Run targeted Server.Tests filters via `scripts/agent/test.sh … --filter …` while iterating
- [ ] T6.2 Full `scripts/agent/test.sh all` once (Linux net10) — 0 failed; 0 unexpected skips
- [ ] T6.3 `dotnet build -warnaserror` clean
- [ ] T6.4 Exact-SHA `pull_request` CI **5/5 green**; record Server.Tests duration for **AC-6**
- [ ] T6.5 Confirm installer job green (B-6 marker tolerance) (**AC-9**)
- [ ] T6.6 Fence: `git diff 9cd993d3..HEAD -- src` empty; path audit = criteria §3 only; **0** Lane 1 (**AC-10**)
- [ ] T6.7 Confirm N-1 restore Facts + G1/G2/G3 + `server` throw still intact (**AC-9**)

**Checkpoint**: Ready for GO / merge decision by بن. Still **NO PR** from this Stage 1 agent unless a later implement stage is approved to open one under separate instructions.

---

## Phase 7 — Closure checklist

- [ ] C1 Allow-list-only diff; `0 src/**`; zero `S51_03_*` / `specs/009-*`
- [ ] C2 No Skip / retry / `|| true` / continue-on-error / sleep / weakened asserts
- [ ] C3 No custom xUnit framework/orderer; no xUnit v3 upgrade
- [ ] C4 No committed scratch mutants/demos; all `agent/scratch/*` deleted
- [ ] C5 `ci.yml` touched only inside `"test net10"` 75–92
- [ ] C6 OC-1..OC-6 all satisfied; AC-1..AC-10 mapped
- [ ] C7 Zero user-visible UI copy/design changes

---

## Dependencies / ordering

- Phase 0 before any code.
- Phase 2 harness before Phase 3 CI check (marker semantics must exist).
- Phase 4 can parallelize with late Phase 2 once scan/no-template APIs stable.
- Phase 5 RED demos after GREEN implementation SHA exists.
- Phase 6 after Phase 5 (or overlapping once R-1 clean control passes).
- V* / R* sequential on scratch to avoid cross-contamination.

## Parallel opportunities

- [P] tasks (T001–T003, T1.*, T2.5–T2.6, T3.2–T3.4, T4.4–T4.6, T5.9–T5.10, docs) may run parallel when noted.
- Do **not** parallelize conflicting edits to `GameClubPrefixedTestDatabase.cs` or the same `ci.yml` step hunk.

## Verification map

| ID | Verifies |
| --- | --- |
| V1 / R-1 | AC-1 clean LEFTOVER line |
| V2 / R-2 | AC-1 missing marker fails |
| V3 / R-3 | AC-2 / OC-1 / OC-5 non-server leak |
| V4 / R-4 | AC-3 `gc_pr4_mig_*` |
| V5 / R-5 | AC-3 `sqlchk_*` + stem (**OC-2**) |
| V6 / R-6 | AC-8a shared factory |
| V7 / R-7 | AC-8b / OC-4 unset template |
| V8 / R-8 | AC-9 baseline server leak |
| V9 | AC-6 serial + runtime recorded |
| V10 | AC-7 red-green-log |
| V11 | AC-4 real-path G1/G2 |
| V12 | AC-10 fence + Lane 1 |
| V13 | 5/5 exact-SHA CI + build warnaserror + installer B-6 |
)
