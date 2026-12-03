# income-11a follow-ups (post-r6)

| ID | Topic | Notes |
|----|--------|--------|
| **CLOSED-PO / PO-1** | Wallet top-up must never be pending / unconfirmed | **Ruling — صادق, 2026-12-03 15:39:** «شارژ کیف پول بدون تایید نداریم به هیچ وجه» — a pending or unconfirmed wallet top-up (card-to-card included) must **never** exist. **QA note (4a51e95):** day-1 close record 55,000 vs report 240,000, after a pending wallet top-up confirmed later back-dates onto the closed day, is a **consequence** of a separate product defect (the app can currently create a pending wallet C2C top-up). That defect is fixed in its own later PR (**wallet top-up confirmed-only**). **This PR** adds no wallet-pending assert or behaviour. |
| F5 | `MonthlyIncomeAsync` N+1 per working day | One panel click still walks every day in the month inside `OperatorReportingService.cs` (forbidden path); `monthly-days` embeds `monthlyIncome` once but does not batch per-day income SQL. |
| **N7** | income-11a nits closed in r6 | Stale-month error banner (N6), jsdom comma scope (S4–S6), duplicate `im11aFmtAmount`, duplicated `renderIncomeSummary` body, production test seams (`ExplainBoundedMonthQuerySql` internal; build coordinator hook via test DI). |
| **N8** | On `main` only | Unrelated operator-panel / reporting drift outside income-11a allow-list; tracked on main, not gated by this topic. |

## Known items (PR body)

| ID | Topic | Notes |
|----|--------|--------|
| **N1b** | Monthly summary `byOperator` comma pin | Jsdom asserts `renderIncomeSummary(..., im11aFmtToman)` comma-formats `byOperator` amounts (r8); mutant **J6-byOperator** kills it. |
| **Ds13** | `Ds13CheckpointRaceIntegrationTests` order pollution | Random-order / shared-DB pollution reproduces on **main `8c18863`**; not income-11a scope; gate separately from this topic. |