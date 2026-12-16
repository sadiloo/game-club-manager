# Implementation Plan: S51-01 test-DB isolation

**Branch**: `cursor/forms-s51-01` | **Date**: 2026-12-15 | **Spec**: [spec.md](./spec.md)

**Input**: Clarify-locked spec (ruling: بن 2026-12-15 16:03). Implement only after `APPROVED: implement specs/003-forms-s51-01-testdb`.

## Summary

Harden Server.Tests Postgres isolation: require `GAMECLUB_TEST_DATABASE` (G1), refuse port 5432 (G2), refuse shared/non-prefixed names including `gameclub_test_ci` (G3), always mint/drop `gameclub_test_<12hex>` per factory, move ubuntu net10 to host port 55432 (exactly four `ci.yml` lines), and have the suite list leftovers (fail loud in CI/Release, list-only locally).

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / .NET 10 (Server.Tests); net48 build parity per AGENTS |
| Storage | PostgreSQL 16 — tests **only** `Host=localhost;Port=55432;…` |
| Testing | xUnit + VSTest; `scripts/agent/build.sh` / `test.sh` |
| Allowed paths | Factory, `GameClubPrefixedTestDatabase.cs`, new test file(s), 4 ubuntu postgres `ci.yml` lines, feature dir |
| Forbidden | `src/**`, shell/WPF, scripts, billing/lease, LiveDatabaseReset, other CI lines |

## Approach

1. **Pure guards in `GameClubPrefixedTestDatabase.cs`** (DDD / R2b): functions of connection-string / name values; callable with an explicit string (no process-env mutation required in tests).
2. **Call every create / connect / drop path** through those guards (criterion 6); factory uses mint-always path (stop returning env Database= as the run-in DB).
3. **New `GameClubTestDatabaseRequiredTests.cs`**: behavioural RED-first tests for G1, G2, G3 (`gameclub_test_ci` + non-prefixed), isolation mint/drop, leftover list + CI/Release fail.
4. **`ci.yml`**: only the four port lines (criterion 2). Leftover listing stays in-suite (clarify Q1→C).
5. **G1 throw comment** states required env shape (clarify Q5→B); docs = FOLLOW-UP.
6. **Dispose drop catch**: FOLLOW-UP (clarify Q4→C); do not change this round.

### Env role after change (P1b)

`GAMECLUB_TEST_DATABASE` = admin/template (Host/Port/Username/Password; Database= ignored for run-in name). Each factory always creates `gameclub_test_<12hex>` and drops the tracked name on dispose.

### Leftover policy (clarify Q1→C, Q2→C)

| Mode | Behaviour |
| --- | --- |
| Local / Debug (not CI, not Release gate) | List leftover `gameclub_test_*` (count + names); do **not** fail |
| CI or Release | List leftovers; **fail loud** if count > 0 |

Detection of CI/Release: use existing process signals already used by the suite if any; otherwise `Configuration` / `DOTNET_ENVIRONMENT` / `CI` env — choose the smallest check that matches “CI/Release” without new dependencies. Document the chosen detector in `red-green-log.md` at implement.

## Harness mutant list (concrete)

No product mutants. Each harness mutant is removed **alone**; the named behavioural test must go RED (assertion message from the test body, not a framework compile error).

| Mutant ID | Change (alone) | Killed by behavioural test |
| --- | --- | --- |
| **HM-G1** | Remove G1 only (restore unset/empty → silent default / no throw naming `GAMECLUB_TEST_DATABASE`) | `g1_unset_or_empty_gameclub_test_database_fails_loud_naming_variable` |
| **HM-G2** | Remove G2 only (allow effective port 5432 through create/connect/drop) | `g2_effective_port_5432_is_refused_before_connect` |
| **HM-G3** | Remove G3 only (allow `gameclub_test_ci` / non-prefixed as create/run/drop target) | `g3_shared_or_unprefixed_database_name_is_refused` (covers `gameclub_test_ci` and a non-prefixed name) |
| **HM-LEFT-CI** | Remove leftover-fail in CI/Release only (still may list; never fails when leftovers > 0 under CI/Release) | `leftover_gameclub_test_databases_fail_loud_in_ci_or_release` |

Guard-removed evidence (criterion 7): three separate local runs with only HM-G1 / HM-G2 / HM-G3 applied, each showing `Failed <test>` + assertion message; plus HM-LEFT-CI run. Paste into `red-green-log.md`.

## ci.yml exact edit map

| # | Location (ubuntu net10) | From | To |
| --- | --- | --- | --- |
| 1 | `services.postgres.ports` | `5432:5432` | `55432:5432` |
| 2 | `GAMECLUB_DATABASE` | `Port=5432` | `Port=55432` |
| 3 | `GAMECLUB_TEST_DATABASE` | `Port=5432` | `Port=55432` |
| 4 | pin postgresql client 16 `psql` | default/5432 | `-p 55432` |

Do not touch the linux `dotnet test` filter line (~L77 / PR #71). Conflict = STOP.

## Verification (implement phase; from brief §9)

1. Merge `origin/main` (`git log --oneline -3`).
2. Final-newline scan of all changed files.
3. net48 **and** net10 Release `-warnaserror` builds in separate blocks; warnings == main.
4. Full Server.Tests Release **and** Debug; 0 failed; counts vs base; PackageRemoval* 59/59.
5. `git diff --stat origin/main`: empty `src/**`; `ci.yml` exactly 4 lines.
6. HM-G1 / HM-G2 / HM-G3 (+ HM-LEFT-CI) guard-removed RED runs; paste create/connect/drop call sites.
7. Criteria 1–10 table with results.
8. Scratch run (before GO push): URL + result; service port 55432; passed/total; leftover count == 0.

## Out of scope / FOLLOW-UPS

See [follow-ups.md](./follow-ups.md): Dispose catch (FU-1), docs (FU-2), ShellServerConfigurationTests (FU-3), LiveDatabaseReset (FU-4).
