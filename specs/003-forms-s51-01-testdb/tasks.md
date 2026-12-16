# Tasks: S51-01 test-DB isolation

**Input**: [spec.md](./spec.md), [plan.md](./plan.md)  
**Prerequisites**: Clarify locked (ruling: بن 2026-12-15 16:03). **No coding** until `APPROVED: implement specs/003-forms-s51-01-testdb`.  
**TDD**: R2a — every behavioural task is **RED then GREEN**; record in `red-green-log.md`.  
**Allow-list**: factory, `GameClubPrefixedTestDatabase.cs`, new test file(s), exactly 4 ubuntu postgres `ci.yml` lines, feature dir.

## Test name map (mutant killers)

| Mutant | Behavioural test (FullyQualifiedName~) |
| --- | --- |
| HM-G1 | `g1_unset_or_empty_gameclub_test_database_fails_loud_naming_variable` |
| HM-G2 | `g2_effective_port_5432_is_refused_before_connect` |
| HM-G3 | `g3_shared_or_unprefixed_database_name_is_refused` |
| HM-LEFT-CI | `leftover_gameclub_test_databases_fail_loud_in_ci_or_release` |

---

## Phase 0: Ledger

- [ ] **T000** Create `specs/003-forms-s51-01-testdb/red-green-log.md` (R2a ledger; link each RED/GREEN + mutant run).

---

## Phase 1: G1 — required env (criterion 3, FR-G1, FR-G1DOC)

### RED

- [ ] **T001** **RED** Add `tests/GameClub.Server.Tests/GameClubTestDatabaseRequiredTests.cs` — `g1_unset_or_empty_gameclub_test_database_fails_loud_naming_variable`: pass empty/unset value into pure G1 entry; assert throws and message names `GAMECLUB_TEST_DATABASE`. No process-env mutation required (R2b). Body must run; record assertion message.

### GREEN

- [ ] **T002** **GREEN** Implement G1 in `GameClubPrefixedTestDatabase.cs`; remove silent `localhost:55432/postgres` default; call G1 on every template/resolve path. Comment at throw states required env shape (Q5→B). Wire factory / `ResolveDedicatedConnectionStringOrCreate` / `ResolveServerTemplate` so unset cannot bypass.

**Checkpoint**: G1 test GREEN; HM-G1 (delete G1 only) → G1 test RED.

---

## Phase 2: G2 — refuse port 5432 (criterion 4, FR-G2)

### RED

- [ ] **T003** **RED** Same test file — `g2_effective_port_5432_is_refused_before_connect`: connection string with explicit Port=5432 **and** one that resolves to default 5432; assert refuse before any connect. Assert **effective** port (T17), not a brittle literal-only check that failed on ubuntu historically.

### GREEN

- [ ] **T004** **GREEN** Implement G2 in `GameClubPrefixedTestDatabase.cs`; invoke on every create/connect/drop path. No escape hatch.

**Checkpoint**: G2 GREEN; HM-G2 → G2 test RED.

---

## Phase 3: G3 — shared / unprefixed names (criterion 5, FR-G3)

### RED

- [ ] **T005** **RED** Same test file — `g3_shared_or_unprefixed_database_name_is_refused`: at least **`gameclub_test_ci`** and one **non-prefixed** name refused as create/run/drop target before connect. (Bare `gameclub_test` already partially covered by `TestDatabaseGuard`; do not loosen those tests.)

### GREEN

- [ ] **T006** **GREEN** Extend G3 in `GameClubPrefixedTestDatabase.cs` (refuse `gameclub_test_ci` + non-prefix + `gameclub_test`); call on every create/connect/drop path. Do **not** refuse CI’s `gameclub_test_<run_id>_…_linux` template name (P1b).

**Checkpoint**: G3 GREEN; HM-G3 → G3 test RED. `TestDatabaseGuardTests` + `ServerCheckpointDatabaseGuardTests` still green unchanged.

---

## Phase 4: Isolation — always mint 12hex (criterion 1, FR-ISO)

### RED

- [ ] **T007** **RED** Behavioural test(s) in the new file (or sibling): when a valid template env is supplied, factory/resolve path still creates a unique `gameclub_test_<12hex>` (not the env Database= name); dispose drops the **tracked** name only.

### GREEN

- [ ] **T008** **GREEN** Change `ResolveDedicatedConnectionStringOrCreate` / factory so env is template-only; always `EnsureInitialized()` mint + dispose tracked drop. Paste create/connect/drop call sites through G1–G3 into `red-green-log.md`.

**Checkpoint**: Isolation test(s) GREEN; no shared run-in DB when env set.

---

## Phase 5: Leftovers — list + CI/Release fail (criterion 8, FR-LEFT; Q1→C, Q2→C)

### RED

- [ ] **T009** **RED** `leftover_gameclub_test_databases_fail_loud_in_ci_or_release`: under CI/Release detector, simulated leftover `gameclub_test_*` → fail loud; under local/Debug, list-only (no fail). Suite owns listing (`ci.yml` unchanged beyond port lines).

### GREEN

- [ ] **T010** **GREEN** Implement leftover scan/list in suite teardown path (allow-list files only). Fail when leftovers > 0 in CI/Release; list-only locally.

**Checkpoint**: Leftover tests GREEN; **HM-LEFT-CI** (remove fail-loud only) → leftover CI/Release test RED.

---

## Phase 6: ci.yml four lines (criterion 2, FR-CI)

- [ ] **T011** Edit `.github/workflows/ci.yml` ubuntu net10 only: (1) ports `55432:5432`, (2–3) both env `Port=55432`, (4) `psql -p 55432`. Verify `git diff origin/main -- .github/workflows/ci.yml` shows **exactly those 4 changed lines**. Do not touch ~L77 filter (PR #71).

**Checkpoint**: Diffstat gate for `ci.yml` passes.

---

## Phase 7: Mutant evidence + verification

- [ ] **T012** Run HM-G1, HM-G2, HM-G3, HM-LEFT-CI **separately**; paste Failed test + assertion message into `red-green-log.md`.
- [ ] **T013** Full verification per plan § Verification / brief §9 (builds, Server.Tests R+D, PackageRemoval 59/59, empty `src/**`, criteria 1–10 table).
- [ ] **T014** Scratch push `agent/scratch/forms-s51-01-<UTC>` only after implement complete; paste scratch-ci URL + result before requesting GO push. **No real push** without `GO push <sha>` from بن.

---

## Parallelism notes

- T001–T006 are sequential TDD pairs (G1→G2→G3) sharing one new test file and one harness file.
- T007–T010 depend on G1–G3 call sites existing.
- T011 may land after guards compile against Port=55432 locally; CI proof needs the four lines.
- T012–T014 are post-green gates.

## STOP conditions (from brief)

Preflight fail; base drift; change outside allow-list; `ci.yml` more than 4 lines or conflict on PR #71 filter line; red CI on real push → STOP and report.
