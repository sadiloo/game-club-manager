# Red-green log — S51-01 test-DB isolation

**Branch**: `cursor/forms-s51-01`  
**Spec**: [spec.md](./spec.md) | [tasks.md](./tasks.md)  
**Criteria**: GO v3 sha256 `997eff988c99a8209ca6aaed0797f1de793e87af4ea350cb5a6a48e7240dd31a`

| Task | Phase | Evidence |
| --- | --- | --- |
| T000 | ledger | this file |
| T001 G1 | RED | `Assert.Throws() Failure: No exception was thrown` ×3 (`/tmp/g1-red.log`) |
| T002 G1 | GREEN | Passed 3/3 (`/tmp/g1-green.log`) |
| T003 G2 | RED | `Assert.Throws() Failure: No exception was thrown` ×2 (`/tmp/g2-red.log`) |
| T004 G2 | GREEN | Passed 2/2 (`/tmp/g2-green.log`) |
| T005 G3 | RED | `gameclub_test_ci` → No exception (`/tmp/g3-red.log`; postgres case already green) |
| T006 G3 | GREEN | Passed 13 with guard tests (`/tmp/g3-green.log`) |
| T007 ISO | RED | `Assert.NotEqual() Failure: Strings are equal` env DB returned (`/tmp/iso-left-red.log`) |
| T008 ISO | GREEN | mint ≠ env; factory sets `GAMECLUB_TEST_DATABASE` to minted CS (ServerApplication prefers env) |
| T009 LEFT | RED | `Assert.Throws() Failure: No exception was thrown` (`/tmp/iso-left-red.log`) |
| T010 LEFT | GREEN | ReportLeftoverDatabases throws when failLoud; suite marker + Dispose/ProcessExit check |
| T012 HM-G1 | RED alone | Failed g1_* / No exception (`/tmp/hm-g1.log`) |
| T012 HM-G2 | RED alone | Failed g2_* / No exception (`/tmp/hm-g2.log`) |
| T012 HM-G3 | RED alone | Failed g3_* ×2 / No exception (`/tmp/hm-g3.log`) |
| T012 HM-LEFT-CI | RED alone | Failed leftover_* / No exception (`/tmp/hm-left.log`) |

## Call sites (criterion 6)

Guards live in `GameClubPrefixedTestDatabase.cs`:

| Guard | Method | Call sites |
| --- | --- | --- |
| G1 | `EnsureGameClubTestDatabaseRequired` | `ResolveServerTemplate`; `ResolveDedicatedConnectionStringOrCreate`; hooked via factory ConfigureWebHost |
| G2 | `EnsureAllowedTestPort` | `ResolveServerTemplate`; `EnsureInitialized` (admin + `EnsureConnectionAllowed`); `Dispose` before drop; `EnsureConnectionAllowed`; factory after resolve |
| G3 | `EnsureAllowedTestDatabaseName` | `EnsureInitialized` before create; `Dispose` before drop; `EnsureConnectionAllowed`; `TestDatabaseGuard.EnsureDeletableDatabaseName` → delegates here; factory CreateHost before EnsureDeleted |

## Full suite (local)

- Server.Tests Release + `DisableTestParallelization`: **superseded** — early local note said 959/959 (`/tmp/*.log` not preserved). At d2db2f6 / fix-round evidence: **960/960** (see below).
- PackageRemoval*: **59/59** (`FullyQualifiedName~PackageRemoval`)
- `src/**` diff vs `origin/main`: empty; `ci.yml` numstat was recorded as `4 4` here but the accepted port-remap edit is **+8/−6** (AMENDMENT 4) — do not treat `4 4` as current fact.

## Fix round (NO-GO 49591650723)

Root cause: [fix-round-root-cause.md](./fix-round-root-cause.md).

## Scratch fix RED — 2026-12-15 run 49617812988

- Branch `agent/scratch/forms-s51-01-fix-20261215184035` @ b717721 = XFIX bfc6c17 + one scratch commit.
- ubuntu: Server.Tests success; G2 success (~12m, no 30m hang); orphan FATAL env DB missing; mutants skipped.
- windows B-6: scratch called nonexistent `./scripts/windows/install-ci-postgres.ps1` (ci.yml uses inline `choco install postgresql16`).
- STOP: no second scratch push. Orphan connect fixed locally to `-d gameclub_test` + env datname filter; Windows scratch must copy choco verbatim.

| Change | Evidence |
| --- | --- |
| Assembly teardown (ALC Unloading + ProcessExit), not zzz order | `GameClubTestDatabaseAssemblyTeardown` |
| DisposeLeaked snapshot `.ToArray()`; DropTracked skips live-owned DBs | HM-A3 KILLED |
| No leftover check / `Environment.Exit` in per-DB Dispose | G2 hang root |
| `FailFast` instead of `Exit` on suite leftover | G2 hang root |
| Marker write via `Path.GetTempPath()` + tolerate missing BaseDirectory | installer B-6 DirectoryNotFound |
| ci.yml orphan-writers `Port=55432` + Database from env | criterion (c) |
| Server.Tests after fix | **960/960**, leftover DBs on PG **0** (`/tmp/server-tests-fix2.log`; `/tmp` evidence not preserved long-term) |

## Superseded counts (Issue #87 / AC-7)

Do **not** treat the older local **959/959** note or `ci.yml` numstat **`4 4`** as current facts. Accepted historical correction: **960/960** at d2db2f6; `ci.yml` port remaps **+8/−6** (AMENDMENT 4).

## Notes

- `ServerApplication` overwrites `ConnectionStrings:Default` with `GAMECLUB_TEST_DATABASE` when set (`src` out of allow-list). Factory sets env to the minted connection string after mint so host and factory share one DB.
- Leftover scan counts only `gameclub_test_` + 12 hex (ignores template labels like `*_linux` / `localdev`).
- Dispose catch unchanged (Q4 follow-up). ClearPool before drop to improve drop success.
