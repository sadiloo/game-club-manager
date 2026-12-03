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