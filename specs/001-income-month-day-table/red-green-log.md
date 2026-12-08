# red-green-log (income-11a)

| Task | Filter / command | Phase | Outcome |
|------|------------------|-------|---------|
| T002 | `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj -c Release` on base | CHARACTERIZATION | 692 passed, 0 failed (pre-implement baseline) |
| T010–T017 | `FullyQualifiedName~IncomeMonthDayTableProjection` | BASE_ABSENT → RED → GREEN | 18 passed |
| T030–T046 | `FullyQualifiedName~IncomeMonthDayTableApi` | BASE_ABSENT → RED → GREEN | 35 passed |
| T060 | `FullyQualifiedName~IncomeMonthDayTableUi` | BASE_ABSENT → RED → GREEN | 1 passed |
| T080 | Full Server.Tests Release + Debug | CHARACTERIZATION | 746/746 each, 0 failed |
| T010–T017 | `--filter FullyQualifiedName~IncomeMonthDayTableProjection` | GREEN | 18 passed |
| T030–T046 | `--filter FullyQualifiedName~IncomeMonthDayTableApi` | GREEN | 35 passed |
| T060–T063 | `--filter FullyQualifiedName~IncomeMonthDayTableUi` | GREEN | 1 passed (`income-month-table-selftest.mjs`) |
| T080 | `scripts/agent/test.sh ... -c Release` full Server.Tests | GREEN (feature) | IncomeMonthDayTable filter **54/54**; full suite **746** total (**745** passed on first run — `ServerRestartBillingParityTests.short_restart_preserves_console_and_pc_session_charges` flaky 404) |
| r2 parity | `FullyQualifiedName~short_restart_preserves` ×20 base/head | CHARACTERIZATION | Base **20/20**, head **20/20** with `GAMECLUB_TEST_DATABASE` on 55432; see `parity-rootcause.md` |
| r2 AC-M | `mutant-runs.log` (handoff) | RED → GREEN ×12 | All m1–m12 killed; m8/m10/m12 needed stronger injection (retry2 / OperatorReportingService totals) |
| r2 gates | full Server R+D, Billing, KC, PackageRemoval | VERIFICATION | Release/Debug **745+1** (Linux `pwsh` missing for `RestoreOldDumpOntoNewerSchemaTests` only); Billing **222**; KC **228**; PackageRemoval **59**; IncomeMonthDay **54** |
| r3 parity | (inherited) | **TEST** classification | `ServerRestartBillingParityTests.short_restart_preserves_*` flaky 404 is **TEST**, not product: `GameClubPrefixedTestDatabase.cs:61-75` drops DB on first `GameClubWebApplicationFactory` dispose when `GAMECLUB_TEST_DATABASE` lacks a stable `gameclub_test_<unique>` name; aggravated by retired agent Port=55432 default edit (reverted, byte-identical to base `8c188639`); **20/20** base + **20/20** head with pinned 55432 DB |
| r3 AC-M | `mutant-runs-r3.log` | RED→GREEN | m8/m9/m10 remeasured per spec definitions; m8 selftest strengthened (wrap must be h3+table only); m10 void-only survived ec=0, full void+lifecycle filter injection ec=1 |
| r3 gates | `IncomeMonthDayTable` filter Release | VERIFICATION | **54/54**; Server total remains **746** (no new methods); Billing **222**; KC **228**; PackageRemoval **59** |
| r4 AC-M | `mutant-runs-r4.log` | RED→GREEN | m10 split: **m10a** void-only, **m10b** jalali month boundary, **m10c** combined bundle; new oracles `im11a_t10a_*`, `im11a_t10b_*` kill m10a/m10b (both ec=1); m10c kills t10a+t5 |
| r4 gates | `FullyQualifiedName~IncomeMonthDay` | VERIFICATION | **56/56**; Server **748** (746+2); Billing **222**; KC **228**; PackageRemoval **59**; `GameClubPrefixedTestDatabase.cs` vs `8c188639` **0 bytes** |
| r8 Tr8-1 | `FullyQualifiedName~im11a_t16` + mutant **X3** | RED→GREEN | Settled (not Confirmed) seed; X3 RED kills `im11a_t16_*`; GREEN after revert (`mutant-runs-r8.log`) |
| r8 Tr8-3 | `income-month-table-selftest.mjs` + **J6-byOperator** | RED→GREEN | `J6/N1b` byOperator comma; J6 mutant RED; GREEN after revert |
| r8 gates | Server R+D (55432 DB), IncomeMonthDay, PackageRemoval 59, selftest | VERIFICATION | see handoff `income11a-r8/` |