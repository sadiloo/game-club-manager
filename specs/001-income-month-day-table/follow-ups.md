# income-11a follow-ups (post-r6)

| ID | Topic | Notes |
|----|--------|--------|
| **OPEN-PO / PO-1** | Pending wallet C2C top-ups / back-dating on confirm | **Open question with صادق** — not a follow-up item. Merge waits on his answer. **No test** locks wallet-top-up pending behaviour until he answers; **add a test once he answers.** |
| F5 | `MonthlyIncomeAsync` N+1 per working day | One panel click still walks every day in the month inside `OperatorReportingService.cs` (forbidden path); `monthly-days` embeds `monthlyIncome` once but does not batch per-day income SQL. |
| **N7** | income-11a nits closed in r6 | Stale-month error banner (N6), jsdom comma scope (S4–S6), duplicate `im11aFmtAmount`, duplicated `renderIncomeSummary` body, production test seams (`ExplainBoundedMonthQuerySql` internal; build coordinator hook via test DI). |
| **N8** | On `main` only | Unrelated operator-panel / reporting drift outside income-11a allow-list; tracked on main, not gated by this topic. |