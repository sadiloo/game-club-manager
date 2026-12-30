# Feature Specification: S51-01 test-DB isolation

**Feature Branch**: `cursor/forms-s51-01` (git); SpecKit dir `specs/003-forms-s51-01-testdb`

**Created**: 2026-12-15

**Status**: Clarify locked (بن 2026-12-15 16:03); plan+tasks written; await `APPROVED: implement specs/003-forms-s51-01-testdb`

**Input**: KERNEL-SK v1 Checkpoint v3 full — Forms S51-01 test-DB isolation, r1

**Product spec**: None. Harness / CI isolation only. No product mutants. No `src/**` changes.

**Base commit**: `d7eb79f09bed277b25a9de4880e0e99151064cca` (`origin/main`, verified `git ls-remote`)

**Criteria source**: WS1-S51-01-TESTDB.md (review-notes/criteria-2026-12-15), sha256 `901a68c816ea351a6fc2a63ed453c1ad23a5334c6a2d9c3b2d712e934680de0b` — clarify answers locked **ruling: بن 2026-12-15 16:03**; nothing added after lock

---

## Goal

Every `GameClub.Server.Tests` test runs in its own `gameclub_test_<12hex>` DB on port **55432**, dropped afterwards; `GAMECLUB_TEST_DATABASE` is required and fails loud; port **5432** and shared names are refused by three guards (**G1–G3**), each proven by its own RED test.

---

## Preflight (P0 / P1b)

| Check | Result |
| --- | --- |
| Base SHA vs `origin/main` | **PASS** — local HEAD and `ls-remote` both `d7eb79f09bed277b25a9de4880e0e99151064cca` |
| Panel-login-lock merged | **PASS** — PR #68 `cursor/panellock-ab` MERGED 2026-12-13; `PanelLogin*` present in factory seed/reset |
| Goal already met? | **NO** — gaps below remain on base |
| Criteria file in tree | **MISSING** — sha256 cited in brief; text copied into § GO criteria below from task prompt |

### Gaps on base (verified in code)

| Gap | Evidence |
| --- | --- |
| G1 missing | `ResolveServerTemplate()` (`GameClubPrefixedTestDatabase.cs` L84–104) silently defaults to `localhost:55432/.../postgres` when env unset |
| G2 missing | Set env value is not port-checked; no refuse of 5432 before connect/create/drop |
| G3 incomplete | `gameclub_test_ci` is **not** refused as run-in/create/drop target; `TestDatabaseGuard` refuses bare `gameclub_test` and non-prefix, but not `gameclub_test_ci` |
| Env used as shared test DB | `ResolveDedicatedConnectionStringOrCreate` (L106–131) returns the env connection string itself when set — factories share CI's `gameclub_test_<run_id>_<attempt>_linux` instead of minting `gameclub_test_<12hex>` |

### P1b — CI `GAMECLUB_TEST_DATABASE` vs G1–G3

**CI ubuntu net10 today** (`.github/workflows/ci.yml` L30–31):

```text
Host=localhost;Port=5432;Database=gameclub_test_${{ github.run_id }}_${{ github.run_attempt }}_linux;Username=postgres;Password=postgres
```

| Question | Finding |
| --- | --- |
| Is env only admin/base, or the DB tests run in? | **Today: the DB tests run in.** `ResolveDedicatedConnectionStringOrCreate` returns env as-is when set; `EnsureInitialized()` (unique 12hex) runs only when env is unset. **Intended after this topic (criteria 1 + brief GAP):** env is admin/template (host/port/user/password); each factory always mints/drops `gameclub_test_<12hex>`. |
| Would G1 refuse CI's value? | **No** — CI sets the variable (non-empty). |
| Would G2 refuse CI's value? | **Today yes (Port=5432).** After the allowed 4-line `ci.yml` change → `Port=55432`, G2 does **not** refuse. |
| Would G3 refuse CI's Database name? | **No** — `gameclub_test_<run_id>_<attempt>_linux` has prefix `gameclub_test_`, is not `gameclub_test_ci`, is not exactly `gameclub_test`. Do **not** widen G3. |
| P1b gate | **PASS** — proceed; do not widen guards. |

### Out of scope (confirm)

- `LiveDatabaseReset.cs` — S51-C1
- `TestDatabaseGuardTests` / `ServerCheckpointDatabaseGuardTests` — stay green unchanged
- `src/**`, Shell/WPF, Kiosk Windows tests, `scripts/**`, billing/lease

---

## Scope allow-list (= DONE D3, rewritten clarify Q3→C)

| Allowed | Notes |
| --- | --- |
| `tests/GameClub.Server.Tests/GameClubPrefixedTestDatabase.cs` | Guards G1–G3 + leftover helpers live here |
| `tests/GameClub.Server.Tests/GameClubWebApplicationFactory.cs` | Call sites; isolation path |
| `tests/GameClub.Server.Tests/GameClubTestDatabaseRequiredTests.cs` (and any sibling new test file(s) under Server.Tests for this topic) | **New** — G1–G3 + leftover behavioural tests |
| `.github/workflows/ci.yml` | **Exactly 4** ubuntu postgres lines (criterion 2); nothing else |
| `specs/003-forms-s51-01-testdb/**` | Feature dir |

`src/**` diff MUST be empty. No shell/WPF. No other CI changes.

### ci.yml exact diff (criterion 2)

1. postgres service ports: `5432:5432` → `55432:5432`
2. `GAMECLUB_DATABASE` Port=`5432` → `55432`
3. `GAMECLUB_TEST_DATABASE` Port=`5432` → `55432`
4. `psql` in "pin postgresql client 16" → `-p 55432`

Do **not** touch PR #71's linux dotnet test filter line (~L77). Conflict on that line = STOP.

---

## GO criteria (verbatim from review; frozen after clarify + LOCK-1)

Source: WS1-S51-01-TESTDB.md (review-notes/criteria-2026-12-15), sha256 `901a68c816ea351a6fc2a63ed453c1ad23a5334c6a2d9c3b2d712e934680de0b` [DRAFT until LOCK-1 with صادق's OK]

# WS1 S51-01 test-DB isolation — GO criteria v2 (بن rulings 2026-12-15; frozen after clarify; nothing added after lock)

Scope allow-list: GameClubWebApplicationFactory, GameClubPrefixedTestDatabase.cs, the new test file, and ci.yml (limited lines, item 2). src/** (app code) diff must be empty. No product mutants apply; each harness guard is proven by its own red-first behavioural test.

1. Isolation (already on main, must not regress): each factory creates a unique `gameclub_test_<12hex>` DB and drops exactly that DB on dispose, including when a test fails. The drop uses the tracked name, never a name re-read from env, and never drops a shared DB.
2. ci.yml diff is exactly these lines and nothing else: (a) ubuntu net10 postgres service mapping 5432:5432 -> 55432:5432; (b) the 2 env lines GAMECLUB_DATABASE and GAMECLUB_TEST_DATABASE Port=5432 -> Port=55432; (c) the 1 psql line in "pin postgresql client 16" -> port 55432. Review checks `git diff main -- .github/workflows/ci.yml` shows only these 4 changed lines.
3. Guard G1, unset/empty GAMECLUB_TEST_DATABASE: fails loudly at startup with a message naming the variable. No fallback (the current silent default localhost:55432/postgres is removed). Own test, RED when G1 is removed.
4. Guard G2, port 5432: a connection string resolving to port 5432 (explicit or default) is refused before any connect/create/drop. Own test, RED when G2 is removed. Strict: no override or escape hatch.
5. Guard G3, shared names: `gameclub_test_ci`, `gameclub_test`, and any name without the `gameclub_test_` prefix are refused as the DB that tests create, run in or drop, before any connect/create/drop. Own test (cover gameclub_test_ci and a non-prefixed name), RED when G3 is removed.
6. Each guard lives in GameClubPrefixedTestDatabase.cs and is called on every path that creates, connects to or drops a test DB (no path bypasses it; paste the call sites).
7. TDD: red-green log shows each of the G1–G3 tests RED first on behaviour (no regex/source-text tests), and each RED again when only its own guard is deleted (paste the 3 guard-removed runs, local is fine).
8. CI on the exact SHA: ubuntu net10 actually runs the full Server suite against postgres on 55432 (paste the service log/port and passed/total). Count is unchanged or higher than main, nothing skipped or filtered. No leftover `gameclub_test_*` DBs after the run (listed in the log).
9. CI terminal GREEN on the exact SHA: push + PR ci, all jobs.
10. No Skip, retries, sleeps, catch-ignore or `|| true`; nothing outside the allow-list changes.

---

## DONE LIST (صادق approved; D3 rewritten per clarify Q3 → C, ruling: بن 2026-12-15 16:03)

| ID | Text |
| --- | --- |
| D1 | Every Server test uses its own `gameclub_test_*` DB on port 55432 and drops it. |
| D2 | `GAMECLUB_TEST_DATABASE` is required and fails loud, with no 5432 fallback, covered by a new DB-required test. |
| D3 | Allowed paths only: `GameClubWebApplicationFactory`, `GameClubPrefixedTestDatabase.cs`, the new test file(s), and exactly the 4 ubuntu postgres lines in `ci.yml`. No `src`, shell/WPF, or other CI changes. |
| D4 | Review's criteria come before specify; business questions go to صادق. |
| D5 | CI green on the exact SHA, with review and QA GO. |

---

## Functional requirements (harness)

| ID | Requirement |
| --- | --- |
| FR-G1 | Unset/empty `GAMECLUB_TEST_DATABASE` → loud failure naming the variable; no silent default |
| FR-G2 | Effective port 5432 (explicit or Npgsql default) refused before any connect/create/drop; no escape hatch |
| FR-G3 | Refuse `gameclub_test_ci`, `gameclub_test`, and any name without `gameclub_test_` prefix as create/run/drop target before connect/create/drop |
| FR-ISO | Every factory path mints unique `gameclub_test_<12hex>`, drops tracked name on dispose (including test failure) |
| FR-CI | Ubuntu net10 Postgres published on 55432; env Port=55432; pin-client `psql` uses `-p 55432` |
| FR-TDD | New behavioural tests in `GameClubTestDatabaseRequiredTests.cs`; red-first; guard-deleted RED re-runs |
| FR-DDD | Guards are pure functions of the env/connection-string value; testable without mutating process env |
| FR-LEFT | Suite lists leftover `gameclub_test_*` after run (`ci.yml` stays at 4 port lines). Fail loud in CI/Release; list-only locally (clarify Q1→C, Q2→C) |
| FR-G1DOC | At G1 throw: comment stating required env shape; docs FOLLOW-UP (clarify Q5→B) |

### T17 note

Assert the **effective** port from the connection string / builder, not a hard-coded literal `55432` in a way that failed on ubuntu CI historically.

---

## Hard rules (from brief)

- R1: A RED is a PRODUCT defect unless PROVEN a TEST defect.
- R2a: Failing test FIRST; record red (body ran, own assertion message); then code; then green — in `red-green-log.md`.
- R2b: Guards pure / DDD; testable without mutating process env.
- MONEY: never touch billing/lease; PackageRemoval* stays 59/59.
- TESTS: no deleted test, loosened assert, or changed Timeout.

---

## Clarifications

**ruling: بن 2026-12-15 16:03** (technical rulings by بن / coordinator; Q3 and Q5 are technical, not business). Verbatim answers:

1) C: the suite prints the leftovers, and ci.yml stays at the 4 port lines.

2) C: fail loud in CI/Release, list only locally. Leftovers from a crashed local debug run shouldn't block dev work, while in CI a leftover means a dispose bug.

3) C: rewrite D3 to name the allowed paths: the factory, GameClubPrefixedTestDatabase.cs, the new test file(s), and exactly the 4 ubuntu postgres lines in ci.yml. No src, shell/WPF or other CI changes.

4) C: follow-up.

5) B: a comment at the throw stating the required env shape, plus a docs follow-up.

See also [follow-ups.md](./follow-ups.md) (FU-1 Dispose catch; FU-2 docs).

---

## Assumptions (locked; later items → FOLLOW-UPS)

- Existing `TestDatabaseGuardTests` / `ServerCheckpointDatabaseGuardTests` remain unchanged and green.
- `ShellServerConfigurationTests` fallback string mentioning `gameclub_test_ci` is out of allow-list → not touched this round (FU-3).
- Windows CI jobs already use Port=55432; this topic only changes ubuntu net10's four lines.
- Nothing added to GO criteria after this clarify lock; later items are FOLLOW-UPS only.
