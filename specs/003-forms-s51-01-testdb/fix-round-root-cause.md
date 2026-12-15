# Fix-round root cause — run 49591650723 / job 152710396053

## (a) Leftover `gameclub_test_514524999e6a`

Evidence from ubuntu `test net10` log:

```
Failed GameClub.Server.Tests.ZzzLeftoverGameClubTestDatabaseSuiteTests.zzz_suite_teardown_disposes_leaks_and_reports_zero_minted_leftovers
LEFTOVER_GAMECLUB_TEST_DATABASES count=1 names=[gameclub_test_514524999e6a]
```

Mint source (same assembly, undisposed factories — not IntegrationTests process):

```
tests/GameClub.Server.Tests/PcSpecialBandHarnessTests.cs
  L29  var local = new GameClubWebApplicationFactory { ... }   // no Dispose
  L96  var local = new GameClubWebApplicationFactory { ... }   // no Dispose
tests/GameClub.Server.Tests/PcSpecialBandProductionIgnoresHarnessEnvTests.cs
  L31  var factory = new GameClubWebApplicationFactory();     // no Dispose
```

Why dispose did not run: those locals are never `using`/`await using`. Suite relied on `zzz_*` + `TestCollectionOrderer` to call `DisposeLeakedFactoriesForSuiteTeardown` last; xUnit does not guarantee collection order by name, so the leaked DBs can outlive the zzz assert.

## (b) G2 hang after leftover print

```
LEFTOVER_GAMECLUB_TEST_DATABASES count=1 names=[gameclub_test_514524999e6a]
Leftover gameclub_test_* databases after suite: gameclub_test_514524999e6a
Passed ... live_server_two_outages_bill_matches_main_g2_oracle
##[error]The action 'kiosk owned-server G2 and re-pair oracle' has timed out after 30 minutes.
```

`GameClubPrefixedTestDatabase.Dispose` finally called `RunSuiteLeftoverCheck` → `Environment.Exit(1)` under vstest while the host still had threads; Exit did not finish the job, step hung until timeout.

## (c) Orphan-writers step

`ci.yml` post-test step still uses `psql ... -d gameclub_test` with default port 5432 (service is 55432).

## (d) Installer B-6 `DirectoryNotFoundException`

`WriteLeftoverLine` writes `AppContext.BaseDirectory/LEFTOVER_...` and hardcodes `/tmp/LEFTOVER_...`. On Windows installer layout, `/tmp` is missing and/or BaseDirectory is gone during collection cleanup → cleanup failure → exit 1 despite 2/2 passed.
