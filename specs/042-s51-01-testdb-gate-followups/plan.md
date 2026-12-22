# Implementation Plan: S51-01 test-DB leftover gate follow-ups (Issue #87)

**Branch**: `cursor/s51-01-testdb-gate-followups` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/042-s51-01-testdb-gate-followups/spec.md` (**AC-1..AC-10**; RED **R-1..R-8**; **0 open clarify questions**; locked **OC-1..OC-6**). Locked criteria sha256 `3b79973d8b43d0293b1e5576214e876cca68a95e0cadebd3356ede82a68afaa1`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until explicit implement approval. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `9cd993d3e2515c8832be54551d75d626cd97431a`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

**Test/CI-only (`t1566` lean / `speed-1`, `0 src/**`)** follow-ups for Issue #87 after #86. On base `9cd993d3` the leftover gate is incomplete:

1. **Visibility / fail-closed CI (G1, OC-1/OC-6):** `"test net10"` (`ci.yml` **75–92**) never echoes the LEFTOVER marker at default verbosity; missing marker does not fail the step.
2. **Observation before cleanup (G2, OC-1/OC-5):** Gate fixture only on `server`; ProcessExit `RunSuiteTeardown` (**441–448**) DisposeLeaked→DropTracked→check with `throwOnLeftover: false` + FailFast (**356**) hides non-`server` (and Kiosk IT) leaks from vstest exit code.
3. **Name coverage (G3, OC-2):** Scan counts only `gameclub_test_` + 12 hex; misses `gc_pr4_mig_*`, `gameclub_test_sqlchk_*`, and eight stem prefixes.
4. **Unset template (G8b, OC-4):** blank `GAMECLUB_TEST_DATABASE` writes `note=no_template` and returns (**330–336**) even under failLoud/throw.
5. **Docs / serial / catches / real-path tests (G4–G7, G8a):** serial flag undocumented; stale red-green-log; catch audit; real-path G1/G2 tests; never exclude live-owned DBs from gate count.

Stage 3 implements OC-1..OC-6 inside the criteria §3 file fence, proves with RED demos **R-1..R-8** (no app-code mutants, no 20× loops), then exact-SHA 5/5 CI.

## Technical context

| Item | Value |
| --- | --- |
| Language / TFM | C# / xunit **2.9.3**; Linux CI net10.0 Release via `GameClub.linux.slnf` |
| Primary harness | `tests/GameClub.Server.Tests/GameClubPrefixedTestDatabase.cs` (scan, marker, teardown, no-template) |
| Factory (catch audit / keep N-1) | `GameClubWebApplicationFactory.cs` — env restore **must stay** |
| Gate fixture | `GameClubTestDatabaseLeftoverGateFixture.cs` — keep `server` throw |
| CI step | `.github/workflows/ci.yml` `"test net10"` **75–92** only (**OC-6**) |
| Stale doc | `specs/003-forms-s51-01-testdb/red-green-log.md` |
| Gate profile | **`t1566` lean / `speed-1`** — exact-SHA 5/5 + verified R-1..R-8; **no** app mutants; **no** 20× |
| Constraints | `0 src/**`; zero Lane 1; no xUnit v3; no custom framework/orderer (**OC-1**); no Skip/retry/`\|\| true`/sleep |
| Scale | Focused edits in harness + one CI step + tests + one stale log |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **OC-1** | Record leftover **before** ProcessExit cleanup; fail `"test net10"` on `count>0` or missing marker; keep `server` throw; no custom xUnit framework/orderer | Reorder / record in teardown path before lines **444–446**; extend step **75–92** to read marker(s) and fail |
| **OC-2** | Count every test-created DB except template + `gameclub_test`/`gameclub_test_ci` | Widen `ListLeftover*` beyond 12-hex filter; include `gc_pr4_mig_*` + all stem prefixes |
| **OC-3** | Keep serial; comment why; record runtime | Edit attribute comment at `GameClubTestDatabaseRequiredTests.cs:7`; note duration from exact-SHA CI log |
| **OC-4** | Unset template fails CI/Release; Debug list-only | Change **330–336** path when `ShouldFailLoudOnLeftovers` |
| **OC-5** | Kiosk IT leftovers fail via OC-1 | Same marker check in `"test net10"` covers Kiosk IT testhost; do **not** edit G2 step **112–129** |
| **OC-6** | `ci.yml` only inside `"test net10"` 75–92 | No new step; keep `PIPESTATUS` + Shell-count |
| Clarify count | **0 open** | Implement AC text as locked |
| Lane 1 | Overlap 0 | Never touch `S51_03_*` / `specs/009-*` / money `src/**` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence = criteria §3; `0 src/**`; zero Lane 1 | PASS |
| TDD / fail-capable; scratch RED R-1..R-8 planned | PASS |
| Test/CI-only → harness + CI step only | PASS |
| No fake-green / no Skip / no weaken / no app mutants | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/042-s51-01-testdb-gate-followups/
├── spec.md       # Feature spec + clarify (0 open Qs) + OC-1..OC-6
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Server.Tests/
├── GameClubPrefixedTestDatabase.cs          # EDIT — scan widen, no-template, pre-cleanup record, catch audit
├── GameClubWebApplicationFactory.cs         # EDIT — catch audit only; KEEP env restore (N-1)
├── GameClubTestDatabaseLeftoverGateFixture.cs  # EDIT only if needed; KEEP server throw
├── GameClubTestDatabaseRequiredTests.cs     # EDIT — serial comment; real-path G1/G2; optional leftover helpers
├── S51_01_*.cs                              # NEW optional — real-path / gate tests
├── AcceptanceScenarioTests.cs               # EDIT only lines 14–17 if wiring changes
├── Pr52R4HttpLastSeenTestDatabase.cs        # EDIT only if attaching gate fixture
├── KioskAttachPathSeamTests.cs              # EDIT only collection def (:12) if attaching gate
└── OperatorGridFenceTestDatabase.cs         # EDIT only if attaching gate fixture

.github/workflows/ci.yml                     # EDIT only "test net10" body lines 75–92
specs/003-forms-s51-01-testdb/red-green-log.md  # EDIT — AC-7 stale facts
```

**Forbidden**: `src/**`, `S51_03_*`, `specs/009-*`, other feature tests, `scratch-ci.yml` / other ci steps, `tests/GameClub.Kiosk.Windows.IntegrationTests/**`, `installer/**`, `scripts/**`, `wwwroot/**`, `*.csproj` package bumps, committed scratch demos.

**Structure decision**: Prefer **OC-1(b)** recording in `RunSuiteTeardown` / leftover check **before** DisposeLeaked/DropTracked, plus CI-step marker enforcement — do **not** add `TestCollectionOrderer` or custom `XunitTestFramework`. Keep `server` fixture throw. Widen scan in `ListLeftoverGameClubTestDatabases` / filter helpers. Optional new `S51_01_*` file for real-path tests to avoid bloating RequiredTests.

---

## Detailed design

### 1. Pre-cleanup leftover record + CI fail-closed (OC-1, OC-5, OC-6, AC-1, AC-2)

**Today**: `RunSuiteTeardown` (**441–448**) disposes/drops **then** checks with `throwOnLeftover: false`. Gate fixture only on `server`. `"test net10"` never reads markers.

**Plan**:
1. Record leftover scan result (and write marker line) **before** DisposeLeaked (**444**) / DropTracked (**446**), so ProcessExit cannot hide leaks.
2. Keep `GameClubTestDatabaseLeftoverGateFixture` throw on `server` (**AC-9**).
3. Inside `"test net10"` (**75–92** only): after `dotnet test` (preserve `rc=${PIPESTATUS[0]}` and Shell-count block), echo/check LEFTOVER marker(s) attributable to Server.Tests (and any Kiosk IT testhost in the same step per **OC-5**); fail if missing/unreadable/stale or `count > 0`; then `exit $rc` (or elevated rc).
4. Stale-file defense: prefer BaseDirectory per-testhost marker and/or require marker freshness tied to this step (e.g. truncate/remove before test, or require step-local path). Missing marker ⇒ fail (**AC-1**, **AC-5**).

### 2. Widen leftover name coverage (OC-2, AC-3)

**Today**: SQL `LIKE 'gameclub\_test\_%'` + `IsMintedGameClubTestDatabaseName` (exactly 12 hex) → misses `gc_pr4_mig_*` and stem names.

**Plan**: Count every test-created DB except:
- the env template connection's own database name, and
- `gameclub_test` / `gameclub_test_ci`.

Must include: `gc_pr4_mig_*`, `gameclub_test_sqlchk_*`, `gameclub_test_harnesssql_*`, `gameclub_test_restoreold_*`, `gameclub_test_seedval_*`, `gameclub_test_mig_*`, `gameclub_test_s5109_*`, `gameclub_test_pr52r5_*`, `gameclub_test_gridfence_*`, `gameclub_test_kiosk_attach_*`, and standard `gameclub_test_<12hex>`. Template labels like `gameclub_test_<run>_<attempt>_linux|_win|_shell` must remain excluded (control).

### 3. Unset template fail-closed (OC-4, AC-8b)

**Today**: blank env → `note=no_template` + return (**330–336**).

**Plan**: When `ShouldFailLoudOnLeftovers()` (CI truthy or Release), fail/throw naming `GAMECLUB_TEST_DATABASE` instead of returning success. Local Debug keeps today's list-only line.

### 4. Serial keep + comment + runtime (OC-3, AC-6)

Keep `DisableTestParallelization = true` at `GameClubTestDatabaseRequiredTests.cs:7`. Add comment: process-wide `GAMECLUB_TEST_DATABASE` rewrite (`GameClubWebApplicationFactory`), process-level template statics, `LiveFactories` / `LiveMintedNames`, cluster-wide leftover scan → parallel unsafe without redesign. Record Server.Tests duration from exact-SHA CI ubuntu log as accepted.

### 5. Real-path guard tests (AC-4)

Add committed tests that construct factory / exercise real paths for:
- (i) unset/blank env → throw naming `GAMECLUB_TEST_DATABASE`
- (ii) port 5432 → throw before connect

Leftover failure through real gate/teardown proven by RED demos (committed suite cannot stay red). Existing direct-call tests may remain but do not count as proof.

### 6. Catch audit (AC-5) + shared factory (AC-8a)

Audit (document in Stage 3 / keep behaviour unless fence requires change):

| Catch site | On gate path? | If fires |
| --- | --- | --- |
| `DropTracked…` catch ~**101–105** | Off (cleanup) | DB may remain → gate must still see it if recorded pre-drop / or post-fail remains |
| `Dispose` drop catch ~**141–146** (FU-1) | Off | Leftover must still be counted (**AC-5** / **AC-8a**) |
| `TryWriteLeftoverMarker` empty IO/Unauth **391/395** | Load-bearing for AC-1 | Missing marker ⇒ **CI step fails** |
| `CaptureProcess…` ArgumentException **266–268** | Off (N-1) | Keeps raw; do not break restore |
| `DisposeLeaked…` catch **308–312** | Off | Log; leftover may remain → gate counts |
| `IsDatabaseOwnedByLiveFactory` empty ArgumentException **339–341** | Off (drop decisions) | Unparsable → not owned → may drop; gate must not exclude live-owned from **count** |

**Forbidden**: exclude DBs owned by live factories from gate count (would silent-pass shared factory cleanup failure — **AC-8a** / **R-6**). No new empty/log-and-continue catch on the gate decision path.

### 7. Stale red-green-log (AC-7)

Edit `specs/003-forms-s51-01-testdb/red-green-log.md`: remove/supersede `959/959` and `ci.yml numstat 4 4` as current facts; note corrected `960/960` at d2db2f6 and `+8/−6` accepted by AMENDMENT 4; note `/tmp` evidence not preserved.

### 8. Non-weakening (AC-9) + fence (AC-10)

Keep G1/G2/G3, minting, port 55432 refusal, N-1 restore + tests (`:123–195`), `server` throw, installer B-6 marker tolerance. Diff only allow-list paths; `git diff 9cd993d3..HEAD -- src` empty; zero Lane 1.

---

## RED demos R-1..R-8 + scratch workflow rule

No app-code mutants. No 20× loops. Each demo: `agent/scratch/<name>` = implementation SHA + **one** scratch commit (demo only; never merged). Verify: parent = implementation SHA; `git diff` only demo files; log shows leftover name / gate-or-step failure / non-zero exit; pair with clean control on implementation SHA (`count=0`).

| Demo | Intent |
| --- | --- |
| **R-1** | Clean run → Server.Tests LEFTOVER `count=0` visible in `"test net10"` |
| **R-2** | Marker deleted/unwritable → `"test net10"` fails |
| **R-3** | Leak outside `server` → run fails; not hidden by ProcessExit |
| **R-4** | Leaked `gc_pr4_mig_<hex>` → fails naming it |
| **R-5** | Leaked `gameclub_test_sqlchk_<hex>` → fails; plus stem e.g. `gameclub_test_harnesssql_` (**OC-2**) |
| **R-6** | Shared `server` factory cleanup skipped → gate fails (**AC-8a**) |
| **R-7** | Unset template Release/CI → fails naming `GAMECLUB_TEST_DATABASE` |
| **R-8** | Baseline `gameclub_test_<12hex>` leak in `server` → still fails |
| **Control** | Template labels present → green |

Scratch DB demos: port **55432** only; test-only names; clean up leaked DB after evidence; never touch `gameclub_test`, `gameclub_test_ci`, `gameclub_mig_test_*`.

### Scratch-workflow hard rule (document for Stage 3)

When a RED demo needs workflow/CI changes on `agent/scratch/*`:

1. Put apply/test/cleanup logic in a **separate** `.ps1` / `.py` / `.sh` script file — **NO** code embedded in workflow `run: |` blocks.
2. Before push, run a local **`yaml.safe_load`** check (e.g. `scripts/agent/validate-scratch-ci.py` or equivalent Python `yaml.safe_load` on any touched workflow YAML).
3. Push only to `agent/scratch/<name>` (never merge; never open PR from scratch).
4. After verified RED/GREEN evidence: delete **all** `agent/scratch/*` branches; capture `SCRATCH_BRANCH_DELETED` log line and `git ls-remote --heads origin 'agent/scratch/*'` showing empty.
5. **Forbidden** on feature PR: committed scratch RED-demo files; edits to `.github/workflows/scratch-ci.yml` (criteria fence); other ci.yml steps outside **75–92**.

---

## Risks / rollback

| Risk | Mitigation |
| --- | --- |
| False red from template labels | Explicit exclude template datname + `gameclub_test`/`gameclub_test_ci`; control demo |
| Stale temp marker from prior process | Truncate/require step-local / BaseDirectory attribution; missing ⇒ fail |
| Breaking N-1 env restore | Do not change restore path; keep `:123–195` green |
| Installer B-6 (missing BaseDirectory) | Marker empty catches may stay for BaseDirectory; CI fail-closed via missing marker check — do not break `KioskSetupVerifyLockTests` |
| Lane 1 collision | Never edit `S51_03_*` / `specs/009-*` / `src/**` |
| Over-wide SQL listing production DBs | Bound to test prefixes / known stems; still exclude shared names |

---

## Stage 3 verification plan (after implement approval)

1. Targeted harness/unit tests via `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter …`
2. Full `scripts/agent/test.sh all` (Linux net10) once before claim
3. RED demos R-1..R-8 on `agent/scratch/*` with scratch-workflow rule; delete branches
4. Exact-SHA `pull_request` 5/5 green; record Server.Tests duration (**AC-6**)
5. Fence: `git diff 9cd993d3..HEAD -- src` empty; allow-list-only path audit

**STOP**: This Stage 1 commit contains **only** `specs/042-s51-01-testdb-gate-followups/**`. No implement. **NO PR**.
)
