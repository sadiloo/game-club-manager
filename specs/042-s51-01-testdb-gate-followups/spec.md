# Feature Specification: S51-01 test-DB leftover gate follow-ups (Issue #87)

**Feature Branch**: `cursor/s51-01-testdb-gate-followups` (git); SpecKit dir `specs/042-s51-01-testdb-gate-followups`

**Created**: 2026-12-22

**Status**: Stage 3 — implement under Stage 2 **PLAN GO WITH ADJUSTMENTS (ADJ-1..ADJ-6)**. Specs may be updated; **NO PR** this turn.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-01-testdb-gate-followups/criteria.md`, sha256 `3b79973d8b43d0293b1e5576214e876cca68a95e0cadebd3356ede82a68afaa1`) — Issue #87 Lane 2; Test/CI-only (`t1566` lean gate / `speed-1`).

**Base commit (Stage 1 branch root)**: `9cd993d3e2515c8832be54551d75d626cd97431a` (`main`).

**Classification (Stage 3)**: **Test/CI-only (`t1566` lean gate / `speed-1`, `0 src/**`)**. Exact-SHA `pull_request` CI 5/5 green + verified RED demos `R-1..R-8` + clean control. **No** app-code mutants, **no** 20× loops. Product/UX: **zero** user-visible UI copy, label, or design changes; `@Ui/Ux` not needed.

**Parallel Lane 1**: Issue #91 (`S51-03` strict money) — **zero** file overlap (`S51_03_*`, `specs/009-s51-03-strict-money-input/**`, money/API `src/**`).

**Scope fence (Stage 3 — planned; honor criteria §3)**:

- **Allowed (only)**:
  - `tests/GameClub.Server.Tests/GameClubPrefixedTestDatabase.cs`
  - `tests/GameClub.Server.Tests/GameClubWebApplicationFactory.cs` (catch audit only; env restore must stay)
  - `tests/GameClub.Server.Tests/GameClubTestDatabaseLeftoverGateFixture.cs`
  - `tests/GameClub.Server.Tests/GameClubTestDatabaseRequiredTests.cs` (incl. assembly attribute at line 7) and/or new `tests/GameClub.Server.Tests/S51_01_*` test files
  - `tests/GameClub.Server.Tests/AcceptanceScenarioTests.cs` — only `ServerCollection` fixture wiring (lines 14–17), if needed
  - Collection-definition files only to attach a gate fixture if needed: `Pr52R4HttpLastSeenTestDatabase.cs`, `KioskAttachPathSeamTests.cs` (definition at line 12), `OperatorGridFenceTestDatabase.cs`
  - `.github/workflows/ci.yml` — **inside** existing `"test net10"` step (lines **75–92**) only (**OC-6**)
  - `specs/003-forms-s51-01-testdb/red-green-log.md` (item 7 / **AC-7**)
  - `specs/042-s51-01-testdb-gate-followups/**`
- **Forbidden**:
  - **`src/**`** (all app code)
  - **`tests/GameClub.Server.Tests/S51_03_*`** and **`specs/009-s51-03-strict-money-input/**`** (Lane 1)
  - Any `S51_09_*`, `S51_04_*`, or other feature test files not listed above
  - `.github/workflows/scratch-ci.yml`, `k-race-repro.yml`, `shell-blank-race*.yml`; other `ci.yml` steps/jobs
  - `tests/GameClub.Kiosk.Windows.IntegrationTests/**` unless بن approves (prefer shared Server.Tests harness)
  - `installer/**`, `scripts/**`, UI (`wwwroot/**`), `*.csproj` package changes (no xUnit v3)
  - Any `Skip =`, retry, `|| true`, `continue-on-error`, sleep; weakening/deleting asserts; committed scratch RED-demo files

**Stage 3 Gate Profile (`t1566` / `speed-1`)**:
- Exact-SHA **5/5 `pull_request` CI green** (ubuntu net10, windows net48+net10, windows-2022 kiosk integration, installer, shell)
- Verified RED demos **R-1..R-8** + clean control (scratch only; deleted after)
- Fence clean vs criteria §3; `git diff 9cd993d3..HEAD -- src` empty

---

## Goal

Close Issue #87 non-blocking follow-ups from #86 review/QA: make the leftover gate fail-closed for every testhost in `"test net10"`, cover all test-created DB name prefixes (not only `gameclub_test_<12hex>`), surface the LEFTOVER line at default CI verbosity, close the unset-template fail-open path in CI/Release, keep serial execution with documented rationale, refresh stale `red-green-log.md`, and prove behaviour with RED demos — without touching `src/**` or Lane 1.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `9cd993d3e2515c8832be54551d75d626cd97431a` |
| Criteria hash | **PASS** — sha256 `3b79973d8b43d0293b1e5576214e876cca68a95e0cadebd3356ede82a68afaa1` |
| Feature dir | **PASS** — `specs/042-s51-01-testdb-gate-followups` |
| Git branch | **PASS** — `cursor/s51-01-testdb-gate-followups` |
| Goal already met on base? | **NO** — gaps G1–G8 still open (see Gaps) |
| Lane 1 overlap | **PASS** — allow-list has **0** `S51_03_*` / `specs/009-*` / money `src/**` |
| Business clarify | **PASS** — **0** open (`OC-1..OC-6` pre-locked; see Clarifications) |
| UI copy/design | **PASS** — zero user-visible changes |

### Observed `main` (`9cd993d3`) ground truth (read-only)

| Claim | Confirmed on `9cd993d3` |
| --- | --- |
| xUnit | `GameClub.Server.Tests.csproj:26-27` → xunit **2.9.3** (+ runner.visualstudio 3.1.4); **no** assembly fixtures (v3-only) |
| `"test net10"` | `.github/workflows/ci.yml` **75–92**; `dotnet test GameClub.linux.slnf …` at **80**; `PIPESTATUS` **81**; Shell-count / `exit $rc` **82–92**. Default console verbosity — no echo of leftover marker |
| `GameClub.linux.slnf` | Includes `GameClub.Server.Tests` **and** `GameClub.Kiosk.Windows.IntegrationTests` (csproj references Server.Tests harness) |
| Marker write | `WriteLeftoverLine` **361–369**: BaseDirectory overwrite **365**; temp append **366–368**; `TryWriteLeftoverMarker` **372–398** empty `IOException`/`UnauthorizedAccessException` |
| Gate fixture | `GameClubTestDatabaseLeftoverGateFixture.cs` **9–27** (Dispose **13–26** → `RunSuiteLeftoverCheck(..., throwOnLeftover: true)` **22–25**); wired only on `server` via `AcceptanceScenarioTests.cs` **14–17** |
| Other collections | `pr52-r4-http-lastseen` `Pr52R4HttpLastSeenTestDatabase.cs:33`; `kiosk-attach-seam` `KioskAttachPathSeamTests.cs:12`; `operator-grid-fence` `OperatorGridFenceTestDatabase.cs:33` — **no** gate fixture |
| No-collection DB creators | `AcceptanceHarnessSqlSchemaTests.cs:14`; `RestoreOldDumpOntoNewerSchemaTests.cs:17`; `DatabaseSeedInitialUsersValidationTests.cs:13`; `GameClubTestDatabaseRequiredTests.cs:11` |
| ProcessExit teardown | `GameClubTestDatabaseAssemblyTeardown` **411–449**: ALC + ProcessExit **426–427**; `RunSuiteTeardown` **441–448** = DisposeLeaked **444** → ClearAllPools **445** → DropTracked **446** → `RunSuiteLeftoverCheck` **447** (`throwOnLeftover: false`) → FailFast **356** (cannot redden vstest) |
| Scan filter | `ListLeftoverGameClubTestDatabases` **300–320** SQL `LIKE 'gameclub\_test\_%'` **307**; `IsMintedGameClubTestDatabaseName` **275–298** = `gameclub_test_` + exactly 12 lowercase hex |
| Bypass prefixes | `gc_pr4_mig_*` `Pr4Review2IntegrationTests.cs:151`; `gameclub_test_sqlchk_*` `AcceptanceHarnessSqlSchemaTests.cs:81`; plus stems `harnesssql_` **158/170/182**, `restoreold_` **141/184**, `seedval_` **32**, `mig_` `RemovePackagesMigrationTests.cs:15`, `s5109_` (8 hex) `S51_09_RoundingSettingsMigrationTests.cs:35`, `pr52r5_` / `gridfence_` / `kiosk_attach_` collection DBs |
| Unset template | `RunSuiteLeftoverCheck` **323–357**: blank env → **330–336** `note=no_template` + return (fail-open even with failLoud/throw) |
| Serial | `[assembly: CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]` `GameClubTestDatabaseRequiredTests.cs:7` — no why-comment |
| Factory env restore (N-1) | Capture **124–127, 236–271**; restore Dispose **206–228** / **273–297**; regression tests `GameClubTestDatabaseRequiredTests.cs:123–158, 160–195` — must stay green |
| Stale log | `specs/003-forms-s51-01-testdb/red-green-log.md` lines **37** (`959/959`), **39** (`numstat 4 4`), **60** (`960/960`) |
| G2 ubuntu step | `ci.yml` **112–129** — report-only for leftovers (OC-5 gates Kiosk IT leftovers via OC-1 marker in `"test net10"`, not this step) |

---

## Clarifications

### Locked technical decisions (`OC-1..OC-6`) — verbatim

Recorded here as the locked answers for Issue #87 open choices (criteria §2). **Do not re-open** in Stage 3.

- **OC-1:** Record leftover result before ProcessExit cleanup and fail the existing `"test net10"` CI step on `count > 0` or missing marker, alongside the `server` collection throw (no custom xUnit framework/orderer).
- **OC-2:** Count every test-created DB except template + `gameclub_test`/`gameclub_test_ci` (covers `gc_pr4_mig_*`, `gameclub_test_sqlchk_*`, and all 8 extra prefixes).
- **OC-3:** Keep serial execution (`DisableTestParallelization`), document why in a comment, and record runtime.
- **OC-4:** Unset `GAMECLUB_TEST_DATABASE` template fails in CI/Release; local Debug keeps list-only line.
- **OC-5:** Kiosk IT / G2 leftovers also fail the run via OC-1.
- **OC-6:** Allow `.github/workflows/ci.yml` edits only inside existing `"test net10"` step (lines 75–92; no new step).

### `/speckit.clarify` — 2026-12-22

**0 open clarify questions.**

Rationale: `OC-1..OC-6` are pre-locked in the brief and recorded verbatim above. Criteria **AC-1..AC-10**, RED intents **R-1..R-8**, file fence, non-weakening (**AC-9**), and zero UI copy are fully specified. No new business/product ambiguity surfaced during specify (no pricing, Persian UI, operator policy, or API contract choice). No `[NEEDS CLARIFICATION]` markers remain. No `clarify-questions.md` produced. Proceed to `/speckit.plan`.

### Stage 2 locked adjustments (`ADJ-1..ADJ-6`) — 2026-12-22

From `/cursor/stores/bot/s51-01-testdb-gate-followups/stage2/REPORT.md` (sha256 `e63cb61d89f2620e4fdb3746adbe2289c9f4f6d06bd218d82a08da1ee357c51e`):

- **ADJ-1:** Durable per-process precleanup marker file (never overwritten by post-cleanup); include assembly name.
- **ADJ-2:** `"test net10"` deletes stale precleanup markers before `dotnet test`; requires **both** Server.Tests and Kiosk IT markers; echo with path; fail on missing / `count>0` / `note=no_template`; never mask non-zero `dotnet test` rc; no shared temp marker as source of truth.
- **ADJ-3:** Exclude only `gameclub_test`, `gameclub_test_ci`, and original template / `gameclub_test_<digits>_<digits>_(linux|win|shell)` (+ `*_localdev`); never exclude current-env test-created name; count only `gameclub_test_*` and `gc_pr4_mig_*`.
- **ADJ-4:** Module-init capture of original template (implemented); label rule from ADJ-3 also applied.
- **ADJ-5:** R-6 leaves shared `server` DB present while factory still live; log shows that exact name failing.
- **ADJ-6:** Base RED-first on `9cd993d3` required; R-3/R-4/R-5 logs show precleanup `count>0` naming the leak; R-3 leak outside `server`.

---

## Gaps addressed

| ID | Defect (criteria item) | Spec response |
| --- | --- | --- |
| **G1** | `"test net10"` prints no Server.Tests LEFTOVER line at default verbosity; marker shared/stale risk | **AC-1**, **OC-1**, **OC-6** |
| **G2** | Leaks outside `server` hidden by ProcessExit DisposeLeaked/DropTracked before observable gate | **AC-2**, **OC-1**, **OC-5** |
| **G3** | Scan misses `gc_pr4_mig_*`, `gameclub_test_sqlchk_*`, and 8 stem prefixes | **AC-3**, **OC-2** |
| **G4** | Guard tests call guards directly; no real-path leftover failure proof in-suite | **AC-4** (+ RED demos for leftover) |
| **G5** | Empty / log-and-continue catches; marker swallow load-bearing for CI | **AC-5** |
| **G6** | Serial flag undocumented; runtime not recorded as accepted | **AC-6**, **OC-3** |
| **G7** | Stale `red-green-log.md` facts | **AC-7** |
| **G8a** | Risk of excluding live-owned DBs from gate (silent pass) | **AC-8a** — must **not** exclude |
| **G8b** | Unset template → `note=no_template` fail-open in CI/Release | **AC-8b**, **OC-4** |

**N-1 (already fixed on main):** factory env restore after drop — keep green; do not regress.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — CI surfaces LEFTOVER and fails closed (Priority: P1)

As CI / QA on ubuntu `pull_request` `"test net10"`, a clean Server.Tests run MUST print an attributable `LEFTOVER_GAMECLUB_TEST_DATABASES count=0 names=[]` line at default verbosity; a missing/unreadable/stale marker or `count > 0` MUST fail the step while preserving `PIPESTATUS` and Shell-count checks.

**Why this priority**: Issue #87 item 1 + OC-1/OC-6; without it leftover races stay invisible.

**Independent Test**: Clean exact-SHA CI log (**R-1**); scratch missing-marker (**R-2**).

**Acceptance Scenarios**:

1. **Given** implementation SHA clean run, **When** `"test net10"` finishes, **Then** log shows Server.Tests-attributable `LEFTOVER_GAMECLUB_TEST_DATABASES count=0 names=[]` (**AC-1** / **R-1**).
2. **Given** marker deleted/unwritable in scratch, **When** `"test net10"` runs, **Then** step fails (**AC-1** fail-closed / **R-2**).
3. **Given** `count > 0` recorded pre-cleanup, **When** the step checks the marker, **Then** step fails (**OC-1**).

---

### User Story 2 — Leaks outside `server` fail the run (Priority: P1)

As CI, a DB leaked by a non-`server` collection or no-collection class MUST fail the run and MUST NOT be silently dropped by ProcessExit before observation. Kiosk IT leftovers in the same `"test net10"` step also fail via the recorded marker (**OC-5**).

**Why this priority**: Issue #87 item 2; ProcessExit FailFast cannot redden vstest.

**Independent Test**: Scratch leak in non-`server` collection (**R-3**); Kiosk IT leftover covered by OC-1 marker.

**Acceptance Scenarios**:

1. **Given** leak outside `server`, **When** suite/teardown records leftovers before DisposeLeaked/DropTracked, **Then** run fails with leftover name (**AC-2** / **R-3**).
2. **Given** Kiosk IT leftover in the same step, **When** marker checked, **Then** step fails (**OC-5** via **OC-1**).
3. **Given** baseline `gameclub_test_<12hex>` leak inside `server`, **When** gate runs, **Then** still fails (**R-8** / non-weakening).

---

### User Story 3 — Widened leftover name coverage (Priority: P1)

As CI, leftovers named `gc_pr4_mig_<12hex>`, `gameclub_test_sqlchk_<12hex>`, and the eight stem prefixes MUST be counted; template labels `gameclub_test_<run>_<attempt>_*`, `gameclub_test`, and `gameclub_test_ci` MUST never count.

**Why this priority**: Issue #87 item 3 + OC-2 widen.

**Independent Test**: **R-4**, **R-5**, plus one stem-prefix demo (e.g. `gameclub_test_harnesssql_`); clean control for templates.

**Acceptance Scenarios**:

1. **Given** leaked `gc_pr4_mig_<hex>`, **When** gate/scan runs, **Then** counted and fails (**AC-3** / **R-4**).
2. **Given** leaked `gameclub_test_sqlchk_<hex>`, **When** gate/scan runs, **Then** counted and fails (**AC-3** / **R-5**).
3. **Given** leaked stem prefix (e.g. `gameclub_test_harnesssql_*`), **When** gate/scan runs, **Then** counted and fails (**OC-2**).
4. **Given** only template labels present, **When** clean run, **Then** `count=0` green (control).

---

### User Story 4 — Real-path guards + unset template fail-closed (Priority: P2)

As a reviewer, new tests MUST exercise real factory/fixture/teardown paths for G1/G2/leftover (not direct guard calls alone), shared-factory leftovers still fail (**AC-8a**), and unset template in CI/Release fails naming `GAMECLUB_TEST_DATABASE` while local Debug keeps list-only (**OC-4** / **AC-8b**).

**Why this priority**: Items 4 + 8; proves gate path without leaving suite permanently red.

**Independent Test**: New real-path Facts for G1/G2; **R-6**, **R-7**.

**Acceptance Scenarios**:

1. **Given** factory with unset/blank env, **When** constructed via real path, **Then** throws naming `GAMECLUB_TEST_DATABASE` (**AC-4**(i)).
2. **Given** factory/DB path with port 5432, **When** real path runs, **Then** throws before connect (**AC-4**(ii)).
3. **Given** shared `server` factory DB still present at gate time (scratch), **When** gate observes, **Then** fails; live-owned DBs are **not** excluded from count (**AC-8a** / **R-6**).
4. **Given** unset template + `CI=true` or Release, **When** leftover check runs, **Then** fails naming `GAMECLUB_TEST_DATABASE` (**AC-8b** / **R-7**); Debug list-only per **OC-4**.

---

### User Story 5 — Serial keep + catch audit + stale log (Priority: P3)

As maintainers, keep `DisableTestParallelization` with a why-comment and recorded runtime (**OC-3** / **AC-6**); audit every catch in criteria §1 row 5 (**AC-5**); correct stale `red-green-log.md` (**AC-7**); never weaken N-1 / G1–G3 / installer B-6 (**AC-9**).

**Why this priority**: Items 5–7; documentation and non-regression.

**Independent Test**: Diff review + exact-SHA CI + installer job green.

**Acceptance Scenarios**:

1. **Given** assembly attribute at line 7, **When** Stage 3 lands, **Then** flag remains, comment explains process-wide env/statics/cluster scan, runtime recorded (**AC-6**).
2. **Given** catches listed in §1 row 5, **When** audited, **Then** each has on/off gate-path outcome; missing marker fails CI; no new empty catch on gate path (**AC-5**).
3. **Given** `red-green-log.md`, **When** edited, **Then** no longer states `959/959` or `numstat 4 4` as current facts (**AC-7**).

---

### Edge Cases

- Marker write fails (`IOException` / `UnauthorizedAccessException`) → CI step must fail (missing marker), not pass.
- Temp marker append shared across Server.Tests + Kiosk IT → CI echo must be attributable / not satisfiable by stale earlier-run file.
- ProcessExit still drops tracked DBs after pre-cleanup record — cleanup remains backup; gate observation happens first (**OC-1**).
- Template DB labels present on cluster → never false-red (control).
- Factory Dispose drop failure (FU-1 log catch) → leftover DB still counted by gate (fail closed).
- Parallel Lane 1 edits land concurrently → this lane never touches `S51_03_*` / `specs/009-*` / money `src/**` (**AC-10**).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Suite/teardown MUST record leftover result **before** DisposeLeaked/DropTracked ProcessExit cleanup; `"test net10"` MUST fail on `count > 0` or missing/unreadable/stale marker (**OC-1**, **AC-1**, **AC-2**).
- **FR-002**: Existing `server` collection leftover throw MUST remain (**OC-1**, **AC-9**).
- **FR-003**: Leftover scan MUST count every test-created DB except the env template's own database name and `gameclub_test` / `gameclub_test_ci`, including `gc_pr4_mig_*`, `gameclub_test_sqlchk_*`, and all eight extra stem prefixes (**OC-2**, **AC-3**).
- **FR-004**: Keep `[assembly: CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]`; add why-comment; record Server.Tests duration from exact-SHA CI (**OC-3**, **AC-6**).
- **FR-005**: Unset/blank `GAMECLUB_TEST_DATABASE` MUST fail leftover check in CI (`CI` truthy) or Release; local Debug keeps list-only line (**OC-4**, **AC-8b**).
- **FR-006**: Kiosk IT leftovers in `"test net10"` MUST fail the run via the OC-1 recorded-marker check (**OC-5**).
- **FR-007**: `ci.yml` edits ONLY inside `"test net10"` lines 75–92; no new step; keep `PIPESTATUS` + Shell-count (**OC-6**, **AC-1**).
- **FR-008**: New guard coverage MUST use real factory/fixture/teardown paths for G1, G2, and leftover observation proof via RED demos (**AC-4**).
- **FR-009**: Catch audit for every §1-row-5 catch; marker failure ⇒ CI fail; no new empty/log-and-continue catch on gate path; do **not** exclude live-owned DBs from gate count (**AC-5**, **AC-8a**).
- **FR-010**: Correct `specs/003-forms-s51-01-testdb/red-green-log.md` stale facts (**AC-7**).
- **FR-011**: Non-weakening: G1/G2/G3, minting, port 55432 refusal, N-1 env restore + tests, `server` gate throw, installer B-6 marker tolerance (**AC-9**).
- **FR-012**: Diff vs `9cd993d3` touches only criteria §3 allowed paths; zero Lane 1 overlap (**AC-10**).

### Key Entities

- **Leftover marker line**: `LEFTOVER_GAMECLUB_TEST_DATABASES count=N names=[…]` (optional `note=…` today for no_template — CI/Release must not treat blank template as success).
- **Pre-cleanup recorded result**: per-process artifact written before DisposeLeaked/DropTracked, consumed by `"test net10"`.
- **Test-created DB names**: minted `gameclub_test_<12hex>`, stem-prefixed `gameclub_test_<stem><hex>`, and `gc_pr4_mig_<12hex>`; excluded: template datname, `gameclub_test`, `gameclub_test_ci`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Exact-SHA `pull_request` CI **5/5 green**; `"test net10"` log shows Server.Tests LEFTOVER `count=0` (**AC-1**, **AC-9**).
- **SC-002**: RED demos **R-1..R-8** verified from logs (parent = implementation SHA; diff only demo files; failure message + non-zero exit); paired green control; scratch branches deleted.
- **SC-003**: `gc_pr4_mig_*`, `gameclub_test_sqlchk_*`, and at least one stem prefix fail the gate when leaked; templates never false-red (**AC-3**).
- **SC-004**: Unset template in Release/CI fails naming `GAMECLUB_TEST_DATABASE` (**AC-8b** / **R-7**).
- **SC-005**: `git diff 9cd993d3..HEAD -- src` empty; no Lane 1 paths; fence audit clean (**AC-10**).
- **SC-006**: `dotnet build -warnaserror` clean; installer job green (B-6).

## Assumptions

- xUnit remains **2.9.3** (no v3 / no `IAssemblyFixture`).
- `"test net10"` continues to run both Server.Tests and Kiosk.Windows.IntegrationTests via `GameClub.linux.slnf`.
- Scratch RED demos use `agent/scratch/*` only; never merged; workflow mutations use separate script files + local `yaml.safe_load` before push (see `plan.md` / `tasks.md`).
- G2 ubuntu step (`ci.yml` 112–129) stays report-only for leftovers; gating is via OC-1 inside `"test net10"`.
- Criteria.md and this brief override `AGENTS.md` on PR handling for this stage (**NO PR**).
)
