# red-green-log r5 (on 9caeffe)

| Item | Phase | Evidence |
|------|-------|----------|
| F1 snapshot race `im11a_t11_*` | RED@9caeffe → GREEN | Barrier confirm between monthly/pending reads; repeatable-read tx |
| F2 stale month UI | RED@9caeffe → GREEN | `im11aMonthlyIncomeLoadSeq` + single `monthly-days` payload; jsdom stale test |
| F3 `9378/10` | RED@9caeffe → GREEN | `im11a_t12_*` → 400 `invalid_month`, not 500 |
| F3 `9378/11` | CHARACTERIZATION@9caeffe | Already 400 on parent; not red-first evidence |
| F4 pending SQL bound | GREEN | `im11a_t14_*` legacy parity; `im11a_t15_*` RP2 oracle 3,500 |
| F6 operator invalid month | GREEN | `im11a_t6_operator_invalid_month_*` → 403 before 400 |
| F7/F8 DI + `monthlyIncome` | GREEN | `im11a_t13_*`; scoped `IncomeMonthDayTable` |
| T3 no-token | **CHARACTERIZATION** | Middleware returns 401 for all `/api/operator/*`; not red-first |
| F4 query shape | RED if SQL bound removed | `im11a_t18_*` (`WorkingDayYear >` / `<` in pending SQL) |
| RP7 wallet/gift | GREEN | `im11a_t17_rp7_*` (kills X11, X13) |
| Ruling auth | GREEN | `EnsureAggregateReportAccess` in `IncomeMonthDayTable` + `OperatorContext`; `OperatorReportingService.cs` byte-identical to 9caeffe |
| Ruling commas | GREEN | `renderIncomeSummary(body, formatAmount?)`; monthly path passes `im11aFmtToman`; jsdom daily-vs-monthly guard |

Counts (Release R==D): Server **756 passed / 757 total** (parent 756 + `im11a_t17`,`im11a_t18` − drop `9378/11` t12 case); topic **65** `im11a_*`; Billing **222**; KC **228**; PackageRemoval **59**. Unrelated fail: `RestoreOldDumpOntoNewerSchemaTests` (pwsh).